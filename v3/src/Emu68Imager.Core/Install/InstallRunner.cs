// Makes an image file from an install request, in the current imager's order (Write-ImageCreation):
// the file system, the downloads, the files for each partition, then the disk itself.
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.Disk.Writing;
using Emu68Imager.Core.Downloads;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.Core.Install;

/// <summary>Something that stops the install, in words for the user.</summary>
public sealed class InstallFailedException(string message) : Exception(message);

public static class InstallRunner
{
    /// <param name="atOnce">How many files to download at the same time.</param>
    /// <param name="stage">Called with the name of each stage as it starts.</param>
    /// <param name="log">Every line of detail, from any thread.</param>
    /// <exception cref="InstallFailedException">A stage failed; the message says why.</exception>
    public static async Task WriteImageAsync(InstallRequest request, string imagePath, AppFolders folders,
        Downloader downloader, int atOnce, Action<string> stage, Action<string> log, CancellationToken cancel = default)
    {
        var problems = InstallBuilder.Problems(request);
        if (problems.Count > 0)
            throw new InstallFailedException(string.Join(Environment.NewLine, problems));

        stage("Getting the Amiga file system");
        var sheet = request.Sheet;
        await Downloading(() => AmigaFileSystems.FetchAsync(sheet, downloader, folders.Downloads, folders.AmigaFileSystems, cancel));

        stage("Downloading");
        var downloads = InstallBuilder.Downloads(sheet, request.Packages, request.Context.KickstartVersion);
        await Downloading(() => downloader.FetchAsync(downloads, request.DownloadsFolder, atOnce, cancel));

        stage("Preparing the files");
        var files = await Task.Run(() => InstallBuilder.Build(request, log, cancel), cancel).ConfigureAwait(false);

        stage("Writing the image");
        // The user's own file systems are used before the ones the imager fetches.
        var fileSystems = AmigaFileSystems.Find(sheet, folders.FileSystems, folders.AmigaFileSystems);
        var plan = DiskWritePlan.ForImage(request.Layout, imagePath, fileSystems, files);
        foreach (var note in plan.Notes)
            log(note);
        if (plan.Problems.Count > 0)
            throw new InstallFailedException(string.Join(Environment.NewLine, plan.Problems));

        var writer = new HstDiskWriter();
        writer.Message += (_, line) => log(line);
        if (await writer.Run(plan.Steps, cancel).ConfigureAwait(false) is { } error)
            throw new InstallFailedException(error);
    }

    private static async Task Downloading(Func<Task> fetch)
    {
        try
        {
            await fetch().ConfigureAwait(false);
        }
        catch (DownloadFailedException e)
        {
            throw new InstallFailedException("These files couldn't be downloaded:" + Environment.NewLine + e.Message);
        }
    }
}
