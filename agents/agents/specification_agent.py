import json
import re
from typing import Literal

from services.llm_service import LlmCallError, LlmService
from services.prompt_service import PromptService
from services.question_text import NEW, StoredQuestion, merge_questions, parse_question_texts

Mode = Literal["discussion", "generation"]

SECTION_KEYS = (
    "overview",
    "problemStatement",
    "targetUsers",
    "initialScope",
    "userFlow",
    "architecture",
    "edgeCases",
    "nonFunctional",
)


class SpecificationAgent:
    """Discusses a specification, writes the first one, and applies discussion outcomes."""

    name = "Specification Agent"
    role = "Product Manager"
    prompt_template = "specification_agent_discussion.j2"
    generation_template = "specification_agent_generation.j2"
    update_template = "specification_update.j2"

    def __init__(
        self,
        prompt_service: PromptService | None = None,
        llm_service: LlmService | None = None,
        mode: Mode = "discussion",
    ) -> None:
        if mode not in ("discussion", "generation"):
            raise ValueError("mode must be 'discussion' or 'generation'.")
        self.prompt_service = prompt_service or PromptService()
        self._llm_service = llm_service
        self.mode: Mode = mode
        self._prompts = {
            "discussion": self.prompt_service.render(self.prompt_template),
            "generation": self.prompt_service.render(self.generation_template),
        }
        self.system_prompt = self._prompts[mode]
        self.update_prompt = self.prompt_service.render(self.update_template)
        self.reconcile_prompt = self.prompt_service.render("open_questions_reconcile.j2")
        self.sync_prompt = self.prompt_service.render("specification_sync.j2")

    def respond(self, message: str, context: str | None = None) -> str:
        if self.mode == "generation":
            raw = self._complete(self._prompts["generation"], message, context, max_tokens=4096)
            sections, questions = parse_specification(raw)
            payload = {**sections, "openQuestions": [item.question for item in questions]}
            return json.dumps(payload)
        return self._complete(self._prompts["discussion"], message, context)

    def generate(
        self,
        name: str,
        description: str | None = None,
        review: str | None = None,
        previous: str | None = None,
    ) -> tuple[dict[str, str], list[StoredQuestion]]:
        project_name = name.strip()
        details = description.strip() if description and description.strip() else "No description was provided."
        user_message = (
            f"Project name: {project_name}\n"
            f"Description: {details}\n\n"
            "Write the initial specification as JSON."
        )
        if review and review.strip() and previous and previous.strip():
            user_message = (
                f"{user_message}\n\nPrevious draft:\n{previous.strip()}\n\n"
                f"Reviewer comments:\n{review.strip()}\n\n"
                "Revise the draft so these comments are addressed. "
                "Keep text the reviewer did not question."
            )
        raw = self._llm().complete(self._prompts["generation"], user_message, max_tokens=4096)
        return parse_specification(raw)

    def refine(
        self,
        document: dict[str, str],
        questions: list[StoredQuestion],
        question: str,
        transcript: str,
        summary: str,
        resolved: bool,
        blocked: bool = False,
        answered: bool = False,
        new_questions: list[str] | None = None,
    ) -> tuple[dict[str, str], list[StoredQuestion]]:
        if blocked:
            outcome = "blocked"
        elif resolved:
            outcome = "resolved"
        else:
            outcome = "not resolved"
        notes = summary.strip() or "No separate summary was written."
        extras = [item.strip() for item in (new_questions or []) if item and item.strip()]
        listed = "\n".join(f"- {item}" for item in extras) if extras else "(none)"
        current = "\n\n".join(
            f"{key}:\n{(document.get(key) or '').strip() or '(empty)'}" for key in SECTION_KEYS
        )
        open_questions = "\n".join(
            f"- {item.question}" for item in questions if item.status != "resolved"
        ) or "(none)"
        user_message = (
            f"Question: {question.strip()}\n"
            f"Outcome: {outcome}\n\n"
            f"New questions:\n{listed}\n\n"
            f"Current specification:\n{current}\n\n"
            f"Open questions:\n{open_questions}\n\n"
            f"Discussion:\n{transcript.strip() or '(no discussion)'}\n\n"
            f"Summary:\n{notes}\n\n"
            "Return the updated specification as JSON."
        )
        raw = self._llm().complete(self.update_prompt, user_message, max_tokens=8192)
        updated, model_questions = parse_specification_update(raw)
        return merge_specification(
            document,
            questions,
            updated,
            model_questions,
            question,
            resolved,
            blocked=blocked,
            answered=answered,
            new_questions=extras,
        )

    def reconcile(self, message: str, context: str | None = None) -> list[str]:
        raw = self._complete(self.reconcile_prompt, message, context, max_tokens=2048)
        return parse_resolved_questions(raw)

    def sync(self, message: str, context: str | None = None) -> dict[str, str]:
        raw = self._complete(self.sync_prompt, message, context, max_tokens=4096)
        return parse_specification_sync(raw)

    def _complete(
        self,
        system_prompt: str,
        message: str,
        context: str | None,
        max_tokens: int | None = None,
    ) -> str:
        user_message = message.strip()
        if context and context.strip():
            user_message = f"{user_message}\n\nExisting document:\n{context.strip()}"
        return self._llm().complete(system_prompt, user_message, max_tokens=max_tokens)

    def _llm(self) -> LlmService:
        if self._llm_service is None:
            self._llm_service = LlmService()
        return self._llm_service


