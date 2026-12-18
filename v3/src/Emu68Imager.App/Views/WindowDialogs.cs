// The real dialogs: an OK/Cancel window, a message with OK, and the system's folder and save pickers.
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Emu68Imager.App.ViewModels;

namespace Emu68Imager.App.Views;

public sealed class WindowDialogs(Control owner) : IUserDialogs
{
    private Window? Owner => TopLevel.GetTopLevel(owner) as Window;

    public Task<bool> ConfirmAsync(string title, string message) => ShowAsync(title, message, withCancel: true);

    public Task TellAsync(string title, string message) => ShowAsync(title, message, withCancel: false);

    private async Task<bool> ShowAsync(string title, string message, bool withCancel)
    {
        if (Owner is not { } window) return false;

        var ok = new Button { Content = "OK", MinWidth = 90, IsDefault = true, HorizontalContentAlignment = HorizontalAlignment.Center };
        ok.Classes.Add("primary");
        // Without Cancel, Esc closes the message as OK does.
        var cancel = new Button { Content = "Cancel", MinWidth = 90, IsCancel = true, IsVisible = withCancel,
            HorizontalContentAlignment = HorizontalAlignment.Center };
        cancel.Classes.Add("secondary");

        var dialog = new Window
        {
            Title = title,
            Icon = window.Icon,
            Width = 520,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (IBrush?)Application.Current?.FindResource("PageBrush") ?? Brushes.White,
            Content = new StackPanel
            {
                Margin = new Thickness(24),
                Spacing = 16,
                Children =
                {
                    new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right,
                        Children = { cancel, ok },
                    },
                },
            },
        };
        WindowFit.Apply(dialog);
        ok.Click += (_, _) => dialog.Close(true);
        cancel.Click += (_, _) => dialog.Close(false);
        return await dialog.ShowDialog<bool>(window);
    }

    public async Task<string?> PickFolderAsync(string title, string startFolder)
    {
        if (Owner is not { } window) return null;
        var folders = await window.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            SuggestedStartLocation = await StartAt(window, startFolder),
        });
        return folders.FirstOrDefault()?.TryGetLocalPath();
    }

    public async Task<string?> PickImageFileAsync(string startFolder)
    {
        if (Owner is not { } window) return null;
        var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save the image file as",
            FileTypeChoices =
            [
                new FilePickerFileType("Virtual hard disk (.vhd)") { Patterns = ["*.vhd"] },
                new FilePickerFileType("Disk image (.img)") { Patterns = ["*.img"] },
            ],
            DefaultExtension = "vhd",
            SuggestedFileName = "Emu68.vhd",
            SuggestedStartLocation = await StartAt(window, startFolder),
            ShowOverwritePrompt = true,
        });
        return file?.TryGetLocalPath();
    }

    /// <summary>A folder for a picker to open in, or null (the system's choice) if it isn't there.</summary>
    public static async Task<IStorageFolder?> StartAt(TopLevel window, string folder) =>
        Directory.Exists(folder) ? await window.StorageProvider.TryGetFolderFromPathAsync(folder) : null;
}
