using System.Net;
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Tests.InputData;

public class InputDataStoreTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("e68-inputdata-");

    public void Dispose()
    {
        InputDataStore.UseBuiltIn();
        _dir.Delete(recursive: true);
    }

    private string SavePath => Path.Combine(_dir.FullName, "sub", "input-data.tsv");

    private static HttpClient ClientReturning(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(new FakeHandler(_ => new HttpResponseMessage(status) { Content = new StringContent(body) }));

    private static string RealLookingSheet() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "InputData", "snapshot.txt"));

    [Fact]
    public void The_built_in_copy_has_every_table_the_pages_need()
    {
        InputDataStore.UseBuiltIn();
        var sheet = InputDataStore.Current;

        foreach (var table in new[] { "ScreenModes", "ScreenModesWB", "OSVersionstoInstall", "Emu68Versions", "AHIVersions",
                     "MUIVersions", "NetworkStackVersions", "PoseidonVersions", "IconSets", "OSLanguages", "P96Resolutions", "DiskTypes" })
            Assert.NotEmpty(sheet[table]);
        Assert.Equal("built-in copy", InputDataStore.Source);
    }

    [Fact]
    public async Task A_good_download_is_saved_and_returned()
    {
        using var client = ClientReturning(RealLookingSheet());

        var sheet = await InputDataStore.DownloadAsync(client, SavePath);

        Assert.NotNull(sheet);
        Assert.True(File.Exists(SavePath));
        Assert.False(File.Exists(SavePath + ".saving"));
        Assert.NotEmpty(sheet["ScreenModesWB"]);
    }

    [Fact]
    public async Task A_failed_download_changes_nothing()
    {
        using var client = ClientReturning("", HttpStatusCode.ServiceUnavailable);

        Assert.Null(await InputDataStore.DownloadAsync(client, SavePath));
        Assert.False(File.Exists(SavePath));
    }

    [Fact]
    public async Task A_page_that_isnt_the_sheet_is_not_saved_over_a_good_copy()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SavePath)!);
        File.WriteAllText(SavePath, RealLookingSheet());
        var before = File.ReadAllText(SavePath);
        using var client = ClientReturning("<html>Sign in to continue</html>");

        Assert.Null(await InputDataStore.DownloadAsync(client, SavePath));
        Assert.Equal(before, File.ReadAllText(SavePath));
    }

    [Fact]
    public async Task The_saved_copy_is_used_on_the_next_start()
    {
        using var client = ClientReturning(RealLookingSheet().Replace("Workbench 3.9", "Workbench 3.9 (changed)"));
        await InputDataStore.DownloadAsync(client, SavePath);

        Assert.True(InputDataStore.UseSavedCopy(SavePath));

        Assert.Contains(InputDataStore.Current["OSVersionstoInstall"], r => r["KickstartVersionFriendlyName"] == "Workbench 3.9 (changed)");
        Assert.StartsWith("downloaded ", InputDataStore.Source);
    }

    [Fact]
    public void Without_a_saved_copy_the_built_in_one_stays()
    {
        Assert.False(InputDataStore.UseSavedCopy(Path.Combine(_dir.FullName, "missing.tsv")));
    }

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
