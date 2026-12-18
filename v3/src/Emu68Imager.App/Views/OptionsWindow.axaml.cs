using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Emu68Imager.App.Views;

public partial class OptionsWindow : Window
{
    public OptionsWindow()
    {
        InitializeComponent();
        WindowFit.Apply(this);
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}
