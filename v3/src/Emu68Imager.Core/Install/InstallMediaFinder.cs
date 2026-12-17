// Finds the user's Workbench install media in a folder, as the current imager's Get-OSSources (what
// is needed), Compare-ADFHashes (ADFs, recognised by MD5) and Compare-CDHashes (the OS 3.9 CD,
// recognised by a few of its files, and the Boing Bag archives, by MD5) do.
//
// Deliberate differences from the current imager:
// - Media that are needed but not found are always listed as missing; the current imager's CD check
//   never lists any (ORIGINAL-IMAGER-ISSUES.md 20).
// - There's no limit of 500 files, and CD images and archives are picked by their extension
//   (.iso, .lha) rather than by the name containing "iso" or "lha" anywhere.
using System.Security.Cryptography;
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Install;

/// <summary>One piece of install media the chosen Workbench needs.</summary>
/// <param name="Name">Its name in the input data (SourceLocation / ADF_Name), e.g. "Workbench3_1".</param>
/// <param name="SourceType">"ADF", "CD", "Archive" or "ArchiveInArchive".</param>
/// <param name="ArchiveInArchive">Files inside it that are archives themselves, joined with ", ".</param>
public sealed record InstallMediaNeeded(string Name, string SourceType, string FriendlyName, string ArchiveInArchive, string ArchiveInArchivePassword);

/// <summary>What was found for one piece of install media.</summary>
/// <param name="Path">The file, or null if it wasn't found.</param>
/// <param name="InstallMedia">"Disk", "CD" or "Archive", from the matching InstallMediaHashes row.</param>
/// <param name="Source">Who made it, e.g. "Cloanto" (ADFSource).</param>
public sealed record FoundMedia(string Name, string FriendlyName, string? Path, string Hash, string InstallMedia, string Source)
{
    public bool IsFound => Path is not null;
}

public static class InstallMediaFinder
{
    /// <summary>The size of a double-density ADF, the only files checked for ADFs.</summary>
    public const long AdfSize = 901120;

    /// <summary>The install media the chosen Workbench, icon set and languages need (Get-OSSources).</summary>
    /// <param name="diskType">"MBR" or "GPT": icons for the FAT32 drives come from media too.</param>
    public static IReadOnlyList<InstallMediaNeeded> Needed(InputDataSheet sheet, FileChoices choices, string diskType)
    {
        var friendlyNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in sheet["InstallMediaHashes"])
            friendlyNames[row["ADF_Name"]] = row["FriendlyName"];   // the last one wins, as in the current imager

        var sources = sheet["OSSources"].Where(r => PackageFiles.IsFor(r, choices))
            .Select(r => (Location: r["SourceLocation"], Type: r["SourceType"], Aia: r["ArchiveinArchiveName"], Password: r["ArchiveinArchivePassword"]))
            .Concat(sheet["DiskIcons"].Where(r => PackageFiles.IsFor(r, choices))
                .Where(r => r["DiskType"].Split(',').Select(t => t.Trim()) is var types
                            && (types.Contains("Amiga") || types.Contains(diskType, StringComparer.OrdinalIgnoreCase)))
                .Where(r => r["IconType"] != "RamDisk")
                .Select(r => (Location: r["IconSource"], Type: r["InstallMedia"], Aia: "", Password: "")));

