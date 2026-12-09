# CodeViva

CodeViva is a web application that checks whether developers understand the C# code they submit (including AI-generated code) before it moves forward.

---

## Problem
Developers can paste or submit code—especially AI-generated snippets—without noticing security or reliability bugs or truly understanding how the code works. Standard linters check syntax, not whether the author can explain their own code.

## Solution
CodeViva pairs static/AI risk scanning with a short 3-question "viva" (oral-style check):
1. A developer submits a C# snippet with a title.
2. The backend sends the code (as untrusted text, never executed) to an LLM (Groq) or the built-in mock analyzer to find risks and generate 3 questions specific to that snippet.
3. The developer answers all 3 questions and receives a `0–10` score with a short reason for each answer, followed by a deterministic `PASS`, `REVIEW`, or `BLOCK` decision.

---

## Working Features
- **Submit Screen (`/submit`)**:
  - Title (`1–150` chars) and C# code (`1–10,000` chars) form with validation, loading spinner, and friendly error alerts.
  - **Load sample** selector with 3 built-in C# examples:
    1. *Safe: Discount Calculator*
    2. *SQL Injection: User Lookup*
    3. *Missing Null Checks: Order Formatter*
- **Viva Screen (`/viva/:id`)**:
  - Displays submitted C# code with line numbers and highlights risky lines by severity (`High`, `Medium`, `Low`).
  - Lists detected risks (`Line`, `Severity`, `Explanation`).
  - Displays 3 code-specific questions with answer boxes, then shows each `0–10` score, reason, average score, and a colour badge (`PASS`, `REVIEW`, `BLOCK`, or `ERROR`).
- **History Screen (`/history`)**:
  - Lists past submissions with score, result badge, timestamp, and a link to reopen any Viva page.
  - When a reviewer has overridden a result, the row shows the original result, the required reason, and the override time.
- **Dashboard Screen (`/dashboard`)**:
  - One endpoint, `GET /api/submissions/dashboard`, returns live counts from SQLite: total submissions, `PASS` / `REVIEW` / `BLOCK` counts, average score, and the most common risk categories.
  - The page draws those numbers as Bootstrap progress bars (no chart library).
- **3-minute Viva timer**:
  - The Viva screen counts down from the submission time and auto-submits the answers (including blanks) when the 3 minutes end.
  - The API rejects answers after 3 minutes plus 15 seconds of grace (`VivaPolicy`).
- **Human override (`/reviewer` and the Viva page)**:
  - A reviewer enters a code on `/reviewer`. The API checks it against `Reviewer:Code` from configuration (never a hardcoded value).
  - `POST /api/submissions/{id}/override` requires that code in the `X-Reviewer-Code` header, a new result (`PASS`, `REVIEW`, or `BLOCK`), and a reason.
  - The original result, new result, reason, and time are stored and shown in History and on the Viva page.
- **Switchable AI Service (`IAiService`)**:
  - **Real LLM mode (`LlmAiService`)**: Uses Groq's OpenAI-compatible Chat Completions API (`openai/gpt-oss-20b`), reads `Groq:ApiKey` from `.NET User Secrets`, enforces a 30-second timeout, validates JSON strictly, and guards against prompt injection with randomized `<untrusted_...>` tags.
  - **Offline Mock mode (`MockAiService`)**: Switchable via `Ai:UseMock` in `appsettings.json` so demos work without network access or an API key.
- **Fail-Safe Result Rules (`ResultEvaluator`)**:
  - `ERROR` if the AI call fails or returns invalid JSON (**never** marks `PASS` on failure).
  - `BLOCK` if any `High`-severity risk is found (regardless of viva score).
  - `PASS` if there are no `High` risks and the average score is `>= 7.0`.
  - `REVIEW` if there are no `High` risks and the average score is `< 7.0`.

---

## Tech Stack
- **Backend**: ASP.NET Core 8 Web API, Entity Framework Core 8, SQLite (`codeviva.db`)
- **Frontend**: Angular 18 (standalone components, reactive forms), Bootstrap 5
- **AI Provider**: Groq OpenAI-compatible Chat Completions API (`openai/gpt-oss-20b`) + offline Mock AI implementation
- **Testing**: xUnit (`CodeViva.Tests`)

---

## Architecture Flow

