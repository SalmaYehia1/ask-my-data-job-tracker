using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AskMyData.Api.DTOs;
using AskMyData.Api.Exceptions;

namespace AskMyData.Api.Infrastructure.Providers;

public class OpenRouterLlmClient : ILlmClient
{
    private readonly HttpClient _http;
    private readonly string _apiKey;
    private readonly string _modelName;

    public OpenRouterLlmClient(HttpClient http, IConfiguration config)
    {
        _http = http;
        // Read configuration specific to OpenRouter or fallback to free models
        _apiKey = config["OpenRouterApi:Key"] ?? string.Empty;
        _modelName = config["OpenRouterApi:Model"] ?? "openrouter/free";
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
                throw new LlmExtractionException("OpenRouter output was missing roleTitle.");

            return extracted;
        }
        catch (JsonException ex)
        {
            throw new LlmExtractionException("OpenRouter did not return valid JSON.", ex);
        }
    }

    public async Task<string> CompleteAsync(string systemPrompt, string userPrompt)
    {
        if (string.IsNullOrEmpty(_apiKey))
            throw new LlmExtractionException("OpenRouter API key is not configured.");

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
        var response = await _http.PostAsJsonAsync("https://openrouter.ai/api/v1/chat/completions", requestBody);

        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync();
            throw new LlmExtractionException($"OpenRouter returned {(int)response.StatusCode}: {errorContent}");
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
        // If OpenRouter doesn't handle your embeddings, you can throw or let the fallback handle it
        throw new NotImplementedException("Embeddings handled by primary provider.");
    }
}