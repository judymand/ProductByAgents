# API

ASP.NET Core API for ProductByAgents. It is the only service that talks to PostgreSQL, and the only service the Angular app calls. Agent work is delegated to the Python service at `Agents:BaseUrl`.

## Setup

Requires the .NET 10 SDK and a running PostgreSQL database. From the `backend` folder:

```bash
dotnet tool restore
dotnet ef database update --project ProductByAgents.Api
dotnet run --project ProductByAgents.Api
```

The API listens on http://localhost:5080.

`ProductByAgents.Api/appsettings.json` holds:

- `ConnectionStrings:DefaultConnection` — PostgreSQL connection string. The database name used in development is `productbyagents`.
- `Agents:BaseUrl` — agents service, default `http://localhost:8000`.
- `Cors:AllowedOrigins` — default `http://localhost:4200`.

Start the agents service before creating a project or generating artifacts. Calls to the agents service time out after five minutes.

## Responsibilities

- Projects, the specification document, open questions, user stories, tasks, risks, and decisions.
- The generation pipeline started by `POST /api/projects`. Status is available at `GET /api/projects/{id}/generation` until the process restarts. The pipeline order is specification, decisions, open-question reconciliation, user stories, tasks, risks, then a specification sync with the accepted decisions and the task data model.
- One review pass per generated artifact. If the reviewer does not approve, the drafting agent revises once. The first draft is kept when the agents service is unavailable or a revision comes back empty. After a user-story revision, the reviewer checks that every requirement from the first draft is still present, and the first draft is kept when one was omitted. Task generation also withholds approval while a saved user story has no linked task.
- Open-question discussions. The API keeps the in-progress session and persists the transcript, the updated document, and newly raised questions.
- Token usage. Each model call returned by the agents service is priced and stored as a usage cost.

## HTTP API

| Route | Purpose |
| --- | --- |
| `/api/projects` | List, create, update, and delete projects. Create starts generation. |
| `/api/projects/{id}/generation` | Current pipeline step, phase, errors, and events |
| `/api/projects/{id}/conversations` | Saved build and discussion transcripts |
| `/api/projects/{id}/costs` | Recorded model usage for the project |
| `/api/projects/{id}/discuss` | Single product-agent reply |
| `/api/projects/{id}/document` | Read and update the specification, generate it, and read the latest section changes |
| `/api/projects/{id}/document/open-question` | Start, continue, or read an open-question discussion |
| `/api/projects/{id}/open-questions` | List open questions and reconcile ones already answered |
| `/api/projects/{id}/user-stories` | CRUD and `POST .../generate` |
| `/api/projects/{id}/tasks` | CRUD and `POST .../generate` |
| `/api/projects/{id}/risks` | CRUD and `POST .../generate` |
| `/api/projects/{id}/decisions` | CRUD and `POST .../generate` |

Generate endpoints add items that are not already stored. They do not replace the existing list.

## Data

A project owns one document and collections of open questions, user stories, tasks, risks, decisions, usage costs, and agent conversations. Document section edits are stored as changes.

Specification sections are overview, problem statement, target users, initial scope, user flow, architecture, edge cases, and non-functional requirements.

Open-question statuses are `new`, `discussed`, `needs_input`, and `resolved`.
