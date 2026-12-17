# OrderPilot AI: Day 1 setup

**Goal for today:** React (port 5173) → .NET Web API (port 5080) → SQL Server **and** Gemini all talking to each other.
You're done when http://localhost:5173 shows two green **Connected** cards.

Time: about 3–4 hours.

---

## Checklist

- [ ] 1. Restore WideWorldImporters
- [ ] 2. Create the OrderPilot database
- [ ] 3. Create the two SQL logins
- [ ] 4. Get a free Gemini API key
- [ ] 5. Run `setup.ps1`
- [ ] 6. Save secrets with `dotnet user-secrets`
- [ ] 7. Run the API and the React app, and see both cards green
- [ ] 8. Push to GitHub

---

## 1. Restore WideWorldImporters (about 20 min)

Open `database/01_restore_wideworldimporters.sql` in SSMS and follow the numbered comments:

1. Run the first `SELECT`. It shows the folder SQL Server can read backups from.
2. Download **WideWorldImporters-Full.bak** from
   https://github.com/Microsoft/sql-server-samples/releases/tag/wide-world-importers-v1.0
   and copy it into that folder.
3. Run the rest of the script. The last query should show about 663 customers and 73,595 orders.

> The sample data ends in mid-2016. Our AI tools will treat the latest order date as "today",
> so questions like "last quarter" still make sense.

## 2. Create the OrderPilot database (5 min)

Run `database/02_create_orderpilot_db.sql`.
The last line tests the new **VECTOR** type, and the result should be `1`.

## 3. Create the SQL logins (10 min)

Open `database/03_create_logins.sql`.

- If the first query returns **1**, switch the server to mixed mode: in SSMS, right-click the server → **Properties** → **Security** → **SQL Server and Windows Authentication mode** → OK. Then restart the **SQL Server (SQLEXPRESS)** service.
- **Change both passwords** in the script, then run it.
- The last block must print `OK: reader is read-only`. That's your proof that the AI can't change data.

Also run `SELECT @@SERVERNAME;`. You'll need the name (for example `KUMAR-PC\SQLEXPRESS`) in step 6.

## 4. Get a free Gemini API key (5 min)

1. Go to https://aistudio.google.com/apikey and sign in with a Google account.
2. Click **Create API key**. No credit card is needed.
3. In AI Studio, open the rate-limits / usage page and note a **Flash** or **Flash-Lite** model that shows free-tier limits.
   If it isn't `gemini-3.5-flash-lite`, change `Ai:Model` in `appsettings.json` to that name.

