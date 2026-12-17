// Opens every step at several window sizes, with every optional section showing, and fails
// when something is squeezed, runs out of its box or covers something else. Add a case here
// whenever a new overlap is found.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Xunit;
using Emu68Imager.App.ViewModels;
using Emu68Imager.App.Views;

namespace Emu68Imager.App.Tests;

public class LayoutTests
{
    // Smallest window the app allows, a normal one, and a wide one.
    public static IEnumerable<object[]> Cases() =>
        from step in Enumerable.Range(0, 5)
        from width in new[] { 900, 1200, 1900 }
        select new object[] { step, width };

    [AvaloniaFact]
    public void The_windows_have_the_imagers_icon()
    {
        Assert.NotNull(new MainWindow { DataContext = new MainViewModel(TestDisks.List) }.Icon);
        Assert.NotNull(new P96ResolutionsWindow().Icon);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Cases))]
    public void Nothing_overflows_or_overlaps(int step, int width)
    {
        var vm = new MainViewModel(TestDisks.List);
        ShowEverything(vm);
        vm.CurrentStepIndex = step;

        var window = new MainWindow { DataContext = vm, Width = width, Height = 820 };
        window.Show();
        // Let bindings, templates and layout settle.
        for (int i = 0; i < 3; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }

        var problems = Find(window).Concat(FindClippedBoxes(window)).Concat(FindClippedDropDowns(window)).Distinct().ToList();
        window.Close();

        Assert.True(problems.Count == 0,
            $"Step {step + 1} at width {width}:\n" + string.Join("\n", problems));
    }

    [AvaloniaTheory]
    [InlineData(620)]
    [InlineData(780)]
    [InlineData(1200)]
    public void The_p96_resolutions_window_fits(int width)
    {
        var display = new DisplayViewModel();
        var editor = new P96ResolutionsViewModel(display.P96, (1280, 720));
        editor.Problem = "That is the resolution of the Workbench screen mode you chose, so it can't be removed.";

        var window = new P96ResolutionsWindow { DataContext = editor, Width = width, Height = 620 };
        window.Show();
        for (int i = 0; i < 3; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }

        var problems = Find(window).Concat(FindClippedBoxes(window)).Distinct().ToList();
        window.Close();

        Assert.True(problems.Count == 0, $"P96 window at width {width}:\n" + string.Join("\n", problems));
    }

    [AvaloniaTheory]
    [InlineData(900)]
    [InlineData(1200)]
    [InlineData(1900)]
    public void Workbench_version_cards_keep_their_size_and_show_their_names(int width)
    {
        var vm = new MainViewModel { CurrentStepIndex = 0 };
        var window = new MainWindow { DataContext = vm, Width = width, Height = 820 };
        window.Show();
        for (int i = 0; i < 3; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }

        var cards = window.GetVisualDescendants().OfType<ListBoxItem>()
            .Where(c => c.DataContext is OsChoice).ToList();
        var problems = new List<string>();
        Assert.True(cards.Count >= 5, "expected a card for each Workbench version");
        foreach (var card in cards)
        {
            var name = card.GetVisualDescendants().OfType<TextBlock>().First();
            if (card.Bounds.Width < 190)
                problems.Add($"{name.Text}: card is only {card.Bounds.Width:0} wide");
            if (name.Bounds.Width + 0.5 < name.DesiredSize.Width || name.Bounds.Right > card.Bounds.Width)
                problems.Add($"{name.Text}: name is cut off");
            if (card.Bounds.Height > 150)
                problems.Add($"{name.Text}: card is {card.Bounds.Height:0} tall, its text is squeezed into a narrow column");
        }
        window.Close();

        Assert.True(problems.Count == 0, $"At width {width}:\n" + string.Join("\n", problems));
    }

    [AvaloniaTheory]
    [InlineData(900)]
    [InlineData(1200)]
    [InlineData(1900)]
    public void Choosing_a_workbench_version_moves_nothing(int width)
    {
        var vm = new MainViewModel { CurrentStepIndex = 0 };
        var window = new MainWindow { DataContext = vm, Width = width, Height = 820 };
        window.Show();
        var os = (AmigaOsViewModel)vm.Steps[0];

        var seen = new List<string>();
        foreach (var choice in os.OsChoices)
        {
            os.SelectedOs = choice;
            for (int i = 0; i < 3; i++)
            {
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }

            var cards = window.GetVisualDescendants().OfType<ListBoxItem>()
                .Where(c => c.DataContext is OsChoice).ToList();
            var section = cards[0].GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("card"));
            seen.Add($"section {section.Bounds}; choices " + string.Join(" ", cards.Select(c => c.Bounds.ToString())));
        }
        window.Close();

        Assert.True(seen.Distinct().Count() == 1,
            $"At width {width} the layout changes with the selection:\n" + string.Join("\n", seen.Distinct()));
    }

    // Turns on every option that reveals more controls, so they all get checked.
    private static void ShowEverything(MainViewModel vm)
    {
        vm.ShowUpdate(new Emu68Imager.Core.Settings.UpdateInfo("3.0.1", "https://github.com/mja65/Emu68-Imager-Software/releases"));
        vm.Notice = "Loaded the settings from a file with a rather long name.e68. The settings file writes to " +
                    @"\disk9, which isn't connected. Choose the disk again in step 4.";
        foreach (var s in vm.Steps)
        {
            switch (s)
            {
                case AmigaOsViewModel os:
                    os.SelectedEmu68Version = os.Emu68Versions.First(v => v.Value != "Release");   // shows the test version warning
                    // A path can be longer than any box (it scrolls), and the real ones depend on the machine.
                    os.KickstartFolder = "/Emu68/UserFiles/Kickstarts";
                    os.InstallMediaFolder = "/Emu68/UserFiles/InstallMedia";
                    os.KickstartStatus = "Emu68 Imager does not support encrypted AmigaForever ROMs. You will need to either " +
                                         "find an unencrypted version or decrypt the ROM. The file found was: /Emu68/UserFiles/Kickstarts/amiga-os-310-a1200.rom";
                    os.InstallDisks.Add(new InstallDisk("Workbench 3.1 (Cloanto Amiga Forever 2016)", true, "amiga-os-310-workbench.adf"));
                    os.InstallDisks.Add(new InstallDisk("Extras 3.1", false, "Add it to the folder and press Rescan"));
                    break;
                case SoftwareViewModel software:
                    software.SelectedNetworkStack = software.NetworkStacks.Last();
                    software.Ssid = "John\u2019s iPhone";                              // shows the Wi-Fi warning
                    software.WifiPassword = "caf\u00e9";
                    break;
                case DisplayViewModel d:
                    d.SelectedOutputType = d.OutputTypes.Single(o => o.Value == "RTG"); // Unicam needs RTG
                    d.SelectedPiScreenMode = d.PiScreenModes.Single(m => m.Value == "Custom");
                    d.CustomWidth = "1920";
                    d.CustomHeight = "1080";
                    d.UnicamEnabled = true;
                    d.UnicamScanLinesEnabled = true;
                    d.C790Refused = true;                                               // shows the C790 warning
                    d.SdOverclock = true;
                    break;
                case DiskLayoutViewModel disk:
                    disk.SelectedDisk = disk.Disks[0];   // sets up the partitions, with Workbench's settings showing
                    disk.Amiga!.Message = "You have 100 partitions on this disk! No more partitions can be added.";
                    break;
                case ReviewViewModel review:
                    review.IsWriting = true;                                            // shows Stop, the bar and the progress line
                    review.WriteStatus = "Writing to Disk 2 Generic Ultra HS-SD/MMC USB Device 14.832GiB…";
                    review.ProgressText = "Stage 6 of 6 · step 12 of 15 · 12:34 so far";
                    break;
            }
        }
    }

    // Our own controls, not the parts inside the theme's templates (those have names like
    // "Pill" and "PART_Popup" and are drawn by the theme, not by us).
    private static bool IsOurs(Control c) =>
        c.IsEffectivelyVisible && c.Bounds.Width > 0 && c.Bounds.Height > 0
        && !IsInsideScroller(c) && c is not ScrollBar
        && !c.GetVisualAncestors().Any(a => a is Popup or PopupRoot);

    private static double DesiredWidth(Control c) => c.DesiredSize.Width - c.Margin.Left - c.Margin.Right;

    private static IEnumerable<string> Find(Window window)
    {
        foreach (var c in window.GetVisualDescendants().OfType<Control>().Where(IsOurs))
        {
            bool isLeaf = c is TextBlock or Button or CheckBox or RadioButton or TextBox or ComboBox or NumericUpDown or Slider;

            // 1. Given less room than it asked for: its text is cut off or spills out.
            if (isLeaf && !(c is TextBlock { TextWrapping: TextWrapping.Wrap }) && string.IsNullOrEmpty(c.Name)
                && DesiredWidth(c) > c.Bounds.Width + 0.5)
                yield return $"squeezed: {Describe(c)} needs {DesiredWidth(c):0} but got {c.Bounds.Width:0}";

            // 1b. A one-line label whose whole text is wider than the room it was given. (A panel of
            //     fixed width measures its children against that width, so check 1 misses these.)
            if (c is TextBlock { TextWrapping: TextWrapping.NoWrap, TextTrimming: var trim } label && trim == TextTrimming.None
                && !string.IsNullOrEmpty(label.Text) && label.Bounds.Width > 0)
            {
                var layout = new Avalonia.Media.TextFormatting.TextLayout(label.Text,
                    new Typeface(label.FontFamily, label.FontStyle, label.FontWeight), label.FontSize, null);
                double room = label.Bounds.Width - label.Padding.Left - label.Padding.Right;
                if (layout.Width > room + 0.5)
                    yield return $"text cut off: {Describe(c)} needs {layout.Width:0} but got {room:0}";
            }

            // 2. Sticks out of the layout panel it sits in, sideways.
            // (A negative margin is allowed to reach out on purpose.)
            if (string.IsNullOrEmpty(c.Name) && c.GetVisualParent() is Panel parent && parent.Bounds.Width > 0
                && (c.Bounds.Right > parent.Bounds.Width - Math.Min(0, c.Margin.Right) + 0.5
                    || c.Bounds.X < Math.Min(0, c.Margin.Left) - 0.5))
                yield return $"outside its panel: {Describe(c)} spans {c.Bounds.X:0}..{c.Bounds.Right:0} in {Describe(parent)} of width {parent.Bounds.Width:0}";
        }
    }

    // 4. Text typed in a box that is too narrow to show all of it. (Text boxes, including the
    //    ones inside number boxes, scroll sideways when the text does not fit.)
    private static IEnumerable<string> FindClippedBoxes(Window window)
    {
        foreach (var box in window.GetVisualDescendants().OfType<TextBox>()
                     .Where(b => b.IsEffectivelyVisible && b.Bounds.Width > 0 && !b.GetVisualAncestors().Any(a => a is Popup or PopupRoot)))
        {
            var scroller = box.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
            if (scroller is { Viewport.Width: > 0 } && scroller.Extent.Width > scroller.Viewport.Width + 2)
                yield return $"text cut off in box: \"{box.Text}\" needs {scroller.Extent.Width:0} but the box shows {scroller.Viewport.Width:0}";
        }
    }

    // 5. A drop-down whose chosen item does not fit in the box.
    private static IEnumerable<string> FindClippedDropDowns(Window window)
    {
        foreach (var box in window.GetVisualDescendants().OfType<ComboBox>()
                     .Where(b => b.IsEffectivelyVisible && b.Bounds.Width > 0 && !b.GetVisualAncestors().Any(a => a is Popup or PopupRoot)))
        {
            var shown = box.GetVisualDescendants().OfType<ContentControl>().FirstOrDefault(c => c.Name == "ContentPresenter");
            if (shown is not null && shown.DesiredSize.Width > shown.Bounds.Width + 0.5)
                yield return $"drop-down cut off: \"{box.SelectedItem}\" needs {shown.DesiredSize.Width:0} but the box shows {shown.Bounds.Width:0}";
        }
    }

    // Parts inside a scrolling area are meant to extend past it.
    private static bool IsInsideScroller(Visual v) =>
        v.GetVisualAncestors().Any(a => a is ScrollContentPresenter && a.GetVisualAncestors().OfType<ScrollViewer>().First() is { Name: not "PageScroller" });

    private static string Describe(Control c)
    {
        var text = c switch
        {
            TextBlock t => $" \"{t.Text}\"",
            ContentControl cc when cc.Content is string s => $" \"{s}\"",
            _ => "",
        };
        return $"{c.GetType().Name}{(string.IsNullOrEmpty(c.Name) ? "" : "#" + c.Name)}{text}";
    }
}
