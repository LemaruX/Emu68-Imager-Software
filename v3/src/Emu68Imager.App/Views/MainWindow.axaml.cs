using System;
using System.ComponentModel;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Emu68Imager.App.ViewModels;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.Views;

public partial class MainWindow : Window
{
    private static readonly FilePickerFileType SettingsFileType = new("Emu68 Imager settings files")
    {
        Patterns = ["*.e68"],
    };

    public MainWindow()
    {
        InitializeComponent();
        WindowFit.Apply(this);
    }

    private MainViewModel? ViewModel => DataContext as MainViewModel;

    protected override void OnDataContextChanged(System.EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (ViewModel is { } vm) vm.PropertyChanged += OnViewModelChanged;
    }

    // Each step opens at the top. Posted so it runs after the new page is laid out, as a
    // list on the page can scroll its selected row into view while loading.
    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentStep))
            Dispatcher.UIThread.Post(ScrollToTop, DispatcherPriority.Background);
    }

    private void ScrollToTop() => PageScroller.Offset = default;

    private async Task<IStorageFolder?> SettingsFolder() =>
        ViewModel is { } vm ? await WindowDialogs.StartAt(this, vm.Folders.Settings) : null;

    // Opens the release's page in the browser. Only github.com pages are ever opened.
    private async void OnDownloadUpdate(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.UpdateUrl is { } url && UpdateChecker.IsGitHubPage(url))
            await Launcher.LaunchUriAsync(new Uri(url));
    }

    // The Options window: this computer's choices (logging), the imager's folders, and updates.
    private async void OnOptions(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } vm)
            return;
        var options = new OptionsViewModel(vm.Folders, vm.Preferences,
            async path =>
            {
                try
                {
                    return await Launcher.LaunchDirectoryInfoAsync(new System.IO.DirectoryInfo(path));
                }
                catch (Exception ex) when (ex is System.IO.IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    return false;
                }
            },
            vm.CheckForUpdateNowAsync, vm.UpdateInputDataNowAsync);
        await new OptionsWindow { DataContext = options }.ShowDialog(this);
    }

    private async void OnLoadSettings(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Load settings",
            FileTypeFilter = [SettingsFileType, FilePickerFileTypes.All],
            AllowMultiple = false,
            SuggestedStartLocation = await SettingsFolder(),
        });
        if (files.Count == 1 && files[0].TryGetLocalPath() is { } path)
        {
            ViewModel?.LoadSettings(path);
            ScrollToTop(); // the notice is at the top
        }
    }

    private async void OnSaveSettings(object? sender, RoutedEventArgs e)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save settings",
            FileTypeChoices = [SettingsFileType],
            DefaultExtension = "e68",
            SuggestedFileName = "Emu68 settings.e68",
            ShowOverwritePrompt = true,
            SuggestedStartLocation = await SettingsFolder(),
        });
        if (file?.TryGetLocalPath() is { } path)
        {
            ViewModel?.SaveSettings(path);
            ScrollToTop();
        }
    }
}
