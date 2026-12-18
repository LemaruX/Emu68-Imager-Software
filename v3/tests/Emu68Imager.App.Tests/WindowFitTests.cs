// Windows made for a big screen are made smaller on a small one (or a high scaling), and still open.
using Avalonia.Headless.XUnit;
using Emu68Imager.App.ViewModels;
using Emu68Imager.App.Views;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.Tests;

public class WindowFitTests
{
    [Fact]
    public void A_window_that_fits_the_screen_is_left_alone()
    {
        var (w, h, minW, minH) = WindowFit.Limit(1200, 820, 900, 600, 1920, 1040);

        Assert.Equal((1200d, 820d, 900d, 600d), (w, h, minW, minH));
    }

    [Fact]
    public void The_main_window_is_smaller_on_a_1080p_screen_at_150_percent()
    {
        // 1920x1080 at 150% is 1280x720 to work with (a little less for the taskbar).
        var (w, h, _, minH) = WindowFit.Limit(1200, 820, 900, 600, 1280, 680);

        Assert.Equal(1200d, w);
        Assert.Equal(680 - WindowFit.FrameAllowance, h);
        Assert.Equal(600d, minH);
    }

    [Fact]
    public void The_smallest_size_stops_a_tiny_screen_making_the_window_unusable()
    {
        // A 1366x768 screen at 150% is 911x512.
        var (w, h, minW, minH) = WindowFit.Limit(1200, 820, 900, 600, 911, 512 - 40);

        Assert.True(w <= 911 && w >= WindowFit.Smallest);
        Assert.True(h <= 512 && h >= WindowFit.Smallest);
        Assert.True(minW <= w && minH <= h);
    }

    [AvaloniaFact]
    public void The_windows_open_with_the_fit_applied()
    {
        var folders = new AppFolders(Path.Combine(Path.GetTempPath(), "fit-test-" + Guid.NewGuid().ToString("N")));
        var options = new OptionsWindow
        {
            DataContext = new OptionsViewModel(folders, new AppPreferences(), _ => Task.FromResult(true),
                () => Task.FromResult(""), () => Task.FromResult("")),
        };
        var main = new MainWindow { DataContext = new MainViewModel(TestDisks.List) };

        options.Show();
        main.Show();

        Assert.True(options.Bounds.Width > 0 && main.Bounds.Width > 0);
        options.Close();
        main.Close();
    }
}
