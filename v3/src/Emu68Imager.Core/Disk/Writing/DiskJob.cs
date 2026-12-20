// Writing to a physical disk needs administrator rights. The current imager asks for them when it
// starts; v3 prepares everything as the user and only runs the disk steps with them, in a second
// copy of the imager (see DiskJobWorker and ElevatedDiskJob). A disk job is those steps and the
// disk they were made for.
using System.Text.Json;

namespace Emu68Imager.Core.Disk.Writing;

/// <summary>Runs a disk job and returns null when it worked, otherwise what went wrong.</summary>
public delegate Task<string?> DiskJobRunner(DiskJob job, Action<string> log, CancellationToken cancel);

/// <summary>The steps that set up <paramref name="Disk"/>, made for that disk.</summary>
public sealed record DiskJob(TargetDisk Disk, IReadOnlyList<DiskStep> Steps)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public const string NeedsAdministrator = "Writing to a disk needs administrator rights.";

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static DiskJob FromJson(string json) =>
        JsonSerializer.Deserialize<DiskJob>(json, Json) ?? throw new JsonException("The disk job is empty.");

    /// <summary>
    /// Null when <paramref name="expected"/> is one of the disks the imager may write to now, with the
    /// same path, model and size; otherwise why not. Run just before writing, so a card swapped in
    /// the meantime (another disk now at the same path) isn't written to.
    /// </summary>
    public static string? CheckDisk(TargetDisk expected, IReadOnlyList<TargetDisk> now)
    {
        var found = now.FirstOrDefault(d => string.Equals(d.OutputPath, expected.OutputPath, StringComparison.OrdinalIgnoreCase));
        if (found is null)
            return $"{expected.FriendlyName} isn't connected any more, so nothing was written. " +
                   "Connect it again and choose it in step 4.";
        if (found.SizeBytes != expected.SizeBytes || !string.Equals(found.Model, expected.Model, StringComparison.Ordinal))
            return $"The disk at {expected.OutputPath} is now {found.FriendlyName}, not {expected.FriendlyName}, " +
                   "so nothing was written. Choose the disk again in step 4.";
        return null;
    }

    /// <summary>
    /// Checks the disk is still the same one, then runs the steps against it. Needs administrator
    /// rights. Returns null when it worked, otherwise what went wrong.
    /// </summary>
    /// <param name="listDisks">The disks the imager may write to now (TargetDisks.List).</param>
    public async Task<string?> RunAsync(Func<IReadOnlyList<TargetDisk>> listDisks, Action<string> log, CancellationToken cancel)
    {
        if (!Environment.IsPrivilegedProcess)
            return NeedsAdministrator;
        if (CheckDisk(Disk, listDisks()) is { } changed)
            return changed;

        // As the current imager does, the blank file is made new each time.
        foreach (var step in Steps.OfType<CreateImageStep>())
            if (File.Exists(step.ImagePath))
                File.Delete(step.ImagePath);

        log($"Writing to {Disk.FriendlyName} ({Disk.OutputPath})");
        // The blank file sits in the imager's Temp folder; HST Imager's scratch files go there too.
        string? workFolder = Steps.OfType<CreateImageStep>().Select(x => Path.GetDirectoryName(x.ImagePath)).FirstOrDefault();
        var writer = new HstDiskWriter(physicalDrives: true, workFolder: workFolder);
        writer.Message += (_, line) => log(line);
        return await writer.Run(Steps, cancel).ConfigureAwait(false);
    }

    /// <summary>Runs the job in this process, which must have administrator rights.</summary>
    public static Task<string?> RunHere(DiskJob job, Action<string> log, CancellationToken cancel) =>
        job.RunAsync(TargetDisks.List, log, cancel);
}
