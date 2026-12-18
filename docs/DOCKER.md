# Running OrderPilot AI with Docker

One command starts the whole stack:

| Container | What it is | Open on your PC |
|---|---|---|
| `sqlserver` | SQL Server 2025 (Developer edition) | `localhost,14333` in SSMS (user `sa`) |
| `db-init` | One-shot setup: restore WideWorldImporters, create OrderPilot DB, create logins, disable the demo RLS policy | runs once, then exits |
| `api` | ASP.NET Core Web API (.NET 10) | http://localhost:5081/scalar |
| `web` | React app served by nginx (proxies `/api` to the API) | **http://localhost:3000** |

The ports are chosen so Docker never clashes with your normal dev setup
(local SQL Express, `dotnet run` on 5080, Vite on 5173). Both can run at the same time.

---

## 1. Install Docker Desktop (once)

1. Check whether it's already installed: `docker --version` in a terminal.
2. If not, download **Docker Desktop for Windows** from https://www.docker.com/products/docker-desktop/ and install it with the **WSL 2** option ticked.
3. Restart the PC if asked, start Docker Desktop and wait for *"Engine running"* (whale icon in the tray).
4. Check: `docker run --rm hello-world` prints *"Hello from Docker!"*.

> Docker Desktop is free for personal use, education and small businesses.

## 2. Create your `.env` file (once)

```bash
cd /d/Projects/OrderPilot
cp .env.example .env
code .env        # or open it in Notepad
```

Fill in `SA_PASSWORD`, `READER_PASSWORD`, `APP_PASSWORD` and `GEMINI_API_KEY`.
`.env` is in `.gitignore`, so it is never committed.

SQL passwords need 8+ characters with upper case, lower case, a digit and a symbol. Avoid `' " $` and spaces.

## 3. Start everything

```bash
docker compose up -d --build
docker compose logs -f db-init      # first run: watch the restore (1-3 min), Ctrl+C when it says "Database setup complete"
```

Open **http://localhost:3000**. Both cards should be green, just like the dev setup.

## Everyday commands

| Task | Command |
|---|---|
| See what's running | `docker compose ps` |
| Follow API logs | `docker compose logs -f api` |
| Rebuild after code changes | `docker compose up -d --build api web` |
| Stop (keep data) | `docker compose down` |
| Stop and wipe the database | `docker compose down -v` |
| API health check | http://localhost:3000/api/health should return `Healthy` |

## Troubleshooting

| Problem | Fix |
|---|---|
| `sqlserver` keeps restarting | `SA_PASSWORD` is too weak. Make it stronger in `.env`, then `docker compose down -v` and start again. |
| `db-init` exits with an error | `docker compose logs db-init` shows the failing SQL. |
| `api` exits at start: *ApiKey validation failed* | `GEMINI_API_KEY` is missing in `.env`. |
| Port already in use | Change the left-hand port in `docker-compose.yml` (for example `"3001:80"`). |
| Very slow first build | Normal: it downloads the .NET SDK, Node and SQL Server images once (~3 GB). Later builds use the cache. |

---

## Interview notes: concepts in this setup

| Concept | Where | One-line answer |
|---|---|---|
| **Multi-stage build** | Both Dockerfiles | Build with the big SDK image, ship only the small runtime image. Smaller and safer. |
| **Layer caching** | API Dockerfile copies `.csproj` first | `dotnet restore` reruns only when dependencies change, so rebuilds are fast. |
| **Non-root container** | `USER $APP_UID` | Limits damage if the app is ever compromised. |
| **12-factor config** | `ConnectionStrings__WwiReadOnly` env vars | The same image runs anywhere; only environment variables change. `__` maps to `:` in .NET config. |
| **Secrets outside the image** | `.env` + compose interpolation | Images never contain passwords or keys, so they're safe to push to a registry. |
| **Service discovery** | `Server=sqlserver,1433`, `proxy_pass http://api:8080` | Containers reach each other by service name on the compose network. |
| **depends_on + healthcheck** | `service_healthy`, `service_completed_successfully` | The API starts only after SQL Server is ready and the DB setup has finished. |
| **Idempotent init** | `init.sh`, `IF ... IS NULL` | Safe to run on every start, and each step skips itself when already done. |
| **Reverse proxy** | nginx `/api/` → api | One origin for the browser, so production needs no CORS. |
| **Named volume** | `sqldata` | Database survives `docker compose down` and image upgrades. |
| **Health endpoint** | `/api/health` | Lets Docker or a cloud host know the app is alive. |
