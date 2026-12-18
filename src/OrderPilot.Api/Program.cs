using System.ClientModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;
using OrderPilot.Api.Data;
using OrderPilot.Api.Data.Wwi;
using OrderPilot.Api.Errors;
using OrderPilot.Api.Infrastructure;
using OrderPilot.Api.Options;
using OrderPilot.Api.Services;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Time;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// ---------- Options pattern: typed + validated settings ----------
builder.Services.AddOptions<AiSettings>()
    .BindConfiguration(AiSettings.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

// ---------- Dependency injection ----------
// SINGLETON: one instance for the whole app. Use for thread-safe, expensive or stateless things.
builder.Services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();

// The AI client is a Singleton too. Gemini (and Groq) expose an OpenAI-compatible API,
// so one OpenAI client + Microsoft.Extensions.AI's IChatClient works for both.
// Switching provider = changing Endpoint/Model/ApiKey in config. No code change.
builder.Services.AddSingleton<IChatClient>(sp =>
{
    var ai = sp.GetRequiredService<IOptions<AiSettings>>().Value;
    var openAi = new OpenAIClient(
        new ApiKeyCredential(ai.ApiKey),
        new OpenAIClientOptions { Endpoint = new Uri(ai.Endpoint) });

    return openAi.GetChatClient(ai.Model).AsIChatClient();
});

// SCOPED: one instance per HTTP request. Use for anything holding per-request state
// (DbContext, unit of work, services that use them).
builder.Services.AddScoped<ISystemStatusService, SystemStatusService>();

// Day 2: order tools
// EF Core DbContext for WideWorldImporters. AddDbContext registers it as SCOPED (one per request).
// NoTracking: we only read, so EF skips change tracking (faster, less memory).
builder.Services.AddDbContext<WwiDbContext>(options => options
    .UseSqlServer(builder.Configuration.GetConnectionString("WwiReadOnly"))
    .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));

builder.Services.AddScoped<IOrderRepository, OrderRepository>();      // SCOPED: per request, uses WwiDbContext (read-only login)
builder.Services.AddScoped<IOrderQueryService, OrderQueryService>();  // SCOPED: validation + caching, used by API and AI
builder.Services.AddTransient<IPeriodParser, PeriodParser>();          // TRANSIENT: stateless, new instance every time
builder.Services.AddMemoryCache();                                     // IMemoryCache is a SINGLETON shared by all requests

// Turns ArgumentException from services into HTTP 400 (runs before the default 500 handler)
builder.Services.AddExceptionHandler<BadRequestExceptionHandler>();

builder.Services.AddControllers();
builder.Services.AddHealthChecks();   // liveness probe for Docker / cloud hosts
builder.Services.AddOpenApi();          // generates /openapi/v1.json
// Consistent JSON errors (RFC 7807). In Development we also return the real exception
// message so the React page shows WHY something failed; in Production the message stays generic.
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ctx =>
{
    if (ctx.HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment()
        && ctx.Exception is not null
        && ctx.ProblemDetails.Status >= 500)
    {
        ctx.ProblemDetails.Detail = ctx.Exception.Message;
    }
});

builder.Services.AddCors(options => options.AddPolicy("web", policy => policy
    .WithOrigins(builder.Configuration["Web:Origin"] ?? "http://localhost:5173")
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

// ---------- Middleware pipeline (order matters) ----------
app.UseExceptionHandler();              // unhandled exceptions -> ProblemDetails JSON, no stack traces leak
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();        // API test UI at /scalar
}
app.UseCors("web");
app.MapControllers();
app.MapHealthChecks("/api/health");   // returns "Healthy" when the app is up

app.Run();
