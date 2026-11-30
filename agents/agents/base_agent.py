from abc import ABC, abstractmethod

from services.prompt_service import PromptService


class BaseAgent(ABC):
    """Shared contract for discussion agents.

    Subclasses own one role and a Jinja prompt template. `system_prompt`
    is loaded at construction so a model call can replace `respond` later
    without changing the API.
    """

    name: str
    role: str
    prompt_template: str

    def __init__(self, prompt_service: PromptService | None = None) -> None:
        self.prompt_service = prompt_service or PromptService()
        self.system_prompt = self.prompt_service.render(self.prompt_template)

    @abstractmethod
    def respond(self, message: str, context: str | None = None) -> str:
        """Return the agent's reply to a discussion message."""

    def complete_turn(self, system_prompt: str, message: str) -> str:
        """Reply to one open-question turn using the turn system prompt."""
        raise NotImplementedError(f"{type(self).__name__} does not take open-question turns.")

    def _context_note(self, context: str | None) -> str:
        if context and context.strip():
            return " I reviewed the existing document and kept this aligned with it."
        return ""
