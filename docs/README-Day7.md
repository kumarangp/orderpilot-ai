# OrderPilot AI: Day 7, MCP server + AI audit dashboard

**Goal:**
1. **MCP server.** OrderPilot publishes its tools over the Model Context Protocol, so any MCP client (Claude Code, Claude Desktop, VS Code, MCP Inspector) can use them.
2. **AI audit dashboard.** One page shows everything the AI did: chat questions and MCP tool calls, failures, speed and token cost.

```
 Claude Code / MCP Inspector ──HTTP──▶ /mcp  (OrderPilot API)
                                         │  guard: this PC only, or Bearer key
                                         │  rate limit: 60 calls/min
                                         ▼
                          OrderPilotMcpTools ── same services as the REST API and chat
                                         │
                          McpCallRunner ── audit row per call ──▶ ai.AuditLog ──▶ /audit page
```

## Ordering over MCP: preview first, a person approves, then create

| Step | Tool | Saves? |
|---|---|---|
| 1 | `search_customers`, `search_stock_items` | No (read-only) |
| 2 | **`preview_order`** returns prices, total, stock and credit warnings and a `previewToken` (valid 15 min) | **No** |
| 3 | The client shows the preview; **the user approves** | No |
| 4 | **`create_order(previewToken)`** creates exactly the previewed order | Yes, once |

- `create_order` can only create an order that was previewed. It can't take customer or line arguments of its own.
- The token is also the idempotency key, so calling it twice returns the same order.
- Claude Code asks your permission before each tool call, so step 4 needs a real click.
- The order rules are the same as the in-app chat's Confirm button and the manual screen.

## Tools

| Tool | Kind | Uses |
|---|---|---|
| `search_customers` | read | `IOrderQueryService` (cached) |
| `get_top_customers`, `get_unshipped_orders`, `get_low_stock_items`, `get_order_details`, `get_sales_summary` | read | `IOrderQueryService` |
| `search_policies` | read | RAG over policy PDFs (`IDocumentService`) |
| `search_stock_items` | read | `IOrderEntryService` |
| `preview_order` | read | `IOrderEntryService.CheckAsync` |
| `create_order` | **write** | `IOrderEntryService.CreateAsync` (idempotent) |

## Who can call /mcp

| Setting | Allowed |
|---|---|
| `Mcp:ApiKey` empty (default, local dev) | Only this computer (loopback). Nothing on the network can reach it. |
| `Mcp:ApiKey` set (needed for Docker) | Requests with `Authorization: Bearer <key>`, compared in constant time |

---

## Steps

```bash
cd /d/Projects/OrderPilot
dotnet build OrderPilot.slnx          # restores ModelContextProtocol.AspNetCore 2.4.0
dotnet test OrderPilot.slnx           # expect 71 passed
dotnet run --project src/OrderPilot.Api --launch-profile http      # terminal 1
cd web && npm run dev                                               # terminal 2
```
No database changes today: MCP calls go into the existing `ai.AuditLog` with Provider = `MCP`.

### Connect Claude Code (you have it installed)
```bash
claude mcp add --transport http orderpilot http://localhost:5080/mcp
claude mcp list                       # orderpilot ... Connected
```
Then, in Claude Code:
1. *"Using orderpilot, who were our top 5 customers last quarter?"*
2. *"Using orderpilot, what does our returns policy say about damaged goods?"*
3. *"Using orderpilot, create an order for Tailspin Toys (Head Office): 20 USB rocket launchers (Gray), PO TT-4471."*
   You should see `search_customers`, then `search_stock_items`, then `preview_order` with a preview.
4. Approve. Claude asks permission for `create_order`; allow it, and you get *"Created. orderId …"*.
5. Open **Traditional way › Sales orders**: the order is there as **AI**.

### Or test with MCP Inspector (no Claude needed)
```bash
npx @modelcontextprotocol/inspector
```
Choose Transport **Streamable HTTP** and URL `http://localhost:5080/mcp`, then Connect. Under **Tools › List tools**, call `preview_order` with `customerId: 1` and `lines: [{"stockItemId":3,"quantity":20}]`.

### Docker
In `.env`, set `MCP_API_KEY=` to a long random value. Then run `docker compose up -d --build` and connect:
```bash
claude mcp add --transport http orderpilot-docker http://localhost:5081/mcp --header "Authorization: Bearer <your key>"
```

## Test checklist
- [ ] `claude mcp list` shows **orderpilot Connected**, and its tool list has 10 tools
- [ ] A read question uses the right tool, and the answer matches the Data explorer
- [ ] An order goes through **preview first**; nothing appears in Sales orders until `create_order`
- [ ] Ask Claude to call `create_order` twice with the same token: one order only
- [ ] `create_order` with a made-up token fails with "Unknown or expired previewToken"
- [ ] A customer on credit hold: `preview_order` says it can't be created and returns no token
- [ ] **AI audit** page (top menu): MCP calls appear with a purple **MCP** chip; chat questions show tokens
- [ ] Filter **Source = MCP**, tick **Failed only**, click a row to see the error
- [ ] From another PC or phone on your network, `http://<your-ip>:5080/mcp` is refused (401). The API listens on localhost only by default, so you may not reach it at all.

### Commit
```bash
git add . && git commit -m "Day 7: MCP server (preview-then-create ordering, access guard, audit) and AI audit dashboard" && git push
```

## If something goes wrong

| Symptom | Fix |
|---|---|
| `claude mcp list` shows **Failed to connect** | Is the API running on 5080? Check `http://localhost:5080/api/health`. |
| 401 Unauthorized | `Mcp:ApiKey` is set (user-secrets or env) but the client sends no key. Add `--header "Authorization: Bearer …"` or clear the key. |
| 429 Too Many Requests | Over 60 calls/min. Wait a minute. |
| Build error mentioning `McpServerTool` / `McpException` | Package restore failed. Run `dotnet restore`, and check that `ModelContextProtocol.AspNetCore` 2.4.0 is in the csproj. |
| AI audit page is empty | Ask the chat one question, or make one MCP call, then click **Refresh**. |

---

## Interview notes

| Concept | Where | One-line answer |
|---|---|---|
| **MCP (Model Context Protocol)** | `Mcp/OrderPilotMcpTools.cs` | A standard way to expose tools to any AI client. Write the tools once; Claude, VS Code and others use them. |
| **Server vs client** | Day 3 chat = OrderPilot *calls* an AI. Day 7 = an AI *calls* OrderPilot | The same business services sit behind both directions. |
| **Streamable HTTP, stateless** | `WithHttpTransport()` + `MapMcp("/mcp")` | Plain HTTP requests, no sticky sessions, so it scales like any API. |
| **DI into tools** | Tool method parameters | Services are injected per call, and the SDK hides them from the tool's schema. |
| **Tool annotations** | `ReadOnly`, `Idempotent` | Tell the client which tools only read, so it can ask permission for the one that writes. |
| **Preview → approve → create** | `preview_order` / `create_order` + `McpOrderPreviews` | The write tool can only create what was previewed and shown, and the token makes it idempotent. |
| **Least privilege for AI** | Read tools on the read-only login; one narrow write tool | An AI agent gets the smallest set of actions it needs. |
| **Endpoint security** | `McpAccess` + rate limit | Loopback-only by default; Bearer key with constant-time compare for Docker; 60 calls/min. |
| **AI observability** | `McpCallRunner`, `AuditService`, `/audit` page | Every AI action is logged with tools, time, tokens and errors. You can't improve what you don't measure. |
| **p95 latency** | `AuditStats.Percentile95` | The average hides slow outliers; p95 is what 1 in 20 users actually waits. |
