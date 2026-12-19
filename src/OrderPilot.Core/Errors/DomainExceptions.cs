namespace OrderPilot.Core.Errors;

// Thrown by services, turned into HTTP responses by exception handlers in the API.
// Services stay free of HTTP concepts; the API decides the status code.

/// <summary>One or more fields are invalid -> HTTP 400 with an error per field.</summary>
public sealed class ValidationFailedException(IReadOnlyDictionary<string, string> errors)
    : Exception("One or more fields are invalid.")
{
    public IReadOnlyDictionary<string, string> Errors { get; } = errors;
}

/// <summary>The request is valid but clashes with current data (e.g. delete a customer that has orders) -> HTTP 409.</summary>
public sealed class ConflictException(string message) : Exception(message);
