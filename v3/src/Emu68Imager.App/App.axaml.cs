using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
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
            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainViewModel(null, new AppPreferences(folders.PreferencesFile), folders),
            };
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
}
