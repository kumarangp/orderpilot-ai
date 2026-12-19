# OrderPilot AI: Day 6, Traditional way (Master, Transactions, Reports)

**Goal:** a complete "traditional" order system to compare the AI against:
maintain customers and items, enter orders on one screen, and read the results in reports.
The Day 5 wizard is replaced by a single order entry screen.

```
Traditional way ▾
├── Master        Customers (CRUD)   Items (CRUD)
├── Transactions  Sales order entry  Sales orders
└── Reports       Order register  Sales by customer  Manual vs AI  Stock reorder
```

## Design decisions

| Decision | Why |
|---|---|
| New customers and items are written to the **real WideWorldImporters tables** | The AI chat, order entry and reports see them immediately. No second "customers" table to keep in sync. |
| A **third DbContext** (`WwiMasterDbContext`) for those writes | The AI keeps its read-only `WwiDbContext` (reader login), so the AI path still cannot write anything. |
| `orderpilot_app` may write **four tables only** | `Sales.Customers`, `Application.People`, `Warehouse.StockItems`, `Warehouse.StockItemHoldings`. Granted per table in `04_day6_master_data.sql`, which also proves it can't write `Sales.Orders`. |
| IDs from WideWorldImporters' **sequences** | `NEXT VALUE FOR Sequences.CustomerID`, the same way that database numbers its own rows. A head office bills to its own new ID. |
| **Delete is checked first** | `GET …/delete-check` explains *why* a record can't go (it has orders, invoices or branch accounts) before the user confirms. `DELETE` re-checks and answers 409 Conflict. |
| **Credit hold** blocks new orders | Set on the customer form; enforced in `OrderCheckCalculator`, so manual entry and AI drafts both obey it. |
| **Time and clicks saved with every order** | `app.SalesOrders.EntrySeconds / EntryClicks`; the Manual vs AI report averages them. |
| Customer search cache is **invalidated** on save | A new customer appears in order entry and the AI's `search_customers` straight away (`CustomerCacheSignal`). |

## What was added

| Layer | File | What it does |
|---|---|---|
| SQL | `database/04_day6_master_data.sql` | Effort columns; per-table grants; sequence grants; proof the boundary holds. Safe to re-run. Docker runs it automatically. |
| Core | `Models/MasterDataModels.cs`, `Models/ReportModels.cs` | Request/response records for master data and reports |
| Core | `MasterData/MasterDataValidator.cs` | Pure field rules, error keys = JSON field names (unit-tested) |
| Core | `MasterData/ReorderCalculator.cs` | Suggested reorder quantity in whole outer packs (unit-tested) |
| Core | `Errors/DomainExceptions.cs` | `ValidationFailedException` (→ 400 per field), `ConflictException` (→ 409) |
| API | `Data/Master/WwiMasterDbContext.cs` | Write context + lookup entities + `NextIdAsync(sequence)` |
| API | `Services/MasterDataService.cs` | Customer and item CRUD, database rules, delete checks |
| API | `Services/ReportService.cs` | Orders, sales by customer, manual vs AI, stock reorder |
| API | `Controllers/MasterDataController.cs`, `ReportsController.cs` | `/api/master/*`, `/api/reports/*` |
| API | `Errors/DomainExceptionHandler.cs`, `Infrastructure/CustomerCacheSignal.cs` | Error mapping; cache invalidation |
| React | `pages/manual/*` | Layout with sidebar (nested routes), 10 screens |
| React | `components/SearchSelect.tsx`, `DeleteDialog.tsx`, `Field.tsx`, `Pager.tsx`, `TraditionalMenu.tsx` | Reusable pieces |
| Tests | `MasterDataValidatorTests.cs`, `ReorderCalculatorTests.cs`, credit-hold test | 16 new tests (64 total) |

## API

| Method | Path | Result |
|---|---|---|
| GET | `/api/master/lookups` | Categories, delivery methods, head offices, suppliers, colors, package types |
| GET | `/api/master/cities?name=lis` | City picker |
| GET | `/api/master/customers?search=&categoryId=&page=1` | 25 per page |
| GET / POST / PUT / DELETE | `/api/master/customers/{id}` | 200 / 201 / 204 / 204, or 400 with field errors, 404, 409 |
| GET | `/api/master/customers/{id}/delete-check` | `{ canDelete, reason }` |
| same set | `/api/master/items…` | Stock items |
| GET | `/api/reports/orders?source=&from=&to=` | Sales orders and Order register |
| GET | `/api/reports/sales-by-customer`, `/manual-vs-ai`, `/stock-reorder` | Reports |

---

## Steps

1. **Database** (SSMS, as your admin login): open and run `database/04_day6_master_data.sql`.
   The Messages tab should end with `OK: orderpilot_app cannot write Sales.Orders` and `Day 6 database changes complete.`
2. **Remove the Day 5 wizard** (replaced by the new order entry screen):
   ```bash
   git rm web/src/pages/TraditionalPage.tsx
   ```
