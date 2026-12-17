// Fetches the files of a DownloadPlan into a folder and checks each one, as the current imager's
// Get-PackagesfromInternet and Get-AmigaFileWeb do: Aminet files from its mirrors one after
// another, other files with three attempts and then the backup address.
// Differences: a file is downloaded beside its final name and only takes that name once it has
// passed its check; and a file already there is kept only when a hash proves it is right.
using System.Collections.Concurrent;
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Downloads;

/// <param name="Reason">What went wrong on the last try, in words for the user.</param>
public sealed record DownloadFailure(Download Download, string Reason);

/// <param name="downloaded">The files that did arrive, by name.</param>
public sealed class DownloadFailedException(IReadOnlyList<DownloadFailure> failures, IReadOnlyDictionary<string, string> downloaded)
    : Exception(string.Join(Environment.NewLine, failures.Select(f =>
        $"{f.Download.FileName} (needed for {string.Join(", ", f.Download.Packages)}): {f.Reason}")))
{
    public IReadOnlyList<DownloadFailure> Failures { get; } = failures;

    public IReadOnlyDictionary<string, string> Downloaded { get; } = downloaded;
}

public sealed record AminetMirror(string Address, bool Preferred)
{
    public static IReadOnlyList<AminetMirror> From(InputDataSheet sheet) => sheet["AminetMirrors"]
        .Select(r => new AminetMirror($"{r["Type"]}://{r["MirrorURL"]}", r.GetBool("FirstServer")))
        .ToList();
}

