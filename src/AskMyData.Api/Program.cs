using AskMyData.Api.Data;
using AskMyData.Api.Exceptions;
using AskMyData.Api.Infrastructure;
using AskMyData.Api.Infrastructure.Providers;
using AskMyData.Api.Services;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// 1. Register both concrete HTTP clients
builder.Services.AddHttpClient<GeminiLlmClient>();
builder.Services.AddHttpClient<OpenRouterLlmClient>(); // <-- Added OpenRouter client

// 2. Register the FallbackLlmClient chain (tries Gemini first, falls back to OpenRouter)
builder.Services.AddScoped<ILlmClient>(provider =>
{
    var gemini = provider.GetRequiredService<GeminiLlmClient>();
    var openRouter = provider.GetRequiredService<OpenRouterLlmClient>(); // <-- Resolved from DI
    var logger = provider.GetRequiredService<ILogger<FallbackLlmClient>>();

    // Order matters: Gemini will be tried first. If it throws an exception (like 429 Rate Limit), 
    // it automatically falls back to OpenRouter!
    return new FallbackLlmClient(new ILlmClient[] { gemini, openRouter }, logger);
});

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Postgres")));

builder.Services.AddScoped<JobApplicationService>();
builder.Services.AddScoped<JobMatchingService>();
builder.Services.AddScoped<IVectorStore, QdrantVectorStore>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();
app.UseCors("AllowFrontend");

app.UseExceptionHandler(errApp =>
{
    errApp.Run(async context =>
    {
        var feature = context.Features.Get<IExceptionHandlerFeature>();
        var ex = feature?.Error;

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = ex is LlmExtractionException or InvalidOperationException
            ? StatusCodes.Status400BadRequest
            : StatusCodes.Status500InternalServerError;

        await context.Response.WriteAsJsonAsync(new { error = ex?.Message ?? "An unexpected error occurred." });
    });
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.MapControllers();

app.Run();