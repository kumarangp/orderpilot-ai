using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace OrderPilot.Api.Errors;

// IExceptionHandler (ASP.NET Core 8+): turns validation exceptions into HTTP 400 ProblemDetails
// instead of a generic 500. Services just throw ArgumentException; this decides the HTTP status.
// Anything not handled here falls through to the default handler (500).
public sealed class BadRequestExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is not ArgumentException argEx) return false;

        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid request",
                // ArgumentOutOfRangeException appends "Actual value was ..." - keep only the first line.
                Detail = argEx.Message.Split('\n')[0].Trim(),
            },
        });
    }
}
