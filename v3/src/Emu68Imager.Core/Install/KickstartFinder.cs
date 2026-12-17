// Finds the Kickstart ROMs in the folder the user picked, by their MD5 checksums (ROMHashes
// table), as the current imager's Compare-KickstartHashes does: the ROM the chosen Workbench
// starts from, and the ROMs WHDLoad wants. Only files of a ROM's size are read, and the search
// stops once everything has been found.
using System.Security.Cryptography;
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Install;

/// <param name="KickstartVersion">The Workbench version this ROM starts, or "" for a ROM only WHDLoad wants.</param>
/// <param name="Fat32Name">Its name on the boot partition.</param>
/// <param name="WhdLoadName">Its name in Devs/Kickstarts, or "" if WHDLoad doesn't want it.</param>
/// <param name="Path">The file, or "" when it wasn't found.</param>
/// <param name="ExcludeMessage">Why this ROM can't be used (an encrypted one), or "".</param>
public sealed record KickstartRom(string KickstartVersion, string FriendlyName, string Fat32Name, string WhdLoadName,
    string Path, string ExcludeMessage)
{
    public bool CanStartWorkbench => KickstartVersion.Length > 0 && ExcludeMessage.Length == 0;
}

public enum KickstartSearchLimit
{
    None,
    /// <summary>Too many ROM-sized files with the subfolders, so only the folder itself was searched.</summary>
    SubfoldersIgnored,
    /// <summary>Too many ROM-sized files in the folder itself, so nothing was searched.</summary>
    TooManyFiles,
}

/// <param name="Found">In the order found. An unusable ROM is only kept when no usable one was found.</param>
/// <param name="Missing">ROMs WHDLoad wants that weren't found.</param>
public sealed record KickstartSearch(IReadOnlyList<KickstartRom> Found, IReadOnlyList<KickstartRom> Missing,
    KickstartSearchLimit Limit)
{
    /// <summary>The ROM to start from, or null. The install must not run without one (issue 29).</summary>
    public KickstartRom? Main => Found.FirstOrDefault(r => r.CanStartWorkbench);
}

public static class KickstartFinder
{
    public const int DefaultMaximumFiles = 500;

    // 256 KB and 512 KB ROMs, and an Amiga Forever encrypted 512 KB ROM.
    private static readonly long[] RomSizes = [262144, 524288, 524299];

    public static KickstartSearch Find(string folder, InputDataSheet sheet, string kickstartVersion,
        int maximumFiles = DefaultMaximumFiles)
    {
        folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        var files = new List<string>();
        AddRomSizedFiles(folder, files);
        var inFolder = files.Where(f => string.Equals(Path.GetDirectoryName(f), folder, StringComparison.OrdinalIgnoreCase)).ToList();
        if (inFolder.Count > maximumFiles)
            return new KickstartSearch([], [], KickstartSearchLimit.TooManyFiles);
        var limit = KickstartSearchLimit.None;
        if (files.Count > maximumFiles)
            (files, limit) = (inFolder, KickstartSearchLimit.SubfoldersIgnored);

        var mainRows = new Dictionary<string, InputDataRow>(StringComparer.OrdinalIgnoreCase);
        var whdRows = new Dictionary<string, InputDataRow>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in sheet["ROMHashes"])
        {
            if (row["KickstartVersion"].Split(',', StringSplitOptions.TrimEntries).Contains(kickstartVersion, StringComparer.OrdinalIgnoreCase))
                mainRows[row["Hash"]] = row;
            if (row["WHDLoadName"].Length > 0)
                whdRows[row["Hash"]] = row;
        }

        var found = new List<KickstartRom>();
        var foundWhd = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool foundMain = false, foundExcluded = false;
        foreach (var file in files)
        {
            if (foundMain && foundWhd.Count == whdRows.Count)
                break;
            var hash = Hash(file);

            KickstartRom? rom = null;
            if (mainRows.TryGetValue(hash, out var main))
            {
                if (!foundMain && main["IncludeorExclude"].Equals("Include", StringComparison.OrdinalIgnoreCase))
                {
                    foundMain = true;
                    rom = Rom(main, kickstartVersion, file);
                }
                else if (!foundExcluded && main["IncludeorExclude"].Equals("Exclude", StringComparison.OrdinalIgnoreCase))
                {
                    foundExcluded = true;
                    rom = Rom(main, kickstartVersion, file);
                }
            }
            if (whdRows.TryGetValue(hash, out var whd) && foundWhd.Add(hash))
                rom = rom is null ? Rom(whd, "", file) : rom with { WhdLoadName = whd["WHDLoadName"] };
            if (rom is not null)
                found.Add(rom);
        }

        var missing = whdRows.Where(r => !foundWhd.Contains(r.Key)).Select(r => Rom(r.Value, "", "")).ToList();
        if (foundMain)
            found.RemoveAll(r => r.ExcludeMessage.Length > 0);
        return new KickstartSearch(found, missing, limit);
    }

    private static KickstartRom Rom(InputDataRow row, string version, string path) => new(version, row["FriendlyName"],
        row["FAT32Name"], row["WHDLoadName"], path,
        row["IncludeorExclude"].Equals("Exclude", StringComparison.OrdinalIgnoreCase) ? row["ExcludeMessage"] : "");

    private static string Hash(string file)
    {
        using var stream = File.OpenRead(file);
        return Convert.ToHexString(MD5.HashData(stream));
    }

    // A folder's own files first, then each subfolder's, hidden ones too.
    private static void AddRomSizedFiles(string folder, List<string> files)
    {
        var options = new EnumerationOptions { AttributesToSkip = 0 };
        var info = new DirectoryInfo(folder);
        files.AddRange(info.EnumerateFiles("*", options)
            .Where(f => RomSizes.Contains(f.Length))
            .Select(f => f.FullName)
            .Order(StringComparer.OrdinalIgnoreCase));
        foreach (var sub in info.EnumerateDirectories("*", options).Select(d => d.FullName).Order(StringComparer.OrdinalIgnoreCase))
            AddRomSizedFiles(sub, files);
    }
}
