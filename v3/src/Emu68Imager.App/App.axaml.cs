using System;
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
            // Start with the last download (or the built-in copy), then fetch the latest for next time,
            // so the window never waits on the internet.
            InputDataStore.UseSavedCopy();
            _ = RefreshInputDataAsync();
            desktop.MainWindow = new MainWindow { DataContext = new MainViewModel(null, new AppPreferences(AppPreferences.DefaultPath)) };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static async Task RefreshInputDataAsync()
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        await InputDataStore.DownloadAsync(client);
    }
}
