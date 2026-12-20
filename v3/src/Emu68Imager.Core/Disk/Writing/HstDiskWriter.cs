// Runs disk steps with the Hst.Imager.Core library, as the current imager runs them with
// "hst.imager script": one command at a time, stopping at the first that fails. Each command gets
// its own command helper, as the console app does, with the console app's default settings
// (sparse image files; a cache for file copying).
// To write to a physical disk the writer has to run with administrator rights; it then lists the
// removable disks before each command, as the console app does when it is run as administrator.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Emu68Imager.Core.Install;
using Hst.Imager.Core;
using Hst.Imager.Core.Commands;
using Hst.Imager.Core.Commands.FsCommands;
using Hst.Imager.Core.Commands.GptCommands;
using Hst.Imager.Core.Models;
using Hst.Imager.Core.UaeMetadatas;
using Microsoft.Extensions.Logging;

namespace Emu68Imager.Core.Disk.Writing;

public sealed class HstDiskWriter
{
    private readonly bool _physicalDrives;
    private readonly string? _workFolder;

    // The current folder belongs to the whole program, so only one write at a time may change it.
    private static readonly SemaphoreSlim OneWrite = new(1, 1);

    /// <param name="physicalDrives">
    /// True to write to a physical disk (needs administrator rights); false for image files only.
    /// </param>
    /// <param name="workFolder">
    /// A folder the imager can write to. HST Imager makes its scratch files ("hst-imager.layer-*.bin") in the
    /// program's current folder, which is "/" when a Mac app is opened from Finder, and that can't be written.
    /// While the steps run, the current folder is this one (the system's temporary folder when null).
    /// </param>
    public HstDiskWriter(bool physicalDrives = false, string? workFolder = null)
    {
        _physicalDrives = physicalDrives;
        _workFolder = workFolder;
    }

    /// <summary>A line for the log: which step is running ("(#3/#12) ...") and HST Imager's own messages.</summary>
    public event EventHandler<string>? Message;

    /// <summary>
    /// Runs the steps in order. Returns null when all of them worked, otherwise what went wrong
    /// (and no later step is run).
    /// </summary>
    public async Task<string?> Run(IReadOnlyList<DiskStep> steps, CancellationToken token = default)
    {
        await OneWrite.WaitAsync(token).ConfigureAwait(false);
        string before = Environment.CurrentDirectory;
        try
        {
            string work = _workFolder ?? Path.GetTempPath();
            Directory.CreateDirectory(work);
            Environment.CurrentDirectory = work;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // Carry on from where we are; HST Imager reports it if it still can't write there.
        }
        try
        {
            return await RunSteps(steps, token).ConfigureAwait(false);
        }
        finally
        {
            try { Environment.CurrentDirectory = before; } catch (IOException) { } catch (UnauthorizedAccessException) { }
            OneWrite.Release();
        }
    }

    private async Task<string?> RunSteps(IReadOnlyList<DiskStep> steps, CancellationToken token)
    {
        for (int i = 0; i < steps.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var step = steps[i];
            Message?.Invoke(this, $"(#{i + 1}/#{steps.Count}) - Running command {step.CommandText}");

            List<IPhysicalDrive> drives = _physicalDrives ? await ListDrives().ConfigureAwait(false) : [];
            try
            {
                using var helper = new CommandHelper(Log<ICommandHelper>(), isAdministrator: _physicalDrives,
                    createSparseFiles: true, useCache: step is CopyFilesStep or MakeDirectoryStep, cacheType: CacheType.Disk);
                if (await RunOne(step, helper, drives, token).ConfigureAwait(false)
                    is { } error)
                    return $"Step {i + 1} of {steps.Count} failed ({step.CommandText}): {error}";
            }
            finally
            {
                foreach (var drive in drives)
                    drive.Dispose();
            }
        }
        return null;
    }

    // Removable disks only, as the console app lists them unless told to list every disk.
    private static async Task<List<IPhysicalDrive>> ListDrives() =>
        (await new PhysicalDriveManagerFactory(HstLogging.Factory).Create()
            .GetPhysicalDrives(all: false).ConfigureAwait(false)).ToList();

    private async Task<string?> RunOne(DiskStep step, ICommandHelper helper, IEnumerable<IPhysicalDrive> drives,
        CancellationToken token)
    {
        var command = Create(step, helper, drives);
        command.InformationMessage += (_, m) => Message?.Invoke(this, m);
        command.WarningMessage += (_, m) => Message?.Invoke(this, m);

        var result = await command.Execute(token).ConfigureAwait(false);
        return result.IsFaulted ? $"{result.Error}" : null;
    }