def parse_specification(raw: str) -> tuple[dict[str, str], list[StoredQuestion]]:
    """Turn the model reply into document sections and a list of open questions."""
    payload = _load_json_object(raw)
    required = (*SECTION_KEYS, "openQuestions")
    missing = [key for key in required if key not in payload]
    if missing:
        names = ", ".join(missing)
        raise LlmCallError(f"The specification is missing {names}.")
    sections = {key: _as_text(payload.get(key), key) for key in SECTION_KEYS}
    if not any(sections.values()):
        raise LlmCallError("The specification did not include any section text.")
    try:
        questions = [StoredQuestion(text, NEW) for text in parse_question_texts(payload.get("openQuestions"))]
    except ValueError as exc:
        raise LlmCallError(str(exc)) from exc
    return sections, questions


def parse_specification_update(raw: str) -> tuple[dict[str, str], list[str] | None]:
    """Read a partial specification. Missing sections stay unchanged in the merge."""
    payload = _load_json_object(raw)
    sections = {
        key: _as_text(payload.get(key), key)
        for key in SECTION_KEYS
        if key in payload
    }
    model_questions = None
    if "openQuestions" in payload:
        try:
            model_questions = parse_question_texts(payload.get("openQuestions"))
        except ValueError as exc:
            raise LlmCallError(str(exc)) from exc
    if not sections and model_questions is None:
        raise LlmCallError("The specification update did not include any section.")
    return sections, model_questions


SYNC_SECTION_KEYS = ("initialScope", "userFlow", "architecture", "edgeCases")


def parse_specification_sync(raw: str) -> dict[str, str]:
    """Read the sections that must change so the specification matches later choices."""
    payload = _load_json_object(raw)
    sections: dict[str, str] = {}
    for key in SYNC_SECTION_KEYS:
        if key not in payload:
            continue
        text = _as_text(payload.get(key), key).strip()
        if text:
            sections[key] = text
    return sections


def parse_resolved_questions(raw: str) -> list[str]:
    """Read the exact open questions that the document already answers."""
    text = raw.strip()
    fence = re.search(r"```(?:json)?\s*(.*?)```", text, re.DOTALL | re.IGNORECASE)
    if fence:
        text = fence.group(1).strip()

    start = text.find("[")
    end = text.rfind("]")
    if start == -1 or end <= start:
        raise LlmCallError("The resolved questions were not valid JSON.")

    try:
        payload = json.loads(text[start : end + 1])
    except json.JSONDecodeError as exc:
        raise LlmCallError("The resolved questions were not valid JSON.") from exc

    if not isinstance(payload, list):
        raise LlmCallError("The resolved questions were not a JSON array.")

    questions: list[str] = []
    for index, item in enumerate(payload, start=1):
        if not isinstance(item, str) or not item.strip():
            raise LlmCallError(f"Resolved question {index} must be text.")
        questions.append(item.strip())
    return questions


def merge_specification(
    original: dict[str, str],
    questions: list[StoredQuestion],
    updated: dict[str, str],
    model_questions: list[str] | None,
    question: str,
    resolved: bool,
    blocked: bool = False,
    answered: bool = False,
    new_questions: list[str] | None = None,
) -> tuple[dict[str, str], list[StoredQuestion]]:
    """Keep sections the model cleared by accident, then settle the discussed question."""
    merged = {key: (original.get(key) or "").strip() for key in SECTION_KEYS}
    for key, value in updated.items():
        text = value.strip()
        if text:
            merged[key] = text
    settled = merge_questions(
        questions,
        model_questions,
        question,
        resolved=resolved,
        blocked=blocked,
        answered=answered,
        raised=new_questions or [],
    )
    return merged, settled


def _load_json_object(raw: str) -> dict:
    text = raw.strip()
    fence = re.search(r"```(?:json)?\s*(.*?)```", text, re.DOTALL | re.IGNORECASE)
    if fence:
        text = fence.group(1).strip()

    start = text.find("{")
    end = text.rfind("}")
    if start == -1 or end <= start:
        raise LlmCallError("The specification was not valid JSON.")

    try:
        payload = json.loads(text[start : end + 1])
    except json.JSONDecodeError as exc:
        raise LlmCallError("The specification was not valid JSON.") from exc

    if not isinstance(payload, dict):
        raise LlmCallError("The specification was not a JSON object.")
    return payload


def _as_text(value: object, key: str) -> str:
    if value is None:
        return ""
    if isinstance(value, str):
        return value.strip()
    if isinstance(value, list):
        lines: list[str] = []
        for item in value:
            if not isinstance(item, str) or not item.strip():
                raise LlmCallError(f"The specification field '{key}' must be text.")
            lines.append(f"- {item.strip()}")
        return "\n".join(lines)
    raise LlmCallError(f"The specification field '{key}' must be text.")
