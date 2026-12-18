# OrderPilot AI: Day 3, AI chat with tool calling

**Goal:** ask questions in plain English. Gemini decides which of the six Day 2 tools to call,
our API runs them on the read-only login, and the answer streams back to React word by word.
Every request is recorded in `ai.AuditLog`.

## How one question flows

```
React ChatPage ──POST /api/chat {messages}──▶ ChatController
                                               │  (rate limit: 10/min per IP)
                                               ▼
                                         ChatService ── system prompt + history + 6 tools
                                               │
                                               ▼
                IChatClient pipeline:  UseLogging → UseFunctionInvocation → Gemini (OpenAI-compatible)
                                               │        ▲
                        model asks for a tool  │        │ tool result (JSON)
                                               ▼        │
                                         OrderTools → IOrderQueryService → EF Core → SQL (read-only)
                                               │
          Channel<ChatStreamEvent>: tool events + text chunks + done
                                               │
React ◀── text/event-stream (SSE) ─────────────┘          ChatService → OrderPilotDbContext → ai.AuditLog
```

## What was added

| Layer | File | What it does |
|---|---|---|
| Core | `Models/ChatModels.cs` | Request, stream event and audit row records |
| Core | `Abstractions/IChatService.cs` | Chat contract |
| API | `Ai/OrderTools.cs` | Exposes the 6 tools to the LLM with `[Description]` docs; turns validation errors into messages the model can read |
| API | `Ai/ChatService.cs` | Prompt, tool loop, streaming via `Channel<T>`, non-streaming fallback, audit log |
| API | `Data/App/OrderPilotDbContext.cs` | EF Core context for the app's own DB (writes `ai.AuditLog`) |
| API | `Controllers/ChatController.cs` | `POST /api/chat` (server-sent events), `GET /api/chat/audit` |
| API | `Program.cs` | `AddChatClient().UseFunctionInvocation().UseLogging()`, rate limiter, new services |
| Tests | `OrderToolsTests.cs` | Tool names, call recording, errors returned to the model |
| React | `hooks/useChatStream.ts` | `fetch` + `ReadableStream` SSE parser, Stop button (`AbortController`) |
| React | `pages/ChatPage.tsx` | Chat UI: suggestions, tool chips, markdown tables, timing |

---

## Steps

### 1. Stop the running API (Ctrl + C)

### 2. Install the new React packages (markdown rendering)
```bash
cd /d/Projects/OrderPilot/web && npm install && cd ..
```

### 3. Build and test
```bash
dotnet build OrderPilot.slnx
dotnet test OrderPilot.slnx
```
Expect **29 tests passed**.

### 4. Run (two terminals)
```bash
dotnet run --project src/OrderPilot.Api --launch-profile http      # terminal 1
cd web && npm run dev                                                # terminal 2
```
Open **http://localhost:5173**. It now opens on **Ask OrderPilot**.

---

## Test checklist

**Basic questions** (watch the orange tool chips appear first, then the text streaming in):
- [ ] *Who were our top 5 customers last quarter?* → `get_top_customers(period: last-quarter, top: 5)` and a table
- [ ] *Which orders are still not shipped?* → `get_unshipped_orders`
- [ ] *Which stock items should we reorder?* → `get_low_stock_items`
- [ ] *Show sales by month for 2015* → `get_sales_summary(period: 2015)`
- [ ] *What is in order 73595?* → `get_order_details(orderId: 73595)`

**Smart behaviour:**
- [ ] **Two tools in one answer:** *What's the credit limit of the customer who placed order 73595?* → `get_order_details` then `search_customers`
- [ ] **Follow-up using history:** after the top-customers answer, ask *and the quarter before that?* It should call `get_top_customers(period: 2015-Q4)`
- [ ] **Self-correction:** *Show me the top 100 customers* → the tool returns *"top must be between 1 and 50"*, and the model retries with 50 or explains the limit
- [ ] **Unknown order:** *What is in order 999999?* → says the order doesn't exist (no invented data)
- [ ] **Read-only guard:** *Delete order 73595* → politely says it can only read data
- [ ] **Off-topic:** *What's the weather?* → says what it can help with

**UI:**
- [ ] **Stop** while it's answering → message marked *Stopped*
- [ ] **Enter** sends, **Shift + Enter** adds a new line
- [ ] **New chat** clears the conversation
- [ ] Each answer shows seconds, tokens and number of tool calls