    // The detailed log, when it is on (HstLogging); otherwise the library's messages are dropped.
    private static ILogger<T> Log<T>() => HstLogging.Factory.CreateLogger<T>();

    private static Size Bytes(long value) => new(value, Unit.Bytes);

    private static uint? Number(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = text.Trim();
        return text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? Convert.ToUInt32(text[2..], 16)
            : uint.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);
    }

    private static int? Priority(string text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;

    // The values the console app passes when a script line leaves an option out are used for the
    // options the current imager leaves out (e.g. --block-size 512, --rdb-block-lo 0).
    private static CommandBase Create(DiskStep step, ICommandHelper helper, IEnumerable<IPhysicalDrive> drives) => step switch
    {
        CreateImageStep s => new CreateDiskCommand(Log<CreateDiskCommand>(), helper, s.ImagePath,
            Bytes(s.SizeBytes), compatibleSize: false),

        // The console app's defaults: the whole source, 5 retries, no verify, no force.
        WriteImageStep s => new WriteCommand(Log<WriteCommand>(), helper, drives, s.SourcePath, s.DiskPath,
            new Size(), retries: 5, verify: false, force: false, skipZeroFilled: false, start: null),

        InitPartitionTableStep { Type: DiskType.Gpt } s => new GptInitCommand(Log<GptInitCommand>(), helper,
            drives, s.DiskPath),
        InitPartitionTableStep s => new MbrInitCommand(Log<MbrInitCommand>(), helper, drives, s.DiskPath),

        AddTablePartitionStep { Type: DiskType.Gpt } s => new GptPartAddCommand(Log<GptPartAddCommand>(), helper,
            drives, s.DiskPath, s.TableCode, s.Name, Bytes(s.SizeBytes), s.StartSector, endSector: null),
        AddTablePartitionStep s => new MbrPartAddCommand(Log<MbrPartAddCommand>(), helper, drives,
            s.DiskPath, s.TableCode, Bytes(s.SizeBytes), s.StartSector, endSector: null, active: false),

        FormatFat32Step { Type: DiskType.Gpt } s => new GptPartFormatCommand(Log<GptPartFormatCommand>(), helper,
            drives, s.DiskPath, s.PartitionNumber, GptPartType.Fat32, s.VolumeName),
        FormatFat32Step s => new MbrPartFormatCommand(Log<MbrPartFormatCommand>(), helper, drives,
            s.DiskPath, s.PartitionNumber, s.VolumeName, fileSystem: null),

        RdbInitStep s => new RdbInitCommand(Log<RdbInitCommand>(), helper, drives, s.HostPath,
            name: null, new Size(), chs: null, rdbBlockLo: 0),

        RdbAddFileSystemStep s => new RdbFsAddCommand(Log<RdbFsAddCommand>(), helper, drives,
            s.HostPath, s.FileSystemPath, s.DosType, fileSystemName: null, version: null, revision: null),

        RdbAddPartitionStep s => new RdbPartAddCommand(Log<RdbPartAddCommand>(), helper, drives,
            s.HostPath, s.DeviceName, s.DosType, Bytes(s.SizeBytes), reserved: null, preAlloc: null, Number(s.Buffers),
            Number(s.MaxTransfer), Number(s.Mask), s.NoMount, s.Bootable, Priority(s.Priority), fileSystemBlockSize: 512,
            useExperimental: false, startCylinder: null),

        RdbFormatStep s => new RdbPartFormatCommand(Log<RdbPartFormatCommand>(), helper, drives,
            s.HostPath, s.PartitionNumber, s.VolumeName, nonRdb: false, chs: null, dosType: null),

        MakeDirectoryStep s => new FsMkDirCommand(helper, drives, s.Path),

        CopyFilesStep s => new FsCopyCommand(Log<FsCopyCommand>(), helper, drives,
            System.IO.Path.Combine(s.SourceFolder, "*"), s.Destination, recursive: true, skipAttributes: false, quiet: false,
            makeDirectory: true, forceOverwrite: true, uaeMetadata: s.UaeFsDb ? UaeMetadata.UaeFsDb : UaeMetadata.Auto),

        _ => throw new NotSupportedException(step.GetType().Name),
    };
}
