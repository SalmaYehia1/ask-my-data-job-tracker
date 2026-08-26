using AskMyData.Api.DTOs;

namespace AskMyData.Api.Infrastructure;

public interface ILlmClient
{
    Task<ExtractedJobApplicationDto> ExtractJobApplicationAsync(string rawText);
    Task<float[]> GetEmbeddingAsync(string text);
}