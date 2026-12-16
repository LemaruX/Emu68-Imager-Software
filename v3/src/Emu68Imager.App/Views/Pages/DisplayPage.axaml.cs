using Avalonia.Controls;
using Avalonia.Interactivity;
using Emu68Imager.App.ViewModels;

namespace Emu68Imager.App.Views.Pages;

public partial class DisplayPage : UserControl
{
    public DisplayPage()
    {
        InitializeComponent();
    }

    private async void OnCustomiseP96(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not DisplayViewModel display || TopLevel.GetTopLevel(this) is not Window owner)
            return;

        var editor = new P96ResolutionsViewModel(display.P96, display.WorkbenchResolution);
        var window = new P96ResolutionsWindow { DataContext = editor };
        if (await window.ShowDialog<bool>(owner))
            display.ApplyP96(editor.Set);
    }
}
