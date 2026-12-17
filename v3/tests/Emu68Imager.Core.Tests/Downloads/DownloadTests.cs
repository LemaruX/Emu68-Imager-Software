// The download list, the file checks and the downloader, against a pretend web server.
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Emu68Imager.Core.Downloads;
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Tests.Downloads;

public sealed class DownloadTests : IDisposable
{
    private static readonly InputDataSheet Sheet = InputDataSheet.LoadSnapshot();

    private static readonly byte[] Lha = [0x20, 0x00, .. "-lh5-"u8, 1, 2, 3];
    private static readonly byte[] WebPage = "<html>Not found</html>"u8.ToArray();

    private readonly string _folder = Directory.CreateTempSubdirectory("e68-downloads").FullName;
    private readonly List<string> _asked = [];

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private sealed class Server(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel) =>
            Task.FromResult(answer(request));
    }

    private Downloader Downloader(Func<string, byte[]?> files, params AminetMirror[] mirrors)
    {
        var client = new HttpClient(new Server(request =>
        {
            var url = request.RequestUri!.ToString();
            _asked.Add(url);
            return files(url) is { } body
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) }
                : new HttpResponseMessage(HttpStatusCode.NotFound);
        }));
        return new Downloader(client, mirrors, wait: (_, _) => Task.CompletedTask);
    }

    private static Download Web(string name, string url, string backup = "", byte[]? md5Of = null) =>
        new(name, SourceKind.Web, ["Thing"], url, backup,
            md5Of is null ? null : Convert.ToHexString(MD5.HashData(md5Of)), "", "", "");

    [Fact]
    public async Task The_backup_address_is_used_after_three_tries_and_a_wrong_file_is_refused()
    {
        var downloader = Downloader(url => url.StartsWith("http://backup/") ? Lha : WebPage);

        var paths = await downloader.FetchAsync([Web("a.lha", "http://main/a.lha", "http://backup/a.lha")], _folder, cancel: Token);

        Assert.Equal(Lha, File.ReadAllBytes(paths["a.lha"]));
        Assert.Equal(3, _asked.Count(u => u.StartsWith("http://main/")));
        Assert.False(File.Exists(paths["a.lha"] + ".part"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task Every_file_is_tried_and_the_failures_can_be_tried_again(int atOnce)
    {
        var up = false;
        var downloader = Downloader(url => url.Contains("good") || up ? Lha : null);
        Download[] plan = [Web("bad1.lha", "http://main/bad1.lha"), Web("good.lha", "http://main/good.lha"), Web("bad2.lha", "http://main/bad2.lha")];

        var error = await Assert.ThrowsAsync<DownloadFailedException>(() => downloader.FetchAsync(plan, _folder, atOnce, Token));

        Assert.Equal(["bad1.lha", "bad2.lha"], error.Failures.Select(f => f.Download.FileName));
        Assert.All(error.Failures, f => Assert.Equal("the server answered 404 Not Found.", f.Reason));
        Assert.Equal(["good.lha"], error.Downloaded.Keys);

        up = true;
        var again = await downloader.FetchAsync(error.Failures.Select(f => f.Download), _folder, atOnce, Token);

        Assert.Equal(2, again.Count);
    }

    [Fact]
    public async Task Nothing_is_left_behind_when_every_address_fails()
    {
        var downloader = Downloader(_ => WebPage);

        var error = await Assert.ThrowsAsync<DownloadFailedException>(() =>
            downloader.FetchAsync([Web("a.lha", "http://main/a.lha", md5Of: Lha)], _folder, cancel: Token));

        Assert.Contains("Thing", error.Message);
        Assert.Equal("the file doesn't match its MD5 hash.", Assert.Single(error.Failures).Reason);
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public async Task A_file_that_matches_its_hash_is_not_downloaded_again()
    {
        File.WriteAllBytes(Path.Combine(_folder, "a.lha"), Lha);
        var downloader = Downloader(_ => null);

        await downloader.FetchAsync([Web("a.lha", "http://main/a.lha", md5Of: Lha)], _folder, cancel: Token);

        Assert.Empty(_asked);
    }

    [Fact]
    public async Task Aminet_files_are_tried_on_each_mirror_once_preferred_first()
    {
        var downloader = Downloader(url => url.StartsWith("http://c/") ? Lha : null,
            new("http://c", false), new("http://first", true));

        await downloader.FetchAsync([Web("a.lha", "http://aminet.net/util/a.lha") with { Kind = SourceKind.Aminet }], _folder, cancel: Token);

        Assert.Equal(["http://first/util/a.lha", "http://c/util/a.lha"], _asked);
    }

    [Fact]
    public async Task A_github_file_comes_from_the_release_list_and_must_match_its_hash()
    {
        var list = "\"SourceLocation\";\"Release_TagName\";\"Digest\";\"Name\";\"DownloadURL\"\r\n" +
                   $"\"t.lha\";\"v1\";\"sha256:{Convert.ToHexString(SHA256.HashData(Lha)).ToLowerInvariant()}\";\"t-1.lha\";\"http://gh/t-1.lha\"\r\n";
        var downloader = Downloader(url => url == SourceLookups.GithubReleaseListUrl ? Encoding.UTF8.GetBytes(list)
            : url == "http://gh/t-1.lha" ? Lha : null);

        var paths = await downloader.FetchAsync([Web("t.lha", "https://api.github.com/x") with { Kind = SourceKind.Github }], _folder, cancel: Token);

        Assert.Equal(Lha, File.ReadAllBytes(paths["t.lha"]));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(10)]
    public async Task No_more_files_are_asked_for_at_once_than_chosen(int atOnce)
    {
        var server = new SlowServer();
        var downloader = new Downloader(new HttpClient(server), []);
        var plan = Enumerable.Range(1, 30).Select(i => Web($"{i}.lha", $"http://main/{i}.lha")).ToList();

        var paths = await downloader.FetchAsync(plan, _folder, atOnce, Token);

        Assert.Equal(30, paths.Count);
        Assert.Equal(atOnce, server.Most);
    }

    // Takes a moment over each file and counts how many were being asked for at once.
    private sealed class SlowServer : HttpMessageHandler
    {
        private int _now;
        public int Most { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            var now = Interlocked.Increment(ref _now);
            lock (this)
                Most = Math.Max(Most, now);
            await Task.Delay(50, cancel);
            Interlocked.Decrement(ref _now);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Lha) };
        }
    }

    [Theory]
    [InlineData("..\\a.lha")]
    [InlineData("../a.lha")]
    public async Task A_file_name_cannot_lead_outside_the_folder(string name) =>
        await Assert.ThrowsAsync<DownloadFailedException>(() =>
            Downloader(_ => Lha).FetchAsync([Web(name, "http://main/a.lha")], _folder, cancel: Token));

    [Fact]
    public void The_first_search_result_that_is_not_excluded_is_taken()
    {
        const string page = """
            <a href="/search?name=x">again</a>
            <a href="/util/libs/IconLib_beta.lha">IconLib_beta.lha</a>
            <a href="/util/libs/IconLib_46.lha">IconLib_46.lha</a>
            """;

        Assert.Equal("http://aminet.net/util/libs/IconLib_46.lha", SourceLookups.AminetResult(page, "beta"));
        Assert.Equal("http://aminet.net/util/libs/IconLib_beta.lha", SourceLookups.AminetResult(page, ""));
    }

    [Fact]
    public void The_newest_whdload_wrapper_is_taken()
    {
        const string page = """
            <a href="/turran/ftp/Misc/WHDLoadWrapper_1.lha">/Misc/WHDLoadWrapper_1.lha</a>
            <a href="/turran/ftp/Misc/WHDLoadWrapper_2.lha">/Misc/WHDLoadWrapper_2.lha</a>
            """;

        Assert.Equal("http://ftp2.grandis.nu/turran/ftp/Misc/WHDLoadWrapper_2.lha", SourceLookups.WhdLoadWrapperResult(page));
    }

    [Fact]
    public void Packages_from_the_same_file_share_one_download()
    {
        var names = Sheet["PackageSources"].Select(r => r["PackageName"]).ToHashSet();

        var plan = DownloadPlan.For(Sheet, names, "3.2.3");

        Assert.NotEmpty(plan);
        Assert.Equal(plan.Count, plan.Select(d => d.FileName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Contains(plan, d => d.Packages.Count > 1);
        Assert.All(plan.Where(d => d.Kind == SourceKind.Aminet), d => Assert.StartsWith("http", d.Url));
    }

    private static CancellationToken Token => CancellationToken.None;

    [Fact]
    public void The_archives_that_come_with_the_imager_are_fetched_from_its_repository()
    {
        var sheet = Emu68Imager.Core.InputData.InputDataSheet.LoadSnapshot();
        string[] packages = ["Roadshow - Common", "Roadshow - Demo", "AmiTCPNG", "Roadshow - Full"];

        var shipped = Assert.Single(DownloadPlan.Shipped(sheet, packages, "3.2.3"));

        Assert.Equal("Roadshow-Demo.lha", shipped.FileName);
        Assert.Equal("25471647C76D8EAB98F78D24945B3FC6", shipped.Md5);
        Assert.Equal("https://raw.githubusercontent.com/mja65/Emu68-Imager-Software/main/Assets/AmigaFiles/LocalAmigaPackages/Roadshow-Demo.lha", shipped.Url);
        Assert.DoesNotContain(DownloadPlan.For(sheet, packages, "3.2.3"), d => d.FileName == shipped.FileName);
    }
}
