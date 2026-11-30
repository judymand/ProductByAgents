import logging
from pathlib import Path

from dotenv import load_dotenv
from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, Field

from agents.base_agent import BaseAgent
from agents.decision_agent import DecisionAgent
from agents.engineer_agent import EngineerAgent
from agents.product_agent import ProductAgent
from agents.reviewer_agent import ReviewerAgent
from agents.risk_agent import RiskAgent
from agents.specification_agent import SECTION_KEYS, SpecificationAgent
from services.llm_service import LlmCallError, LlmConfigurationError, TokenUsage, track_usage
from services.open_question_discussion import DiscussionTurn, OpenQuestionDiscussion
from services.question_text import StoredQuestion, coerce_status
from services.prompt_service import PromptService

load_dotenv(Path(__file__).resolve().parent / ".env")

logger = logging.getLogger("uvicorn.error")
app = FastAPI(title="ProductByAgents Agents")

prompt_service = PromptService()
agents: dict[str, BaseAgent] = {
    "product": ProductAgent(prompt_service),
    "engineer": EngineerAgent(prompt_service),
    "reviewer": ReviewerAgent(prompt_service),
    "risk": RiskAgent(prompt_service, mode="discussion"),
    "decision": DecisionAgent(prompt_service, mode="discussion"),
}
risk_generation = RiskAgent(prompt_service, mode="generation")
decision_generation = DecisionAgent(prompt_service, mode="generation")
product_generation = ProductAgent(prompt_service, mode="generation")
engineer_generation = EngineerAgent(prompt_service, mode="generation")
specification_agent = SpecificationAgent(prompt_service)


class DiscussRequest(BaseModel):
    project_id: int = Field(..., ge=1)
    message: str = Field(..., min_length=1)
    context: str | None = None


class AgentTurnRequest(BaseModel):
    message: str = Field(..., min_length=1)
    context: str | None = None
    review: str | None = None


class GeneratedRisk(BaseModel):
    title: str
    description: str
    impact: str
    severity: str
    mitigation: str


class GeneratedDecision(BaseModel):
    title: str
    description: str
    status: str


class GeneratedUserStory(BaseModel):
    title: str
    description: str
    acceptanceCriteria: str


class GeneratedTask(BaseModel):
    title: str
    description: str
    estimate: int | float
    userStoryTitle: str


class TokenUsageModel(BaseModel):
    inputTokens: int = 0
    outputTokens: int = 0


class GeneratedRisksResponse(BaseModel):
    items: list[GeneratedRisk]
    usage: TokenUsageModel


class GeneratedDecisionsResponse(BaseModel):
    items: list[GeneratedDecision]
    usage: TokenUsageModel


class GeneratedUserStoriesResponse(BaseModel):
    items: list[GeneratedUserStory]
    usage: TokenUsageModel


class GeneratedTasksResponse(BaseModel):
    items: list[GeneratedTask]
    usage: TokenUsageModel


class DiscussResponse(BaseModel):
    agent: str
    role: str
    message: str
    usage: TokenUsageModel = Field(default_factory=TokenUsageModel)


def _usage_model(usage: TokenUsage) -> TokenUsageModel:
    return TokenUsageModel(inputTokens=usage.input_tokens, outputTokens=usage.output_tokens)


@app.post("/discuss", response_model=DiscussResponse)
def discuss(request: DiscussRequest) -> DiscussResponse:
    agent = agents["product"]
    try:
        with track_usage() as ledger:
            reply = agent.respond(request.message, request.context)
            usage = _usage_model(ledger.total())
    except LlmConfigurationError as exc:
        raise HTTPException(status_code=500, detail=str(exc)) from exc
    except LlmCallError as exc:
        raise HTTPException(status_code=502, detail=str(exc)) from exc
    except Exception as exc:
        raise HTTPException(status_code=500, detail="The agent could not respond.") from exc

    return DiscussResponse(
        agent=agent.name,
        role=agent.role,
        message=reply,
        usage=usage,
    )


