from typing import Literal, cast

from agents.base_agent import BaseAgent
from services.llm_service import LlmService
from services.prompt_service import PromptService

ReviewType = Literal[
    "specification",
    "user_stories",
    "tasks",
    "risks",
    "decisions",
    "discussion",
]

REVIEW_TEMPLATES: dict[str, str] = {
    "specification": "reviewer_specification.j2",
    "user_stories": "reviewer_user_stories.j2",
    "tasks": "reviewer_tasks.j2",
    "risks": "reviewer_risks.j2",
    "decisions": "reviewer_decisions.j2",
    "discussion": "reviewer_discussion.j2",
}


class ReviewerAgent(BaseAgent):
    """Reviews an artifact or a discussion outcome using the prompt for that type."""

    name = "Reviewer Agent"
    role = "Reviewer"
    prompt_template = REVIEW_TEMPLATES["specification"]

    def __init__(
        self,
        prompt_service: PromptService | None = None,
        llm_service: LlmService | None = None,
        review_type: ReviewType = "specification",
    ) -> None:
        _require_review_type(review_type)
        super().__init__(prompt_service)
        self._prompts = {
            kind: self.prompt_service.render(template)
            for kind, template in REVIEW_TEMPLATES.items()
        }
        self.review_type: ReviewType = review_type
        self.system_prompt = self._prompts[review_type]
        self._llm_service = llm_service

    def respond(
        self,
        message: str,
        context: str | None = None,
        review_type: ReviewType | None = None,
    ) -> str:
        kind = self.review_type if review_type is None else _require_review_type(review_type)
        return self._llm().complete(self._prompts[kind], _user_message(message, context))

    def _llm(self) -> LlmService:
        if self._llm_service is None:
            self._llm_service = LlmService()
        return self._llm_service


def _require_review_type(review_type: str) -> ReviewType:
    if review_type not in REVIEW_TEMPLATES:
        allowed = ", ".join(REVIEW_TEMPLATES)
        raise ValueError(f"review_type must be one of {allowed}.")
    return cast(ReviewType, review_type)


def _user_message(message: str, context: str | None) -> str:
    user_message = message.strip()
    if context and context.strip():
        user_message = f"{user_message}\n\nMaterial to review:\n{context.strip()}"
    return user_message
