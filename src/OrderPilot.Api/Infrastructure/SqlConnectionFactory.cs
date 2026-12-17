using Microsoft.Data.SqlClient;

namespace OrderPilot.Api.Infrastructure;

public interface ISqlConnectionFactory
{
    SqlConnection CreateWwiReadOnly();   // orderpilot_reader -> WideWorldImporters (AI tools)
    SqlConnection CreateApp();           // orderpilot_app    -> OrderPilot (audit log, documents, orders)
}

// Registered as a Singleton: it only holds two connection strings, has no per-request state,
// and is safe to share. Each call returns a NEW connection; ADO.NET pools the real connections.
public sealed class SqlConnectionFactory(IConfiguration config) : ISqlConnectionFactory
{
    private readonly string _wwiReadOnly = config.GetConnectionString("WwiReadOnly")
        ?? throw new InvalidOperationException("Missing ConnectionStrings:WwiReadOnly (set it with dotnet user-secrets).");

    private readonly string _app = config.GetConnectionString("OrderPilot")
        ?? throw new InvalidOperationException("Missing ConnectionStrings:OrderPilot (set it with dotnet user-secrets).");

    public SqlConnection CreateWwiReadOnly() => new(_wwiReadOnly);
    public SqlConnection CreateApp() => new(_app);
}