public sealed class Downloader(
    HttpClient client, IReadOnlyList<AminetMirror> mirrors, Action<string>? log = null, Func<TimeSpan, CancellationToken, Task>? wait = null)
{
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(30);
    private readonly Func<TimeSpan, CancellationToken, Task> _wait = wait ?? Task.Delay;
    private IReadOnlyDictionary<string, GithubFile>? _releases;

    // Why one file couldn't be fetched.
    private sealed class FileProblem(string reason) : Exception(reason);

    /// <summary>The choices for how many files to download at once in parallel.</summary>
    public const int FewestAtOnce = 2, DefaultAtOnce = 4, MostAtOnce = 10;

    /// <summary>Make sure every file of the plan is in the folder, and return their paths by file name.</summary>
    /// <param name="atOnce">
    /// How many files to download at the same time: 1, or more when "Download Files in Parallel"
    /// (RunParallel) is chosen. The log may then be called from several threads at once.
    /// </param>
    /// <exception cref="DownloadFailedException">
    /// Thrown after everything has been tried, listing every file that failed. To try again, pass
    /// just those downloads back in.
    /// </exception>
    public async Task<IReadOnlyDictionary<string, string>> FetchAsync(
        IEnumerable<Download> plan, string folder, int atOnce = 1, CancellationToken cancel = default)
    {
        Directory.CreateDirectory(folder);
        var downloads = plan.ToList();
        if (downloads.Any(d => d.Kind == SourceKind.Github) && _releases is null
            && await PageAsync(SourceLookups.GithubReleaseListUrl, cancel).ConfigureAwait(false) is { } list)
            _releases = SourceLookups.ParseGithubReleases(list);

        var paths = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var failures = new ConcurrentBag<DownloadFailure>();
        var options = new ParallelOptions { MaxDegreeOfParallelism = atOnce, CancellationToken = cancel };
        // Two rows may save to the same name; those take turns.
        await Parallel.ForEachAsync(downloads.GroupBy(d => d.FileName, StringComparer.OrdinalIgnoreCase), options, async (sameName, stop) =>
        {
            foreach (var download in sameName)
            {
                try
                {
                    paths[download.FileName] = await FetchOneAsync(download, folder, stop).ConfigureAwait(false);
                }
                // One file failing doesn't stop the others.
                catch (Exception e) when (e is FileProblem or IOException or UnauthorizedAccessException or UriFormatException)
                {
                    log?.Invoke($"{download.FileName}: {e.Message}");
                    failures.Add(new DownloadFailure(download, e.Message));
                }
            }
        }).ConfigureAwait(false);

        if (!failures.IsEmpty)
            throw new DownloadFailedException(failures.OrderBy(f => f.Download.FileName, StringComparer.OrdinalIgnoreCase).ToList(), paths);
        return paths;
    }

    private async Task<string> FetchOneAsync(Download download, string folder, CancellationToken cancel)
    {
        // The name comes from the spreadsheet; it must not lead outside the folder.
        // Both kinds of slash are refused on every system.
        if (download.FileName.Length == 0 || download.FileName.IndexOfAny(['/', '\\']) >= 0 || download.FileName is "." or "..")
            throw new FileProblem("the input data has a bad file name.");
        var path = Path.Combine(folder, download.FileName);

        GithubFile? release = null;
        if (download.Kind == SourceKind.Github)
            release = (_releases ?? throw new FileProblem("the list of GitHub releases couldn't be downloaded.")).GetValueOrDefault(download.FileName)
                ?? throw new FileProblem("it isn't in the list of GitHub releases.");

        if (File.Exists(path)
            && (release?.Sha256 is { } sha && FileChecks.Sha256Matches(path, sha)
                || download.Md5 is { } md5 && FileChecks.Md5Matches(path, md5)))
        {
            log?.Invoke($"{download.FileName}: already downloaded.");
            return path;
        }

        var part = path + ".part";
        var lastProblem = "";
        try
        {
            foreach (var (url, attempts) in await AddressesAsync(download, release, cancel).ConfigureAwait(false))
            {
                for (int attempt = 1; attempt <= attempts; attempt++)
                {
                    if (attempt > 1)
                        await _wait(TimeSpan.FromSeconds(5 * (attempt - 1)), cancel).ConfigureAwait(false);
                    log?.Invoke($"{download.FileName}: downloading from {url}");

                    var problem = await SaveAsync(url, part, cancel).ConfigureAwait(false) ?? Check(download, release, part);
                    if (problem is null)
                    {
                        File.Move(part, path, overwrite: true);
                        return path;
                    }
                    lastProblem = problem;
                    log?.Invoke($"{download.FileName}: {problem}");
                }
            }
            throw new FileProblem(lastProblem);
        }
        finally
        {
            File.Delete(part);
        }
    }

    private static string? Check(Download download, GithubFile? release, string part)
    {
        if (release?.Sha256 is { } sha)
            return FileChecks.Sha256Matches(part, sha) ? null : "the file doesn't match its SHA-256 hash.";
        if (download.Md5 is { } md5)
            return FileChecks.Md5Matches(part, md5) ? null : "the file doesn't match its MD5 hash.";
        return FileChecks.LooksRight(part, download.FileName) ? null : "what arrived isn't that kind of file.";
    }

    private async Task<IReadOnlyList<(string Url, int Attempts)>> AddressesAsync(
        Download download, GithubFile? release, CancellationToken cancel)
    {
        var url = download.Kind switch
        {
            SourceKind.Github => release!.Url,
            SourceKind.AminetSearch => await SearchAminetAsync(download, cancel).ConfigureAwait(false),
            SourceKind.WhdLoadWrapper => SourceLookups.WhdLoadWrapperResult(
                await PageAsync(SourceLookups.WhdLoadWrapperSearchUrl, cancel).ConfigureAwait(false) ?? "") ?? download.BackupUrl,
            _ => download.Url,
        };
        if (url.Length == 0)
            throw new FileProblem("no address could be found for it.");

        var uri = new Uri(url);
        if (uri.Host.Equals("aminet.net", StringComparison.OrdinalIgnoreCase))
            return InOrder().Select(m => (m.Address + uri.PathAndQuery, 1)).ToList();

        var addresses = new List<(string, int)> { (url, 3) };
        if (download.BackupUrl.Length > 0 && download.BackupUrl != url)
            addresses.Add((download.BackupUrl, 3));
        return addresses;
    }

    // The preferred mirror first, then the rest in a random order, to share the load.
    private IEnumerable<AminetMirror> InOrder() =>
        mirrors.OrderByDescending(m => m.Preferred).ThenBy(_ => Random.Shared.Next());

    private async Task<string> SearchAminetAsync(Download download, CancellationToken cancel)
    {
        var path = SourceLookups.AminetSearchPath(download.SearchTerm, download.SearchMinimumDate);
        foreach (var mirror in InOrder())
            if (await PageAsync(mirror.Address + path, cancel).ConfigureAwait(false) is { } page)
                return SourceLookups.AminetResult(page, download.SearchExclusion)
                    ?? throw new FileProblem($"Aminet has no file matching \"{download.SearchTerm}\".");
        throw new FileProblem("Aminet couldn't be reached to search for it.");
    }

    private async Task<string?> PageAsync(string url, CancellationToken cancel)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(IdleTimeout);
        try
        {
            using var response = await client.SendAsync(Request(url), timeout.Token).ConfigureAwait(false);
            return response.IsSuccessStatusCode
                ? await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false)
                : null;
        }
        catch (HttpRequestException) { return null; }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { return null; }
    }

    /// <summary>Save an address to a file. Returns what went wrong, or null.</summary>
    private async Task<string?> SaveAsync(string url, string path, CancellationToken cancel)
    {
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        idle.CancelAfter(IdleTimeout);
        try
        {
            using var response = await client.SendAsync(Request(url), HttpCompletionOption.ResponseHeadersRead, idle.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return $"the server answered {(int)response.StatusCode} {response.ReasonPhrase}.";

            await using var from = await response.Content.ReadAsStreamAsync(idle.Token).ConfigureAwait(false);
            await using var to = File.Create(path);
            var buffer = new byte[65536];
            int read;
            while ((read = await from.ReadAsync(buffer, idle.Token).ConfigureAwait(false)) > 0)
            {
                await to.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
                idle.CancelAfter(IdleTimeout);    // only silence counts, not a slow download
            }
            return null;
        }
        catch (HttpRequestException e)
        {
            log?.Invoke(e.Message);
            return "the server couldn't be reached.";
        }
        catch (IOException e) { return e.Message; }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { return "the server stopped answering."; }
    }

    // ftp2.grandis.nu only answers an Amiga.
    private static HttpRequestMessage Request(string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd(
            request.RequestUri!.Host.EndsWith("grandis.nu", StringComparison.OrdinalIgnoreCase) ? "AmigaHttpClient" : "Emu68Imager");
        return request;
    }
}