*(Optional backup: create a free key at https://console.groq.com. Day 3 covers switching to it.)*

## 5. Run the setup script (15 min)

Put this whole folder somewhere such as `D:\OrderPilot-Day1`. Then, in PowerShell:

```powershell
cd D:\OrderPilot-Day1
powershell -ExecutionPolicy Bypass -File .\setup.ps1 -Root "D:\Projects\OrderPilot"
```

The script does the following:

- Creates the solution and its projects (`OrderPilot.Api`, `OrderPilot.Core`, `OrderPilot.Tests`).
- Adds the NuGet packages.
- Copies in the starter code and the React app.
- Builds everything and makes the first Git commit.

If `dotnet --version` shows something lower than **10**, install the .NET 10 SDK first. Visual Studio 2026 normally includes it.

## 6. Save secrets (5 min)

Secrets **never** go into `appsettings.json` or Git. Run these in `D:\Projects\OrderPilot`, using your server name and passwords:

```powershell
$api = "src/OrderPilot.Api"
dotnet user-secrets set "Ai:ApiKey" "PASTE_GEMINI_KEY" --project $api
dotnet user-secrets set "ConnectionStrings:WwiReadOnly" "Server=KUMAR-PC\SQLEXPRESS;Database=WideWorldImporters;User Id=orderpilot_reader;Password=YOUR_READ_PASSWORD;TrustServerCertificate=True;Application Name=OrderPilot.AiTools" --project $api
dotnet user-secrets set "ConnectionStrings:OrderPilot" "Server=KUMAR-PC\SQLEXPRESS;Database=OrderPilot;User Id=orderpilot_app;Password=YOUR_APP_PASSWORD;TrustServerCertificate=True;Application Name=OrderPilot.Api" --project $api
dotnet user-secrets list --project $api
```

## 7. Run it (10 min)

You need two terminals.

```powershell
# Terminal 1: API (opens the Scalar API test page at http://localhost:5080/scalar)
dotnet run --project src/OrderPilot.Api --launch-profile http
```

```powershell
# Terminal 2: React
cd web
npm run dev
```

Open **http://localhost:5173**. Both cards should say **Connected**:

- **SQL Server:** customer, order and stock counts, plus *AI login is read-only = Yes*.
- **AI provider:** Gemini replies *"OrderPilot is connected."* and shows its response time and token count.

You can also test the API directly at `http://localhost:5080/scalar`.

## 8. Push to GitHub (10 min)

Create an empty **public** repo named `orderpilot-ai` on GitHub (no README), then run:

```powershell
git remote add origin https://github.com/kumarangp/orderpilot-ai.git
git push -u origin main
```

---

## If something fails

| Error | Fix |
|---|---|
| App stops at start: *"DataAnnotation validation failed … ApiKey"* | The Gemini key isn't set. Repeat step 6. This is `ValidateOnStart` doing its job. |
| *Missing ConnectionStrings:WwiReadOnly* | Repeat step 6 for the connection strings. |
| *Login failed for user 'orderpilot_reader'* | Mixed mode is off (step 3) or the password is wrong. |
| *A network-related or instance-specific error* | Wrong server name. Use the exact `@@SERVERNAME` value and check the SQL Server (SQLEXPRESS) service is running. |
| AI card: *404* or *model not found* | Use a model name from AI Studio in `Ai:Model`. |
| AI card: *429* | You hit the free-tier limit. Wait a minute and press **Check again**. |
| Restore fails on the `InMemory` file | Change the MOVE target folder to one SQL Server can write to, or use `WideWorldImporters-Standard.bak` from the same release page. |
| React shows *500* or *proxy error* | The API isn't running on port 5080. Start Terminal 1 first. |

---

## Concepts you used today (interview notes)

| Concept | Where | One-line answer |
|---|---|---|
| **Singleton** | `SqlConnectionFactory`, `IChatClient` | One instance for the app. Must be thread-safe. Good for clients that are expensive to create. |
| **Scoped** | `SystemStatusService` | One instance per HTTP request. A Scoped service may use Singletons, but a Singleton must never hold a Scoped service (captive dependency). |
| **Transient** | Coming on Day 4 | A new instance every time it's requested. |
| **Options pattern** | `AiSettings` | Config binds to a typed class. `ValidateOnStart` fails fast on bad config. |
| **User-secrets** | Step 6 | Local secret store outside the repo. In production you'd use environment variables or Key Vault. |
| **Interface + thin controller** | `ISystemStatusService`, `SystemController` | The controller only handles HTTP; the service can be mocked in tests. |
| **async/await + CancellationToken** | Every method | Frees threads during I/O. The token stops work when the client disconnects. |
| **Middleware pipeline** | `Program.cs` | Exception handler → CORS → controllers. Order matters. |
| **ProblemDetails** | `AddProblemDetails` | Standard JSON error format, with no stack traces leaking to clients. |
| **Least-privilege SQL login** | `orderpilot_reader` | The AI layer physically can't write data, even if the model asks it to. |
| **React custom hook** | `useApi.ts` | Reusable data-loading logic with `useState`, `useEffect` and `useCallback`. |
| **useEffect cleanup + AbortController** | `useApi.ts` | Cancels the fetch on unmount and avoids state updates on unmounted components. |
| **Props / presentational component** | `StatusCard.tsx` | Gets everything through props and owns no data. |
| **Vite proxy** | `vite.config.ts` | `/api` forwards to .NET, so there are no CORS issues in development. |

**Next, Day 2:** the order data tools (`GetTopCustomers`, `GetUnshippedOrders`, `GetLowStockItems`…), their REST endpoints, and the first EF Core model.
