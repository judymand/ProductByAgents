import re
from dataclasses import dataclass
from difflib import SequenceMatcher

NEW = "new"
DISCUSSED = "discussed"
NEEDS_INPUT = "needs_input"
RESOLVED = "resolved"
_STATUSES = {NEW, DISCUSSED, NEEDS_INPUT, RESOLVED}
_PLACEHOLDER = re.compile(
    r"^(none|n/a|na|no open questions|no remaining questions|none remaining)\.?$",
    re.IGNORECASE,
)


@dataclass(frozen=True)
class StoredQuestion:
    question: str
    status: str

_MARKER = re.compile(r"^(?:[-*+]|\d+[.)])\s+")
_STATUS = re.compile(r"\[(?:resolved|unresolved|blocked|discussed)\]", re.IGNORECASE)
_DECISION = re.compile(
    r"(?:^|\n)\s*DECISION:\s*(resolved|continue|stuck|ask[\s_-]?user)\s*$",
    re.IGNORECASE,
)
_NEW_QUESTION = re.compile(r"(?:^|\n)\s*NEW_QUESTION:\s*(.+)", re.IGNORECASE)
_POLITE = re.compile(
    r"\b(sorry|please|honestly|actually|um+|uh+|well|thanks|thank you|about that|about this|right now|for now|yet|really|just)\b",
    re.IGNORECASE,
)
_UNKNOWN_PATTERNS = (
    r"i do(?: not|n'?t) know(?: the answer| that| this)?",
    r"i have no (?:idea|clue)",
    r"(?:i am|i'm|im) not sure",
    r"not sure",
    r"no (?:idea|clue|answer)",
    r"i can(?:not|'t) (?:say|answer)(?: that)?",
    r"(?:i )?do(?: not|n'?t) have (?:the |an |that )?(?:answer|information)",
    r"idk",
    r"dunno",
    r"unsure",
    r"unknown",
    r"n/?a",
    r"skip",
    r"pass",
)


def normalize_question(value: str) -> str:
    text = _MARKER.sub("", value.strip())
    text = _STATUS.sub("", text)
    text = re.sub(r"\s+", " ", text).strip(" \t.?:;\"'`*_~")
    return text.lower()


def same_question(left: str, right: str) -> bool:
    a = normalize_question(left)
    b = normalize_question(right)
    if not a or not b:
        return False
    if a == b:
        return True
    if len(a) >= 12 and len(b) >= 12 and (a in b or b in a):
        return True
    if len(a) >= 24 and len(b) >= 24 and SequenceMatcher(None, a, b).ratio() >= 0.72:
        return True
    return False


def is_unknown_answer(value: str) -> bool:
    """True when the user is declining to answer, rather than supplying new information."""
    text = value.strip().lower().replace("’", "'")
    text = re.sub(r"[^a-z0-9'\s/]", " ", text)
    text = _POLITE.sub(" ", text)
    text = re.sub(r"\s+", " ", text).strip()
    if not text or len(text.split()) > 10:
        return False
    return any(re.fullmatch(pattern, text) for pattern in _UNKNOWN_PATTERNS)


def split_decision(raw: str) -> tuple[str, str]:
    text = raw.strip()
    match = _DECISION.search(text)
    if not match:
        return "continue", text
    decision = re.sub(r"[\s-]+", "_", match.group(1).lower())
    if decision == "askuser":
        decision = "ask_user"
    body = text[: match.start()].strip()
    return decision, body or text


def split_turn(raw: str) -> tuple[str, str, list[str]]:
    """Separate the decision, the visible reply, and any newly raised questions."""
    questions = [match.group(1).strip(" \t-") for match in _NEW_QUESTION.finditer(raw) if match.group(1).strip()]
    without_questions = _NEW_QUESTION.sub("", raw)
    decision, body = split_decision(without_questions)
    cleaned = re.sub(r"\n{3,}", "\n\n", body).strip()
    if decision == "ask_user" and not cleaned:
        cleaned = "What is missing before this question can be decided?"
    return decision, cleaned or body, questions


def coerce_status(status: str | None) -> str:
    value = (status or "").strip().lower().replace(" ", "_").replace("-", "_")
    if value == "needsinput":
        value = NEEDS_INPUT
    return value if value in _STATUSES else NEW


def question_text(raw: str) -> str:
    text = _MARKER.sub("", raw.strip())
    text = _STATUS.sub("", text)
    return re.sub(r"\s+", " ", text).strip()


