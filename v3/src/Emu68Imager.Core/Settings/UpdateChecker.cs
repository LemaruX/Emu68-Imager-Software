// Is there a newer release of the imager? As the current imager does (Get-Emu68ImagerCurrentVersion):
// read the project's GitHub releases, ignore pre-releases, take the highest version and compare it
// with this one. Anything that goes wrong (offline, GitHub busy, an odd reply) means "no update":
// a failed check mustn't bother the user.
using System.Net.Http.Headers;
using System.Text.Json;

namespace Emu68Imager.Core.Settings;

/// <summary>A release newer than this imager.</summary>
/// <param name="Version">E.g. "3.0.1".</param>
/// <param name="PageUrl">The release's page on GitHub, where it can be downloaded.</param>
public sealed record UpdateInfo(string Version, string PageUrl);

public static class UpdateChecker
{
    /// <summary>The releases the current imager reads (SetVariables.ps1, Emu68GithubRepository).</summary>
    public const string ReleasesUrl = "https://api.github.com/repos/mja65/Emu68-Imager-Software/releases";

    /// <summary>The newer release, or null when this is the newest or the check couldn't be made.</summary>
    public static async Task<UpdateInfo?> CheckAsync(HttpClient client, Version current, string releasesUrl = ReleasesUrl,
        CancellationToken cancel = default) =>
        (await CheckWithStatusAsync(client, current, releasesUrl, cancel).ConfigureAwait(false)).Update;

    /// <summary>
    /// As <see cref="CheckAsync"/>, but also says whether GitHub could be asked at all, so the Options window can
    /// tell "you have the newest version" from "couldn't check".
    /// </summary>
    public static async Task<(bool Reached, UpdateInfo? Update)> CheckWithStatusAsync(HttpClient client, Version current,
        string releasesUrl = ReleasesUrl, CancellationToken cancel = default)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, releasesUrl);
            // GitHub refuses requests without a User-Agent.
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("Emu68Imager", $"{current.Major}.{current.Minor}"));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var response = await client.SendAsync(request, cancel).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return (false, null);
            return (true, Newest(await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false), current));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            if (cancel.IsCancellationRequested) throw;
            return (false, null);
        }
    }

    /// <summary>The newest release in GitHub's list of releases that is higher than <paramref name="current"/>.</summary>
    public static UpdateInfo? Newest(string releasesJson, Version current)
    {
        using var doc = JsonDocument.Parse(releasesJson);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
            return null;

        UpdateInfo? best = null;
        Version? bestVersion = null;
        var here = Normal(current);
        foreach (var release in doc.RootElement.EnumerateArray())
        {
            if (release.ValueKind != JsonValueKind.Object || Flag(release, "prerelease") || Flag(release, "draft"))
                continue;
            if (Text(release, "tag_name") is not { } tag || !Version.TryParse(tag.TrimStart('v', 'V'), out var parsed))
                continue;
            var version = Normal(parsed);
            if (version <= here || (bestVersion is not null && version <= bestVersion))
                continue;
            if (Text(release, "html_url") is not { } url || !IsGitHubPage(url))
                continue;
            bestVersion = version;
            best = new UpdateInfo(tag.TrimStart('v', 'V'), url);
        }
        return best;
    }

    /// <summary>Only pages on github.com are offered, whatever the reply says.</summary>
    public static bool IsGitHubPage(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
        uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase);

    // 3.0 and 3.0.0 and 3.0.0.0 are the same release. Releases have been numbered with four parts (v2.2.13.2).
    private static Version Normal(Version v) => new(v.Major, Math.Max(v.Minor, 0), Math.Max(v.Build, 0), Math.Max(v.Revision, 0));

    private static bool Flag(JsonElement e, string name) =>
        e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.True;

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
}
