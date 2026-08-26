namespace AskMyData.Api.Infrastructure;

public interface IVectorStore
{
    Task UpsertAsync(Guid id, float[] vector, Dictionary<string, object> payload);
    Task DeleteAsync(Guid id);
}
