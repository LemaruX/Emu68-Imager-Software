// The Options window's buttons: opening folders (making them if they're missing) and saying what happened.
using Emu68Imager.App.ViewModels;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.Tests;

public sealed class OptionsTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();

    public void Dispose() => _dir.Delete(recursive: true);

    private OptionsViewModel Make(List<string> opened, bool canOpen = true, AppPreferences? prefs = null) =>
        new(new AppFolders(Path.Combine(_dir.FullName, "app")), prefs ?? new AppPreferences(),
            path => { opened.Add(path); return Task.FromResult(canOpen); },
            () => Task.FromResult("You have the newest version."), () => Task.FromResult("Updated."));

    [Fact]
    public async Task A_folder_that_is_missing_is_made_and_then_opened()
    {
        var opened = new List<string>();
        var options = Make(opened);

        await options.OpenLogsCommand.ExecuteAsync(null);

        var logs = Path.Combine(_dir.FullName, "app", "Logs");
        Assert.True(Directory.Exists(logs));
        Assert.Equal([logs], opened);
        Assert.False(options.HasMessage);
    }

    [Fact]
    public async Task A_folder_that_cant_be_opened_says_where_it_is()
    {
        var options = Make([], canOpen: false);

        await options.OpenUserFilesCommand.ExecuteAsync(null);

        Assert.Contains("Couldn't open the UserFiles folder", options.Message);
        Assert.Contains(Path.Combine(_dir.FullName, "app", "UserFiles"), options.Message);
    }

    [Fact]
    public async Task A_folder_that_cant_be_made_says_why_without_opening_anything()
    {
        // A file is where the Logs folder should be.
        Directory.CreateDirectory(Path.Combine(_dir.FullName, "app"));
        File.WriteAllText(Path.Combine(_dir.FullName, "app", "Logs"), "");
        var opened = new List<string>();

        await Make(opened).OpenLogsCommand.ExecuteAsync(null);

        Assert.Empty(opened);
    }

    [Fact]
    public async Task The_update_buttons_show_what_they_found()
    {
        var options = Make([]);

        await options.CheckForUpdateCommand.ExecuteAsync(null);
        Assert.Equal("You have the newest version.", options.Message);

        await options.UpdateInputDataCommand.ExecuteAsync(null);
        Assert.Equal("Updated.", options.Message);
    }

    [Fact]
    public void The_log_choices_are_the_saved_preferences()
    {
        var prefs = new AppPreferences();
        var options = Make([], prefs: prefs);

        options.DetailedLog = true;
        options.KeepNewestLogs = true;
        options.LogsToKeep = 3;

        Assert.True(prefs.DetailedLog);
        Assert.True(prefs.KeepNewestLogs);
        Assert.Equal(3, prefs.LogsToKeep);
    }
}
