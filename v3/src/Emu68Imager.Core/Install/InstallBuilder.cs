// Prepares everything that goes onto the disk, in one folder per partition, by running the install
// steps in the order of the current imager's Write-ImageCreation. The files must already be
// downloaded (DownloadPlan), and the media, ROMs and user files found; the disk itself is written
// afterwards (DiskWritePlan) from the folders this fills.
using Emu68Imager.Core.Archives;
using Emu68Imager.Core.Boot;
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.Disk.Writing;
using Emu68Imager.Core.Display;
using Emu68Imager.Core.Downloads;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Network;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.Core.Install;

/// <summary>Everything chosen and found for one install.</summary>
public sealed record InstallRequest
{
    public required InputDataSheet Sheet { get; init; }

    /// <summary>The version choices; its FullPicasso96, RoadshowFiles and MiamiFiles say what <see cref="UserFiles"/> holds.</summary>
    public required PackageContext Context { get; init; }

    /// <summary>From <see cref="PackageCatalog.ToInstall"/>.</summary>
    public required IReadOnlyList<PackageToInstall> Packages { get; init; }

    public required DiskLayout Layout { get; init; }

    /// <summary>config.txt and cmdline.txt choices.</summary>
    public required BootSettings Boot { get; init; }

    public required KickstartSearch Kickstarts { get; init; }

    /// <summary>The downloads folder, holding every file of <see cref="InstallBuilder.Downloads"/>.</summary>
    public required string DownloadsFolder { get; init; }

    /// <summary>Where the partition folders are made. Folders already there with their names are replaced.</summary>
    public required string WorkFolder { get; init; }

    /// <summary>Enable Bup Test on first boot.</summary>
    public bool BusTest { get; init; }

    // The rest is only used when Workbench is installed.
    public IReadOnlyCollection<string> Languages { get; init; } = ["English"];
    public string IconSet { get; init; } = "";
    public IReadOnlyList<PackageLocation> Locations { get; init; } = [];
    public IReadOnlyList<InstallMediaNeeded> MediaNeeded { get; init; } = [];
    public IReadOnlyList<FoundMedia> Media { get; init; } = [];

    /// <summary>The user's own files by package name, e.g. "Roadshow - Full".</summary>
    public IReadOnlyDictionary<string, string> UserFiles { get; init; } = new Dictionary<string, string>();

    public WorkbenchScreenMode? ScreenMode { get; init; }
    public int ColourDepth { get; init; }
    public IReadOnlyList<P96Resolution> P96Resolutions { get; init; } = [];
    public string? Ssid { get; init; }
    public string? WifiPassword { get; init; }
    public bool WorkbenchBackdrop { get; init; }
}

public enum InstallPage { AmigaOs, Software, Display, Disk }

public sealed record InstallProblem(string Message, InstallPage Page);

public static class InstallBuilder
{
    private const string SupportingFiles = "SupportingFiles.zip";

    /// <summary>What has to be in the downloads folder before <see cref="Build"/>.</summary>
    public static IReadOnlyList<Download> Downloads(InputDataSheet sheet, IReadOnlyList<PackageToInstall> packages,
        string kickstartVersion) =>
        DownloadPlan.For(sheet, Selected(packages), kickstartVersion);

    /// <summary>Why the install can't be prepared, in words for the user. Empty when it can.</summary>
    public static IReadOnlyList<string> Problems(InstallRequest r) => Checks(r).Select(p => p.Message).ToList();

    /// <summary><see cref="Problems"/>, each with the page where it is put right.</summary>
    public static IReadOnlyList<InstallProblem> Checks(InstallRequest r)
    {
        var problems = new List<InstallProblem>();
        if (r.Kickstarts.Main is null)
            problems.Add(new($"No Kickstart ROM for Workbench {r.Context.KickstartVersion} was found.", InstallPage.AmigaOs));
        if (r.Context.InstallOsFiles)
        {
            if (r.ScreenMode is null)
                problems.Add(new("No Workbench screen mode is chosen.", InstallPage.Display));
            var found = r.Media.Where(m => m.IsFound).Select(m => m.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var needed in r.MediaNeeded.Where(n => !found.Contains(n.Name)))
                problems.Add(new($"The install media {needed.FriendlyName} wasn't found.", InstallPage.AmigaOs));
        }
        return problems;
    }

