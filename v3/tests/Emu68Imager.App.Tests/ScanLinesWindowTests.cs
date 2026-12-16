// Clicks "Enable scan lines" in the real window. The first tick once did nothing: the empty
// drop-downs hand back null, which crashed the tick and left the box and the setting out of step.
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Emu68Imager.App.ViewModels;
using Emu68Imager.App.Views;
using Xunit;

namespace Emu68Imager.App.Tests;

public class ScanLinesWindowTests
{
    [AvaloniaFact]
    public void Ticking_enable_scan_lines_shows_the_two_drop_downs_first_time()
    {
        var vm = new MainViewModel(TestDisks.List);
        var d = vm.Steps.OfType<DisplayViewModel>().Single();
        d.SelectedOutputType = d.OutputTypes.Single(o => o.Value == "RTG");   // Unicam needs RTG
        d.UnicamEnabled = true;
        vm.CurrentStepIndex = vm.Steps.ToList().IndexOf(d);
        var window = new MainWindow { DataContext = vm, Width = 1200, Height = 820 };
        window.Show();
        void Settle() { for (int i = 0; i < 3; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
        Settle();

        var box = window.GetVisualDescendants().OfType<CheckBox>().Single(c => (c.Content as string) == "Enable scan lines");
        bool DropDownsShown() => window.GetVisualDescendants().OfType<TextBlock>()
            .Where(t => t.Text?.StartsWith("Scan lines") == true).All(t => t.IsEffectivelyVisible && t.Bounds.Height > 0);

        box.IsChecked = true;
        Settle();
        Assert.True(d.UnicamScanLinesEnabled);
        Assert.True(DropDownsShown());
        Assert.Equal("4", d.UnicamScanLinesNonLaced);
        Assert.Equal("4", d.UnicamScanLinesLaced);

        box.IsChecked = false;
        Settle();
        Assert.False(d.UnicamScanLinesEnabled);
        Assert.False(DropDownsShown());
        Assert.True(string.IsNullOrEmpty(d.UnicamScanLinesNonLaced));

        box.IsChecked = true;
        Settle();
        Assert.True(DropDownsShown());
        window.Close();
    }
}
