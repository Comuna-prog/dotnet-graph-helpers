using System.Globalization;
using System.Text;
using System.Text.Json;

namespace DotnetGraphHelpers;

public sealed record GraphUser(string Id, string DisplayName, string? Mail, string? UserPrincipalName);

public sealed class ContactFinder
{
    private readonly GraphClient _graph;
    private readonly int _pageSize;
    private readonly double _tieEpsilon;
    private readonly double _minScore;

    public ContactFinder(GraphClient graph, int pageSize = 200, double tieEpsilon = 0.05, double minScore = 0.4)
    {
        _graph = graph;
        _pageSize = pageSize;
        _tieEpsilon = tieEpsilon;
        _minScore = minScore;
    }

    public async Task<GraphUser?> FindAsync(string query, CancellationToken ct = default)
    {
        var normQuery = Normalize(query);
        if (string.IsNullOrWhiteSpace(normQuery))
        {
            return null;
        }

        var candidates = new List<(GraphUser User, double Score)>();
        await foreach (var element in _graph.PaginateAsync($"users?$top={_pageSize}", ct).ConfigureAwait(false))
        {
            var user = ParseUser(element);
            var score = Score(user, normQuery);
            if (score >= _minScore)
            {
                candidates.Add((user, score));
            }
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        candidates.Sort((a, b) => b.Score.CompareTo(a.Score));
        if (candidates.Count >= 2 && candidates[0].Score - candidates[1].Score < _tieEpsilon)
        {
            return null;
        }
        return candidates[0].User;
    }

    internal static double Score(GraphUser user, string normQuery)
    {
        var display = Normalize(user.DisplayName);
        var queryTokens = new HashSet<string>(normQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (queryTokens.Count == 0)
        {
            return 0.0;
        }

        if (display == normQuery)
        {
            return 1.0;
        }

        var displayTokens = new HashSet<string>(display.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (!string.IsNullOrWhiteSpace(display) && queryTokens.IsSubsetOf(displayTokens))
        {
            return 0.8;
        }

        var mailLocal = Normalize((user.Mail ?? user.UserPrincipalName ?? string.Empty).Split('@')[0]);
        if (!string.IsNullOrWhiteSpace(mailLocal) &&
            mailLocal.Replace(".", string.Empty).Replace("-", string.Empty).Contains(normQuery.Replace(" ", string.Empty)))
        {
            return 0.7;
        }

        var matched = queryTokens.Intersect(displayTokens).Count();
        return (double)matched / queryTokens.Count * 0.5;
    }

    private static GraphUser ParseUser(JsonElement element)
    {
        var id = element.TryGetProperty("id", out var idProp) ? idProp.GetString() ?? string.Empty : string.Empty;
        var displayName = element.TryGetProperty("displayName", out var dnProp) ? dnProp.GetString() ?? string.Empty : string.Empty;
        var mail = element.TryGetProperty("mail", out var mailProp) && mailProp.ValueKind == JsonValueKind.String ? mailProp.GetString() : null;
        var upn = element.TryGetProperty("userPrincipalName", out var upnProp) && upnProp.ValueKind == JsonValueKind.String ? upnProp.GetString() : null;
        return new GraphUser(id, displayName, mail, upn);
    }

    internal static string Normalize(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }
        var nfkd = text.Normalize(NormalizationForm.FormKD);
        var sb = new StringBuilder(nfkd.Length);
        foreach (var c in nfkd)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c);
            }
        }
        return string.Join(' ', sb.ToString().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
