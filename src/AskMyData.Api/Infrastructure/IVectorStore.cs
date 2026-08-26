namespace AskMyData.Api.Infrastructure;

public interface IVectorStore
{
    Task UpsertAsync(Guid id, float[] vector, Dictionary<string, object> payload);
    Task DeleteAsync(Guid id);

    // Returns matching JobApplication IDs, best match first (Qdrant already ranks by similarity)
    Task<IReadOnlyList<Guid>> SearchAsync(float[] queryVector, int limit);
}
