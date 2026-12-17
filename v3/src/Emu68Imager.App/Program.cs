using Avalonia;
using System;
using Emu68Imager.Core.Disk.Writing;

namespace Emu68Imager.App;

class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    // "--disk-job <folder>": the copy started with administrator rights to write a disk. It has no window.
    [STAThread]
    public static int Main(string[] args)
    {
        if (args is [DiskJobWorker.Argument, var folder])
            return DiskJobWorker.RunAsync(folder, DiskJob.RunHere).GetAwaiter().GetResult();
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
