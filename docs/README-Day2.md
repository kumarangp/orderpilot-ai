# OrderPilot AI: Day 2, order data tools

**Goal:** six read-only "tools" over WideWorldImporters, with REST endpoints, validation, caching,
unit tests, and a React **Data explorer** page to try them by hand. On Day 3 the AI calls these same tools.

## What was added

| Layer | File | What it does |
|---|---|---|
| Core | `Models/OrderModels.cs` | DTO records returned by the tools |
| Core | `Time/PeriodParser.cs` | `last-quarter`, `2016-Q1`, `last-30-days`, `ytd` … turned into a date range |
| Core | `Abstractions/IOrderRepository.cs`, `IOrderQueryService.cs` | Interfaces (contracts) |
| API | `Data/Wwi/WwiEntities.cs`, `WwiDbContext.cs` | EF Core model of the WideWorldImporters tables we read (read-only context) |
| API | `Data/OrderRepository.cs` | EF Core LINQ queries. The original Dapper + SQL version is kept **commented** above each method for comparison |
| API | `Services/OrderQueryService.cs` | Validation, date handling, caching |
| API | `Controllers/OrdersController.cs` | 6 endpoints under `/api/orders`, `/api/stock`, `/api/customers` |
| API | `Errors/BadRequestExceptionHandler.cs` | Bad input returns **400** with a clear message instead of a 500 |
| Tests | `PeriodParserTests.cs`, `OrderQueryServiceTests.cs` | xUnit + Moq, no database needed |
| React | `pages/ExplorerPage.tsx`, `components/DataTable.tsx` | Tabs per tool, forms, sortable tables, bar charts |
| React | `App.tsx`, `main.tsx`, `pages/SetupPage.tsx` | React Router with 2 pages; Explorer is lazy-loaded |

## The six tools

| Tool | Endpoint | Try |
|---|---|---|
| Top customers | `GET /api/orders/top-customers?period=last-quarter&top=5` | `period=2016-Q1`, `period=ytd` |
| Unshipped orders | `GET /api/orders/unshipped?olderThanDays=0&top=20` | `olderThanDays=3` |
| Low stock | `GET /api/stock/low?top=10` | |
| Sales by month | `GET /api/orders/sales-summary?period=last-year` | `period=2015` |
| Order details | `GET /api/orders/73595` | `/api/orders/999999` returns 404 |
| Find customer | `GET /api/customers/search?name=tailspin` | `name=a` returns 400 |

---

## Steps

### 1. Stop the running API
Press **Ctrl + C** in the terminal running `dotnet run`, and stop Visual Studio if it's running there.

### 2a. Add EF Core (the repository now uses EF Core instead of hand-written SQL)
```bash
cd /d/Projects/OrderPilot
dotnet add src/OrderPilot.Api/OrderPilot.Api.csproj package Microsoft.EntityFrameworkCore.SqlServer
```

### 2b. Install the new React package (React Router)
```bash
cd /d/Projects/OrderPilot/web
npm install
cd ..
```

### 3. Build and run the tests
```bash
dotnet build OrderPilot.slnx
dotnet test OrderPilot.slnx
```
Expect **all tests passed** (about 25). If anything fails, copy the output to Claude.

### 4. Run it
```bash
# Terminal 1
dotnet run --project src/OrderPilot.Api --launch-profile http
# Terminal 2
cd web && npm run dev
```
- Open **http://localhost:5173/explorer** and click through all six tabs.
- In **http://localhost:5080/scalar**, try the bad inputs from the table above (400 and 404).

### 5. Commit
```bash
git add . && git commit -m "Day 2: order tools, REST endpoints, validation, caching, tests, data explorer" && git push
```

### 6. (Optional) Update the Docker version
```bash
docker compose up -d --build api web
```
Then open http://localhost:3000/explorer.

---

## Interview notes: concepts used today

| Concept | Where | One-line answer |
|---|---|---|
| **All three DI lifetimes** | `Program.cs` | `PeriodParser` Transient (stateless), `OrderRepository`/`OrderQueryService` Scoped (per request), `IMemoryCache` and connection factory Singleton (shared). |
| **Repository pattern** | `IOrderRepository` → `OrderRepository` | SQL lives in one place; services work in business terms and can be tested with a mock repository. |
| **EF Core vs Dapper** | `OrderRepository.cs` (both versions) | EF: LINQ, provider-independent, strongly typed, less SQL to maintain. Dapper: full SQL control, fewest round trips, slightly faster. Both are parameterised, so both are safe from SQL injection. |
| **Fluent API mapping** | `WwiDbContext.OnModelCreating` | Maps classes to existing tables/schemas, keys, relationships and decimal precision without changing the database. |
| **NoTracking + read-only context** | `UseQueryTrackingBehavior`, `SaveChanges` throws | Read-only workloads skip change tracking; the context can never write. |
| **LINQ to SQL translation** | `GroupBy` → `GROUP BY`, `Distinct().Count()` → `COUNT(DISTINCT)`, `Contains` → `LIKE` | Watch the API console: EF logs every SQL statement it generates. |
| **Sargable filters** | `OrderDate <= cutoff` | Lets SQL Server use an index, unlike wrapping the column in `DATEDIFF`. |
| **Least privilege** | read-only login | Even a bug or a misbehaving AI can't change data. |
| **Round trips** | Order details: Dapper `QueryMultiple` (1 trip) vs EF (2 small queries) | A typical ORM trade-off: convenience vs fewer round trips. |
| **DTOs as records** | `OrderModels.cs` | Immutable, concise, value equality; Dapper maps columns to constructor parameters. |
| **Validation in the service layer** | `Guard.Between` | One set of rules for both REST callers and the AI. |
| **IExceptionHandler** | `BadRequestExceptionHandler` | Maps `ArgumentException` to 400 ProblemDetails; services don't know about HTTP. |
| **Cache-aside with IMemoryCache** | customer search, "business today" | Check the cache, load from the DB on a miss, expire after 10 minutes. |
| **Source-generated Regex** | `[GeneratedRegex]` | Compiled at build time: faster and trimming-safe. |
| **Unit testing with mocks** | `OrderQueryServiceTests` | Moq replaces the database; `Verify` proves the cache prevents a second DB call. |
| **Theory tests** | `PeriodParserTests` | One test method, many `[InlineData]` cases. |
| **React Router + lazy loading** | `App.tsx` | `lazy(() => import(...))` + `Suspense`: Explorer code downloads only when opened. |
| **URL as state** | `useSearchParams` | The selected tool survives refresh and can be bookmarked or shared. |
| **Generic component** | `DataTable<T>` | One table for any row type, fully type-checked columns. |
| **useMemo** | table sorting | Re-sorts only when rows or the sort column change. |
| **key to reset state** | `<ToolPanel key={tool.id}>` | Changing the key remounts the panel, so the form resets per tool. |
| **Config-driven UI** | `TOOLS` array | Adding a tool means adding one object; no new page code. |

**Next, Day 3:** the AI chat. Gemini decides which of these six tools to call, the API runs it, and the answer streams back to React.
