using System.Diagnostics;
using Dapper;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OrderPilot.Api.Infrastructure;
using OrderPilot.Api.Options;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Models;

namespace OrderPilot.Api.Services;

// Registered as Scoped (one per HTTP request).
// It receives Singletons (connection factory, chat client, options) through the constructor.
// A Scoped service may depend on Singletons; the reverse (Singleton -> Scoped) is the
// "captive dependency" bug, and ASP.NET Core throws at startup in Development if you try it.
public sealed class SystemStatusService(
    ISqlConnectionFactory db,
    IChatClient chat,
    IOptions<AiSettings> aiOptions,
    ILogger<SystemStatusService> logger) : ISystemStatusService
{
    public async Task<DbStatus> CheckDatabaseAsync(CancellationToken ct)
    {
        const string sql = """
            SELECT
                (SELECT COUNT(*) FROM Sales.Customers)      AS Customers,
                (SELECT COUNT(*) FROM Sales.Orders)         AS Orders,
                (SELECT COUNT(*) FROM Warehouse.StockItems) AS StockItems,
                (SELECT MAX(OrderDate) FROM Sales.Orders)   AS LatestOrderDate,
                CAST(CASE WHEN IS_ROLEMEMBER('db_datawriter') = 0
                           AND IS_ROLEMEMBER('db_owner') = 0 THEN 1 ELSE 0 END AS bit) AS ReadOnlyLogin;
            """;

        await using var wwi = db.CreateWwiReadOnly();
        var status = await wwi.QuerySingleAsync<DbStatus>(new CommandDefinition(sql, cancellationToken: ct));

        await using var app = db.CreateApp();
        var tableCount = await app.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM sys.tables WHERE SCHEMA_NAME(schema_id) IN ('ai', 'app');",
            cancellationToken: ct));
        status.OrderPilotDbReady = tableCount >= 5;

        return status;
    }

    public async Task<AiStatus> CheckAiAsync(CancellationToken ct)
    {
        var ai = aiOptions.Value;
        var stopwatch = Stopwatch.StartNew();

        var response = await chat.GetResponseAsync(
            "Reply with exactly this sentence and nothing else: OrderPilot is connected.",
            cancellationToken: ct);

        stopwatch.Stop();
        logger.LogInformation("AI check {Provider}/{Model} took {ElapsedMs} ms",
            ai.Provider, ai.Model, stopwatch.ElapsedMilliseconds);

        return new AiStatus(ai.Provider, ai.Model, response.Text.Trim(),
            stopwatch.ElapsedMilliseconds, response.Usage?.TotalTokenCount);
    }
}
