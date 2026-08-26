using AskMyData.Api.DTOs;

namespace AskMyData.Api.Infrastructure;

public interface ILlmClient
{
    Task<ExtractedJobApplicationDto> ExtractJobApplicationAsync(string rawText);

    // isQuery=true uses RETRIEVAL_QUERY (for user prompts), false uses RETRIEVAL_DOCUMENT (for saved jobs)
    Task<float[]> GetEmbeddingAsync(string text, bool isQuery = false);

    // For free-form chat tasks (spelling cleanup, final RAG answer) — no forced JSON schema
    Task<string> CompleteAsync(string systemPrompt, string userPrompt);
}
