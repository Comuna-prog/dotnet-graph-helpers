namespace DotnetGraphHelpers;

/// <summary>
/// Minimal interface any injected HTTP transport must satisfy. Kept intentionally small
/// so tests can supply a scripted fake and production can adapt <c>HttpClient</c>.
/// </summary>
public interface IHttpTransport
{
    Task<HttpResponse> SendAsync(
        HttpMethod method,
        string url,
        IReadOnlyDictionary<string, string>? headers = null,
        byte[]? content = null,
        CancellationToken cancellationToken = default);
}

public sealed record HttpResponse(
    int StatusCode,
    IReadOnlyDictionary<string, string> Headers,
    byte[] Body)
{
    public bool IsSuccess => StatusCode is >= 200 and < 300;

    public string BodyAsString() => System.Text.Encoding.UTF8.GetString(Body);
}
