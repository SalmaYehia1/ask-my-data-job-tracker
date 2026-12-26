# Ask My Data – AI Job Application Tracker

A job-search assistant that turns raw job postings into structured data with an LLM and finds the
postings that best match your background or resume using semantic (vector) search.

![.NET 8](https://img.shields.io/badge/.NET_8-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![ASP.NET Core](https://img.shields.io/badge/ASP.NET_Core-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-4169E1?style=flat-square&logo=postgresql&logoColor=white)
![Qdrant](https://img.shields.io/badge/Qdrant-DC244C?style=flat-square)
![Gemini](https://img.shields.io/badge/Gemini-8E75B2?style=flat-square&logo=googlegemini&logoColor=white)
![React](https://img.shields.io/badge/React-20232A?style=flat-square&logo=react&logoColor=61DAFB)
![Docker](https://img.shields.io/badge/Docker-2496ED?style=flat-square&logo=docker&logoColor=white)

## Features

- **Paste a posting, get structured data.** The LLM extracts company, role, salary range,
  description and keywords from raw text. You can preview the result before saving it.
- **Semantic job matching.** Describe your background in plain words, or upload your resume as a
  PDF, and get the saved postings that match it by meaning, not just by exact words.
- **Relevance threshold.** Matches below a cosine-similarity cut-off are dropped, so unrelated
  jobs are not shown just to fill the list.
- **LLM fallback chain.** If the main provider fails (for example a 429 rate limit), the request
  automatically falls back to the next provider (Gemini first, then OpenRouter).
- **Graceful degradation.** Spelling cleanup and the friendly summary are optional LLM calls;
  if they fail, matching still works, because the core search is pure vector search.
- **Search and filter** saved applications by text or keyword.

## Architecture

```
React (Vite) frontend
        |
        v
ASP.NET Core Web API  ──>  ILlmClient (FallbackLlmClient: Gemini -> OpenRouter)
        |                        extraction · embeddings (gemini-embedding-001, 1536 dims)
        |
        ├──>  PostgreSQL (EF Core)   job applications, statuses, keywords (many-to-many)
        └──>  Qdrant                 one vector per posting for semantic search
```

When a posting is saved, its role, company, description and keywords are embedded and stored in
Qdrant under the same id as the PostgreSQL row. A search embeds the query, asks Qdrant for the
nearest postings, keeps those above the threshold, and loads them from PostgreSQL in Qdrant's
ranking order.

## Tech stack

| Layer | Technology |
|---|---|
| Backend | C#, .NET 8, ASP.NET Core Web API, Swagger |
| Data | PostgreSQL 16, Entity Framework Core (Npgsql), migrations |
| Vector search | Qdrant |
| AI | Gemini (generation + embeddings), OpenRouter (fallback), PdfPig (resume PDF text) |
| Frontend | React 19, Vite, React Router |
| Infrastructure | Docker Compose (PostgreSQL + Qdrant) |

## Project structure

```
src/
├── AskMyData.Api/
│   ├── Controllers/      REST endpoints
│   ├── Services/         JobApplicationService (extract, save, index), JobMatchingService (search)
│   ├── Infrastructure/   ILlmClient, FallbackLlmClient, LLM providers, QdrantVectorStore
│   ├── Models/           JobApplication, ApplicationStatus, Keyword, Resume
│   ├── DTOs/             request and response shapes
│   ├── Data/             AppDbContext
│   └── Migrations/       EF Core migrations
└── AskMyData.Web/        React frontend (jobs list, job details, add job, resume matchmaker)
docker-compose.yml        PostgreSQL + Qdrant
```

## Getting started

### Prerequisites

- .NET 8 SDK
- Node.js 18+
- Docker
- A Gemini API key (an OpenRouter key is optional, for the fallback)

### 1. Start the databases

```bash
docker compose up -d
```

PostgreSQL runs on port 5432 and Qdrant on port 6343.

### 2. Configure API keys

Keys are kept out of the repository with .NET user secrets:

```bash
cd src/AskMyData.Api
dotnet user-secrets set "LlmApi:Key" "<your-gemini-key>"
dotnet user-secrets set "LlmApi:GenerateModel" "<gemini-model-name>"
dotnet user-secrets set "OpenRouterApi:Key" "<your-openrouter-key>"   # optional
```

### 3. Run the API

```bash
cd src/AskMyData.Api
dotnet ef database update
dotnet run
```

Swagger UI is available at `http://localhost:5164/swagger` in development.

### 4. Run the frontend

```bash
cd src/AskMyData.Web
npm install
npm run dev
```

## API endpoints

| Method | Endpoint | Description |
|---|---|---|
| `GET` | `/api/jobapplications?q=&keyword=` | List saved applications, with optional search and keyword filter |
| `GET` | `/api/jobapplications/keywords` | All keywords |
| `GET` | `/api/jobapplications/{id}` | One application |
| `POST` | `/api/jobapplications/extract-preview` | Extract structured data from a posting without saving |
| `POST` | `/api/jobapplications` | Extract, save and index a posting |
| `POST` | `/api/jobapplications/chat-match` | Match saved jobs to a free-text description of your background |
| `POST` | `/api/jobapplications/match-resume` | Upload a resume PDF and get matching jobs |
| `DELETE` | `/api/jobapplications/{id}` | Delete an application and its vector |
