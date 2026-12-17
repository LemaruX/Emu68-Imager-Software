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
using Hst.Imager.Core;
using Hst.Imager.Core.Commands;
using Hst.Imager.Core.Commands.FsCommands;
using Hst.Imager.Core.Commands.GptCommands;
using Hst.Imager.Core.Models;
using Hst.Imager.Core.UaeMetadatas;
using Microsoft.Extensions.Logging.Abstractions;

namespace Emu68Imager.Core.Disk.Writing;

public sealed class HstDiskWriter
{
    private readonly bool _physicalDrives;

    /// <param name="physicalDrives">
    /// True to write to a physical disk (needs administrator rights); false for image files only.
    /// </param>
    public HstDiskWriter(bool physicalDrives = false) => _physicalDrives = physicalDrives;

    /// <summary>A line for the log: which step is running ("(#3/#12) ...") and HST Imager's own messages.</summary>
    public event EventHandler<string>? Message;

    /// <summary>
    /// Runs the steps in order. Returns null when all of them worked, otherwise what went wrong
    /// (and no later step is run).
    /// </summary>
    public async Task<string?> Run(IReadOnlyList<DiskStep> steps, CancellationToken token = default)
    {
        for (int i = 0; i < steps.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var step = steps[i];
            Message?.Invoke(this, $"(#{i + 1}/#{steps.Count}) - Running command {step.CommandText}");

            List<IPhysicalDrive> drives = _physicalDrives ? await ListDrives().ConfigureAwait(false) : [];
            try
            {
                using var helper = new CommandHelper(NullLogger<ICommandHelper>.Instance, isAdministrator: _physicalDrives,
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
        (await new PhysicalDriveManagerFactory(NullLoggerFactory.Instance).Create()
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
        CreateImageStep s => new CreateDiskCommand(NullLogger<CreateDiskCommand>.Instance, helper, s.ImagePath,
            Bytes(s.SizeBytes), compatibleSize: false),

        // The console app's defaults: the whole source, 5 retries, no verify, no force.
        WriteImageStep s => new WriteCommand(NullLogger<WriteCommand>.Instance, helper, drives, s.SourcePath, s.DiskPath,
            new Size(), retries: 5, verify: false, force: false, skipZeroFilled: false, start: null),

        InitPartitionTableStep { Type: DiskType.Gpt } s => new GptInitCommand(NullLogger<GptInitCommand>.Instance, helper,
            drives, s.DiskPath),
        InitPartitionTableStep s => new MbrInitCommand(NullLogger<MbrInitCommand>.Instance, helper, drives, s.DiskPath),

        AddTablePartitionStep { Type: DiskType.Gpt } s => new GptPartAddCommand(NullLogger<GptPartAddCommand>.Instance, helper,
            drives, s.DiskPath, s.TableCode, s.Name, Bytes(s.SizeBytes), s.StartSector, endSector: null),
        AddTablePartitionStep s => new MbrPartAddCommand(NullLogger<MbrPartAddCommand>.Instance, helper, drives,
            s.DiskPath, s.TableCode, Bytes(s.SizeBytes), s.StartSector, endSector: null, active: false),

        FormatFat32Step { Type: DiskType.Gpt } s => new GptPartFormatCommand(NullLogger<GptPartFormatCommand>.Instance, helper,
            drives, s.DiskPath, s.PartitionNumber, GptPartType.Fat32, s.VolumeName),
        FormatFat32Step s => new MbrPartFormatCommand(NullLogger<MbrPartFormatCommand>.Instance, helper, drives,
            s.DiskPath, s.PartitionNumber, s.VolumeName, fileSystem: null),

        RdbInitStep s => new RdbInitCommand(NullLogger<RdbInitCommand>.Instance, helper, drives, s.HostPath,
            name: null, new Size(), chs: null, rdbBlockLo: 0),

        RdbAddFileSystemStep s => new RdbFsAddCommand(NullLogger<RdbFsAddCommand>.Instance, helper, drives,
            s.HostPath, s.FileSystemPath, s.DosType, fileSystemName: null, version: null, revision: null),

        RdbAddPartitionStep s => new RdbPartAddCommand(NullLogger<RdbPartAddCommand>.Instance, helper, drives,
            s.HostPath, s.DeviceName, s.DosType, Bytes(s.SizeBytes), reserved: null, preAlloc: null, Number(s.Buffers),
            Number(s.MaxTransfer), Number(s.Mask), s.NoMount, s.Bootable, Priority(s.Priority), fileSystemBlockSize: 512,
            useExperimental: false, startCylinder: null),

        RdbFormatStep s => new RdbPartFormatCommand(NullLogger<RdbPartFormatCommand>.Instance, helper, drives,
            s.HostPath, s.PartitionNumber, s.VolumeName, nonRdb: false, chs: null, dosType: null),

        MakeDirectoryStep s => new FsMkDirCommand(helper, drives, s.Path),

        CopyFilesStep s => new FsCopyCommand(NullLogger<FsCopyCommand>.Instance, helper, drives,
            System.IO.Path.Combine(s.SourceFolder, "*"), s.Destination, recursive: true, skipAttributes: false, quiet: false,
            makeDirectory: true, forceOverwrite: true, uaeMetadata: s.UaeFsDb ? UaeMetadata.UaeFsDb : UaeMetadata.Auto),

        _ => throw new NotSupportedException(step.GetType().Name),
    };
}
