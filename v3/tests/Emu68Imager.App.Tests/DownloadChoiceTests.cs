// The "Download files in parallel" choice and the number of files at once.
using Emu68Imager.App.ViewModels;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.Tests;

public sealed class DownloadChoiceTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();

    public void Dispose() => _dir.Delete(recursive: true);

    private static ReviewViewModel Review(MainViewModel vm) => vm.Steps.OfType<ReviewViewModel>().Single();

    [Fact]
    public void A_new_set_up_downloads_four_at_once()
    {
        var review = Review(new MainViewModel(TestDisks.List));

        Assert.True(review.DownloadInParallel);
        Assert.Equal(4, review.DownloadsAtOnce);
        Assert.Equal([2, 3, 4, 5, 6, 7, 8, 9, 10], review.AtOnceChoices);
    }

    [Fact]
    public void The_tick_box_is_saved_in_the_settings_file()
    {
        var path = Path.Combine(_dir.FullName, "saved.e68");
        var vm = new MainViewModel(TestDisks.List);
        Review(vm).DownloadInParallel = false;
        Assert.True(vm.SaveSettings(path));

        var other = new MainViewModel(TestDisks.List);
        Assert.True(other.LoadSettings(path));

        Assert.False(Review(other).DownloadInParallel);
    }

    [Fact]
    public void The_number_is_remembered_on_this_computer()
    {
        var path = Path.Combine(_dir.FullName, "new folder", "preferences.txt");
        Review(new MainViewModel(TestDisks.List, new AppPreferences(path))).DownloadsAtOnce = 8;

        Assert.Equal(8, Review(new MainViewModel(TestDisks.List, new AppPreferences(path))).DownloadsAtOnce);
    }

    [Theory]
    [InlineData("DownloadsAtOnce=500", 10)]
    [InlineData("DownloadsAtOnce=0", 2)]
    [InlineData("DownloadsAtOnce=lots", 4)]
    [InlineData("nonsense", 4)]
    public void A_damaged_preferences_file_does_no_harm(string text, int atOnce)
    {
        var path = Path.Combine(_dir.FullName, "preferences.txt");
        File.WriteAllText(path, text);

        Assert.Equal(atOnce, new AppPreferences(path).DownloadsAtOnce);
    }
}
