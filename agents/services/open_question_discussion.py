from dataclasses import dataclass
from difflib import SequenceMatcher

from agents.base_agent import BaseAgent
from agents.reviewer_agent import ReviewerAgent
from agents.specification_agent import SECTION_KEYS, SpecificationAgent
from services.llm_service import LlmCallError, LlmService, set_usage_bucket
from services.prompt_service import PromptService
from services.question_text import StoredQuestion, is_unknown_answer, pause_for_user, same_question, split_turn

MAX_ROUNDS = 5
MAX_REVIEW_CYCLES = 2
ADJUSTMENT_ROUNDS = 2
_REVIEW_DECISION = "review"
_SIMILARITY = 0.9
_OUTCOMES = {
    "resolved": "The agents marked the question resolved and proposed a specification change.",
    "blocked": "The user does not know the answer, so the question stays open.",
    "no_progress": "The agents stopped because they were not making progress.",
    "max_rounds": "The discussion reached the round limit without a clear resolution.",
}


@dataclass(frozen=True)
class DiscussionTurn:
    agent: str
    role: str
    message: str
    decision: str


@dataclass(frozen=True)
class OpenQuestionResult:
    question: str
    rounds: int
    stopped_because: str
    summary: str
    messages: list[DiscussionTurn]
    document: dict[str, str]
    questions: list[StoredQuestion]
    waiting_for_user: bool
    raised_questions: list[str]
    applied_despite_review: bool


