using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

var chunks = Chunker.Split("# Guide\n## Start\nHello\n\nWorld\n## End\nDone").ToArray();
if (chunks.Length != 2 || !chunks[0].StartsWith("Guide / Start") || !chunks[1].Contains("Done"))
    throw new Exception("Heading split failed");
if (string.Concat(Chunker.Split(new string('x', 4200))).Length != 4200)
    throw new Exception("Long paragraph lost text");

var settings = new AzureSettings("https://blob.test/file.md?sig=test", "https://ai.test",
    "key", "embedding", "chat", "https://search.test", "admin", "orbit");
var mock = new AzureMock();
using var http = new HttpClient(mock);
var service = new DocumentChat(http, settings, new AzureAI(http, settings), new VectorIndex(http, settings));
foreach (var version in new[] { 1, 1, 2 })
{
    mock.Version = version;
    var result = await service.Answer([new("user", "What color?")], default);
    if (result != "Blue [1]" || mock.Uploads != version) throw new Exception("Unexpected answer or upload count");
}
Console.WriteLine("Passed: chunking, ingestion, ETag reuse, revision update, vector retrieval and answer.");

class AzureMock : HttpMessageHandler
{
    public int Version = 1;
    public int Uploads;
    string revision = "";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (path == "/file.md")
        {
            var tag = $"\"v{Version}\"";
            if (request.Headers.IfNoneMatch.ToString() == tag) return new(HttpStatusCode.NotModified);
            var blob = new HttpResponseMessage { Content = new StringContent("# Colors\nBlue") };
            blob.Headers.ETag = new(tag);
            return blob;
        }

        if (path == "/indexes/orbit" && request.Method == HttpMethod.Get)
            return new(Uploads == 0 ? HttpStatusCode.NotFound : HttpStatusCode.OK);

        var body = await request.Content!.ReadFromJsonAsync<JsonElement>(token);
        switch (path)
        {
            case "/indexes/orbit" when body.GetProperty("fields")[3].GetProperty("dimensions").GetInt32() == 2:
                return new(HttpStatusCode.Created);
            case "/openai/v1/embeddings":
                return Json(new { data = new[] { new { index = 0, embedding = new[] { 1, 0 } } } });
            case "/indexes/orbit/docs/index":
                var doc = body.GetProperty("value")[0];
                var next = doc.GetProperty("revision").GetString()!;
                if (revision == next || doc.GetProperty("vector").GetArrayLength() != 2) throw new Exception("Wrong upload");
                revision = next;
                Uploads++;
                return Json(new { value = new[] { new { status = true } } });
            case "/indexes/orbit/docs/search":
                if (body.GetProperty("filter").GetString() != $"revision eq '{revision}'" ||
                    body.GetProperty("vectorQueries")[0].GetProperty("vector")[0].GetInt32() != 1)
                    throw new Exception("Wrong vector query");
                return Json(new { value = new[] { new { content = "Colors: Blue" } } });
            case "/openai/v1/chat/completions" when body.ToString().Contains("Colors: Blue"):
                return Json(new { choices = new[] { new { message = new Message("assistant", "Blue [1]") } } });
            default: throw new Exception("Unexpected request " + path);
        }
    }

    static HttpResponseMessage Json(object value) => new() { Content = JsonContent.Create(value) };
}
