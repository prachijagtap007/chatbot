# Orbit document chat

Orbit answers questions about one UTF-8 Markdown or plain-text blob up to 2 MiB. The ASP.NET Core 8 backend serves the bundled React and Redux frontend. Keep this app local. It has no user authentication.

## Configure Azure

1. Upload the file to Azure Blob Storage. Generate a read-only SAS URL for that blob.
2. Deploy an embedding model and a chat completions model on the same Azure OpenAI resource. Use the deployment names in the configuration.
3. Prepare an Azure AI Search service with API key access. Choose a dedicated index name. Orbit uses the admin key to create the index on first use, upload documents and run queries.
4. From the project root in PowerShell, run the following once.

```powershell
Copy-Item azure.example.json azure.local.json
```

Replace every placeholder in `azure.local.json`. Use resource root URLs without API paths. Keep the entire SAS query string in BlobSasUrl. The local file is ignored by Git and excluded from publishing. Environment variables such as `Azure__SearchAdminKey` override file values. Never put credentials in Client or wwwroot.

## Run

```powershell
dotnet run --urls http://localhost:5080
```

Open http://localhost:5080 and ask a specific question about the file. Restart after changing settings. If the port is occupied, stop the running Orbit process first. The header indicates whether configuration is present. The first question checks access.

## How retrieval works

- DocumentChat.cs downloads the blob on the first question after startup. Subsequent questions make conditional requests with the blob ETag. Changes trigger reindexing. Restarts repeat embedding work and can incur charges.
- Chunker.cs groups paragraphs under Markdown heading paths and splits long paragraphs at word boundaries where possible. PDF and Word files require text extraction before upload.
- AzureAI.cs embeds batches of up to 16 chunks. VectorIndex.cs creates the index using the returned vector dimensions. If the embedding model changes, use a new index name.
- Each question is embedded separately. Azure AI Search returns up to five passages matching the current revision. Older revisions remain in the index until you remove them. Newly indexed passages may take a few seconds to appear.
- Azure OpenAI receives those passages, up to two prior exchanges and the question. Citation numbers refer to passages in that answer. Broad summaries can omit material outside the top five results.
- The browser stores chat history. Select New chat to clear it before switching documents. The backend sends document content and questions to the configured Azure services.

## Verify and edit

Run `dotnet run --project Tests` for offline tests with simulated Azure HTTP responses. No Azure keys are needed.

Edit Client/App.jsx for UI, Client/chat.js for Redux state and requests, Client/history.js for local storage and wwwroot/style.css for styles. To rebuild with Node.js and npm, run `npm ci` and `npm run build` from Client. Alternatively, on this workstation run the following from the project root.

```powershell
$env:Path = "$pwd\.tools\bin;$env:Path"
node .tools/package/bin/npm-cli.js --prefix Client run build
```
