using Qdrant.Client;
using Qdrant.Client.Grpc;

namespace AskMyData.Api.Infrastructure;

public class QdrantVectorStore : IVectorStore
{
    private readonly QdrantClient _client;
    private const string CollectionName = "jobapplications";

    public QdrantVectorStore(IConfiguration configuration)
    {
        // Use port 6344 for gRPC communication with the Docker container
        _client = new QdrantClient("localhost", 6344);
    }

    public async Task UpsertAsync(Guid id, float[] vector, Dictionary<string, object> payload)
    {
        // 1. Ensure collection exists before upserting
        var collections = await _client.ListCollectionsAsync();
        if (!collections.Contains(CollectionName))
        {
            await _client.CreateCollectionAsync(
                collectionName: CollectionName,
                vectorsConfig: new VectorParams
                {
                    Size = 1536,
                    Distance = Distance.Cosine
                }
            );
        }

        // 2. Map dictionary payload to Qdrant Map schema
        var qdrantPayload = new Dictionary<string, Value>();
        foreach (var kvp in payload)
        {
            if (kvp.Value is string s)
            {
                qdrantPayload[kvp.Key] = s;
            }
        }

        // 3. Upsert the point
        await _client.UpsertAsync(
            collectionName: CollectionName,
            points: new List<PointStruct>
            {
                new PointStruct
                {
                    Id = id,
                    Vectors = vector,
                    Payload = { qdrantPayload }
                }
            }
        );
    }

    public async Task DeleteAsync(Guid id)
    {
        await _client.DeleteAsync(
            collectionName: CollectionName,
            ids: new List<Guid> { id }
        );
    }
}
