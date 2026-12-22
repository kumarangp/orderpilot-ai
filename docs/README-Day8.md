# OrderPilot AI: Day 8, changing saved orders (AI, MCP and manual)

**Problem found in testing:** the AI had no way to change a saved order. Asked to "set Required by 01-JAN-2027", it drafted a whole new order, and Confirm created a duplicate (#73653).

**Fix:** an order can now be **changed**, from three places, all through the same rules and the same `PUT`:

| Where | How | Saved when |
|---|---|---|
| Chat | AI calls **`draft_order_change`**; the chat shows a *Change to order #N* card with before → after | You press **Confirm change** |
| MCP (Claude Code) | **`preview_order_change`** returns the change and a token; **`update_order(token)`** applies it | You approve the `update_order` call |
| Traditional way › Sales orders › **Edit** | Change PO, date and quantities, remove or add lines, with live before → after | You press **Save changes** |

What can change: **PO, required-by date, line quantities, removing lines, adding lines.** The customer can't change; that would be a different order.

## Rules

| Rule | Why |
|---|---|
| Header-only changes (PO, date) are always allowed and keep the original prices | They add no value to the order, so credit and stock rules don't apply |
| Line changes re-run every order rule (stock, credit, credit hold) and use today's prices | Same as a new order |
| **Optimistic concurrency** (`RowVersion`) | If someone saved the order after you opened it, your save is refused (409) instead of silently overwriting theirs |
| The chat tells the AI what happened to each card | The AI only sees text, not the cards. After you confirm, the history says *"saved as sales order #73652"*, so the next "change the date" becomes a change, not a duplicate |
| Only OrderPilot orders (73650 and up) can be changed | WideWorldImporters history stays read-only |

## What was added

| Layer | File | What it does |
|---|---|---|
| SQL | `database/05_day8_order_updates.sql` | `RowVersion rowversion`, `ModifiedAtUtc` on `app.SalesOrders`. Safe to re-run; Docker runs it. |
| Core | `Orders/OrderChanges.cs` | Pure rules: merge "set qty / 0 removes / new item adds", before/after per line, may it be saved, strict `yyyy-MM-dd` dates |
| Core | `Models/OrderEntryModels.cs` | `UpdateOrderRequest`, `EditableOrder`, `LineChange`, `OrderUpdatePreview`, `UpdatedOrder` |
| API | `OrderEntryService` + controller | `GET /api/entry/orders/{id}`, `POST …/{id}/preview-update`, `PUT …/{id}` (200, 404 or 409) |
| AI | `OrderTools.DraftOrderChange`, prompt rules, `orderChange` stream event | Change drafts instead of duplicates |
| MCP | `preview_order_change`, `update_order` | Same two-step approval as ordering; a retry with the same token doesn't apply twice |
| React | `OrderChangeCard`, `OrderChangeView`, `OrderEditPage`, Edit button + "edited" tag on Sales orders | |
| React | `ChatPage` | Tool calls show real arguments (no more `[object Object]`) |
| Tests | `OrderChangesTests`, `OrderToolsTests`, `McpTests` | 11 new (82 total) |

## Steps
1. SSMS (admin login): run `database/05_day8_order_updates.sql`. It ends with `Day 8 database changes complete.`
2. Build, test and run:
   ```bash
   dotnet build OrderPilot.slnx
   dotnet test OrderPilot.slnx        # expect 82 passed
   dotnet run --project src/OrderPilot.Api --launch-profile http
   cd web && npm run dev
   ```

## Test checklist
- [ ] Chat: *"create order for Akhil Nadar: 2 Dell XPS 13 Laptop"* → **Confirm order** → saved as #N
- [ ] Same chat: *"Set Required by 2027-01-01"* → tool chip shows **draft_order_change**; the card shows *Required by not set → 2027-01-01*
- [ ] **Confirm change** → "Order #N updated". **Sales orders**: still ONE order, with an **edited** tag
- [ ] *"Make it 3 laptops and add 4 USB rocket launchers"* → before/after with Changed and Added → Confirm
- [ ] *"Remove the rocket launchers"* → Removed → Confirm
- [ ] **Sales orders › Edit**: change the PO only → "Only the header changes" → Save
- [ ] Concurrency: open **Edit** in two tabs, save in tab 1, then save in tab 2 → *"changed by someone else … Reload"*
- [ ] Customer on credit hold: changing the date works, but adding a line is blocked
- [ ] Claude Code: *"Using orderpilot, change order #N required date to 2027-02-01"* → `preview_order_change` → approve `update_order`

### Commit
Day 7 isn't committed yet, so this commit covers both:
```bash
git add . && git commit -m "Days 7-8: MCP server, AI audit dashboard, and changing saved orders (AI, MCP, manual) with optimistic concurrency" && git push
```

## Interview notes

| Concept | One-line answer |
|---|---|
| **Optimistic concurrency** | Each row has a `rowversion`. The UPDATE includes `WHERE RowVersion = <what I loaded>`; 0 rows updated means someone else saved first, so it returns 409 instead of losing their change. No locks are held while a person thinks. |
| **PUT with the whole state** | The client sends the full new order plus the version it saw. The server diffs, validates and saves it in one transaction. Simple and idempotent. |
| **Patch for the AI, full state for the API** | People (and models) describe changes as deltas ("make it 3"). `OrderChanges.Merge` turns the delta into the full state, and the API stays simple. |
| **Give the model the state it can't see** | The AI only reads text. The UI writes "saved as order #N" into the history, so the model updates that order instead of duplicating it. |
| **Found by testing, fixed at the root** | The duplicate wasn't a prompt problem: the AI lacked a tool. Adding the right tool, with human approval, fixed it. |
