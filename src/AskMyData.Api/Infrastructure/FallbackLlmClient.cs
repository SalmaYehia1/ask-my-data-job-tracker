using AskMyData.Api.DTOs;
using AskMyData.Api.Exceptions;

namespace AskMyData.Api.Infrastructure;

public class FallbackLlmClient : ILlmClient
{
    private readonly IEnumerable<ILlmClient> _providers;

    public FallbackLlmClient(IEnumerable<ILlmClient> providers)
    {
        _providers = providers;
    }

    public async Task<ExtractedJobApplicationDto> ExtractJobApplicationAsync(string rawText)
    {
        foreach (var provider in _providers)
        {
            try
            {
                return await provider.ExtractJobApplicationAsync(rawText);
            }
            catch (LlmExtractionException ex) when (ex.Message.Contains("429") || ex.Message.Contains("Resource Exhausted"))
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
            try
            {
                return await provider.CompleteAsync(systemPrompt, userPrompt);
            }
            catch (LlmExtractionException ex) when (ex.Message.Contains("429") || ex.Message.Contains("Resource Exhausted"))
            {
                continue;
            }
        }
        return "AI analysis unavailable due to rate limits, but your matching records are shown below.";
    }
}