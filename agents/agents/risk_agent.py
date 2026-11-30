import json
import re
from typing import Literal

from agents.base_agent import BaseAgent
from services.llm_service import LlmCallError, LlmService
from services.prompt_service import PromptService

Mode = Literal["discussion", "generation"]
SEVERITIES = ("Low", "Medium", "High")


class RiskAgent(BaseAgent):
    """Identifies risks in discussion and returns a structured risk list in generation."""

    name = "Risk Agent"
    role = "Risk Analyst"
    prompt_template = "risk_agent_discussion.j2"
    generation_template = "risk_agent_generation.j2"

    def __init__(
        self,
        prompt_service: PromptService | None = None,
        llm_service: LlmService | None = None,
        mode: Mode = "discussion",
    ) -> None:
        if mode not in ("discussion", "generation"):
            raise ValueError("mode must be 'discussion' or 'generation'.")
        super().__init__(prompt_service)
        self.mode: Mode = mode
        self._prompts = {
            "discussion": self.system_prompt,
            "generation": self.prompt_service.render(self.generation_template),
        }
        self.system_prompt = self._prompts[mode]
        self._llm_service = llm_service

    def respond(self, message: str, context: str | None = None) -> str:
        if self.mode == "generation":
            return json.dumps(self.generate(message, context))
        return self._complete(self._prompts["discussion"], message, context)

    def generate(
        self,
        message: str,
        context: str | None = None,
        review: str | None = None,
    ) -> list[dict[str, str]]:
        raw = self._complete(self._prompts["generation"], message, context, max_tokens=4096, review=review)
        return parse_risks(raw)

    def _complete(
        self,
        system_prompt: str,
        message: str,
        context: str | None,
        max_tokens: int | None = None,
        review: str | None = None,
    ) -> str:
        return self._llm().complete(
            system_prompt,
            _user_message(message, context, review),
            max_tokens=max_tokens,
        )

    def _llm(self) -> LlmService:
        if self._llm_service is None:
            self._llm_service = LlmService()
        return self._llm_service


def parse_risks(raw: str) -> list[dict[str, str]]:
    """Turn the model reply into a list of title, description, and severity."""
    items = _load_json_array(raw, "risk list")
    risks: list[dict[str, str]] = []
    for index, item in enumerate(items, start=1):
        if not isinstance(item, dict):
            raise LlmCallError(f"Risk {index} must be an object.")
        title = _required_text(item.get("title"), f"Risk {index} title")
        description = _required_text(item.get("description"), f"Risk {index} description")
        impact = _required_text(item.get("impact"), f"Risk {index} impact")
        severity = _canonical(item.get("severity"), SEVERITIES, f"Risk {index} severity")
        mitigation = _required_text(item.get("mitigation"), f"Risk {index} mitigation")
        risks.append(
            {
                "title": title,
                "description": description,
                "impact": impact,
                "severity": severity,
                "mitigation": mitigation,
            }
        )
    return risks


def _user_message(message: str, context: str | None, review: str | None = None) -> str:
    user_message = message.strip()
    if context and context.strip():
        user_message = f"{user_message}\n\nExisting document:\n{context.strip()}"
    if review and review.strip():
        user_message = (
            f"{user_message}\n\nReviewer comments on the previous draft:\n{review.strip()}\n"
            "Return a revised list that addresses these comments. "
            "Keep items the reviewer did not question."
        )
    return user_message


def _load_json_array(raw: str, label: str) -> list:
    text = raw.strip()
    fence = re.search(r"```(?:json)?\s*(.*?)```", text, re.DOTALL | re.IGNORECASE)
    if fence:
        text = fence.group(1).strip()

    start = text.find("[")
    end = text.rfind("]")
    if start == -1 or end <= start:
        raise LlmCallError(f"The {label} was not valid JSON.")

    try:
        payload = json.loads(text[start : end + 1])
    except json.JSONDecodeError as exc:
        raise LlmCallError(f"The {label} was not valid JSON.") from exc

    if not isinstance(payload, list):
        raise LlmCallError(f"The {label} was not a JSON array.")
    return payload


def _required_text(value: object, label: str) -> str:
    if not isinstance(value, str) or not value.strip():
        raise LlmCallError(f"{label} must be text.")
    return value.strip()


def _canonical(value: object, allowed: tuple[str, ...], label: str) -> str:
    if not isinstance(value, str):
        raise LlmCallError(f"{label} must be one of {', '.join(allowed)}.")
    match = next((item for item in allowed if item.lower() == value.strip().lower()), None)
    if match is None:
        raise LlmCallError(f"{label} must be one of {', '.join(allowed)}.")
    return match