def _agent_reply(agent: BaseAgent, request: AgentTurnRequest) -> DiscussResponse:
    try:
        with track_usage() as ledger:
            reply = agent.respond(request.message, request.context)
            usage = _usage_model(ledger.total())
    except LlmConfigurationError as exc:
        raise HTTPException(status_code=500, detail=str(exc)) from exc
    except LlmCallError as exc:
        raise HTTPException(status_code=502, detail=str(exc)) from exc
    except Exception as exc:
        raise HTTPException(status_code=500, detail="The agent could not respond.") from exc

    return DiscussResponse(agent=agent.name, role=agent.role, message=reply, usage=usage)


@app.post("/risks/discuss", response_model=DiscussResponse)
def discuss_risks(request: AgentTurnRequest) -> DiscussResponse:
    return _agent_reply(agents["risk"], request)


@app.post("/decisions/discuss", response_model=DiscussResponse)
def discuss_decisions(request: AgentTurnRequest) -> DiscussResponse:
    return _agent_reply(agents["decision"], request)


@app.post("/risks/generate", response_model=GeneratedRisksResponse)
def generate_risks(request: AgentTurnRequest) -> GeneratedRisksResponse:
    try:
        with track_usage() as ledger:
            items = risk_generation.generate(request.message, request.context, request.review)
            usage = _usage_model(ledger.total())
    except LlmConfigurationError as exc:
        raise HTTPException(status_code=500, detail=str(exc)) from exc
    except LlmCallError as exc:
        raise HTTPException(status_code=502, detail=str(exc)) from exc
    except Exception as exc:
        logger.exception("Risk generation failed")
        raise HTTPException(status_code=500, detail="The risks could not be generated.") from exc

    return GeneratedRisksResponse(items=[GeneratedRisk(**item) for item in items], usage=usage)


@app.post("/decisions/generate", response_model=GeneratedDecisionsResponse)
def generate_decisions(request: AgentTurnRequest) -> GeneratedDecisionsResponse:
    try:
        with track_usage() as ledger:
            items = decision_generation.generate(request.message, request.context, request.review)
            usage = _usage_model(ledger.total())
    except LlmConfigurationError as exc:
        raise HTTPException(status_code=500, detail=str(exc)) from exc
    except LlmCallError as exc:
        raise HTTPException(status_code=502, detail=str(exc)) from exc
    except Exception as exc:
        logger.exception("Decision generation failed")
        raise HTTPException(status_code=500, detail="The decisions could not be generated.") from exc

    return GeneratedDecisionsResponse(items=[GeneratedDecision(**item) for item in items], usage=usage)


@app.post("/user-stories/generate", response_model=GeneratedUserStoriesResponse)
def generate_user_stories(request: AgentTurnRequest) -> GeneratedUserStoriesResponse:
    try:
        with track_usage() as ledger:
            items = product_generation.generate(request.message, request.context, request.review)
            usage = _usage_model(ledger.total())
    except LlmConfigurationError as exc:
        raise HTTPException(status_code=500, detail=str(exc)) from exc
    except LlmCallError as exc:
        raise HTTPException(status_code=502, detail=str(exc)) from exc
    except Exception as exc:
        logger.exception("User story generation failed")
        raise HTTPException(status_code=500, detail="The user stories could not be generated.") from exc

    return GeneratedUserStoriesResponse(items=[GeneratedUserStory(**item) for item in items], usage=usage)


@app.post("/tasks/generate", response_model=GeneratedTasksResponse)
def generate_tasks(request: AgentTurnRequest) -> GeneratedTasksResponse:
    try:
        with track_usage() as ledger:
            items = engineer_generation.generate(request.message, request.context, request.review)
            usage = _usage_model(ledger.total())
    except LlmConfigurationError as exc:
        raise HTTPException(status_code=500, detail=str(exc)) from exc
    except LlmCallError as exc:
        raise HTTPException(status_code=502, detail=str(exc)) from exc
    except Exception as exc:
        logger.exception("Task generation failed")
        raise HTTPException(status_code=500, detail="The tasks could not be generated.") from exc

    return GeneratedTasksResponse(items=[GeneratedTask(**item) for item in items], usage=usage)


class ResolvedQuestionsResponse(BaseModel):
    items: list[str]
    usage: TokenUsageModel


