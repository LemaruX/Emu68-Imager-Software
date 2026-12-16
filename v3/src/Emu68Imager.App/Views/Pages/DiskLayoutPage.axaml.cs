using System;
using Avalonia.Controls;
using Emu68Imager.App.ViewModels;

namespace Emu68Imager.App.Views.Pages;

public partial class DiskLayoutPage : UserControl
{
    public DiskLayoutPage()
    {
        InitializeComponent();
    }

    // The page answers the view model's questions with real dialogs.
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is DiskLayoutViewModel vm) vm.Dialogs = new WindowDialogs(this);
    }
}
