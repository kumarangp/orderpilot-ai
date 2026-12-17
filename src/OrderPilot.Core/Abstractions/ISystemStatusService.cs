using OrderPilot.Core.Models;

namespace OrderPilot.Core.Abstractions;

// The controller depends on this interface, not on the class that implements it.
// That keeps the controller thin and lets unit tests pass in a fake (Moq).
public interface ISystemStatusService
{
    Task<DbStatus> CheckDatabaseAsync(CancellationToken ct);
    Task<AiStatus> CheckAiAsync(CancellationToken ct);
}
