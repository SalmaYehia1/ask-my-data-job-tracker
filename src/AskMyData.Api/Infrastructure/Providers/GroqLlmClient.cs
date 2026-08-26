using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AskMyData.Api.DTOs;
using AskMyData.Api.Exceptions;

namespace AskMyData.Api.Infrastructure.Providers;

public class GroqLlmClient : ILlmClient
{
    private readonly HttpClient _http;
    private readonly string _apiKey;
    private readonly string _modelName;

    public GroqLlmClient(HttpClient http, IConfiguration config)
    {
        _http = http;
        _apiKey = config["GroqApi:Key"] ?? string.Empty;
        _modelName = config["GroqApi:Model"] ?? "llama-3.3-70b-versatile";
    }

    public async Task<ExtractedJobApplicationDto> ExtractJobApplicationAsync(string rawText)
    {
        const string systemPrompt = "Extract job details into JSON format with keys: company, roleTitle, salaryRange, description, postingUrl, keywords (array of strings).";
        var completion = await CompleteAsync(systemPrompt, rawText);

        try
        {
            var extracted = JsonSerializer.Deserialize<ExtractedJobApplicationDto>(
                completion, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (extracted is null || string.IsNullOrWhiteSpace(extracted.RoleTitle))
                throw new LlmExtractionException("Groq output was missing roleTitle.");

            return extracted;
        }
        catch (JsonException ex)
        {
            throw new LlmExtractionException("Groq did not return valid JSON.", ex);
        }
    }

    public async Task<string> CompleteAsync(string systemPrompt, string userPrompt)
    {
        if (string.IsNullOrEmpty(_apiKey))
            throw new LlmExtractionException("Groq API key is not configured.");

        var requestBody = new
        {
            model = _modelName,
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt }
            }
        };

        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        var response = await _http.PostAsJsonAsync("https://api.groq.com/openai/v1/chat/completions", requestBody);

        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync();
            throw new LlmExtractionException($"Groq returned {(int)response.StatusCode}: {errorContent}");
        }

        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString() ?? string.Empty;
    }

    public Task<float[]> GetEmbeddingAsync(string text, bool isQuery = false)
    {
        throw new NotImplementedException("Embeddings are handled by the primary provider.");
    }
}