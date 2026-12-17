using System.Text.Json;

class VectorIndex(HttpClient http, AzureSettings settings)
{
    const string Version = "2025-09-01";

    public async Task EnsureCreated(int dimensions, CancellationToken token)
    {
        using var lookup = await Send(HttpMethod.Get, "", null, token);
        if (lookup.StatusCode != System.Net.HttpStatusCode.NotFound)
        {
            lookup.EnsureSuccessStatusCode();
            return;
        }

        var schema = new
        {
            name = settings.IndexName,
            fields = new object[]
            {
                new { name = "id", type = "Edm.String", key = true },
                new { name = "revision", type = "Edm.String", filterable = true },
                new { name = "content", type = "Edm.String", searchable = true },
                new { name = "vector", type = "Collection(Edm.Single)", searchable = true,
                    dimensions, vectorSearchProfile = "similarity" }
            },
            vectorSearch = new
            {
                algorithms = new[] { new { name = "nearest", kind = "hnsw" } },
                profiles = new[] { new { name = "similarity", algorithm = "nearest" } }
            }
        };
        using var created = await Send(HttpMethod.Put, "", schema, token);
        created.EnsureSuccessStatusCode();
    }

    public async Task Upload(string revision, int offset, string[] chunks, float[][] vectors, CancellationToken token)
    {
        var value = chunks.Select((content, i) => new Dictionary<string, object>
        {
            ["@search.action"] = "upload", ["id"] = $"{revision}-{offset + i}",
            ["revision"] = revision, ["content"] = content, ["vector"] = vectors[i]
        });
        var results = await Documents("index", new { value }, token);
        if (results.Length != chunks.Length || results.Any(r => !r.GetProperty("status").GetBoolean()))
            throw new InvalidDataException("Some document chunks could not be indexed.");
    }

    public async Task<string[]> Search(string revision, float[] vector, CancellationToken token)
    {
        var results = await Documents("search", new
        {
            filter = $"revision eq '{revision}'",
            vectorFilterMode = "preFilter",
            vectorQueries = new[] { new { kind = "vector", vector, fields = "vector", k = 5 } },
            select = "content",
            top = 5
        }, token);
        return results.Select(r => r.GetProperty("content").GetString()!).ToArray();
    }

    async Task<JsonElement[]> Documents(string action, object body, CancellationToken token)
    {
        using var response = await Send(HttpMethod.Post, $"/docs/{action}", body, token);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<SearchResults>(token);
        return result?.Value ?? throw new InvalidDataException("Empty search response.");
    }

    async Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body, CancellationToken token)
    {
        var root = settings.SearchEndpoint.TrimEnd('/');
        var url = $"{root}/indexes/{settings.IndexName}{path}?api-version={Version}";
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Add("api-key", settings.SearchAdminKey);
        if (body != null) request.Content = JsonContent.Create(body);
        return await http.SendAsync(request, token);
    }

    record SearchResults(JsonElement[] Value);
}
