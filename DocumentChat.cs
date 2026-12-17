using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

class DocumentChat(HttpClient http, AzureSettings settings, AzureAI ai, VectorIndex index)
{
    readonly SemaphoreSlim indexing = new(1);
    EntityTagHeaderValue? etag;
    string revision = "";

    public async Task<string> Answer(Message[] history, CancellationToken token)
    {
        var current = await EnsureIndexed(token);
        var query = await ai.Embed([history[^1].Content], token);
        var passages = await index.Search(current, query[0], token);
        if (passages.Length == 0)
            return "No passages are searchable yet. Please try again in a few seconds.";
        return await ai.Answer(history, passages, token);
    }

    async Task<string> EnsureIndexed(CancellationToken token)
    {
        await indexing.WaitAsync(token);
        try
        {
            var blob = new Uri(settings.BlobSasUrl);
            using var request = new HttpRequestMessage(HttpMethod.Get, blob);
            if (etag != null) request.Headers.IfNoneMatch.Add(etag);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            if (response.StatusCode == HttpStatusCode.NotModified && etag != null) return revision;
            response.EnsureSuccessStatusCode();

            var tag = response.Headers.ETag ?? throw new InvalidDataException("Missing blob ETag.");
            var identity = $"{blob.GetLeftPart(UriPartial.Path)}|{tag}|{settings.OpenAIEndpoint}|{settings.EmbeddingDeployment}";
            var next = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));

            const int maxBytes = 2 * 1024 * 1024;
            if (response.Content.Headers.ContentLength is not long size || size > maxBytes)
                throw new InvalidDataException("Use a UTF-8 text or Markdown blob up to 2 MiB.");
            var bytes = await response.Content.ReadAsByteArrayAsync(token);
            var text = new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF');
            int count = 0;
            foreach (var batch in Chunker.Split(text).Chunk(16))
            {
                var vectors = await ai.Embed(batch, token);
                if (count == 0) await index.EnsureCreated(vectors[0].Length, token);
                await index.Upload(next, count, batch, vectors, token);
                count += batch.Length;
            }
            if (count == 0) throw new InvalidDataException("The file has no searchable text.");

            // Only publish a revision after every batch was accepted.
            etag = tag;
            revision = next;
            return revision;
        }
        finally { indexing.Release(); }
    }
}
