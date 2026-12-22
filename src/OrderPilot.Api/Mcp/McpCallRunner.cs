using System.Diagnostics;
using System.Text.Json;
using ModelContextProtocol;
using OrderPilot.Api.Data.App;

namespace OrderPilot.Api.Mcp;

// SCOPED. Wraps every MCP tool call:
//   1. runs it and times it,
//   2. turns validation errors into an McpException, whose message the client's model can read and fix,
//   3. writes one row to ai.AuditLog (Provider = "MCP"), so MCP use shows on the AI audit dashboard.
public sealed class McpCallRunner(OrderPilotDbContext appDb, ILogger<McpCallRunner> logger)
{
    public const string Provider = "MCP";

    public async Task<object> Run(string tool, object args, Func<Task<object>> action)
    {
        var stopwatch = Stopwatch.StartNew();
        string? error = null;
        try
        {
            return await action();
        }
        catch (ArgumentException ex)
        {
            error = ex.Message.Split('\n')[0].Trim();
            throw new McpException(error);
        }
        catch (Exception ex) when (ex is not McpException and not OperationCanceledException)
        {
            error = ex.GetBaseException().Message;
            logger.LogError(ex, "MCP tool {Tool} failed", tool);
            throw new McpException($"{tool} failed. Check the OrderPilot API log.");
        }
        finally
        {
            await AuditAsync(tool, args, stopwatch.ElapsedMilliseconds, error);
        }
    }

    private async Task AuditAsync(string tool, object args, long ms, string? error)
    {
        try
        {
            var question = $"{tool} {JsonSerializer.Serialize(args)}";
            appDb.AuditLog.Add(new AuditLogEntry
            {
                Question = question.Length > 2000 ? question[..2000] : question,
                ToolsUsed = tool,
                Provider = Provider,
                Model = "external MCP client",     // the client's own model; OrderPilot spends no AI tokens here
                DurationMs = (int)ms,
                Succeeded = error is null,
                ErrorMessage = error is { Length: > 2000 } ? error[..2000] : error,
            });
            await appDb.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not write MCP audit row");   // auditing never breaks the tool call
        }
    }
}
