using System.ClientModel;
using System.ClientModel.Primitives;
using System.Threading.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;
using OrderPilot.Api.Ai;
using OrderPilot.Api.Data;
using OrderPilot.Api.Data.App;
using OrderPilot.Api.Data.Master;
using OrderPilot.Api.Data.Wwi;
using OrderPilot.Api.Errors;
using OrderPilot.Api.Evaluation;
using OrderPilot.Api.Infrastructure;
using OrderPilot.Api.Mcp;
using OrderPilot.Api.Options;
using OrderPilot.Api.Rag;
using OrderPilot.Api.Services;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Rag;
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
// ONE OpenAI-compatible client (SINGLETON) shared by chat and embeddings.
builder.Services.AddSingleton(sp =>
{
    var ai = sp.GetRequiredService<IOptions<AiSettings>>().Value;
    var clientOptions = new OpenAIClientOptions { Endpoint = new Uri(ai.Endpoint) };

    // Gemini 3 needs its "thought signatures" sent back during tool calling; the OpenAI
    // library drops them, so a small HTTP handler keeps them (see GeminiThoughtSignatureHandler).
    if (ai.Endpoint.Contains("generativelanguage.googleapis.com", StringComparison.OrdinalIgnoreCase))
    {
        var handler = new GeminiThoughtSignatureHandler(
            sp.GetRequiredService<IMemoryCache>(),
            sp.GetRequiredService<ILogger<GeminiThoughtSignatureHandler>>());
        clientOptions.Transport = new HttpClientPipelineTransport(new HttpClient(handler));
    }

    return new OpenAIClient(new ApiKeyCredential(ai.ApiKey), clientOptions);
});

// AddChatClient builds a PIPELINE around the raw client (like ASP.NET middleware):
//   UseFunctionInvocation -> runs the tool-calling loop automatically
//   UseLogging            -> logs every AI call (prompt/response at Trace level)
builder.Services.AddChatClient(sp =>
    {
        var ai = sp.GetRequiredService<IOptions<AiSettings>>().Value;
        return sp.GetRequiredService<OpenAIClient>().GetChatClient(ai.Model).AsIChatClient();
    })
    .UseFunctionInvocation(configure: f =>
    {
        f.MaximumIterationsPerRequest = 8;    // stop runaway tool loops (drafting an order needs ~5 rounds)
        f.AllowConcurrentInvocation = false;  // tools share one DbContext per request, which is not thread-safe
    })
    .UseLogging();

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

// Day 3: AI chat
builder.Services.AddDbContext<OrderPilotDbContext>(options => options
    .UseSqlServer(builder.Configuration.GetConnectionString("OrderPilot")));   // app login: can write the audit log
builder.Services.AddScoped<OrderTools>();                          // SCOPED: records the tools used in one request
builder.Services.AddScoped<IChatService, ChatService>();

// Day 4: RAG over policy documents
// Embeddings (Gemini's free embedding model, same OpenAI-compatible client). SINGLETON, thread-safe.
builder.Services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(sp =>
{
    var ai = sp.GetRequiredService<IOptions<AiSettings>>().Value;
    return sp.GetRequiredService<OpenAIClient>().GetEmbeddingClient(ai.EmbeddingModel).AsIEmbeddingGenerator();
});
builder.Services.AddTransient<ITextExtractor, FileTextExtractor>();   // TRANSIENT: stateless helpers
builder.Services.AddTransient<ITextChunker, TextChunker>();
builder.Services.AddScoped<IDocumentStore, DocumentStore>();           // SCOPED: per request
builder.Services.AddScoped<IDocumentService, DocumentService>();
builder.Services.AddSingleton<IEmbeddingQueue, EmbeddingQueue>();      // SINGLETON: one queue for the app
builder.Services.AddHostedService<EmbeddingWorker>();                  // background worker for the app's lifetime

// Day 5: order entry (manual screen + confirmed AI drafts)
builder.Services.AddScoped<IOrderEntryService, OrderEntryService>();

// Day 6: master data (customers, items) + reports
// A THIRD DbContext, for writing master data in WideWorldImporters. It uses the orderpilot_app login,
// which database/04_day6_master_data.sql allows to write four tables only. The connection string is the
// OrderPilot one pointed at WideWorldImporters, so there's no extra secret (override with "WwiMaster").
builder.Services.AddDbContext<WwiMasterDbContext>(options => options.UseSqlServer(
    builder.Configuration.GetConnectionString("WwiMaster")
    ?? OnDatabase(builder.Configuration.GetConnectionString("OrderPilot"), "WideWorldImporters")));
builder.Services.AddSingleton<CustomerCacheSignal>();                  // SINGLETON: one signal shared by all requests
builder.Services.AddScoped<IMasterDataService, MasterDataService>();
builder.Services.AddScoped<IReportService, ReportService>();

// Day 7: MCP server + AI audit dashboard
// OrderPilot's tools, published over the Model Context Protocol so Claude Code / Claude Desktop / VS Code
// can use them. Same services as the REST API, so the same validation and read-only boundaries apply.
builder.Services.AddSingleton<McpOrderPreviews>();      // SINGLETON: previews live 15 minutes in IMemoryCache
builder.Services.AddScoped<McpCallRunner>();             // SCOPED: audits each tool call with the request's DbContext
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddMcpServer()
    .WithHttpTransport()                                 // Streamable HTTP (stateless by default in SDK v2)
    .WithToolsFromAssembly();                            // every [McpServerToolType] class in this project

// Day 9: AI evaluation. A run asks the real AI every question in EvalCases and grades the answers.
builder.Services.AddSingleton<EvalQueue>();                 // SINGLETON: hands run IDs to the worker
builder.Services.AddHostedService<EvalWorker>();            // runs evaluations in the background
builder.Services.AddScoped<IEvalService, EvalService>();

// Rate limiting: max 10 chat requests per minute per client IP, so nobody can burn the free AI quota.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("chat", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
    // MCP clients call several tools per question, so they get a higher limit than the chat.
    options.AddPolicy("mcp", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
});

// Turns ArgumentException from services into HTTP 400 (runs before the default 500 handler)
builder.Services.AddExceptionHandler<DomainExceptionHandler>();     // Day 6: field errors -> 400, in-use -> 409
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
        // GetBaseException: EF wraps SQL errors ("see the inner exception"); show the real SQL message.
        ctx.ProblemDetails.Detail = ctx.Exception.GetBaseException().Message;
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

// Day 7: who may call /mcp. No Mcp:ApiKey -> this computer only. With a key -> "Authorization: Bearer <key>".
app.UseWhen(ctx => ctx.Request.Path.StartsWithSegments("/mcp"), mcp => mcp.Use(async (ctx, next) =>
{
    if (!McpAccess.IsAllowed(app.Configuration["Mcp:ApiKey"], ctx.Request.Headers.Authorization.ToString(), ctx.Connection.RemoteIpAddress))
    {
        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return;
    }
    await next(ctx);
}));

app.UseRateLimiter();
app.MapControllers();
app.MapMcp("/mcp").RequireRateLimiting("mcp");   // MCP endpoint: http://localhost:5080/mcp
app.MapHealthChecks("/api/health");   // returns "Healthy" when the app is up

app.Run();

// Same server and login, different database.
static string? OnDatabase(string? connectionString, string database) =>
    string.IsNullOrWhiteSpace(connectionString)
        ? connectionString
        : new SqlConnectionStringBuilder(connectionString) { InitialCatalog = database }.ConnectionString;
