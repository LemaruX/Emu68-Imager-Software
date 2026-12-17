// The Amiga OS page searches the Kickstart folder once it is told to, and again when it changes.
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Emu68Imager.App.ViewModels;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.Tests;

public sealed class FolderSearchTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();

    public void Dispose() => _dir.Delete(recursive: true);

    private static void WaitFor(Func<bool> done)
    {
        var until = DateTime.Now.AddSeconds(10);
        while (!done() && DateTime.Now < until)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(20);
        }
    }

    [AvaloniaFact]
    public void An_empty_folder_says_no_kickstart_was_found_and_a_missing_one_is_searched_as_empty()
    {
        var folders = new AppFolders(_dir.FullName);
        folders.Create();
        var vm = new MainViewModel(TestDisks.List, null, folders);
        var os = vm.Steps.OfType<AmigaOsViewModel>().Single();
        Assert.Equal("", os.KickstartStatus);

        vm.StartSearching();
        WaitFor(() => os.KickstartStatus.StartsWith("No Kickstart"));
        Assert.Equal("No Kickstart ROM for Workbench 3.2.3 was found.", os.KickstartStatus);
        Assert.False(os.KickstartFound);

        os.KickstartFolder = Path.Combine(_dir.FullName, "not-there");
        Assert.Equal("Searching…", os.KickstartStatus);
        WaitFor(() => os.KickstartStatus != "Searching…");
        Assert.Equal("No Kickstart ROM for Workbench 3.2.3 was found.", os.KickstartStatus);
    }
}
