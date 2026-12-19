# OrderPilot AI: Day 5, Traditional way vs AI order drafting

**Goal:** enter the same customer order two ways and compare them. By hand through a 4-step wizard,
or by pasting the email into the chat, where the AI prepares a **draft** that a person confirms.
Both save through the same validated, idempotent API.

## The rule that matters: the AI proposes, a person decides

```
Manual wizard ──────────────┐
                            ├──▶ POST /api/entry/check   (same rules: prices from DB, stock, credit)
AI: draft_order tool ───────┘
                                 shows the result ── person presses Save / Confirm
                                                         │
                                                         ▼
                            POST /api/entry/orders  { idempotencyKey, ... }
                              1. key already used?  → return that order (no duplicate)
                              2. rules fail?        → 400 with the reason (e.g. over credit)
                              3. save header + lines in one transaction (app.SalesOrders)
                              4. two identical requests at once → UNIQUE index lets one win
```
The AI has **no tool that saves**. `draft_order` only checks and displays; the Confirm button calls the API.

## What was added

| Layer | File | What it does |
|---|---|---|
| Core | `Models/OrderEntryModels.cs` | Requests, `OrderCheck`, `CustomerCredit`, `OrderDraft` |
| Core | `Orders/OrderCheckCalculator.cs` | Pure rules: totals, backorders, credit block, merge duplicate lines |
| API | `Services/OrderEntryService.cs` | Stock search, credit (ledger), check, idempotent create |
| API | `Controllers/OrderEntryController.cs` | `/api/entry/stock-items`, `/customers/{id}/credit`, `/check`, `/orders` |
| API | `Data/Wwi/*`, `Data/App/OrderPilotDbContext.cs` | Unit price, customer transactions; `app.SalesOrders` + lines |
| API | `Ai/OrderTools.cs` | Tools 8 and 9: `search_stock_items`, `draft_order` (no save) |
| API | `Ai/ChatService.cs`, `ChatModels.cs` | `draft` stream event; prompt rules for drafting |
| Tests | `OrderCheckCalculatorTests.cs`, `OrderToolsTests.cs` | 10 new tests (48 total) |
| React | `pages/TraditionalPage.tsx` | `useReducer` wizard, debounced search, live time/click/key counters |
| React | `components/DraftOrderCard.tsx` | Draft table + warnings + **Confirm** / Discard (idempotency key per draft) |
| React | `hooks/useDebounce.ts`, `api/client.ts` | Debounce hook, `postJson` helper |

---

## Steps
```bash
cd /d/Projects/OrderPilot
dotnet build OrderPilot.slnx
dotnet test OrderPilot.slnx          # expect 48 passed
dotnet run --project src/OrderPilot.Api --launch-profile http      # terminal 1
cd web && npm run dev                                               # terminal 2
```
No new packages today.

## Test checklist

**Traditional way** (http://localhost:5173/manual)
- [ ] Search *tailspin* → pick **Tailspin Toys (Head Office)** → credit screen shows limit / outstanding / available
- [ ] Add the three items from the email, set quantities, PO `TT-4471`, date 2016-06-10
- [ ] Review shows prices, total and a **backorder warning** if quantity > stock
- [ ] **Save order** → *Sales order #73650 saved* with your time, clicks, keystrokes and screens
- [ ] Note the numbers, then press **Now do it with AI**

**AI drafting** (chat opens with the same email filled in)
- [ ] Send it → tool chips: `search_customers`, `search_stock_items` (×3), `draft_order`
- [ ] A **draft card** appears with lines, total, warnings and **Confirm order** / **Discard**
- [ ] The database has **no new order yet**: `SELECT TOP 5 * FROM OrderPilot.app.SalesOrders ORDER BY Id DESC;`
- [ ] **Confirm order** → *Sales order #… created · N s from question to saved order, 1 click*
- [ ] **Discard** on another draft → nothing saved
- [ ] Unknown product (*Create an order for 5 flying cars for Tailspin Toys*) → the AI says it can't find it rather than guessing

**Safety checks** (http://localhost:5080/scalar)
- [ ] `POST /api/entry/orders` twice with the **same** `idempotencyKey` → first **201**, second **200** with `alreadyExisted: true` and the same order id
- [ ] A customer with a credit limit and a big quantity → **400** *above the available credit*
- [ ] Quantity `0` → **400** *must be between 1 and 10,000*
- [ ] `source: "Robot"` → **400**

**Compare and write down for your README / interview:**

| | Manual | AI |
|---|---|---|
| Time | ___ s | ___ s |
| Clicks | ___ | 2 (Send, Confirm) |
| Keystrokes | ___ | 0 (pasted) |
| Backorder spotted | by eye | flagged automatically |

### Commit
```bash
git add . && git commit -m "Day 5: manual order wizard vs AI order drafting with human confirmation, idempotent order API" && git push
```

---

## If something goes wrong

| Symptom | Likely cause / fix |
|---|---|
| Draft card never appears, AI just talks | The model skipped `draft_order`. Say *"Create a draft order for …"* explicitly. |
| AI stops after a few tool calls | Hit the tool-round limit (8). Ask again; or check the audit log for which tools ran. |
| 500 on save mentioning `app.SalesOrders` | The `app` tables come from `02_create_orderpilot_db.sql`; check they exist and `orderpilot_app` is `db_datawriter`. |
| Credit shows "none" | Many WideWorldImporters branches are billed to their head office (NULL credit limit). That's the data, not a bug. |
| Customer search finds nothing | Row-Level Security policy still on (Day 1 fix), or fewer than 3 letters typed. |

---

## Interview notes: concepts used today

| Concept | Where | One-line answer |
|---|---|---|
| **Human in the loop** | `draft_order` + Confirm button | The AI prepares, a person approves. Write actions never run on model output alone. |
| **Least privilege for AI actions** | No "save" tool exists | The model can't create an order even if prompted to; only the user's click can. |
| **Idempotency key** | `CreateOrderRequest.IdempotencyKey`, `useRef(crypto.randomUUID())` | Same key → same result. Double-clicks, retries and timeouts can't duplicate orders. |
| **Two layers of idempotency** | Lookup first + UNIQUE index + catch 2627/2601 | The check handles normal retries; the database constraint handles simultaneous requests (race condition). |
| **Transaction** | One `SaveChangesAsync` for header + lines | All lines saved or none. |
| **Never trust client prices** | `UnitPrice` read from the DB at save time | The client sends ids and quantities only. |
| **One rule set, many callers** | `OrderCheckCalculator` used by wizard, AI and save | Business rules live in one pure, unit-tested class. |
| **Pure functions for testability** | `OrderCheckCalculator.Build` | No DB or HTTP, so 9 fast tests cover the rules. |
| **201 vs 200** | `OrderEntryController.Create` | 201 Created for a new order; 200 when the key was already used. |
| **Structured tool parameters** | `OrderLineRequest[] lines` | The model fills a typed array from a JSON schema, not free text. |
| **useReducer** | Wizard state | Related state changes go through named actions (`ADD_LINE`, `GO`…), easy to follow and test. |
| **Custom debounce hook** | `useDebounce` | One request after typing stops, not one per keystroke. |
| **useRef for identity** | Idempotency key, AbortController | Values that must survive re-renders without causing them. |
| **Router state** | `navigate('/chat', { state: { prompt } })` | Hands the email from one page to another without putting it in the URL. |
| **Measuring value** | Time, clicks, keystrokes, screens | Shows the business benefit in numbers, not just "it's AI". |

**Next, Day 6:** MCP server (let Claude Desktop / Claude Code use OrderPilot's tools) and an AI audit dashboard.
