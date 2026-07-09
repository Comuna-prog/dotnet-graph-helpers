using System.Text;
using DotnetGraphHelpers;

namespace DotnetGraphHelpers.Tests;

public sealed record FakeCall(HttpMethod Method, string Url, IReadOnlyDictionary<string, string>? Headers, byte[]? Content);

public sealed class FakeHttpTransport : IHttpTransport
{
    private readonly Queue<HttpResponse> _responses;
    public List<FakeCall> Calls { get; } = new();

    public FakeHttpTransport(IEnumerable<HttpResponse> responses)
    {
        _responses = new Queue<HttpResponse>(responses);
    }

    public Task<HttpResponse> SendAsync(HttpMethod method, string url, IReadOnlyDictionary<string, string>? headers = null, byte[]? content = null, CancellationToken cancellationToken = default)
    {
        Calls.Add(new FakeCall(method, url, headers, content));
        return Task.FromResult(_responses.Dequeue());
    }

    public static HttpResponse Ok(string json) => new(200, EmptyHeaders, Encoding.UTF8.GetBytes(json));
    public static HttpResponse OkBinary(byte[] body, string contentType) => new(200, new Dictionary<string, string> { ["Content-Type"] = contentType }, body);
    public static HttpResponse Status(int code, IReadOnlyDictionary<string, string>? headers = null) => new(code, headers ?? EmptyHeaders, Array.Empty<byte>());

    private static readonly IReadOnlyDictionary<string, string> EmptyHeaders = new Dictionary<string, string>();
}
