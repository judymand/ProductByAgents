import logging
import os
from contextlib import contextmanager
from contextvars import ContextVar
from dataclasses import dataclass, field

from anthropic import Anthropic, APIError

logger = logging.getLogger(__name__)


class LlmConfigurationError(Exception):
    """Raised when the model client cannot be configured."""


class LlmCallError(Exception):
    """Raised when a model request fails or returns no text."""


@dataclass
class TokenUsage:
    input_tokens: int = 0
    output_tokens: int = 0

    def add(self, input_tokens: int, output_tokens: int) -> None:
        self.input_tokens += max(int(input_tokens or 0), 0)
        self.output_tokens += max(int(output_tokens or 0), 0)


@dataclass
class UsageLedger:
    """Per-request token totals, split by the active bucket."""

    buckets: dict[str, TokenUsage] = field(default_factory=dict)
    bucket: str = "default"

    def add(self, input_tokens: int, output_tokens: int) -> None:
        usage = self.buckets.setdefault(self.bucket, TokenUsage())
        usage.add(input_tokens, output_tokens)

    def get(self, name: str) -> TokenUsage:
        found = self.buckets.get(name)
        if found is None:
            return TokenUsage()
        return TokenUsage(found.input_tokens, found.output_tokens)

    def total(self) -> TokenUsage:
        combined = TokenUsage()
        for usage in self.buckets.values():
            combined.add(usage.input_tokens, usage.output_tokens)
        return combined


_ledger: ContextVar[UsageLedger | None] = ContextVar("llm_usage_ledger", default=None)


@contextmanager
def track_usage():
    """Collect token usage for the model calls made inside this block."""
    ledger = UsageLedger()
    token = _ledger.set(ledger)
    try:
        yield ledger
    finally:
        _ledger.reset(token)


def set_usage_bucket(name: str) -> None:
    """Label the next model calls. Ignored when no usage ledger is active."""
    ledger = _ledger.get()
    if ledger is not None:
        ledger.bucket = name


class LlmService:
    """Sends a system prompt and a user message to Claude."""

    MODEL = "claude-haiku-5-5"
    # Thinking tokens count toward this limit. A small budget can end on a
    # thinking block and return no text, which aborts the discussion.
    MAX_TOKENS = 8192

    def __init__(self, api_key: str | None = None, model: str | None = None) -> None:
        key = api_key if api_key is not None else os.environ.get("ANTHROPIC_API_KEY")
        if key is None or not key.strip() or key.strip() == "your_key_here":
            raise LlmConfigurationError(
                "ANTHROPIC_API_KEY is missing. Set it in the environment or in agents/.env."
            )
        self._client = Anthropic(api_key=key.strip())
        self._model = model or self.MODEL

    def complete(self, system_prompt: str, user_message: str, max_tokens: int | None = None) -> str:
        budget = max(max_tokens or self.MAX_TOKENS, self.MAX_TOKENS)
        reply = self._complete_once(system_prompt, user_message, budget, disable_thinking=True)
        if not reply:
            raise LlmCallError("The model returned an empty response.")
        return reply

    def _complete_once(
        self,
        system_prompt: str,
        user_message: str,
        max_tokens: int,
        disable_thinking: bool,
    ) -> str:
        extra_body = {"thinking": {"type": "disabled"}} if disable_thinking else None
        try:
            response = self._client.messages.create(
                model=self._model,
                max_tokens=max_tokens,
                system=system_prompt,
                messages=[{"role": "user", "content": user_message}],
                extra_body=extra_body,
            )
        except APIError as exc:
            if disable_thinking and getattr(exc, "status_code", None) == 400:
                return self._complete_once(
                    system_prompt, user_message, max_tokens, disable_thinking=False
                )
            detail = str(exc).strip() or "The model request failed."
            raise LlmCallError(detail[:300]) from exc

        usage = getattr(response, "usage", None)
        _record_usage(
            getattr(usage, "input_tokens", 0) if usage is not None else 0,
            getattr(usage, "output_tokens", 0) if usage is not None else 0,
        )

        reply = _visible_text(response)
        if not reply:
            logger.warning(
                "Model returned no text (stop_reason=%s, blocks=%s)",
                getattr(response, "stop_reason", None),
                [getattr(block, "type", None) for block in getattr(response, "content", [])],
            )
        return reply


def _visible_text(response: object) -> str:
    parts = [
        block.text
        for block in getattr(response, "content", [])
        if getattr(block, "type", None) == "text" and getattr(block, "text", "")
    ]
    return "\n".join(parts).strip()


def _record_usage(input_tokens: int, output_tokens: int) -> None:
    ledger = _ledger.get()
    if ledger is not None:
        ledger.add(input_tokens, output_tokens)