def parse_question_texts(value: object) -> list[str]:
    """Read question text from a JSON array or a legacy markdown block."""
    if value is None:
        return []
    if isinstance(value, str):
        items: list[object] = [line for line in value.splitlines() if line.strip()]
    elif isinstance(value, list):
        items = value
    else:
        raise ValueError("openQuestions must be a list of questions.")

    texts: list[str] = []
    for item in items:
        if isinstance(item, str):
            text = question_text(item)
        elif isinstance(item, dict):
            raw = item.get("question") or item.get("text") or ""
            if not isinstance(raw, str):
                raise ValueError("Each open question must be text.")
            text = question_text(raw)
        else:
            raise ValueError("Each open question must be text.")
        if not text or _PLACEHOLDER.match(text):
            continue
        if any(same_question(text, existing) for existing in texts):
            continue
        texts.append(text)
    return texts


def pause_for_user(
    questions: list[StoredQuestion],
    topic: str,
    raised: list[str],
) -> list[StoredQuestion]:
    """Keep the discussion open and record that it is waiting on the user."""
    result = _without_resolved(questions)
    result = _set_status(result, topic, NEEDS_INPUT, add_if_missing=True)
    result = [
        StoredQuestion(item.question, DISCUSSED if item.status == NEEDS_INPUT and not same_question(item.question, topic) else item.status)
        for item in result
    ]
    return _append(result, raised, skip=topic)


def merge_questions(
    original: list[StoredQuestion],
    model_questions: list[str] | None,
    topic: str,
    *,
    resolved: bool,
    blocked: bool,
    answered: bool,
    raised: list[str],
) -> list[StoredQuestion]:
    """Apply a specification rewrite, then set the discussed question's status."""
    active = _without_resolved(original)
    if model_questions is None:
        model_questions = [item.question for item in active]

    result: list[StoredQuestion] = []
    for text in model_questions:
        cleaned = question_text(text)
        if not cleaned or _PLACEHOLDER.match(cleaned):
            continue
        if any(same_question(cleaned, item.question) for item in result):
            continue
        if any(item.status == RESOLVED and same_question(item.question, cleaned) for item in original):
            continue
        previous = next((item for item in active if same_question(item.question, cleaned)), None)
        status = DISCUSSED if previous and previous.status in {DISCUSSED, NEEDS_INPUT} else NEW
        result.append(StoredQuestion(previous.question if previous else cleaned, status))

    for item in active:
        if item.status not in {DISCUSSED, NEEDS_INPUT}:
            continue
        if resolved and same_question(item.question, topic):
            continue
        match = next((existing for existing in result if same_question(existing.question, item.question)), None)
        if match is None:
            result.append(StoredQuestion(item.question, DISCUSSED))
        elif match.status == NEW:
            result = [
                StoredQuestion(item.question, DISCUSSED) if existing is match else existing
                for existing in result
            ]

    if resolved:
        result = _set_status(result, topic, RESOLVED, add_if_missing=True)
    elif blocked or not answered:
        result = _set_status(result, topic, DISCUSSED, add_if_missing=True)
    elif not any(same_question(item.question, topic) for item in result):
        result = _set_status(result, topic, RESOLVED, add_if_missing=True)
    else:
        result = _set_status(result, topic, DISCUSSED, add_if_missing=False)

    return _append(result, raised, skip=topic if resolved else None)


def _without_resolved(questions: list[StoredQuestion]) -> list[StoredQuestion]:
    visible: list[StoredQuestion] = []
    for item in questions:
        status = coerce_status(item.status)
        text = question_text(item.question)
        if not text or status == RESOLVED:
            continue
        if any(same_question(text, existing.question) for existing in visible):
            continue
        visible.append(StoredQuestion(text, status))
    return visible


def _set_status(
    questions: list[StoredQuestion],
    topic: str,
    status: str,
    *,
    add_if_missing: bool,
) -> list[StoredQuestion]:
    if not question_text(topic):
        return questions

    found = False
    updated: list[StoredQuestion] = []
    for item in questions:
        if not found and same_question(item.question, topic):
            found = True
            updated.append(StoredQuestion(item.question, status))
            continue
        updated.append(item)
    if not found and add_if_missing:
        updated.append(StoredQuestion(question_text(topic), status))
    return updated


def _append(questions: list[StoredQuestion], extra: list[str], skip: str | None = None) -> list[StoredQuestion]:
    result = list(questions)
    for question in extra:
        cleaned = question_text(question)
        if not cleaned or _PLACEHOLDER.match(cleaned):
            continue
        if skip and same_question(cleaned, skip):
            continue
        if any(same_question(cleaned, item.question) for item in result):
            continue
        result.append(StoredQuestion(cleaned, NEW))
    return result
