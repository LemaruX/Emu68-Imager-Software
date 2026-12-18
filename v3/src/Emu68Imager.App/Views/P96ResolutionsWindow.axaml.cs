using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Emu68Imager.App.ViewModels;

namespace Emu68Imager.App.Views;

public partial class P96ResolutionsWindow : Window
{
    public P96ResolutionsWindow()
    {
        InitializeComponent();
        WindowFit.Apply(this);
    }

    private P96ResolutionsViewModel ViewModel => (P96ResolutionsViewModel)DataContext!;

    private void OnAdd(object? sender, RoutedEventArgs e) =>
        ViewModel.Add(AvailableList.SelectedItems?.OfType<P96Item>().ToList() ?? []);

    private void OnRemove(object? sender, RoutedEventArgs e) =>
        ViewModel.Remove(IncludedList.SelectedItems?.OfType<P96Item>().ToList() ?? []);

    private void OnAddCustom(object? sender, RoutedEventArgs e) => ViewModel.AddCustom();

    private void OnReset(object? sender, RoutedEventArgs e) => ViewModel.ResetToDefaults();

    private void OnClear(object? sender, RoutedEventArgs e) => ViewModel.ClearIncluded();

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);

    private void OnSave(object? sender, RoutedEventArgs e) => Close(true);
}