        return sources
            .GroupBy(s => (Type: s.Type.ToLowerInvariant(), Location: s.Location.ToLowerInvariant()))
            .Select(g => new InstallMediaNeeded(g.First().Location, g.First().Type,
                friendlyNames.GetValueOrDefault(g.First().Location, ""),
                string.Join(", ", g.Select(s => s.Aia).Where(a => a.Length > 0).Distinct()),
                string.Join(", ", g.Select(s => s.Password).Where(p => p.Length > 0).Distinct())))
            .ToList();
    }

    /// <summary>
    /// Finds the needed ADFs in a folder and its subfolders (Compare-ADFHashes). Where several
    /// files match, the one whose InstallMediaHashes row has the lowest Sequence is used.
    /// </summary>
    public static IReadOnlyList<FoundMedia> FindAdfs(InputDataSheet sheet, IEnumerable<InstallMediaNeeded> needed, string folder)
    {
        var hashes = new Dictionary<string, string>();
        var candidates = Files(folder).Where(f => new FileInfo(f).Length == AdfSize).ToList();
        var results = new List<FoundMedia>();
        foreach (var target in needed.Where(n => n.SourceType.Equals("ADF", StringComparison.OrdinalIgnoreCase)))
        {
            var rules = sheet["InstallMediaHashes"].Where(r => r["ADF_Name"].Equals(target.Name, StringComparison.OrdinalIgnoreCase)).ToList();
            FoundMedia? best = null;
            var bestSequence = int.MaxValue;
            foreach (var file in candidates)
            {
                if (!hashes.TryGetValue(file, out var hash))
                    hashes[file] = hash = Md5(file);
                var rule = rules.FirstOrDefault(r => r["Hash"].Equals(hash, StringComparison.OrdinalIgnoreCase));
                if (rule is null || rule.GetInt("Sequence") is not { } sequence || sequence >= bestSequence)
                    continue;
                bestSequence = sequence;
                best = new FoundMedia(target.Name, rule["FriendlyName"], file, hash, rule["InstallMedia"], rule["ADFSource"]);
                if (sequence == 1)
                    break;
            }
            results.Add(best ?? Missing(target));
        }
        return results;
    }

    /// <summary>
    /// Finds the OS 3.9 CD and its archives (Compare-CDHashes): a CD image matches when it has all
    /// the files a FileCheck row lists, with the listed total size; an archive matches by MD5.
    /// </summary>
    public static IReadOnlyList<FoundMedia> FindCdMedia(InputDataSheet sheet, IEnumerable<InstallMediaNeeded> needed, string kickstartVersion, string folder)
    {
        var files = Files(folder).ToList();
        var images = files.Where(f => f.EndsWith(".iso", StringComparison.OrdinalIgnoreCase)).ToList();
        var archives = files.Where(f => f.EndsWith(".lha", StringComparison.OrdinalIgnoreCase)).ToList();
        var entries = new Dictionary<string, List<ISOItem>>();
        var hashes = new Dictionary<string, string>();
        var results = new List<FoundMedia>();

        var rules = sheet["InstallMediaHashes"].Where(r => r["WorkbenchVersion"].Split(',').Select(v => v.Trim()).Contains(kickstartVersion));
        foreach (var rule in rules)
        {
            if (rule["TypeofCheck"] == "FileCheck")
            {
                var wanted = rule["FilesChecked"].Split(',').ToHashSet(StringComparer.OrdinalIgnoreCase);
                var details = rule["FileCheckDetails"].Split(',');
                foreach (var image in images)
                {
                    if (!entries.TryGetValue(image, out var list))
                        entries[image] = list = ISOExtractor.GetEntries(image);
                    var matching = list.Where(e => wanted.Contains(e.Path)).ToList();
                    if (matching.Count == int.Parse(details[2]) && matching.Sum(e => (long)e.Size) == long.Parse(details[0]))
                    {
                        results.Add(new FoundMedia(rule["ADF_Name"], rule["FriendlyName"], image, "", rule["InstallMedia"], rule["ADFSource"]));
                        break;
                    }
                }
            }
            else if (rule["TypeofCheck"] == "Hash")
            {
                foreach (var archive in archives)
                {
                    if (!hashes.TryGetValue(archive, out var hash))
                        hashes[archive] = hash = Md5(archive);
                    if (rule["Hash"].Equals(hash, StringComparison.OrdinalIgnoreCase))
                    {
                        results.Add(new FoundMedia(rule["ADF_Name"], rule["FriendlyName"], archive, hash, rule["InstallMedia"], rule["ADFSource"]));
                        break;
                    }
                }
            }
        }

        foreach (var target in needed.DistinctBy(n => n.Name, StringComparer.OrdinalIgnoreCase))
            if (!results.Any(r => r.Name.Equals(target.Name, StringComparison.OrdinalIgnoreCase)))
                results.Add(Missing(target));
        return results;
    }

    private static FoundMedia Missing(InstallMediaNeeded target) => new(target.Name, target.FriendlyName, null, "", "", "");

    private static IEnumerable<string> Files(string folder) =>
        Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 })
                .Order(StringComparer.Ordinal)
            : [];

    private static string Md5(string file)
    {
        using var stream = File.OpenRead(file);
        return Convert.ToHexString(MD5.HashData(stream));
    }
}
