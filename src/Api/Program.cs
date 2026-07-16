using Api.Endpoints;
using Application;
using Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// RFC-7807 ProblemDetails for every error path, including the exception handler's
// 500 — no stack traces or internals leak to the client (SEC-007).
builder.Services.AddProblemDetails();

// Infrastructure adapters behind their ports + fail-fast on a missing PAT (SEC-002),
// and the Application use case (direct handler DI, no MediatR — ADR-0010).
builder.Services.AddCharacterSheetInfrastructure(builder.Configuration);
builder.Services.AddScoped<GenerateCharacterSheetHandler>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    // Full diagnostics are Development-only; production never sees them (SEC-007).
    app.UseDeveloperExceptionPage();
}
else
{
    // Any unhandled fault becomes a generic ProblemDetails 500 with no leak (SEC-007).
    app.UseExceptionHandler();
}

app.MapCharacterEndpoints();

app.Run();

// Exposed so the integration tests can host the real composition root
// (WebApplicationFactory<Program>). It carries no behaviour of its own.
public partial class Program;