```text
[Angular: SubmitComponent]
   │  POST /api/submissions (title, code)
   ▼
[ASP.NET Core API: SubmissionsController]
   │  Ai:UseMock == false ──▶ [LlmAiService] ──HTTPS (Groq:ApiKey)──▶ [Groq API]
   │  Ai:UseMock == true  ──▶ [MockAiService]
   │  (Validates JSON; on failure saves Result="ERROR" & returns HTTP 502)
   ▼
[EF Core -> SQLite (Submissions table)]
   │  Returns SubmissionDetailDto (risks + 3 questions)
   ▼
[Angular: VivaComponent (/viva/:id)]
   │  POST /api/submissions/{id}/answers (3 answers)
   ▼
[SubmissionsController] ──▶ [IAiService (scores 0-10 + reasons)] ──▶ [ResultEvaluator]
   │                                                                  (BLOCK / PASS / REVIEW)
   ▼
[SQLite updates QuestionsJson, Score, Result] ──▶ [VivaComponent & HistoryComponent]
   │
   │  GET  /api/submissions/dashboard
   ▼
[Angular: DashboardComponent]  (counts, average score, risk categories)

[Angular: VivaComponent]
   │  3-minute countdown; auto-submit at 0:00
   │  POST /api/submissions/{id}/answers  (rejected after 3 min + 15 s grace)
   │
   │  After reviewer unlock:
   │  POST /api/submissions/{id}/override  (header X-Reviewer-Code)
   ▼
[SQLite stores OriginalResult, Result, OverrideReason, OverriddenAt]
```

---

## Setup & Run

### Prerequisites
- .NET 8 SDK (or .NET 10 runtime with `<RollForward>Major</RollForward>` configured in the `.csproj` files)
- Node.js & npm

### 1. Store your Groq API key in User Secrets
Do not put API keys in `appsettings.json`. Store your key locally with .NET User Secrets:

```bash
cd CodeViva.Api
dotnet user-secrets set "Groq:ApiKey" "YOUR_GROQ_API_KEY"
```

> To run offline without an API key, set `"UseMock": true` under `"Ai"` in `CodeViva.Api/appsettings.json`.

Set the reviewer code the same way. Do not put it in `appsettings.json` or Git:

```bash
dotnet user-secrets set "Reviewer:Code" "YOUR_REVIEWER_CODE"
```

Without that setting, override and reviewer verification return HTTP 503.

### 2. Run the Backend
```bash
cd CodeViva.Api
dotnet run
```
The API applies EF Core SQLite migrations automatically on startup and listens on `http://localhost:5050` (Swagger UI at `http://localhost:5050/swagger`).

### 3. Run the Frontend
```bash
cd codeviva-web
npm install
npm start
```
Open `http://localhost:4200` in your browser.

### 4. Run Tests
```bash
dotnet test CodeViva.sln
```
Runs the xUnit tests covering `ResultEvaluator` rules, `LlmAiService` JSON validation, timeouts, and error handling, plus `VivaPolicy` time-limit and reviewer-override rules.

### 5. Single Deployment (Azure App Service Free F1)
```bash
cd codeviva-web && npm run build
cd ../CodeViva.Api && dotnet publish -c Release -o ./publish
```
- The Angular production build outputs to `CodeViva.Api/wwwroot` and uses `/api/submissions`.
- In Azure App Service, set Application Settings `Groq__ApiKey` and `Reviewer__Code` (never in files or Git) and `WEBSITES_ENABLE_APP_SERVICE_STORAGE=true`.
- `Reviewer__Code` is the Azure name for `Reviewer:Code`. Reviewer override stays disabled until it is set.
- On Azure, SQLite is stored under `$HOME/data/codeviva.db` with `PRAGMA journal_mode=DELETE` for single-instance (`F1`) compatibility.

---

## Current Limitations
- **Shared reviewer code, not user accounts**: There is no login system. All submissions share one History list. A reviewer can override a result only after entering the configured `Reviewer:Code`.
- **Single SQLite table with JSON blobs**: `RisksJson` and `QuestionsJson` are stored as JSON strings in `Submissions`, which limits SQL-level analytics.
- **SQLite on App Service `/home`**: Works only for a single-instance Free (`F1`) demo; Microsoft recommends Azure SQL or PostgreSQL for production.
- **No retry action on `ERROR`**: If an AI call fails during submission, the user must submit a new snippet instead of retrying the failed one.
- **Single-snippet scope & regex mock**: Submissions are capped at `10,000` characters without multi-file context, and `MockAiService` only checks a few string patterns.
- **Test scope**: Automated tests cover `ResultEvaluator`, `LlmAiService` (with a stub HTTP handler), and `VivaPolicy` (time limit and override). They do not cover `SubmissionsController` integration or Angular components.

## Future Scope
- Add JWT authentication with `Developer` and `Manager` roles and per-developer submission isolation. A simple reviewer-code override already exists.
- Move to normalized relational tables in Azure SQL Server or PostgreSQL. A dashboard for decision counts and common risk categories already exists.
- Add a retry endpoint/button for `ERROR` submissions and combine Roslyn static analysis with the LLM review.
- Add structured logging (e.g., Serilog) and controller integration + Angular tests.