@app.post("/open-questions/reconcile", response_model=ResolvedQuestionsResponse)
def reconcile_open_questions(request: AgentTurnRequest) -> ResolvedQuestionsResponse:
    try:
        with track_usage() as ledger:
            items = specification_agent.reconcile(request.message, request.context)
            usage = _usage_model(ledger.total())
    except LlmConfigurationError as exc:
        raise HTTPException(status_code=500, detail=str(exc)) from exc
    except LlmCallError as exc:
        raise HTTPException(status_code=502, detail=str(exc)) from exc
    except Exception as exc:
        logger.exception("Open question reconciliation failed")
        raise HTTPException(status_code=500, detail="The open questions could not be reconciled.") from exc

    return ResolvedQuestionsResponse(items=items, usage=usage)


class SpecificationSyncResponse(BaseModel):
    initialScope: str | None = None
    userFlow: str | None = None
    architecture: str | None = None
    edgeCases: str | None = None
    usage: TokenUsageModel


@app.post("/specifications/sync", response_model=SpecificationSyncResponse)
def sync_specification(request: AgentTurnRequest) -> SpecificationSyncResponse:
    try:
        with track_usage() as ledger:
            sections = specification_agent.sync(request.message, request.context)
            usage = _usage_model(ledger.total())
    except LlmConfigurationError as exc:
        raise HTTPException(status_code=500, detail=str(exc)) from exc
    except LlmCallError as exc:
        raise HTTPException(status_code=502, detail=str(exc)) from exc
    except Exception as exc:
        logger.exception("Specification sync failed")
        raise HTTPException(status_code=500, detail="The specification could not be aligned.") from exc

    return SpecificationSyncResponse(
        initialScope=sections.get("initialScope"),
        userFlow=sections.get("userFlow"),
        architecture=sections.get("architecture"),
        edgeCases=sections.get("edgeCases"),
        usage=usage,
    )


class SpecificationRequest(BaseModel):
    name: str = Field(..., min_length=1)
    description: str | None = None
    review: str | None = None
    previous: str | None = None


class ReviewRequest(BaseModel):
    review_type: str = Field(..., min_length=1)
    message: str = Field(..., min_length=1)
    context: str | None = None


class OpenQuestionItem(BaseModel):
    question: str
    status: str = "new"


class SpecificationResponse(BaseModel):
    overview: str
    problemStatement: str
    targetUsers: str
    initialScope: str
    userFlow: str
    architecture: str
    edgeCases: str
    nonFunctional: str
    openQuestions: list[OpenQuestionItem]
    usage: TokenUsageModel = Field(default_factory=TokenUsageModel)


class DocumentContext(BaseModel):
    overview: str = ""
    problemStatement: str = ""
    targetUsers: str = ""
    initialScope: str = ""
    userFlow: str = ""
    architecture: str = ""
    edgeCases: str = ""
    nonFunctional: str = ""


class TranscriptTurn(BaseModel):
    agent: str
    role: str
    message: str
    decision: str = "continue"


class OpenQuestionRequest(BaseModel):
    project_id: int = Field(..., ge=1)
    question: str = Field(..., min_length=1)
    document: DocumentContext
    transcript: list[TranscriptTurn] = Field(default_factory=list)
    user_message: str | None = None
    raised_questions: list[str] = Field(default_factory=list)
    open_questions: list[OpenQuestionItem] = Field(default_factory=list)


class DiscussionMessage(BaseModel):
    agent: str
    role: str
    message: str
    decision: str = "continue"


class OpenQuestionResponse(BaseModel):
    question: str
    rounds: int
    stoppedBecause: str
    waitingForUser: bool
    summary: str
    raisedQuestions: list[str]
    messages: list[DiscussionMessage]
    document: SpecificationResponse
    discussionUsage: TokenUsageModel = Field(default_factory=TokenUsageModel)
    documentUpdateUsage: TokenUsageModel = Field(default_factory=TokenUsageModel)
    appliedDespiteReview: bool = False


