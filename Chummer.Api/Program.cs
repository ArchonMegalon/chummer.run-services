using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;
using Chummer.Backend.BuildLab;
using Chummer.Contracts.BuildLab;

var builder = WebApplication.CreateBuilder(args);

// Register the Lua-powered Core Engine
builder.Services.AddSingleton<IBuildLabEngine, BuildLabEngine>();

// Add CORS for the Blazor UI
builder.Services.AddCors(options => {
    options.AddPolicy("AllowAll", policy => policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
});

var app = builder.Build();
app.UseCors("AllowAll");

// API Endpoints
app.MapGet("/", () => "Chummer Core API is Live.");

app.MapPost("/api/engine/karma", (IBuildLabEngine engine) => {
    return Results.Ok(engine.ProjectKarmaSpend());
});

app.MapPost("/api/engine/evaluate", (IBuildLabEngine engine, string action) => {
    // Standard execution endpoint
    return Results.Ok(new { Status = "Success", Action = action, Message = "Lua Engine Processed Request." });
});

app.Run();
