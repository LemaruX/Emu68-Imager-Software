using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Emu68Imager.App.ViewModels;

namespace Emu68Imager.App.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(System.EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is MainViewModel vm) vm.PropertyChanged += OnViewModelChanged;
    }

    // Each step opens at the top. Posted so it runs after the new page is laid out, as a
    // list on the page can scroll its selected row into view while loading.
    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentStep))
            Dispatcher.UIThread.Post(() => PageScroller.Offset = default, DispatcherPriority.Background);
    }
}