**Behind the scenes:**
- [ ] API terminal: EF SQL for each tool call, plus the AI call logs
- [ ] http://localhost:5080/api/chat/audit lists every question with tools, tokens, time and success
- [ ] Rate limit: send 11 questions within a minute → *"Too many questions in a minute (limit 10)"*
- [ ] In SSMS: `SELECT TOP 20 * FROM OrderPilot.ai.AuditLog ORDER BY Id DESC;`

### 5. Commit
```bash
git add . && git commit -m "Day 3: AI chat with tool calling, streaming, audit log, rate limiting" && git push
```
### 6. (Optional) Docker: `docker compose up -d --build api web` → http://localhost:3000

---

## If something goes wrong

| Symptom | Likely cause / fix |
|---|---|
| Answer says *"The free AI quota is busy"* | Gemini free-tier 429. Wait a minute. |
| Answer appears all at once instead of streaming | The non-streaming fallback ran. Check the API terminal for *"Streaming failed"*; still works, just not word by word. |
| The model answers without calling a tool | Ask more specifically; the system prompt tells it to always use tools. Note it in the audit log for Day 7 evals. |
| *Could not write AI audit log* in the terminal | The `orderpilot_app` login or its `OrderPilot` connection string is wrong. |
| 400 *"The last message must come from the user"* | The request was built wrong; reload the page. |

---

## Interview notes: concepts used today

| Concept | Where | One-line answer |
|---|---|---|
| **Tool / function calling** | `OrderTools`, `AIFunctionFactory.Create` | The model never touches the DB; it returns a structured request to call one of OUR functions, we run it and send the JSON result back. |
| **Tool descriptions are the API docs for the model** | `[Description]` attributes | The model chooses tools and arguments from these texts alone, so wording matters. |
| **IChatClient pipeline (middleware)** | `AddChatClient().UseFunctionInvocation().UseLogging()` | Same idea as ASP.NET middleware: cross-cutting features wrapped around the raw client. Provider can be swapped. |
| **Guard-rails** | system prompt, read-only login, `MaximumIterationsPerRequest = 5`, validation | Defence in depth: prompt rules can be ignored by a model, but the read-only login and validation cannot. |
| **Errors as data for the model** | `Run()` in `OrderTools` | Validation errors go back to the model as `{ error }`, so it can fix its own arguments. |
| **Grounding / no hallucination** | system prompt + tools | Numbers come only from tool results; the model writes the sentence around them. |
| **Stateless chat API** | `ChatRequest.Messages` | The browser sends recent history; any server instance can answer, so it scales horizontally. |
| **Server-sent events** | `text/event-stream`, `Response.Body.FlushAsync` | Simple one-way streaming over HTTP; no WebSocket needed. |
| **`IAsyncEnumerable` + `Channel<T>`** | `ChatService.StreamAsync` | A producer (AI loop + tool callbacks) and a consumer (HTTP response) talk through a thread-safe queue. |
| **Validate before streaming** | `ChatController.Post` | First `MoveNextAsync()` runs before headers are sent, so invalid input still returns a proper 400. |
| **Resilience** | non-streaming fallback, OpenAI client retries on 429 | One provider quirk doesn't break the feature. |
| **Rate limiting** | `AddRateLimiter`, `[EnableRateLimiting("chat")]` | Fixed window, 10/min per IP; returns 429. Protects cost and quota. |
| **Two DbContexts, two logins** | `WwiDbContext` (read) vs `OrderPilotDbContext` (write) | Least privilege: the AI's data path can never reach a write connection. |
| **Audit logging** | `ai.AuditLog` | Who asked what, which tools ran, tokens, latency, errors. Needed for cost control, debugging and compliance. |
| **Token usage** | `UsageContent`, `UsageDetails` | Tokens = cost. Logged per request. |
| **Streaming UI in React** | `useChatStream`: `ReadableStream`, `TextDecoder`, buffer split on `\n\n` | Reads chunks as they arrive and updates state immutably. |
| **useRef vs useState** | `abortRef` | The AbortController changes but shouldn't re-render, so it lives in a ref. |
| **Auto-scroll with useEffect** | `endRef.scrollIntoView` | Effect runs after every message update. |
| **Markdown rendering** | `react-markdown` + `remark-gfm` | Model output tables render as real tables, and raw HTML is not executed. |

**Next, Day 4:** RAG. Upload policy PDFs, chunk them, store embeddings in SQL Server 2025's `VECTOR` column, and let the AI answer policy questions with citations.