class OpenQuestionDiscussion:
    """Product and Engineer discuss one question, then a reviewer checks the outcome.

    The discussion stops at five rounds, when this question has one concrete
    answer, when the agents repeat themselves, or when the user cannot answer.
    A partial answer pauses for that one missing fact and does not open a review.
    A different question is parked and does not block this one. Before the
    specification is updated, the reviewer checks only the decision for this
    question. A failed review sends the agents back for one or two more rounds.
    After two reviews the specification is updated even if comments remain.
    """

    def __init__(
        self,
        product: BaseAgent,
        engineer: BaseAgent,
        specification: SpecificationAgent,
        prompt_service: PromptService | None = None,
        llm_service: LlmService | None = None,
        reviewer: ReviewerAgent | None = None,
    ) -> None:
        self._speakers = (product, engineer)
        self._specification = specification
        self._reviewer = reviewer
        self._prompts = prompt_service or PromptService()
        self._llm_service = llm_service

    def run(
        self,
        question: str,
        document: dict[str, str],
        questions: list[StoredQuestion] | None = None,
        transcript: list[DiscussionTurn] | None = None,
        user_message: str | None = None,
        raised_questions: list[str] | None = None,
    ) -> OpenQuestionResult:
        set_usage_bucket("discussion")
        topic = question.strip()
        sections = {key: (document.get(key) or "").strip() for key in SECTION_KEYS}
        stored = list(questions or [])
        turns = list(transcript or [])
        raised = _unique(list(raised_questions or []))
        new_turns: list[DiscussionTurn] = []

        answer = (user_message or "").strip()
        if answer:
            if is_unknown_answer(answer):
                user_turn = DiscussionTurn("You", "Owner", answer, "blocked")
                turns.append(user_turn)
                new_turns.append(user_turn)
                return self._review_and_finish(
                    topic, sections, stored, turns, new_turns, raised, "blocked"
                )

            user_turn = DiscussionTurn("You", "Owner", answer, "user")
            turns.append(user_turn)
            new_turns.append(user_turn)

        stopped = self._run_rounds(topic, sections, stored, turns, new_turns, raised, MAX_ROUNDS)
        if stopped == "awaiting_user":
            return self._waiting(topic, sections, stored, turns, new_turns, raised)
        return self._review_and_finish(topic, sections, stored, turns, new_turns, raised, stopped)

    def _finish(
        self,
        question: str,
        sections: dict[str, str],
        questions: list[StoredQuestion],
        turns: list[DiscussionTurn],
        new_turns: list[DiscussionTurn],
        raised: list[str],
        stopped: str,
        applied_despite_review: bool = False,
    ) -> OpenQuestionResult:
        resolved = stopped == "resolved"
        blocked = stopped == "blocked"
        answered = any(turn.decision == "user" for turn in turns)
        summary = ""
        spoken = _discussion_turns(turns)
        if blocked:
            summary = "The user does not know the answer yet, so this question stays open."
        elif not resolved:
            summary = self._summarize(question, sections, questions, spoken, stopped)

        update_summary = summary
        if applied_despite_review:
            note = (
                "A reviewer still had comments after a second review. "
                "Apply the agents' outcome anyway. Do not treat those comments as a new decision."
            )
            update_summary = f"{summary}\n\n{note}".strip() if summary else note

        set_usage_bucket("document_update")
        updated, settled = self._specification.refine(
            sections,
            questions,
            question,
            _transcript(spoken),
            update_summary,
            resolved=resolved,
            blocked=blocked,
            answered=answered,
            new_questions=raised,
        )
        return OpenQuestionResult(
            question=question,
            rounds=_agent_rounds(turns),
            stopped_because=stopped,
            summary=summary,
            messages=new_turns,
            document=updated,
            questions=settled,
            waiting_for_user=False,
            raised_questions=raised,
            applied_despite_review=applied_despite_review,
        )

    def _run_rounds(
        self,
        topic: str,
        sections: dict[str, str],
        stored: list[StoredQuestion],
        turns: list[DiscussionTurn],
        new_turns: list[DiscussionTurn],
        raised: list[str],
        limit: int,
    ) -> str:
        """Speak until `limit` agent rounds, a decision, or a pause for the user."""
        stopped = "max_rounds"
        start = _agent_rounds(turns) + 1
        for round_number in range(start, limit + 1):
            speaker = self._speakers[(round_number - 1) % len(self._speakers)]
            raw = speaker.complete_turn(
                self._prompts.render("discussion_turn.j2", role=speaker.role),
                _turn_message(topic, round_number, limit, sections, stored, turns),
            )
            decision, message, found = split_turn(raw)
            if decision != "ask_user":
                raised[:] = _unique([*raised, *found])
            turn = DiscussionTurn(speaker.name, speaker.role, message, decision)
            turns.append(turn)
            new_turns.append(turn)

            if decision == "ask_user":
                return "awaiting_user"
            if decision == "resolved":
                return "resolved"
            if _stalled(turns):
                return "no_progress"
        return stopped

    def _review_and_finish(
        self,
        topic: str,
        sections: dict[str, str],
        stored: list[StoredQuestion],
        turns: list[DiscussionTurn],
        new_turns: list[DiscussionTurn],
        raised: list[str],
        stopped: str,
    ) -> OpenQuestionResult:
        """Check the outcome before the specification is updated."""
        for cycle in range(1, MAX_REVIEW_CYCLES + 1):
            comments = self._review(topic, sections, stored, turns, raised, stopped)
            review = DiscussionTurn(
                self._reviewer_name(),
                self._reviewer_role(),
                comments,
                _REVIEW_DECISION,
            )
            turns.append(review)
            new_turns.append(review)
            if _is_approved(comments):
                return self._finish(
                    topic, sections, stored, turns, new_turns, raised, stopped
                )
            if cycle == MAX_REVIEW_CYCLES:
                return self._finish(
                    topic,
                    sections,
                    stored,
                    turns,
                    new_turns,
                    raised,
                    stopped,
                    applied_despite_review=True,
                )

            limit = _agent_rounds(turns) + ADJUSTMENT_ROUNDS
            adjusted = self._run_rounds(
                topic, sections, stored, turns, new_turns, raised, limit
            )
            if adjusted == "awaiting_user":
                return self._waiting(topic, sections, stored, turns, new_turns, raised)
            if adjusted in {"resolved", "no_progress"}:
                stopped = adjusted

        return self._finish(topic, sections, stored, turns, new_turns, raised, stopped)

    def _waiting(
        self,
        topic: str,
        sections: dict[str, str],
        stored: list[StoredQuestion],
        turns: list[DiscussionTurn],
        new_turns: list[DiscussionTurn],
        raised: list[str],
    ) -> OpenQuestionResult:
        return OpenQuestionResult(
            question=topic,
            rounds=_agent_rounds(turns),
            stopped_because="awaiting_user",
            summary="",
            messages=new_turns,
            document=sections,
            questions=pause_for_user(stored, topic, raised),
            waiting_for_user=True,
            raised_questions=raised,
            applied_despite_review=False,
        )

    def _review(
        self,
        question: str,
        sections: dict[str, str],
        questions: list[StoredQuestion],
        turns: list[DiscussionTurn],
        raised: list[str],
        stopped: str,
    ) -> str:
        set_usage_bucket("discussion")
        outcome = _proposed_outcome(turns, stopped)
        parked = "\n".join(f"- {item}" for item in raised) or "(none)"
        message = (
            "Review this discussion before its outcome is applied to the specification.\n\n"
            f"Open question:\n{question}\n\n"
            f"Proposed outcome:\n{outcome}\n\n"
            f"Questions parked for later, not part of this decision:\n{parked}\n\n"
            f"Transcript:\n{_transcript(turns)}"
        )
        reviewer = self._reviewer_agent()
        comments = reviewer.respond(
            message,
            _document_text(sections, questions),
            review_type="discussion",
        )
        return comments.strip() or "The reviewer returned no comments."

    def _reviewer_agent(self) -> ReviewerAgent:
        if self._reviewer is None:
            self._reviewer = ReviewerAgent(self._prompts, self._llm_service, review_type="discussion")
        return self._reviewer

    def _reviewer_name(self) -> str:
        return self._reviewer.name if self._reviewer is not None else ReviewerAgent.name

    def _reviewer_role(self) -> str:
        return self._reviewer.role if self._reviewer is not None else ReviewerAgent.role

    def _summarize(
        self,
        question: str,
        document: dict[str, str],
        questions: list[StoredQuestion],
        turns: list[DiscussionTurn],
        stopped: str,
    ) -> str:
        reason = (
            "The agents were not making progress."
            if stopped == "no_progress"
            else f"The discussion reached the {MAX_ROUNDS}-round limit."
        )
        user_message = (
            f"{reason}\n\n"
            f"Open question:\n{question}\n\n"
            f"Existing specification:\n{_document_text(document, questions)}\n\n"
            f"Transcript:\n{_transcript(turns)}"
        )
        try:
            return self._llm().complete(self._prompts.render("discussion_summary.j2"), user_message)
        except LlmCallError:
            return (
                f"{reason} Use the transcript when updating the specification, "
                "and keep the question open if it still has no concrete answer."
            )

    def _llm(self) -> LlmService:
        if self._llm_service is None:
            self._llm_service = LlmService()
        return self._llm_service


