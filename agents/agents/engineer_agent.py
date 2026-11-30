import json
import re
from typing import Literal

from agents.base_agent import BaseAgent
from services.llm_service import LlmCallError, LlmService
from services.prompt_service import PromptService

Mode = Literal["discussion", "generation"]


class EngineerAgent(BaseAgent):
    """Judges buildability in discussion and returns tasks in generation."""

    name = "Engineer Agent"
    role = "Software Engineer"
    prompt_template = "engineer_agent_discussion.j2"
    generation_template = "engineer_agent_generation.j2"
    foundation_template = "engineer_agent_foundation.j2"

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
            "foundation": self.prompt_service.render(self.foundation_template),
        }
        self.system_prompt = self._prompts[mode]
        self._llm_service = llm_service

    def respond(self, message: str, context: str | None = None) -> str:
        if self.mode == "generation":
            return json.dumps(self.generate(message, context))
        return self._complete(self._prompts["discussion"], message, context)

    def complete_turn(self, system_prompt: str, message: str) -> str:
        return self._llm().complete(system_prompt, message)

    def generate(
        self,
        message: str,
        context: str | None = None,
        review: str | None = None,
    ) -> list[dict[str, str | int | float]]:
        stories = extract_user_stories(context)
        if not stories:
            raw = self._complete(
                self._prompts["generation"],
                message,
                context,
                max_tokens=4096,
                review=review,
            )
            return parse_tasks(raw)

        shared = without_user_stories(context or "")
        story_text = "\n\n".join(story["body"] for story in stories)
        foundation_context = (
            f"{shared}\n\n## User Stories\n"
            "Plan only the shared setup these stories depend on.\n\n"
            f"{story_text}"
        ).strip()
        foundation_raw = self._complete(
            self._prompts["foundation"],
            message,
            foundation_context,
            max_tokens=2048,
            review=review,
        )
        tasks = _take_foundation(parse_tasks(foundation_raw, require_story=False))
        seen = {_title_key(task["title"]) for task in tasks}
        foundation_notes = _foundation_notes(tasks)

        for story in stories:
            story_context = _story_context(shared, story["body"], foundation_notes, tasks)
            raw = self._complete(
                self._prompts["generation"],
                message,
                story_context,
                max_tokens=2048,
                review=review,
            )
            for task in parse_tasks(raw, require_story=False):
                key = _title_key(task["title"])
                if key in seen:
                    _extend_feature_task(tasks, task)
                    continue
                if len([item for item in tasks if item["userStoryTitle"] == story["title"]]) >= MAX_TASKS_PER_STORY:
                    break
                story_title = str(task["userStoryTitle"])
                if story_title and not _same_title(story_title, story["title"]):
                    continue
                seen.add(key)
                task["userStoryTitle"] = story["title"]
                tasks.append(task)
        return tasks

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


MAX_FOUNDATION_TASKS = 6
MAX_TASKS_PER_STORY = 4


def extract_user_stories(context: str | None) -> list[dict[str, str]]:
    """Read the user-story blocks the API places under a User Stories heading."""
    if not context or not context.strip():
        return []
    match = re.search(r"^## User Stories\s*$", context, re.MULTILINE)
    if match is None:
        return []
    rest = context[match.end() :]
    next_section = re.search(r"^## ", rest, re.MULTILINE)
    block = rest[: next_section.start()] if next_section else rest
    stories: list[dict[str, str]] = []
    for part in re.split(r"^### ", block, flags=re.MULTILINE)[1:]:
        lines = part.splitlines()
        heading = lines[0].strip()
        body = "\n".join(lines[1:]).strip()
        title_match = re.search(r"^userStoryTitle:\s*(.+)$", body, re.MULTILINE)
        title = title_match.group(1).strip() if title_match else heading
        if not title:
            continue
        stories.append({"title": title, "body": f"### {heading}\n{body}".strip()})
    return stories


