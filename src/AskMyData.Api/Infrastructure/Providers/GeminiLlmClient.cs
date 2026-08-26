using System.Net.Http.Json;
using System.Text.Json;
using AskMyData.Api.DTOs;
using AskMyData.Api.Exceptions;

namespace AskMyData.Api.Infrastructure;

public class GeminiLlmClient : ILlmClient
{
    private readonly HttpClient _http;
    private readonly string _apiKey;
    private readonly string _generateModel;
    private const string EmbeddingModel = "gemini-embedding-001";
    private const int EmbeddingDimensions = 1536; // must match QdrantVectorStore.VectorSize

    public GeminiLlmClient(HttpClient http, IConfiguration config)
    {
        _http = http;
        _apiKey = config["LlmApi:Key"] ?? throw new InvalidOperationException("LlmApi:Key is not configured");
        _generateModel = config["LlmApi:GenerateModel"] ?? throw new InvalidOperationException("LlmApi:GenerateModel is not configured");
    }

    public async Task<ExtractedJobApplicationDto> ExtractJobApplicationAsync(string rawText)
    {
        const string systemPrompt = """
            You extract job posting details from raw, messy web page text.
            The input may contain navigation menus, footers, cookie notices, and other page clutter — ignore all of that entirely.
            Return ONLY a JSON object with exactly these fields:
            {
              "company": string or null,
              "roleTitle": string or null,
              "salaryRange": string or null,
              "description": string or null,
              "postingUrl": string or null,
              "keywords": array of short strings (skills, requirements, technologies mentioned)
            }
            If a field is not mentioned anywhere in the actual posting, use null (or an empty array for keywords). Never invent information that is not present in the text.
            """;

        var request = new
        {
            systemInstruction = new { parts = new[] { new { text = systemPrompt } } },
            contents = new[] { new { parts = new[] { new { text = rawText } } } },
            generationConfig = new { responseMimeType = "application/json", temperature = 0 }
        };

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{_generateModel}:generateContent?key={_apiKey}";
        var raw = await PostAsync(url, request);

        try
        {
            using var doc = JsonDocument.Parse(raw);
            var content = doc.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString();

            var extracted = JsonSerializer.Deserialize<ExtractedJobApplicationDto>(
                content!, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (extracted is null || string.IsNullOrWhiteSpace(extracted.RoleTitle))
                throw new LlmExtractionException("LLM output was missing a required field (roleTitle).");

            return extracted;
        }
        catch (JsonException ex)
        {
            throw new LlmExtractionException("LLM did not return valid JSON.", ex);
        }
    }

    public async Task<string> CompleteAsync(string systemPrompt, string userPrompt)
    {
        var request = new
        {
            systemInstruction = new { parts = new[] { new { text = systemPrompt } } },
            contents = new[] { new { parts = new[] { new { text = userPrompt } } } },
            generationConfig = new { temperature = 0.3 }
        };

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{_generateModel}:generateContent?key={_apiKey}";
        var raw = await PostAsync(url, request);

        try
        {
            using var doc = JsonDocument.Parse(raw);
            return doc.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString() ?? string.Empty;
        }
        catch (JsonException ex)
        {
            throw new LlmExtractionException("LLM did not return a valid text response.", ex);
        }
    }

    public async Task<float[]> GetEmbeddingAsync(string text, bool isQuery = false)
    {
        var request = new
        {
            content = new { parts = new[] { new { text } } },
            taskType = isQuery ? "RETRIEVAL_QUERY" : "RETRIEVAL_DOCUMENT",
            outputDimensionality = EmbeddingDimensions
        };

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{EmbeddingModel}:embedContent?key={_apiKey}";
        var raw = await PostAsync(url, request);

        try
        {
            using var doc = JsonDocument.Parse(raw);
            return doc.RootElement
                .GetProperty("embedding")
                .GetProperty("values")
                .EnumerateArray()
                .Select(v => v.GetSingle())
                .ToArray();
        }
        catch (JsonException ex)
        {
            throw new LlmExtractionException("LLM did not return a valid embedding.", ex);
        }
    }

    private async Task<string> PostAsync(string url, object body)
    {
        HttpResponseMessage response;
        try
        {
            response = await _http.PostAsJsonAsync(url, body);
        }
        catch (HttpRequestException ex)
        {
            throw new LlmExtractionException("Could not reach the LLM provider.", ex);
        }

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync();
            throw new LlmExtractionException($"LLM provider returned {(int)response.StatusCode}: {errorBody}");
        }

        return await response.Content.ReadAsStringAsync();
    }
}
