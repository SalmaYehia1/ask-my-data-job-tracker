using Qdrant.Client;
using Qdrant.Client.Grpc;

namespace AskMyData.Api.Infrastructure;

public class QdrantVectorStore : IVectorStore
{
    private readonly QdrantClient _client;
    private const string CollectionName = "jobapplications";
    private const int VectorSize = 1536; // must match GeminiLlmClient.EmbeddingDimensions

    public QdrantVectorStore(IConfiguration configuration)
    {
        // Use port 6344 for gRPC communication with the Docker container
        _client = new QdrantClient("localhost", 6344);
    }

    public async Task UpsertAsync(Guid id, float[] vector, Dictionary<string, object> payload)
    {
        await EnsureCollectionAsync();

        var qdrantPayload = new Dictionary<string, Value>();
        foreach (var kvp in payload)
        {
            if (kvp.Value is string s)
            {
                qdrantPayload[kvp.Key] = s;
            }
        }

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

    public async Task<IReadOnlyList<(Guid Id, float Score)>> SearchAsync(float[] queryVector, int limit)
    {
        await EnsureCollectionAsync();

        var searchResults = await _client.QueryAsync(
            collectionName: CollectionName,
            query: queryVector,
            limit: (ulong)limit
        );

        var matches = new List<(Guid Id, float Score)>();
        foreach (var hit in searchResults)
        {
            // hit.Id is a protobuf oneof — .ToString() gives a debug-formatted string, not a bare UUID.
            // Read .Uuid directly (falls back to .ToString() if this point ever used a numeric ID instead).
            var idValue = !string.IsNullOrEmpty(hit.Id.Uuid) ? hit.Id.Uuid : hit.Id.ToString();
            if (Guid.TryParse(idValue, out var parsedGuid))
            {
                matches.Add((parsedGuid, hit.Score));
            }
        }

        return matches;
    }

    public async Task DeleteAsync(Guid id)
    {
        await _client.DeleteAsync(
            collectionName: CollectionName,
            ids: new[] { (PointId)id }
        );
    }

    private async Task EnsureCollectionAsync()
    {
        var collections = await _client.ListCollectionsAsync();
        if (!collections.Contains(CollectionName))
        {
            await _client.CreateCollectionAsync(
                collectionName: CollectionName,
                vectorsConfig: new VectorParams
                {
                    Size = VectorSize,
                    Distance = Distance.Cosine
                }
            );
        }
    }
}