3. **Build, test, run**
   ```bash
   cd /d/Projects/OrderPilot
   dotnet build OrderPilot.slnx
   dotnet test OrderPilot.slnx          # expect 64 passed
   dotnet run --project src/OrderPilot.Api --launch-profile http      # terminal 1
   cd web && npm run dev                                               # terminal 2
   ```
   Docker: `docker compose up -d --build` runs the new script for you (step "4. Day 6").

## Test checklist (http://localhost:5173/manual)

**Master > Customers**
- [ ] Search "tailspin", filter by category, page with Next
- [ ] **+ New customer** → Save empty → red messages under the required fields
- [ ] Fill it in (city: type "Lisco" and pick), Save → green "Customer #… created"
- [ ] Edit it, tick **Credit hold**, Save
- [ ] Delete **Tailspin Toys (Head Office)** → "Cannot delete … orders … Put the account on credit hold instead"
- [ ] Delete your new customer → it's gone

**Master > Items**
- [ ] Create an item with reorder level 50, target 200, on hand 10, per outer 24
- [ ] Delete **USB rocket launcher (Gray)** → blocked (it has order lines)

**Transactions**
- [ ] Sales order entry: your new customer appears in the customer search immediately
- [ ] Your held customer → "Cannot save: … is on credit hold"
- [ ] Tailspin Toys (Head Office) + 20 rocket launchers → backorder warning; Save → "Sales order #… saved … entered in N s with N clicks"
- [ ] Sales orders: the order shows **Manual** with its time and clicks; **View lines**
- [ ] Ask OrderPilot: draft and **Confirm** an order → it shows as **AI**

**Reports**
- [ ] Order register: filter Manual / AI and by date; total row
- [ ] Sales by customer: bars sorted by value
- [ ] Manual vs AI: averages and the "× faster" sentence
- [ ] Stock reorder: your new item is listed with suggested quantity **192** (190 needed → 8 packs of 24)

**Commit**
```bash
git add . && git commit -m "Day 6: Traditional way - customer and item master data, one-screen order entry, sales orders, reports" && git push
```

---

## If something goes wrong

| Symptom | Fix |
|---|---|
| `The INSERT permission was denied on the object 'Customers'` | Run `04_day6_master_data.sql` (step 1). |
| `The UPDATE permission was denied on the object 'CustomerID'` | Same script: it grants the sequences. |
| `Invalid column name 'EntrySeconds'` | Same script: it adds the columns. |
| Customers list empty | Row-level security is on again: `ALTER SECURITY POLICY Application.FilterCustomersBySalesTerritoryRole WITH (STATE = OFF);` |
| New customer not found in order entry | Hard refresh. The cache is cleared on save; if it persists, check the API log for errors. |
| Stock reorder is empty | WideWorldImporters has few items below reorder level; create one as in the checklist. |

---

## Interview notes

| Concept | Where | One-line answer |
|---|---|---|
| **Least privilege, per table** | `04_day6_master_data.sql` | The app login can write exactly four WWI tables; the database refuses everything else, whatever the code does. |
| **Three DbContexts** | `WwiDbContext`, `WwiMasterDbContext`, `OrderPilotDbContext` | One per security boundary: AI reads, master data writes, app data writes. |
| **Validation in layers** | Validator (pure) → service (DB rules) → unique index (race) | Cheap checks first, then rules that need data, then the database as the last guard. |
| **Errors mapped to HTTP** | `DomainExceptionHandler` | Services throw domain exceptions; one place turns them into 400 (per field) or 409. |
| **Check before delete** | `delete-check` + `DeleteDialog` | Users see *why* before confirming; the server still re-checks (never trust the UI). |
| **Parameterised raw SQL** | `SqlQuery<int>($"… {id}")` | Interpolated values become SQL parameters, so no SQL injection. |
| **Explicit transaction** | Item delete | Raw SQL and EF changes commit together or not at all. |
| **Cache invalidation** | `CustomerCacheSignal` (change token) | Expire every cached search at once when a customer changes. |
| **Application join** | `ReportService` | Orders and names live in different databases; join by ID in memory instead of cross-database SQL. |
| **Server-side paging** | `Skip/Take` + total | 600+ customers: send 25 rows, not all of them. |
| **Nested routes + Outlet** | `ManualLayout` | Sidebar stays; only the screen changes. Each screen is lazy-loaded. |
| **Generic component** | `SearchSelect<T>` | One combobox for customers, items and cities; debounced, keyboard-friendly. |
| **Native `<dialog>`** | `DeleteDialog` | `showModal()` gives focus trapping and Escape for free; `useRef` + `useEffect` drive it. |
| **One form for create and edit** | `CustomerFormPage` (`useParams`) | `/customers/new` vs `/customers/:id`; same fields, POST vs PUT. |
| **Measured value** | `EntrySeconds/EntryClicks` | The Manual vs AI report shows the business benefit in real numbers. |
