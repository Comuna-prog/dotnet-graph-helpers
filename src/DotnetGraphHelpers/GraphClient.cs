using System.Text.Json;

namespace DotnetGraphHelpers;

public sealed class GraphClient
{
    private static readonly HashSet<int> RetryableStatus = new() { 429, 500, 502, 503, 504 };

    private readonly IHttpTransport _transport;
    private readonly string _baseUrl;
    private readonly int _maxRetries;
    private readonly TimeSpan _backoff;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    public GraphClient(
        IHttpTransport transport,
        string baseUrl = "https://graph.microsoft.com/v1.0",
        int maxRetries = 3,
        TimeSpan? backoff = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        _baseUrl = baseUrl.TrimEnd('/');
        _maxRetries = maxRetries;
        _backoff = backoff ?? TimeSpan.FromSeconds(1);
        _delay = delay ?? Task.Delay;
    }

    public Task<HttpResponse> GetAsync(string path, CancellationToken ct = default) =>
        RequestAsync(HttpMethod.Get, path, null, null, ct);

    public Task<HttpResponse> PostAsync(string path, byte[]? content = null, IReadOnlyDictionary<string, string>? headers = null, CancellationToken ct = default) =>
        RequestAsync(HttpMethod.Post, path, headers, content, ct);

    public Task<HttpResponse> PutAsync(string path, byte[]? content = null, IReadOnlyDictionary<string, string>? headers = null, CancellationToken ct = default) =>
        RequestAsync(HttpMethod.Put, path, headers, content, ct);

    private async Task<HttpResponse> RequestAsync(HttpMethod method, string path, IReadOnlyDictionary<string, string>? headers, byte[]? content, CancellationToken ct)
    {
        var url = path.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? path : $"{_baseUrl}/{path.TrimStart('/')}";
        HttpResponse? response = null;
        for (var attempt = 1; attempt <= _maxRetries + 1; attempt++)
        {
            response = await _transport.SendAsync(method, url, headers, content, ct).ConfigureAwait(false);
            if (response.IsSuccess || !RetryableStatus.Contains(response.StatusCode))
            {
                return response;
            }
            if (attempt > _maxRetries)
            {
                return response;
            }
            await _delay(ResolveBackoff(response, attempt), ct).ConfigureAwait(false);
        }
        return response!;
    }

    private TimeSpan ResolveBackoff(HttpResponse response, int attempt)
    {
        if (response.Headers.TryGetValue("Retry-After", out var header) && double.TryParse(header, out var seconds))
        {
            return TimeSpan.FromSeconds(seconds);
        }
        return TimeSpan.FromSeconds(_backoff.TotalSeconds * Math.Pow(2, attempt - 1));
    }

    /// <summary>
    /// Iterates all entities across paginated Graph responses, yielding one at a time.
    /// </summary>
    public async IAsyncEnumerable<JsonElement> PaginateAsync(
        string path,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        string? next = path;
        while (next is not null)
        {
            ct.ThrowIfCancellationRequested();
            var response = await GetAsync(next, ct).ConfigureAwait(false);
            if (!response.IsSuccess)
            {
                throw new InvalidOperationException($"Pagination failed with status {response.StatusCode}");
            }
            using var doc = JsonDocument.Parse(response.Body);
            if (doc.RootElement.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.Array)
            {
                foreach (var element in value.EnumerateArray())
                {
                    yield return element.Clone();
                }
            }
            next = doc.RootElement.TryGetProperty("@odata.nextLink", out var link) && link.ValueKind == JsonValueKind.String
                ? link.GetString()
                : null;
        }
    }
}
