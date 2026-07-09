using DotnetGraphHelpers;
using Xunit;

namespace DotnetGraphHelpers.Tests;

public class ContactFinderTests
{
    private static Task NoDelay(TimeSpan _, CancellationToken __) => Task.CompletedTask;

    private static ContactFinder WithUsers(string usersJson)
    {
        var transport = new FakeHttpTransport(new[] { FakeHttpTransport.Ok(usersJson) });
        var graph = new GraphClient(transport, "https://example", delay: NoDelay);
        return new ContactFinder(graph);
    }

    [Fact]
    public async Task Matches_By_Normalized_Full_Name()
    {
        var finder = WithUsers("""
            {"value":[
              {"id":"1","displayName":"Juan Felipe Delgado Quevedo","mail":"juan@x.com"},
              {"id":"2","displayName":"Ana Ríos","mail":"ana@x.com"}
            ]}
            """);

        var match = await finder.FindAsync("juan felipe delgado quevedo");

        Assert.NotNull(match);
        Assert.Equal("Juan Felipe Delgado Quevedo", match!.DisplayName);
    }

    [Fact]
    public async Task Matches_By_Token_Subset()
    {
        var finder = WithUsers("""
            {"value":[
              {"id":"1","displayName":"Juan Felipe Delgado Quevedo","mail":"juan@x.com"},
              {"id":"2","displayName":"Ana Ríos","mail":"ana@x.com"}
            ]}
            """);

        var match = await finder.FindAsync("Felipe Delgado");

        Assert.NotNull(match);
        Assert.StartsWith("Juan Felipe", match!.DisplayName);
    }

    [Fact]
    public async Task Returns_Null_On_Tie()
    {
        var finder = WithUsers("""
            {"value":[
              {"id":"1","displayName":"Juan Perez","mail":"juan1@x.com"},
              {"id":"2","displayName":"Juan Rodriguez","mail":"juan2@x.com"}
            ]}
            """);

        var match = await finder.FindAsync("Juan");

        Assert.Null(match);
    }
}
