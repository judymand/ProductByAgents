# Agents service

Python service that runs the product-definition agents. The .NET API calls this service. It does not access the database.

Agents call Claude through the Anthropic API. Each response includes token usage so the API can record cost.

## Setup

Requires Python 3.10 or newer. From the `agents` folder:

```bash
python -m venv .venv
source .venv/bin/activate
pip install -r requirements.txt
cp .env.example .env
```

Set `ANTHROPIC_API_KEY` in `.env`. Prompts live in `prompts/` as Jinja templates. An agent that both discusses and generates loads a discussion prompt and a generation prompt.

## Run

```bash
uvicorn main:app --reload --port 8000
```

The API is available at http://127.0.0.1:8000. Interactive docs are at http://127.0.0.1:8000/docs.

## Agents

| Agent | Role | Used for |
| --- | --- | --- |
| Product Agent | Product Manager | Discussion replies and user stories |
| Engineer Agent | Software Engineer | Open-question discussion and tasks |
| Specification Agent | Product Manager | The specification, closing answered questions, and aligning the specification with later decisions and tasks |
| Risk Agent | Risk Analyst | Risks |
| Decision Agent | Decision Analyst | Decisions |
| Reviewer Agent | Reviewer | Checking a specification, user stories, tasks, risks, decisions, or a discussion |

## Endpoints

Every endpoint is `POST` and returns JSON. Generation and discussion responses include `usage` with `inputTokens` and `outputTokens`.

| Path | What it returns |
| --- | --- |
| `/discuss` | A Product Agent reply. Body: `project_id`, `message`, optional `context`. |
| `/specifications` | Specification sections and open questions. Body: `name`, optional `description`, `review`, and `previous`. |
| `/user-stories/generate` | User stories from the Product Agent in generation mode. |
| `/tasks/generate` | Tasks from the Engineer Agent: shared foundation tasks, then feature tasks for one user story at a time. |
| `/risks/generate` | Risks. |
| `/decisions/generate` | Decisions. |
| `/risks/discuss` | A plain-text Risk Agent reply. |
| `/decisions/discuss` | A plain-text Decision Agent reply. |
| `/reviews` | Reviewer comments. Body: `review_type`, `message`, optional `context`. `review_type` is `specification`, `user_stories`, `tasks`, `risks`, `decisions`, or `discussion`. |
| `/open-questions/reconcile` | Question texts that the current decisions already answer. |
| `/specifications/sync` | Specification sections that must change so scope and the data model match accepted decisions and tasks. |
| `/discussions/open-question` | A bounded Product Agent and Engineer Agent discussion, an updated specification, and any newly raised questions. |

Generate and discuss bodies use `message`, optional `context`, and optional `review`. `review` is the reviewer feedback from a previous draft. The API sends it when it asks an agent to revise.

`/discussions/open-question` takes the question, the current document, known open questions, the transcript so far, and an optional user answer. The discussion stops when the agents agree, when they need the user, or when the round limit is reached.

## Adding an agent

1. Add a discussion prompt at `prompts/<agent>_discussion.j2`. Add a generation prompt when the agent returns structured JSON.
2. Subclass `BaseAgent` in `agents/`. Set `name`, `role`, and `prompt_template`, and implement `respond`.
3. Register the discussion agent in the `agents` dictionary in `main.py`, and add a route when the .NET API needs to call it.
