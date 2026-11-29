# Frontend

Angular app for ProductByAgents. It talks only to the .NET API.

## Run

From this folder:

```bash
npm install
npm start
```

The app is served at http://localhost:4200. The API base URL is `http://localhost:5080` in `src/environments/environment.ts`. Start the API before using the app.

## Screens

`/` lists projects and creates a new one. Creating a project asks the API to start generation, then opens the project.

`/projects/:id` is the project workspace. Tabs:

- **Discussion** — the live thread for an open question, and the list of questions you can send to the agents.
- **Conversations** — transcripts saved by the API, including the build that created the project.
- **Specification** — the generated document, section editing, open questions, and the latest changes.
- **User Stories**, **Tasks**, **Risks**, and **Decisions** — lists you can create, edit, delete, and generate.
- **Costs** — token usage and estimated cost for the project.

While generation is running, the page polls `GET /api/projects/{id}/generation` and shows the current step.