def without_user_stories(context: str) -> str:
    """Drop the user-story section so each feature call sees one story."""
    return re.sub(
        r"^## User Stories\s*$.*?(?=^## |\Z)",
        "",
        context,
        count=1,
        flags=re.MULTILINE | re.DOTALL,
    ).strip()


def parse_tasks(raw: str, require_story: bool = True) -> list[dict[str, str | int | float]]:
    """Turn the model reply into a list of title, description, estimate, and story title."""
    items = _load_json_array(raw, "task list")
    tasks: list[dict[str, str | int | float]] = []
    for index, item in enumerate(items, start=1):
        if not isinstance(item, dict):
            raise LlmCallError(f"Task {index} must be an object.")
        title = _required_text(item.get("title"), f"Task {index} title")
        description = _required_text(item.get("description"), f"Task {index} description")
        estimate = _required_estimate(item.get("estimate"), f"Task {index} estimate")
        if require_story:
            user_story_title = _required_text(item.get("userStoryTitle"), f"Task {index} user story")
        else:
            user_story_title = _optional_text(item.get("userStoryTitle"))
        tasks.append(
            {
                "title": title,
                "description": description,
                "estimate": estimate,
                "userStoryTitle": user_story_title,
            }
        )
    return tasks


def _take_foundation(
    tasks: list[dict[str, str | int | float]],
) -> list[dict[str, str | int | float]]:
    kept: list[dict[str, str | int | float]] = []
    seen: set[str] = set()
    for task in tasks:
        if len(kept) >= MAX_FOUNDATION_TASKS:
            break
        key = _title_key(task["title"])
        if key in seen:
            continue
        seen.add(key)
        task["userStoryTitle"] = ""
        kept.append(task)
    return kept


def _story_context(
    shared: str,
    story_body: str,
    foundation_notes: str,
    planned: list[dict[str, str | int | float]],
) -> str:
    """Give one story the foundation work and the feature tasks planned so far."""
    parts = [
        shared,
        f"## This user story\n{story_body}",
        f"## Foundation tasks already planned\n{foundation_notes}\n"
        "Do not repeat these, and do not put their work inside a feature task.",
    ]
    earlier = [task for task in planned if str(task["userStoryTitle"]).strip()]
    if earlier:
        parts.append(
            "## Tasks already planned for earlier user stories\n"
            f"{_foundation_notes(earlier)}"
        )
    return "\n\n".join(part.strip() for part in parts if part.strip())


def _extend_feature_task(
    tasks: list[dict[str, str | int | float]],
    incoming: dict[str, str | int | float],
) -> None:
    """Fold extra scope into an earlier feature task instead of adding a duplicate."""
    key = _title_key(incoming["title"])
    added = str(incoming["description"]).strip()
    if not added:
        return
    for task in tasks:
        if not str(task["userStoryTitle"]).strip() or _title_key(task["title"]) != key:
            continue
        existing = str(task["description"]).strip()
        if added.casefold() in existing.casefold():
            return
        task["description"] = added if existing.casefold() in added.casefold() else f"{existing} {added}"
        estimate = incoming["estimate"]
        current = task["estimate"]
        if isinstance(estimate, (int, float)) and isinstance(current, (int, float)) and estimate > current:
            task["estimate"] = estimate
        return


def _foundation_notes(tasks: list[dict[str, str | int | float]]) -> str:
    if not tasks:
        return "(none)"
    return "\n".join(f"- {task['title']}: {task['description']}" for task in tasks)


def _title_key(title: object) -> str:
    return str(title).strip().casefold()


def _same_title(left: str, right: str) -> bool:
    return _title_key(left) == _title_key(right)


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


def _optional_text(value: object) -> str:
    if not isinstance(value, str):
        return ""
    return value.strip()


def _required_estimate(value: object, label: str) -> int | float:
    if isinstance(value, bool) or not isinstance(value, (int, float)):
        raise LlmCallError(f"{label} must be a number.")
    if value < 0:
        raise LlmCallError(f"{label} must be zero or greater.")
    if isinstance(value, float) and value.is_integer():
        return int(value)
    return value
