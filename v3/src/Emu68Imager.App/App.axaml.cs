using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.Downloads;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Settings;
using Emu68Imager.App.ViewModels;
using Emu68Imager.App.Views;

namespace Emu68Imager.App;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var folders = PrepareFolders();
            // Start with the last download (or the built-in copy), then fetch the latest for next time,
            // so the window never waits on the internet.
            InputDataStore.UseSavedCopy(folders.InputDataFile);
            _ = RefreshInputDataAsync(folders.InputDataFile);
            _ = FetchFileSystemsAsync(folders);
            var main = new MainViewModel(null, new AppPreferences(folders.PreferencesFile), folders);
            main.Steps.OfType<Emu68Imager.App.ViewModels.ReviewViewModel>().Single().FetchSheet = async () =>
            {
                using var client = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(30) };
                return await InputDataStore.ForInstallAsync(client, folders.InputDataFile);
            };
            desktop.MainWindow = new MainWindow { DataContext = main };
            _ = main.CheckForUpdateAsync();
            main.StartSearching();
        }

        base.OnFrameworkInitializationCompleted();
    }

    // As the current imager's startup: make any missing folder and clear the last run's temporary files.
    private static AppFolders PrepareFolders()
    {
        var folders = AppFolders.Default();
        try
        {
            folders.Create();
            folders.ClearTemporaryFiles();
        }
        // A file held open elsewhere, say. The window still opens; writing reports its own problems.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Trace.WriteLine($"Couldn't prepare the folders in {folders.Root}: {e.Message}");
        }
        return folders;
    }

    private static async Task RefreshInputDataAsync(string savePath)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        await InputDataStore.DownloadAsync(client, savePath);
    }

    // PFS3, as the current imager fetches it at startup (Get-StartupFiles). Writing a disk will need it.
    private static async Task FetchFileSystemsAsync(AppFolders folders)
    {
        using var client = new HttpClient();
        var sheet = InputDataStore.Current;
        var downloader = new Downloader(client, AminetMirror.From(sheet), line => Trace.WriteLine(line));
        try
        {
            await AmigaFileSystems.FetchAsync(sheet, downloader, folders.Downloads, folders.AmigaFileSystems);
        }
        // Offline, say. It is tried again at the next start.
        catch (Exception e) when (e is DownloadFailedException or IOException or UnauthorizedAccessException)
        {
            Trace.WriteLine($"Couldn't fetch the Amiga file system: {e.Message}");
        }
    }
}
