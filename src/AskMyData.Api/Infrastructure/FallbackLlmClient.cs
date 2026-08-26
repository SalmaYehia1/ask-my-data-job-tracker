using AskMyData.Api.DTOs;
using AskMyData.Api.Exceptions;

namespace AskMyData.Api.Infrastructure;

public class FallbackLlmClient : ILlmClient
{
    private readonly IEnumerable<ILlmClient> _providers;
    private readonly ILogger<FallbackLlmClient>? _logger;

    public FallbackLlmClient(IEnumerable<ILlmClient> providers, ILogger<FallbackLlmClient>? logger = null)
    {
        _providers = providers;
        _logger = logger;
    }

    public async Task<ExtractedJobApplicationDto> ExtractJobApplicationAsync(string rawText)
    {
        foreach (var provider in _providers)
        {
            var modelName = provider.GetType().Name;
            try
            {
                var result = await provider.ExtractJobApplicationAsync(rawText);
                result.UsedAiModel = modelName;
                return result;
            }
            catch (Exception ex) when (ex.Message.Contains("429") || ex.Message.Contains("Resource Exhausted") || ex.Message.Contains("402"))
            {
                continue;
            }
        }
        throw new LlmExtractionException("All LLM providers failed due to quota exhaustion.");
    }

    public async Task<float[]> GetEmbeddingAsync(string text, bool isQuery = false)
    {
        foreach (var provider in _providers)
        {
            try
            {
                return await provider.GetEmbeddingAsync(text, isQuery);
            }
            catch (Exception)
            {
                continue;
            }
        }
        throw new LlmExtractionException("All embedding providers failed.");
    }

    public async Task<string> CompleteAsync(string systemPrompt, string userPrompt)
    {
        foreach (var provider in _providers)
        {
            var modelName = provider.GetType().Name;
            try
            {
                return await provider.CompleteAsync(systemPrompt, userPrompt);
            }
            catch (Exception ex) when (ex.Message.Contains("429") || ex.Message.Contains("Resource Exhausted") || ex.Message.Contains("402"))
            {
                continue;
            }
        }
        return "AI analysis unavailable due to rate limits, but your matching records are shown below.";
    }
}
