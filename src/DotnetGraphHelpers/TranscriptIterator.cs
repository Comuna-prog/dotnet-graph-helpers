using System.Text.Json;

namespace DotnetGraphHelpers;

public sealed class TranscriptIterator
{
    private readonly GraphClient _graph;

    public TranscriptIterator(GraphClient graph)
    {
        _graph = graph;
    }

    /// <summary>
    /// Iterates transcripts for a user's meetings, yielding one JSON element at a time.
    /// Pass <paramref name="since"/> to only receive transcripts created after that UTC moment (useful for delta polling).
    /// </summary>
    public async IAsyncEnumerable<JsonElement> IterUserTranscriptsAsync(
        string userId,
        DateTime? since = null,
        int pageSize = 100,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        var query = $"users/{userId}/onlineMeetings/getAllTranscripts(meetingOrganizerUserId='{userId}')";
        var parts = new List<string> { $"$top={pageSize}" };
        if (since.HasValue)
        {
            var utc = since.Value.Kind == DateTimeKind.Utc ? since.Value : since.Value.ToUniversalTime();
            parts.Add($"$filter=createdDateTime gt {utc:yyyy-MM-ddTHH:mm:ssZ}");
        }
        query = $"{query}?{string.Join("&", parts)}";
        await foreach (var element in _graph.PaginateAsync(query, ct).ConfigureAwait(false))
        {
            yield return element;
        }
    }
}
