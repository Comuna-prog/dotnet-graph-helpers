namespace DotnetGraphHelpers;

public sealed class AttachmentTooLargeException : Exception
{
    public AttachmentTooLargeException(string message) : base(message) { }
}

public sealed record DownloadedAttachment(string Path, string ContentType, long Size);

public sealed class BotAttachmentDownloader
{
    // Explicit mapping. Do NOT rely on MimeTypeMap or system heuristics:
    // Bot Framework has historically attached content types with trailing parameters,
    // and heuristic-based tools have returned .bin when the type was unusual, ruining
    // downstream OCR pipelines that key off extension.
    private static readonly IReadOnlyDictionary<string, string> ExtensionByContentType = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/jpg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/gif"] = ".gif",
        ["image/webp"] = ".webp",
        ["image/bmp"] = ".bmp",
        ["image/heic"] = ".heic",
        ["image/tiff"] = ".tiff",
        ["application/pdf"] = ".pdf",
        ["text/plain"] = ".txt",
        ["audio/ogg"] = ".ogg",
        ["audio/mpeg"] = ".mp3",
        ["audio/mp4"] = ".m4a",
        ["audio/wav"] = ".wav",
        ["video/mp4"] = ".mp4",
    };

    private readonly IHttpTransport _transport;
    private readonly string _inboundDir;
    private readonly long _maxBytes;
    private readonly string _fallbackExtension;

    public BotAttachmentDownloader(
        IHttpTransport transport,
        string inboundDir,
        long maxBytes = 18L * 1024 * 1024,
        string fallbackExtension = ".jpg")
    {
        _transport = transport;
        _inboundDir = inboundDir;
        _maxBytes = maxBytes;
        _fallbackExtension = fallbackExtension;
        Directory.CreateDirectory(_inboundDir);
    }

    public async Task<DownloadedAttachment> DownloadAsync(string url, string basenamePrefix, CancellationToken ct = default)
    {
        var response = await _transport.SendAsync(HttpMethod.Get, url, cancellationToken: ct).ConfigureAwait(false);
        if (!response.IsSuccess)
        {
            throw new InvalidOperationException($"Attachment download failed: HTTP {response.StatusCode}");
        }
        if (response.Body.LongLength > _maxBytes)
        {
            throw new AttachmentTooLargeException($"Attachment is {response.Body.LongLength} bytes, cap is {_maxBytes}");
        }

        var contentType = NormalizeContentType(response.Headers.TryGetValue("Content-Type", out var ct2) ? ct2 : string.Empty);
        var extension = ExtensionByContentType.TryGetValue(contentType, out var ext) ? ext : _fallbackExtension;
        var path = Path.Combine(_inboundDir, basenamePrefix + extension);
        await File.WriteAllBytesAsync(path, response.Body, ct).ConfigureAwait(false);
        return new DownloadedAttachment(path, contentType, response.Body.LongLength);
    }

    private static string NormalizeContentType(string header)
    {
        var semi = header.IndexOf(';');
        return (semi >= 0 ? header[..semi] : header).Trim().ToLowerInvariant();
    }
}
