// Starts the real app headless (no window on screen) so the tests can lay out the pages
// with the real fonts and styles.
using Avalonia;
using Avalonia.Headless;
using Emu68Imager.App;

[assembly: AvaloniaTestApplication(typeof(Emu68Imager.App.Tests.TestAppBuilder))]

namespace Emu68Imager.App.Tests;

public class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia()
        .WithInterFont()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
