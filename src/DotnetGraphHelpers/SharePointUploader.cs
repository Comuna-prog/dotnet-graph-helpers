using System.Text.Json;

namespace DotnetGraphHelpers;

public sealed class UploadException : Exception
{
    public UploadException(string message) : base(message) { }
}

public sealed record UploadResult(string WebUrl, string ItemId, long Size);

public sealed class SharePointUploader
{
    /// <summary>Required alignment for Graph upload session chunks (320 KiB).</summary>
    public const int ChunkAlignment = 320 * 1024;
    private const int DefaultChunkSize = 10 * 1024 * 1024;

    private readonly GraphClient _graph;
    private readonly int _chunkSize;

    public SharePointUploader(GraphClient graph, int chunkSize = DefaultChunkSize)
    {
        if (chunkSize % ChunkAlignment != 0)
        {
            throw new ArgumentException($"chunk size must be a multiple of {ChunkAlignment} bytes", nameof(chunkSize));
        }
        _graph = graph;
        _chunkSize = chunkSize;
    }

    public async Task<UploadResult> UploadAsync(
        string driveId,
        string parentItemId,
        string filePath,
        string? filename = null,
        string conflictBehavior = "replace",
        CancellationToken ct = default)
    {
        if (!File.Exists(filePath))
        {
            throw new UploadException($"File not found: {filePath}");
        }
        var name = filename ?? Path.GetFileName(filePath);
        var sessionUrl = await CreateSessionAsync(driveId, parentItemId, name, conflictBehavior, ct).ConfigureAwait(false);
        return await UploadInChunksAsync(sessionUrl, filePath, ct).ConfigureAwait(false);
    }

    private async Task<string> CreateSessionAsync(string driveId, string parentItemId, string name, string conflictBehavior, CancellationToken ct)
    {
        var path = $"drives/{driveId}/items/{parentItemId}:/{name}:/createUploadSession";
        var body = JsonSerializer.SerializeToUtf8Bytes(new
        {
            item = new Dictionary<string, string>
            {
                ["@microsoft.graph.conflictBehavior"] = conflictBehavior,
                ["name"] = name,
            },
        });
        var headers = new Dictionary<string, string> { ["Content-Type"] = "application/json" };
        var response = await _graph.PostAsync(path, body, headers, ct).ConfigureAwait(false);
        if (!response.IsSuccess)
        {
            throw new UploadException($"createUploadSession failed: HTTP {response.StatusCode}");
        }
        using var doc = JsonDocument.Parse(response.Body);
        if (!doc.RootElement.TryGetProperty("uploadUrl", out var uploadUrl) || uploadUrl.ValueKind != JsonValueKind.String)
        {
            throw new UploadException("Upload session did not return uploadUrl");
        }
        return uploadUrl.GetString()!;
    }

    private async Task<UploadResult> UploadInChunksAsync(string sessionUrl, string filePath, CancellationToken ct)
    {
        var totalSize = new FileInfo(filePath).Length;
        long offset = 0;
        JsonElement? completion = null;
        var buffer = new byte[_chunkSize];
        await using var stream = File.OpenRead(filePath);
        while (offset < totalSize)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(0, _chunkSize), ct).ConfigureAwait(false);
            if (read <= 0)
            {
                break;
            }
            var end = offset + read - 1;
            var headers = new Dictionary<string, string>
            {
                ["Content-Length"] = read.ToString(),
                ["Content-Range"] = $"bytes {offset}-{end}/{totalSize}",
            };
            var chunk = new byte[read];
            Buffer.BlockCopy(buffer, 0, chunk, 0, read);
            var response = await _graph.PutAsync(sessionUrl, chunk, headers, ct).ConfigureAwait(false);
            if (response.StatusCode is not (200 or 201 or 202))
            {
                throw new UploadException($"Chunk {offset}-{end} failed: HTTP {response.StatusCode}");
            }
            offset += read;
            if (response.StatusCode is 200 or 201)
            {
                using var doc = JsonDocument.Parse(response.Body);
                completion = doc.RootElement.Clone();
            }
        }
        if (completion is null)
        {
            throw new UploadException("Upload finished without receiving a completion response");
        }
        var webUrl = completion.Value.TryGetProperty("webUrl", out var w) ? w.GetString() ?? string.Empty : string.Empty;
        var itemId = completion.Value.TryGetProperty("id", out var i) ? i.GetString() ?? string.Empty : string.Empty;
        return new UploadResult(webUrl, itemId, totalSize);
    }
}
