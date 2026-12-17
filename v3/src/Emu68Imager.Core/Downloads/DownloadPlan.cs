// What has to be fetched from the internet for a set of packages: the PackageSources table of the
// input data, as the current imager's Get-PackageDownloadList reads it. Packages that come from
// the same file share one download.
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Downloads;

public enum SourceKind
{
    /// <summary>A fixed address, with an optional second one.</summary>
    Web,
    /// <summary>A path on Aminet, fetched from any of its mirrors.</summary>
    Aminet,
    /// <summary>The newest match of a search on Aminet.</summary>
    AminetSearch,
    /// <summary>A GitHub release, looked up in the list kept with the supporting files.</summary>
    Github,
    /// <summary>The newest WHDLoadWrapper on ftp2.grandis.nu.</summary>
    WhdLoadWrapper,
}

/// <param name="FileName">What the download is saved as (SourceLocation).</param>
/// <param name="Md5">The expected MD5, when the table asks for it to be checked.</param>
public sealed record Download(
    string FileName, SourceKind Kind, IReadOnlyList<string> Packages, string Url, string BackupUrl, string? Md5,
    string SearchTerm, string SearchExclusion, string SearchMinimumDate);

public static class DownloadPlan
{
    public static IReadOnlyList<Download> For(InputDataSheet sheet, IReadOnlyCollection<string> packages, string kickstartVersion) =>
        sheet["PackageSources"]
            .Where(r => packages.Contains(r["PackageName"]))
            .Where(r => r["KickstartVersion"].Split(',', StringSplitOptions.TrimEntries).Contains(kickstartVersion))
            .Select(r => (Row: r, Kind: KindOf(r["SourceType"])))
            .Where(s => s.Kind is not null)         // files the user supplies, and ones made from other downloads
            .Select(s => (s.Row, Download: new Download(
                s.Row["SourceLocation"], s.Kind!.Value, [], s.Row["URL"], s.Row["BackupURL"],
                s.Row.GetBool("PerformHashCheck") ? s.Row["Hash"] : null,
                s.Row["UpdatePackageSearchTerm"], s.Row["UpdatePackageSearchExclusionTerm"], s.Row["UpdatePackageSearchMinimumDate"])))
            .GroupBy(s => s.Download with { Packages = [] })
            .Select(g => g.Key with { Packages = g.Select(s => s.Row["PackageName"]).Distinct().ToList() })
            .ToList();

    // The current imager's repository, which keeps the archives that come with it (the "Local -
    // Archive" rows). v3 doesn't keep copies, so it fetches them from there.
    private const string Repository = "https://raw.githubusercontent.com/mja65/Emu68-Imager-Software/";
    private const string ShippedFolder = "/Assets/AmigaFiles/LocalAmigaPackages/";
    // The commit that last changed the folder, for when the main branch has moved it.
    private const string ShippedCommit = "7261857b96a9211d02ade595b56c3d6da52579e4";

    /// <summary>
    /// The archives that come with the current imager and are needed (Roadshow-Demo.lha), checked
    /// against the table's hash. They are kept apart from <see cref="For"/>, as they are installed
    /// with the local sources, after the downloads.
    /// </summary>
    public static IReadOnlyList<Download> Shipped(InputDataSheet sheet, IReadOnlyCollection<string> packages, string kickstartVersion) =>
        sheet["PackageSources"]
            .Where(r => packages.Contains(r["PackageName"]))
            .Where(r => r["KickstartVersion"].Split(',', StringSplitOptions.TrimEntries).Contains(kickstartVersion))
            .Where(r => r["SourceType"] == "Local - Archive")
            .GroupBy(r => r["SourceLocation"], StringComparer.OrdinalIgnoreCase)
            .Select(g => new Download(g.Key, SourceKind.Web, g.Select(r => r["PackageName"]).Distinct().ToList(),
                Repository + "main" + ShippedFolder + g.Key, Repository + ShippedCommit + ShippedFolder + g.Key,
                g.Select(r => r["Hash"]).FirstOrDefault(h => h.Length > 0), "", "", ""))
            .ToList();

    private static SourceKind? KindOf(string sourceType) => sourceType switch
    {
        "Web" => SourceKind.Web,
        "Web - Aminet" => SourceKind.Aminet,
        "Web - AminetSearch" => SourceKind.AminetSearch,
        "Web - Github" or "Web - Github Emu68 Documentation" => SourceKind.Github,
        "Web - WHDLoadWrapper" => SourceKind.WhdLoadWrapper,
        _ => null,
    };
}
