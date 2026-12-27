# ProductByAgents

Multi-agent product definition. You describe a product, and agents turn that description into a specification, decisions, user stories, tasks, and risks. You can discuss open questions with the agents and edit the results.

## Demo

A 2-minute walkthrough of ProductByAgents - describe a product, and agents turn it into a specification, decisions, user stories, tasks, and risks.

https://github.com/user-attachments/assets/5acec576-972f-403e-99a7-1c3d97bf0696


## Architecture

The Angular app talks only to the .NET API. The API owns PostgreSQL and calls the Python agents service. The agents service runs the model calls and does not access the database.

```
Angular (4200)  →  ASP.NET Core API (5080)  →  Python agents (8000)
                         ↓
                    PostgreSQL
```

| Folder | Role |
| --- | --- |
| `frontend` | Angular UI for projects, discussion, and generated artifacts |
| `backend` | ASP.NET Core API, persistence, generation pipeline, and cost tracking |
| `agents` | FastAPI service that runs the product, engineer, specification, risk, decision, and reviewer agents |

## Run locally

Start PostgreSQL, then the three processes below. Each service has its own setup notes.

1. Agents, from `agents`:

```bash
python -m venv .venv
source .venv/bin/activate
pip install -r requirements.txt
cp .env.example .env
uvicorn main:app --reload --port 8000
```

Set `ANTHROPIC_API_KEY` in `agents/.env` before generating or discussing anything.

2. API, from `backend`:

```bash
dotnet tool restore
dotnet ef database update --project ProductByAgents.Api
dotnet run --project ProductByAgents.Api
```

The API listens on http://localhost:5080. Point `ConnectionStrings:DefaultConnection` in `backend/ProductByAgents.Api/appsettings.json` at your PostgreSQL database, and `Agents:BaseUrl` at the agents service.

3. Frontend, from `frontend`:

```bash
npm install
npm start
```

The app is at http://localhost:4200 and calls the API at http://localhost:5080.

## What happens when you create a project

Creating a project starts a background pipeline in the API. Each agent reads what the previous agents already saved. Reviewer Agent checks every draft, and the drafting agent revises that part once when the review is not an approval. The API saves the result before the next agent starts. If the specification fails, the later agents do not run.

```mermaid
flowchart TD
  idea["You write a name and a description"]
  idea --> spec["Specification Agent writes the specification"]
  spec --> specReview["Reviewer Agent checks the specification"]
  specReview --> decisions["Decision Agent writes decisions from the specification and its open questions"]
  decisions --> decReview["Reviewer Agent checks the decisions"]
  decReview --> reconcile["Specification Agent closes questions those decisions already answer"]
  reconcile --> stories["Product Agent writes user stories from the specification and accepted decisions"]
  stories --> storyReview["Reviewer Agent checks the user stories"]
  storyReview --> hasStories{"Any user stories were saved?"}
  hasStories -->|Yes| tasks["Engineer Agent writes tasks from the user stories"]
  tasks --> taskReview["Reviewer Agent checks the tasks"]
  taskReview --> risks["Risk Agent writes risks from the specification and accepted decisions"]
  hasStories -->|No| risks
  risks --> riskReview["Reviewer Agent checks the risks"]
  riskReview --> align["Specification Agent aligns the specification with accepted decisions and the task data model"]
  align --> saved["The project holds a specification, decisions, stories, tasks, and risks"]
```

Tasks are skipped when no user stories were saved. The Engineer Agent writes shared foundation tasks first, then tasks for one user story at a time. That step is not approved while a saved user story has no linked task. After a user-story revision, the reviewer checks that every requirement from the first draft is still present. A revision that drops one is discarded and the first draft is saved. Later agents see a decision only when its status is Accepted. After risks, the Specification Agent rewrites initial scope, user flow, architecture, or edge cases only where they contradict those decisions or the data model in the tasks. Token usage is stored per project and shown on the Costs tab. The build conversation records the draft, review, and revision messages.

## What happens when you discuss an open question

From the project page you can send one open question to the agents. Product Agent and Engineer Agent take turns, up to five rounds. The discussion pauses when they need a fact from you. When they reach an outcome, Reviewer Agent checks it and can send them back for another pass. Specification Agent then updates the specification. After two reviews the update is applied even if comments remain.

```mermaid
flowchart TD
  question["You choose an open question"]
  question --> turns["Product Agent and Engineer Agent take turns"]
  turns --> waiting{"Do they need your answer?"}
  waiting -->|Yes| reply["You reply, and the same discussion continues"]
  reply --> turns
  waiting -->|No| review["Reviewer Agent checks the outcome"]
  review --> update["Specification Agent updates the specification"]
```

## Project page

A project has these tabs:

- **Discussion** — ask the agents to discuss an open question. Product Agent and Engineer Agent take turns, Reviewer Agent checks the result, and the specification can be updated.
- **Conversations** — saved build and question threads.
- **Specification** — eight sections, plus open questions and recent section changes.
- **User Stories**, **Tasks**, **Risks**, **Decisions** — generated items you can edit, and a generate action that drafts new ones.
- **Costs** — model usage recorded for generation, discussion, and document updates.