@app.post("/discussions/open-question", response_model=OpenQuestionResponse)
def discuss_open_question(request: OpenQuestionRequest) -> OpenQuestionResponse:
    reviewer = agents["reviewer"]
    discussion = OpenQuestionDiscussion(
        agents["product"],
        agents["engineer"],
        specification_agent,
        prompt_service,
        reviewer=reviewer if isinstance(reviewer, ReviewerAgent) else None,
    )
    document = {key: getattr(request.document, key) for key in SECTION_KEYS}
    stored = [
        StoredQuestion(item.question, coerce_status(item.status))
        for item in request.open_questions
        if item.question.strip()
    ]
    prior = [
        DiscussionTurn(turn.agent, turn.role, turn.message, turn.decision or "continue")
        for turn in request.transcript
    ]
    try:
        with track_usage() as ledger:
            result = discussion.run(
                request.question,
                document,
                stored,
                prior,
                request.user_message,
                request.raised_questions,
            )
            discussion_usage = _usage_model(ledger.get("discussion"))
            document_usage = _usage_model(ledger.get("document_update"))
    except LlmConfigurationError as exc:
        logger.exception("Open question discussion is not configured")
        raise HTTPException(status_code=500, detail=str(exc)) from exc
    except LlmCallError as exc:
        logger.exception("Open question discussion failed")
        raise HTTPException(status_code=502, detail=str(exc)) from exc
    except Exception as exc:
        logger.exception("Open question discussion failed")
        raise HTTPException(status_code=500, detail="The open question could not be discussed.") from exc

    return OpenQuestionResponse(
        question=result.question,
        rounds=result.rounds,
        stoppedBecause=result.stopped_because,
        waitingForUser=result.waiting_for_user,
        summary=result.summary,
        raisedQuestions=result.raised_questions,
        messages=[
            DiscussionMessage(
                agent=turn.agent,
                role=turn.role,
                message=turn.message,
                decision=turn.decision,
            )
            for turn in result.messages
        ],
        document=_specification_response(result.document, result.questions),
        discussionUsage=discussion_usage,
        documentUpdateUsage=document_usage,
        appliedDespiteReview=result.applied_despite_review,
    )


def _specification_response(
    sections: dict[str, str],
    questions: list[StoredQuestion],
    usage: TokenUsageModel | None = None,
) -> SpecificationResponse:
    return SpecificationResponse(
        overview=sections.get("overview", ""),
        problemStatement=sections.get("problemStatement", ""),
        targetUsers=sections.get("targetUsers", ""),
        initialScope=sections.get("initialScope", ""),
        userFlow=sections.get("userFlow", ""),
        architecture=sections.get("architecture", ""),
        edgeCases=sections.get("edgeCases", ""),
        nonFunctional=sections.get("nonFunctional", ""),
        openQuestions=[
            OpenQuestionItem(question=item.question, status=coerce_status(item.status))
            for item in questions
            if item.question.strip()
        ],
        usage=usage or TokenUsageModel(),
    )


@app.post("/reviews", response_model=DiscussResponse)
def review_artifact(request: ReviewRequest) -> DiscussResponse:
    reviewer = agents["reviewer"]
    if not isinstance(reviewer, ReviewerAgent):
        raise HTTPException(status_code=500, detail="The reviewer is not available.")
    try:
        with track_usage() as ledger:
            comments = reviewer.respond(request.message, request.context, review_type=request.review_type)
            usage = _usage_model(ledger.total())
    except ValueError as exc:
        raise HTTPException(status_code=400, detail=str(exc)) from exc
    except LlmConfigurationError as exc:
        raise HTTPException(status_code=500, detail=str(exc)) from exc
    except LlmCallError as exc:
        raise HTTPException(status_code=502, detail=str(exc)) from exc
    except Exception as exc:
        logger.exception("Review failed")
        raise HTTPException(status_code=500, detail="The review could not be completed.") from exc

    return DiscussResponse(
        agent=reviewer.name,
        role=reviewer.role,
        message=comments.strip() or "The reviewer returned no comments.",
        usage=usage,
    )


@app.post("/specifications", response_model=SpecificationResponse)
def create_specification(request: SpecificationRequest) -> SpecificationResponse:
    try:
        with track_usage() as ledger:
            sections, questions = specification_agent.generate(
                request.name,
                request.description,
                request.review,
                request.previous,
            )
            usage = _usage_model(ledger.total())
    except LlmConfigurationError as exc:
        raise HTTPException(status_code=500, detail=str(exc)) from exc
    except LlmCallError as exc:
        raise HTTPException(status_code=502, detail=str(exc)) from exc
    except Exception as exc:
        raise HTTPException(status_code=500, detail="The specification could not be generated.") from exc

    return _specification_response(sections, questions, usage)