def _proposed_outcome(turns: list[DiscussionTurn], stopped: str) -> str:
    """The decision under review is the resolving turn, not a status label."""
    if stopped == "resolved":
        for turn in reversed(_discussion_turns(turns)):
            if turn.decision == "resolved" and turn.message.strip():
                return turn.message.strip()
        return "The agents marked the question resolved, but no turn stated the decision."
    return _OUTCOMES.get(stopped, "The agents proposed an update to the specification.")


def _agent_rounds(turns: list[DiscussionTurn]) -> int:
    return sum(1 for turn in turns if turn.decision not in {"user", "blocked", _REVIEW_DECISION})


def _is_approved(comments: str) -> bool:
    cleaned = comments.strip().strip("`*_").rstrip(".").strip()
    return cleaned.lower() == "approved"


def _unique(questions: list[str]) -> list[str]:
    unique: list[str] = []
    for question in questions:
        cleaned = question.strip().lstrip("-").strip()
        if not cleaned:
            continue
        if any(same_question(cleaned, existing) for existing in unique):
            continue
        unique.append(cleaned)
    return unique


def _discussion_turns(turns: list[DiscussionTurn]) -> list[DiscussionTurn]:
    return [turn for turn in turns if turn.decision != _REVIEW_DECISION]


def _stalled(turns: list[DiscussionTurn]) -> bool:
    spoken = _discussion_turns(turns)
    if len(spoken) >= 2 and spoken[-1].decision == "stuck" and spoken[-2].decision == "stuck":
        return True
    if len(spoken) >= 3 and _similar(spoken[-1].message, spoken[-3].message):
        return True
    return False


def _similar(left: str, right: str) -> bool:
    a = " ".join(left.lower().split())
    b = " ".join(right.lower().split())
    if not a or not b:
        return False
    return SequenceMatcher(None, a, b).ratio() >= _SIMILARITY


def _turn_message(
    question: str,
    round_number: int,
    max_rounds: int,
    sections: dict[str, str],
    questions: list[StoredQuestion],
    turns: list[DiscussionTurn],
) -> str:
    """The turn context. Format rules stay in the system prompt."""
    return (
        f"Open question:\n{question}\n\n"
        f"Round {round_number} of {max_rounds}.\n\n"
        f"Existing specification:\n{_document_text(sections, questions)}\n\n"
        f"Discussion so far:\n{_transcript(turns)}"
    )


def _transcript(turns: list[DiscussionTurn]) -> str:
    if not turns:
        return "(no earlier turns)"
    return "\n\n".join(f"{turn.agent} ({turn.role}):\n{turn.message}" for turn in turns)


def _document_text(document: dict[str, str], questions: list[StoredQuestion]) -> str:
    labels = {
        "overview": "Overview",
        "problemStatement": "Problem Statement",
        "targetUsers": "Target Users",
        "initialScope": "Initial Scope",
        "userFlow": "User Flow",
        "architecture": "Architecture",
        "edgeCases": "Edge Cases",
        "nonFunctional": "Non-Functional",
    }
    parts = [
        f"## {labels[key]}\n{document.get(key, '').strip() or '(empty)'}"
        for key in SECTION_KEYS
    ]
    visible = [item.question for item in questions if item.status != "resolved"]
    question_body = "\n".join(f"- {text}" for text in visible) or "(empty)"
    parts.append(f"## Open Questions\n{question_body}")
    return "\n\n".join(parts)
