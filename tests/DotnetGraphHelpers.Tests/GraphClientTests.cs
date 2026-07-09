using DotnetGraphHelpers;
using Xunit;

namespace DotnetGraphHelpers.Tests;

public class GraphClientTests
{
    private static Task NoDelay(TimeSpan _, CancellationToken __) => Task.CompletedTask;

    [Fact]
    public async Task Retries_On_429_Then_Succeeds()
    {
        var transport = new FakeHttpTransport(new[]
        {
            FakeHttpTransport.Status(429, new Dictionary<string, string> { ["Retry-After"] = "0" }),
            FakeHttpTransport.Ok("{\"value\":[]}"),
        });
        var client = new GraphClient(transport, "https://example", 3, delay: NoDelay);

        var response = await client.GetAsync("users");

        Assert.Equal(200, response.StatusCode);
        Assert.Equal(2, transport.Calls.Count);
    }

    [Fact]
    public async Task Gives_Up_After_Max_Retries()
    {
        var responses = Enumerable.Range(0, 5).Select(_ => FakeHttpTransport.Status(500)).ToArray();
        var transport = new FakeHttpTransport(responses);
        var client = new GraphClient(transport, "https://example", 2, delay: NoDelay);

        var response = await client.GetAsync("users");

        Assert.Equal(500, response.StatusCode);
        Assert.Equal(3, transport.Calls.Count);
    }

    [Fact]
    public async Task Paginates_Across_Next_Links()
    {
        var transport = new FakeHttpTransport(new[]
        {
            FakeHttpTransport.Ok("{\"value\":[{\"id\":\"1\"},{\"id\":\"2\"}],\"@odata.nextLink\":\"https://example/users?page=2\"}"),
            FakeHttpTransport.Ok("{\"value\":[{\"id\":\"3\"}]}"),
        });
        var client = new GraphClient(transport, "https://example", delay: NoDelay);

        var ids = new List<string>();
        await foreach (var entity in client.PaginateAsync("users"))
        {
            ids.Add(entity.GetProperty("id").GetString()!);
        }

        Assert.Equal(new[] { "1", "2", "3" }, ids);
    }
}
