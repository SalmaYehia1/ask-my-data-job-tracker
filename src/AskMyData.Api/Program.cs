using AskMyData.Api.Data;
using AskMyData.Api.Infrastructure;
using AskMyData.Api.Infrastructure.Providers;
using AskMyData.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Register the concrete Gemini client
builder.Services.AddHttpClient<GeminiLlmClient>();

// Register the FallbackLlmClient as the implementation of ILlmClient
builder.Services.AddScoped<ILlmClient>(provider =>
{
    var gemini = provider.GetRequiredService<GeminiLlmClient>();
    // Future providers can be resolved and added here easily:
    // var groq = provider.GetRequiredService<GroqLlmClient>();
    
    return new FallbackLlmClient(new ILlmClient[] { gemini });
});

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Postgres")));

// Register the missing services for DB & Vector store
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
// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.MapControllers();

app.Run();