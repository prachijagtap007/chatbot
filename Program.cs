var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("azure.local.json", optional: true).AddEnvironmentVariables();
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 512_000);

var settings = builder.Configuration.GetSection("Azure").Get<AzureSettings>() ?? new();
builder.Services.AddSingleton(settings);
builder.Services.AddSingleton(_ => new HttpClient(new SocketsHttpHandler
{
    AllowAutoRedirect = false,
    PooledConnectionLifetime = TimeSpan.FromMinutes(5)
}));
builder.Services.AddSingleton<AzureAI>();
builder.Services.AddSingleton<VectorIndex>();
builder.Services.AddSingleton<DocumentChat>();

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/api/status", () => new { mode = settings.Ready ? "Azure document chat" : "Azure setup required" });
app.MapPost("/api/chat", Answer);
app.Run();

static async Task<IResult> Answer(Chat chat, DocumentChat service, AzureSettings settings,
    ILogger<DocumentChat> logger, CancellationToken token)
{
    var messages = chat.Messages;
    if (messages is not { Length: > 0 and <= 15 } || messages.Length % 2 == 0 ||
        messages.Where((m, i) => m is null || m.Role != (i % 2 == 0 ? "user" : "assistant")
            || string.IsNullOrWhiteSpace(m.Content) || m.Content.Length > (i % 2 == 0 ? 2000 : 8000)).Any())
        return Results.BadRequest(new { error = "Invalid conversation. Try a new chat." });

    if (!settings.Ready)
        return Results.Json(new { error = "Configure Azure in azure.local.json and restart Orbit." }, statusCode: 503);

    try
    {
        return Results.Ok(new { reply = await service.Answer(messages, token) });
    }
    catch (Exception ex) when (!token.IsCancellationRequested)
    {
        // Keep credentials and document content out of error responses and logs.
        logger.LogWarning("Document chat failed: {Type} {Status}", ex.GetType().Name,
            (ex as HttpRequestException)?.StatusCode);
        var error = ex is InvalidDataException ? ex.Message : "Azure request failed. Check the service settings and try again.";
        return Results.Json(new { error }, statusCode: 502);
    }
}

record Chat(Message[]? Messages);
record Message(string Role, string Content);

record AzureSettings(string BlobSasUrl = "", string OpenAIEndpoint = "", string OpenAIKey = "",
    string EmbeddingDeployment = "", string ChatDeployment = "", string SearchEndpoint = "",
    string SearchAdminKey = "", string IndexName = "")
{
    public bool Ready => new[] { BlobSasUrl, OpenAIEndpoint, OpenAIKey, EmbeddingDeployment,
        ChatDeployment, SearchEndpoint, SearchAdminKey, IndexName }
        .All(value => !string.IsNullOrWhiteSpace(value) && !value.Contains('<'))
        && IsHttps(BlobSasUrl) && IsHttps(OpenAIEndpoint) && IsHttps(SearchEndpoint)
        && System.Text.RegularExpressions.Regex.IsMatch(IndexName, "^[a-z0-9][a-z0-9-]{0,127}$");

    static bool IsHttps(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == "https";
}
