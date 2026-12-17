// Finding a newer release in GitHub's list of releases.
using System.Net;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.Core.Tests.Settings;

public class UpdateCheckerTests
{
    private static string Release(string tag, bool prerelease = false, bool draft = false, string? url = null) =>
        $$"""{"tag_name":"{{tag}}","prerelease":{{prerelease.ToString().ToLowerInvariant()}},"draft":{{draft.ToString().ToLowerInvariant()}},"html_url":"{{url ?? "https://github.com/mja65/Emu68-Imager-Software/releases/tag/" + tag}}"}""";

    private static string List(params string[] releases) => "[" + string.Join(",", releases) + "]";

    [Fact]
    public void The_highest_release_is_offered_when_it_is_newer()
    {
        var update = UpdateChecker.Newest(List(Release("v2.5"), Release("v3.0.1"), Release("v3.0.10"), Release("v3.0.2")), new Version(3, 0, 0));

        Assert.Equal("3.0.10", update?.Version);   // 3.0.10 is higher than 3.0.2, as versions go, not as text
        Assert.EndsWith("/tag/v3.0.10", update?.PageUrl);
    }

    [Theory]
    [InlineData("3.0.0")]
    [InlineData("3.0.0.0")]   // what the program reports for itself
    [InlineData("3.1")]
    public void The_same_or_a_newer_imager_has_no_update(string current)
    {
        Assert.Null(UpdateChecker.Newest(List(Release("v3.0"), Release("v2.9")), Version.Parse(current)));
    }

    [Fact]
    public void Four_part_release_numbers_count()
    {
        // The project's releases are numbered like v2.2.13.2.
        var json = List(Release("v2.2.13"), Release("v2.2.13.2"), Release("v2.2.13.1"));
        Assert.Equal("2.2.13.2", UpdateChecker.Newest(json, new Version(2, 2, 13))?.Version);
        Assert.Equal("2.2.13.2", UpdateChecker.Newest(json, new Version(2, 2, 13, 1))?.Version);
        Assert.Null(UpdateChecker.Newest(json, new Version(2, 2, 13, 2)));
    }

    [Fact]
    public void Pre_releases_and_drafts_are_ignored()
    {
        var json = List(Release("v9.0", prerelease: true), Release("v8.0", draft: true), Release("v3.1"));
        Assert.Equal("3.1", UpdateChecker.Newest(json, new Version(3, 0, 0, 0))?.Version);
    }

    [Fact]
    public void Odd_tags_and_pages_outside_github_are_ignored()
    {
        var json = List(Release("nightly"), Release("v4.0", url: "http://github.com/x"), Release("v4.1", url: "https://example.com/x"),
            Release("v4.2", url: "javascript:alert(1)"), "{}", "7", Release("v3.5"));
        Assert.Equal("3.5", UpdateChecker.Newest(json, new Version(3, 0))?.Version);
    }

    [Fact]
    public async Task A_check_that_cant_be_made_finds_no_update()
    {
        foreach (var handler in new HttpMessageHandler[]
                 {
                     new Fake(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)),               // GitHub's rate limit
                     new Fake(_ => new HttpResponseMessage { Content = new StringContent("not json") }),
                     new Fake(_ => new HttpResponseMessage { Content = new StringContent("{\"message\":\"Not Found\"}") }),
                     new Fake(_ => throw new HttpRequestException("offline")),
                 })
        {
            using var client = new HttpClient(handler);
            Assert.Null(await UpdateChecker.CheckAsync(client, new Version(3, 0, 0)));
        }
    }

    [Fact]
    public async Task The_check_asks_with_a_user_agent_and_returns_the_update()
    {
        HttpRequestMessage? sent = null;
        using var client = new HttpClient(new Fake(r =>
        {
            sent = r;
            return new HttpResponseMessage { Content = new StringContent(List(Release("v3.2"))) };
        }));

        var update = await UpdateChecker.CheckAsync(client, new Version(3, 0, 0), "https://example.test/releases");

        Assert.Equal("3.2", update?.Version);
        Assert.Equal("https://example.test/releases", sent!.RequestUri!.ToString());
        Assert.NotEmpty(sent.Headers.UserAgent);
    }

    private sealed class Fake(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
