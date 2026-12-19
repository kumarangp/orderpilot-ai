using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using OrderPilot.Core.Errors;

namespace OrderPilot.Api.Errors;

// Day 6: turns the services' domain exceptions into HTTP responses.
//   ValidationFailedException -> 400 with { errors: { field: [message] } }, the shape ASP.NET Core uses
//                                for model validation, so React shows each message under its input.
//   ConflictException         -> 409 Conflict (valid request, but current data forbids it).
public sealed class DomainExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        ProblemDetails? problem = exception switch
        {
            ValidationFailedException v => new ValidationProblemDetails(
                v.Errors.ToDictionary(e => e.Key, e => new[] { e.Value }))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Please correct the highlighted fields.",
            },
            ConflictException c => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Not allowed",
                Detail = c.Message,
            },
            _ => null,
        };
        if (problem is null) return false;

        context.Response.StatusCode = problem.Status!.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = problem,
        });
    }
}