    /// <returns>The folders for <see cref="DiskWritePlan"/>.</returns>
    /// <exception cref="InvalidOperationException">There are <see cref="Problems"/>.</exception>
    public static InterimFiles Build(InstallRequest r, Action<string>? log = null, CancellationToken cancel = default)
    {
        var problems = Problems(r);
        if (problems.Count > 0)
            throw new InvalidOperationException(string.Join(Environment.NewLine, problems));

        var installOs = r.Context.InstallOsFiles;
        var version = r.Context.KickstartVersion;
        var selected = Selected(r.Packages);
        var choices = new FileChoices(version, r.Languages, r.IconSet);
        var drives = new InterimDrives(r.WorkFolder);

        void Step(string name)
        {
            cancel.ThrowIfCancellationRequested();
            log?.Invoke(name);
        }

        Step("Creating the partition folders");
        CreateDriveFolders(r.Layout, installOs, drives);

        OsInstallResult os = new();
        if (installOs)
        {
            Step("Installing Workbench");
            var needed = r.MediaNeeded.ToDictionary(n => n.Name, StringComparer.OrdinalIgnoreCase);
            var media = r.Media.Where(m => m.IsFound).ToDictionary(m => m.Name, m => new MediumToUse(m.Path!, m.InstallMedia,
                needed.GetValueOrDefault(m.Name)?.ArchiveInArchive ?? "", needed.GetValueOrDefault(m.Name)?.ArchiveInArchivePassword ?? ""),
                StringComparer.OrdinalIgnoreCase);
            os = OsInstaller.Install(OsInstaller.Files(r.Sheet, choices), media, drives, r.WorkbenchBackdrop);

            Step("Making folders and icons");
            FolderIcons.Write(r.Sheet, choices, r.Layout, PackageFiles.Folders(r.Sheet, selected, version, r.Locations),
                os.DefaultIcons, drives, r.ScreenMode!.Height);
        }

        Step("Installing packages");
        var shipped = Path.Combine(r.WorkFolder, ".shipped");   // no volume name can have a dot
        ShippedArchives.WriteTo(shipped);
        var sources = PackageInstaller.Sources(PackageFiles.For(r.Sheet, selected, choices, r.Locations), r.DownloadsFolder,
            Downloads(r.Sheet, r.Packages, version).Select(d => d.FileName),
            UserFiles.LocalSources(r.Sheet, selected, shipped, r.UserFiles));
        var bootChoices = new BootFileChoices(r.Boot, r.BusTest, r.Context.Emu68VersionType == "Release",
            r.Kickstarts.Main!.Fat32Name, "", r.Sheet["ScreenModes"]);
        var packageIcons = new List<IconToChange>();
        foreach (var source in sources)
        {
            cancel.ThrowIfCancellationRequested();
            PackageInstaller.Install(source, drives, bootChoices, packageIcons);
        }

        if (installOs)
        {
            using var supporting = PackageArchive.Open(Path.Combine(r.DownloadsFolder, SupportingFiles));

            Step("Changing icons");
            IconChanges.Write(os.IconsToChange.Concat(packageIcons),
                PackageFiles.InfoFileChanges(r.Sheet, selected, version, r.Locations), supporting, drives);

            Step("Writing the screen mode settings");
            ScreenModeInstaller.Write(ScreenModeFiles.Build(r.ScreenMode!, r.ColourDepth,
                ScreenModes.FromSheet(r.Sheet).WorkbenchModes, r.P96Resolutions, r.Context.FullPicasso96), drives);

            Step("Changing the Amiga scripts");
            ScriptEditor.Write(PackageFiles.ScriptChanges(r.Sheet, selected, version),
                PackageFiles.PathScripts(r.Sheet, selected, version, r.Locations), os.Scripts, supporting, drives, r.Boot.ImagerVersion);

            Step("Writing the Wi-Fi settings");
            WirelessInstaller.Write(r.Ssid, r.WifiPassword, drives);

            Step("Writing the icon tidying script");
            IconCleanInstaller.Write(r.Layout.AmigaPartitions.Select(p => p.Amiga!.VolumeName), drives);
        }

        Step("Copying the Kickstart ROMs");
        KickstartInstaller.Write(r.Kickstarts.Found, installOs, drives);

        return new InterimFiles(r.WorkFolder, installOs);
    }

    private static HashSet<string> Selected(IEnumerable<PackageToInstall> packages) =>
        packages.Where(p => p.Selected).Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

    // One folder for each partition that gets files, named as DiskWritePlan looks for it (Add-InterimDriveFolders).
    private static void CreateDriveFolders(DiskLayout layout, bool installOs, InterimDrives drives)
    {
        var names = layout.Area.Partitions.Where(p => p.Kind == PartitionKind.Fat32).Select(p => p.VolumeName).ToList();
        if (installOs)
            names.AddRange(layout.AmigaPartitions.Select(p => p.IsDefault ? InterimFiles.WorkbenchFolderName : p.Amiga!.VolumeName));
        foreach (var name in names)
        {
            var folder = Path.Combine(drives.Root, name);
            AppFolders.DeleteFolder(folder);
            drives.CreateFolder(folder);
        }
    }
}
