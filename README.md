# dotnet-graph-helpers

Small, testable C# helpers around the Microsoft Graph HTTP API. .NET 8 counterpart to [`ms-graph-python-helpers`](https://github.com/Comuna-prog/ms-graph-python-helpers). Same design, same guarantees, C# idiomatic.

## What it solves

- **Fuzzy contact lookup.** Business users write names, not object IDs. Given `"felipe delgado"`, find the right Graph user even if the display name in the tenant is `"Juan Felipe Delgado Quevedo"`.
- **SharePoint uploads that survive real files.** Wraps Microsoft's upload session protocol so files above the simple-upload limit go through cleanly. Chunked, resumable, streams from disk.
- **Paginated iteration made honest.** Graph pages with `@odata.nextLink`. An `IAsyncEnumerable<T>` iterator that yields entities one at a time so you can process 50k transcripts without loading them all into memory.
- **Bot Framework image ingestion.** Downloads attachments with the correct extension based on `Content-Type`, enforces a size cap.

Every helper takes an `IHttpTransport` as a dependency so tests can inject a fake without touching the network.

## What it is not

- Not a full Microsoft Graph SDK. Use `Microsoft.Graph` or MSAL for authentication and full API coverage.
- Not opinionated about auth. You pass an already-authenticated transport (client credentials, delegated OAuth, device code — all work).

## Requirements

- .NET 8 SDK or later.

## Build

```bash
dotnet build
dotnet test
```

## Quick start

```csharp
using DotnetGraphHelpers;

// Adapt your existing HttpClient to IHttpTransport (10-line wrapper).
IHttpTransport transport = new HttpClientTransport(myAuthenticatedHttpClient);
var graph = new GraphClient(transport);

var finder = new ContactFinder(graph);
var user = await finder.FindAsync("felipe delgado", ct);

if (user is null)
{
    throw new InvalidOperationException("No confident match");
}
Console.WriteLine($"{user.Id} {user.DisplayName} {user.UserPrincipalName}");
```

## Helpers

| Helper | File | Purpose |
|---|---|---|
| `GraphClient` | `GraphClient.cs` | Thin wrapper over an `IHttpTransport` with retry on 429/5xx and `IAsyncEnumerable` pagination. |
| `ContactFinder` | `ContactFinder.cs` | Accent- and case-insensitive fuzzy matcher against `/users`. Returns the best match or `null` when the confidence gap is too small. |
| `SharePointUploader` | `SharePointUploader.cs` | Upload files through `createUploadSession`. Chunked, aligned to 320 KiB, streams from disk. |
| `TranscriptIterator` | `TranscriptIterator.cs` | Iterates Teams call transcripts across pages with a `since` filter for delta polling. |
| `BotAttachmentDownloader` | `BotAttachmentDownloader.cs` | Downloads Bot Framework attachments, maps `Content-Type` to a real extension, enforces a size cap. |

## Design decisions

- **`IHttpTransport` is injected.** No dependency on `HttpClient` inside library code. Tests use a scripted fake; production uses a real `HttpClient` behind a thin adapter.
- **Pagination is `IAsyncEnumerable<T>`.** Callers can `await foreach` and decide when to stop. This is how you process a tenant's worth of transcripts without allocating them all at once.
- **Contact fuzzy match returns `null` on tie.** If two users match with similar scores, no result is returned. Better to raise for a human than to silently pick the wrong Juan.
- **Attachment extension mapping is explicit.** `image/jpeg` maps to `.jpg` via a deterministic table, not `MimeTypeMap` or heuristics.
- **`Nullable` and `async` all the way.** Every helper method takes a `CancellationToken`, uses `Task` or `IAsyncEnumerable`, and honors nullable annotations.

## Gotchas from real use

- Bot Framework attachment tokens have short expiration. Download the file the moment you receive the message, don't queue the URL for later.
- `createUploadSession` requires the parent drive item to already exist. If a folder needs to be created, use `PUT /drives/{id}/items/{parent}/children` before starting the session.
- `/users` returns paginated results even when only one match exists. Use `$top=999` on lookups.

## Tests

```bash
dotnet test
```

Tests use a scripted `FakeHttpTransport` and cover: retry-then-succeed on 429, giving up after max retries, pagination termination, fuzzy match tie-breaking, and attachment extension resolution.

## License

MIT. See [LICENSE](./LICENSE).
