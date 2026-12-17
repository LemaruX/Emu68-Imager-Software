using System;
using Avalonia.Controls;
using Emu68Imager.App.ViewModels;

namespace Emu68Imager.App.Views.Pages;

public partial class AmigaOsPage : UserControl
{
    public AmigaOsPage()
    {
        InitializeComponent();
    }

    // The page's Browse buttons use real pickers.
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is AmigaOsViewModel vm) vm.Dialogs = new WindowDialogs(this);
    }
}
