// Makes an image file, or sets up a physical disk, from an install request, in the current imager's
// order (Write-ImageCreation): the file system, the downloads, the files for each partition, then the disk itself.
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
        var plan = await PrepareAsync(request, folders, downloader, atOnce, stage, log,
            (fileSystems, files) => DiskWritePlan.ForImage(request.Layout, imagePath, fileSystems, files), cancel);

        stage("Writing the image");
        var writer = new HstDiskWriter(workFolder: folders.Temp);
        writer.Message += (_, line) => log(line);
        if (await writer.Run(plan.Steps, cancel).ConfigureAwait(false) is { } error)
            throw new InstallFailedException(error);
    }

    /// <summary>
    /// Prepares everything as for an image file, then wipes <paramref name="disk"/> and writes it with
    /// <paramref name="runJob"/>, which needs administrator rights (DiskJob.RunHere, or ElevatedDiskJob).
    /// The disk is checked before anything is prepared, and again just before it is written.
    /// </summary>
    /// <param name="listDisks">The disks the imager may write to now (TargetDisks.List).</param>
    public static async Task WriteDiskAsync(InstallRequest request, TargetDisk disk, AppFolders folders,
        Downloader downloader, int atOnce, Action<string> stage, Action<string> log, DiskJobRunner runJob,
        Func<IReadOnlyList<TargetDisk>> listDisks, CancellationToken cancel = default)
    {
        if (request.Layout.DiskSizeBytes > disk.SizeBytes)
            throw new InstallFailedException($"The partitions don't fit on {disk.FriendlyName}. Set them up again in step 4.");
        if (DiskJob.CheckDisk(disk, listDisks()) is { } changed)
            throw new InstallFailedException(changed);

        string wipeFile = Path.Combine(folders.Temp, "Clean.vhd");
        var plan = await PrepareAsync(request, folders, downloader, atOnce, stage, log,
            (fileSystems, files) => DiskWritePlan.ForDisk(request.Layout, disk.OutputPath, wipeFile, fileSystems, files), cancel);

        stage($"Writing to {disk.FriendlyName}");
        if (await runJob(new DiskJob(disk, plan.Steps), log, cancel).ConfigureAwait(false) is { } error)
            throw new InstallFailedException(error);
    }

    // The current imager's order: the file system, the downloads, the files for each partition,
    // then the steps that write the disk.
    private static async Task<DiskWritePlan> PrepareAsync(InstallRequest request,
        AppFolders folders, Downloader downloader, int atOnce, Action<string> stage, Action<string> log,
        Func<IReadOnlyDictionary<string, string>, InterimFiles, DiskWritePlan> makePlan, CancellationToken cancel)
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

        // The user's own file systems are used before the ones the imager fetches.
        var fileSystems = AmigaFileSystems.Find(sheet, folders.FileSystems, folders.AmigaFileSystems);
        var plan = makePlan(fileSystems, files);
        foreach (var note in plan.Notes)
            log(note);
        if (plan.Problems.Count > 0)
            throw new InstallFailedException(string.Join(Environment.NewLine, plan.Problems));
        return plan;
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
