namespace AskMyData.Api.Infrastructure;

public interface IVectorStore
{
    Task UpsertAsync(Guid id, float[] vector, Dictionary<string, object> payload);
    Task DeleteAsync(Guid id);

    // Returns matches with their similarity score, best match first.
    // Cosine similarity ranges roughly -1 (opposite) to 1 (identical); callers decide the cutoff.
    Task<IReadOnlyList<(Guid Id, float Score)>> SearchAsync(float[] queryVector, int limit);
}
