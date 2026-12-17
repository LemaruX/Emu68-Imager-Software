// The packages the user can tick on the Software page, worked out from the input data the way
// the current imager does (Get-SelectablePackages and Get-ConfigurablePackages):
// - Rows of the Packages table whose KickstartVersion list has the chosen Workbench version.
// - "Selectable Package" rows are always offered. Rows with "- DefaultInstall" start ticked.
// - "Selectable Package - Network" rows are offered when the chosen network stack installs them
//   (NetworkStackVersions table, matched on the Emu68 version type and the stack).
// - "Selectable Package - USB" rows are offered when USB is on and the USB stack for the chosen
//   Emu68 version type and Poseidon version installs them (USBStackVersions table).
// - Sorted by the name shown.
// ToInstall then works out what a set-up installs, as Get-PackagestoInstall does.
using System.Text.RegularExpressions;

namespace Emu68Imager.Core.InputData;

/// <param name="Name">PackageName: identifies the package in the input data and in settings files.</param>
/// <param name="InScope">Whether the page offers it, given the network and USB choices.</param>
/// <param name="UserDefinablePath">Whether the drive and folder can be changed.</param>
public sealed record PackageInfo(
    string Name, string FriendlyName, string Type, string Group, string Description, string Url, string Author,
    bool UserDefinablePath, string DefaultDrive, string DefaultPath, bool DefaultSelected, bool InScope)
{
    /// <summary>What the page shows: the friendly name, or the package name when there isn't one.</summary>
    public string DisplayName => FriendlyName.Length > 0 ? FriendlyName : Name;
}

/// <param name="KickstartVersion">KickstartVersiontoUse, e.g. "3.2.3".</param>
/// <param name="Emu68VersionType">e.g. "Release".</param>
/// <param name="NetworkStack">NetworkStack, e.g. "Roadshow - Demo"; empty for none.</param>
/// <param name="UsbEnabled">EnableUSBStack.</param>
/// <param name="PoseidonVersion">PoseidonVersion, e.g. "4.x"; empty for none.</param>
public sealed record PackageContext(
    string KickstartVersion, string Emu68VersionType, string NetworkStack, bool UsbEnabled, string PoseidonVersion)
{
    /// <summary>MUIVersion, e.g. "3.8"; empty for none.</summary>
    public string MuiVersion { get; init; } = "";

    /// <summary>AHIVersion, e.g. "6.0"; empty for none.</summary>
    public string AhiVersion { get; init; } = "";

    /// <summary>DiskType: "MBR" or "GPT".</summary>
    public string DiskType { get; init; } = "";

    /// <summary>InstallOSFiles. When false only the Emu68 boot files are installed.</summary>
    public bool InstallOsFiles { get; init; } = true;

    /// <summary>Whether the user has supplied the full Picasso96, Roadshow or Miami files.</summary>
    public bool FullPicasso96 { get; init; }
    public bool RoadshowFiles { get; init; }
    public bool MiamiFiles { get; init; }
}

/// <param name="Selected">Whether it is installed. Packages that aren't are still listed, as the
/// current imager uses the whole list for some later steps.</param>
public sealed record PackageToInstall(string Name, string Type, bool Selected);

public static class PackageCatalog
{
    private static readonly string[] BaseTypes = ["Selectable Package", "Selectable Package - DefaultInstall"];
    private static readonly string[] NetworkTypes = ["Selectable Package - Network - DefaultInstall", "Selectable Package - Network"];
    private static readonly string[] UsbTypes = ["Selectable Package - USB - DefaultInstall", "Selectable Package - USB"];

    /// <summary>Every selectable package for the Workbench version, with whether each is in scope.</summary>
    public static IReadOnlyList<PackageInfo> Selectable(InputDataSheet sheet, PackageContext context)
    {
        var network = NetworkPackages(sheet, context);
        var usb = UsbPackages(sheet, context);

        var packages = new List<PackageInfo>();
        foreach (var row in sheet["Packages"])
        {
            var type = row["PackageType"];
            bool isBase = BaseTypes.Contains(type), isNetwork = NetworkTypes.Contains(type), isUsb = UsbTypes.Contains(type);
            if (!isBase && !isNetwork && !isUsb)
                continue;
            if (!List(row["KickstartVersion"]).Contains(context.KickstartVersion))
                continue;
            if (packages.Any(p => p.Name == row["PackageName"]))
                continue;

            var name = row["PackageName"];
            var inScope = isBase || (isNetwork && network.Contains(name)) || (isUsb && usb.Contains(name));
            packages.Add(new PackageInfo(
                name, row["PackageNameFriendlyName"], type, row["PackageNameGroup"], row["PackageNameDescription"],
                row["PackageURL"], row["PackageAuthor"], row.GetBool("UserDefinableInstallPath"),
                row["PackageDefaultDrive"], row["PackageDefaultPath"], type.EndsWith("DefaultInstall", StringComparison.Ordinal), inScope));
        }
        return packages.OrderBy(p => p.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    // The package types that are always installed when they are on the list (Get-PackagestoInstall).
    private static readonly HashSet<string> AlwaysInstalledTypes = new(
        ["Mandatory Package", "Emu68", "RTG", "Genet", "MUI", "AHI", "NetworkStack", "Poseidon", "USB Stack", "UserFile", "DiskType"],
        StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> ListedTypes = new(
        ["Mandatory Package", "Selectable Package - DefaultInstall", "Selectable Package"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The packages a set-up installs, worked out as the current imager's Get-PackagestoInstall does:
    /// <list type="bullet">
    /// <item>Every Mandatory and Selectable package for the Workbench version is listed, with the
    /// packages the Emu68, USB, Genet, Poseidon, network stack, MUI, AHI, disk type and RTG choices
    /// name, and "OS Install".</item>
    /// <item>The packages those choices name, and the mandatory ones, are installed. A selectable
    /// package is installed when it is offered on the Software page and ticked there.</item>
    /// <item>Without the Workbench install only Emu68's core files, cmdline.txt and config.txt
    /// packages are listed.</item>
    /// </list>
    /// </summary>
    /// <param name="ticked">The names (PackageName) of the packages ticked on the Software page.</param>
    public static IReadOnlyList<PackageToInstall> ToInstall(InputDataSheet sheet, PackageContext context, IEnumerable<string> ticked)
    {
        var byName = new Dictionary<string, PackageToInstall>(StringComparer.OrdinalIgnoreCase);
        var packages = Rows(sheet, "Packages", context);

        if (!context.InstallOsFiles)
        {
            var emu68 = Configurable(sheet, "Emu68Versions", context, r => Has(r["Emu68VersionType"], context.Emu68VersionType))
                .Where(n => n.Contains("Core Files", StringComparison.Ordinal) || n.Contains("Emu68 Cmdline", StringComparison.Ordinal)
                            || n.Contains("Emu68 ConfigTXT", StringComparison.Ordinal))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var row in packages.Where(r => emu68.Contains(r["PackageName"])))
                byName[row["PackageName"]] = new(row["PackageName"], row["PackageType"], AlwaysInstalledTypes.Contains(row["PackageType"]));
            return [.. byName.Values];
        }

        var named = ChosenPackages(sheet, context);
        foreach (var row in packages.Where(r => named.Contains(r["PackageName"]) || ListedTypes.Contains(r["PackageType"])))
            byName[row["PackageName"]] = new(row["PackageName"], row["PackageType"], AlwaysInstalledTypes.Contains(row["PackageType"]));
        byName["OS Install"] = new("OS Install", "Mandatory Package", true);

        // Only the packages the page offers count as ticked.
        var offered = Selectable(sheet, context).Where(p => p.InScope).Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var name in ticked.Where(offered.Contains))
            if (byName.TryGetValue(name, out var package))
                byName[name] = package with { Selected = true };

        return [.. byName.Values];
    }

    // The packages named by the version choices (Get-ConfigurablePackages, every switch but none).
    private static HashSet<string> ChosenPackages(InputDataSheet sheet, PackageContext c)
    {
        var picasso = c.FullPicasso96 ? "Full" : "Shareware";
        IEnumerable<string> all =
        [
            .. Configurable(sheet, "Emu68Versions", c, r => Has(r["Emu68VersionType"], c.Emu68VersionType)),
            .. UsbPackages(sheet, c),
            .. c.NetworkStack.Length == 0 ? [] : Configurable(sheet, "GENETVersions", c,
                r => Has(r["Emu68VersionType"], c.Emu68VersionType) && Has(r["NetworkStack"], c.NetworkStack)),
            .. c.PoseidonVersion.Length == 0 ? [] : Configurable(sheet, "PoseidonVersions", c, r => Has(r["PoseidonVersion"], c.PoseidonVersion)),
            .. NetworkPackages(sheet, c),
            .. c.MuiVersion.Length == 0 ? [] : Configurable(sheet, "MUIVersions", c, r => Has(r["MUIVersion"], c.MuiVersion)),
            .. c.AhiVersion.Length == 0 ? [] : Configurable(sheet, "AHIVersions", c, r => Has(r["AHIVersion"], c.AhiVersion)),
            .. c.DiskType.Length == 0 ? [] : Configurable(sheet, "DiskTypes", c,
                r => string.Equals(r["DiskType"], c.DiskType, StringComparison.OrdinalIgnoreCase)),
            .. Configurable(sheet, "RTGVersions", c, r => r["PicassoVersion"] == picasso),
        ];
        return all.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static HashSet<string> NetworkPackages(InputDataSheet sheet, PackageContext c)
    {
        if (c.NetworkStack.Length == 0)
            return [];
        // With the user's own files, the demo stacks become the full ones.
        var stack = c.NetworkStack switch
        {
            "Roadshow - Demo" when c.RoadshowFiles => "Roadshow - Full",
            "Miami - Demo" when c.MiamiFiles => "Miami - Full",
            var s => s,
        };
        return Configurable(sheet, "NetworkStackVersions", c,
            r => Has(r["Emu68VersionType"], c.Emu68VersionType) && Has(r["NetworkStack"], stack)).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static HashSet<string> UsbPackages(InputDataSheet sheet, PackageContext c)
    {
        if (!c.UsbEnabled)
            return [];
        return Configurable(sheet, "USBStackVersions", c,
            r => Has(r["Emu68VersionType"], c.Emu68VersionType) && Has(r["PoseidonVersion"], c.PoseidonVersion)).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    // The Packages cells of the rows that match.
    private static IEnumerable<string> Configurable(InputDataSheet sheet, string table, PackageContext c, Func<InputDataRow, bool> match) =>
        Rows(sheet, table, c).Where(match).SelectMany(r => List(r["Packages"]));

    // A table's rows for the Workbench version, as Get-InputFileCSV gives them: a table with a
    // KickstartVersion column keeps the rows that list the version, except these four tables.
    private static readonly HashSet<string> TablesNotByVersion = new(
        ["Emu68Versions", "PoseidonVersions", "NetworkStackVersions", "MUIVersions"], StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<InputDataRow> Rows(InputDataSheet sheet, string table, PackageContext c) =>
        TablesNotByVersion.Contains(table)
            ? sheet[table]
            : sheet[table].Where(r => r.Has("KickstartVersion") is false || Has(r["KickstartVersion"], c.KickstartVersion));

    /// <summary>Whether a comma separated cell lists the value, ignoring case and spaces, as PowerShell's -in does.</summary>
    private static bool Has(string cell, string value) =>
        cell.Split(',').Select(i => i.Trim()).Contains(value, StringComparer.OrdinalIgnoreCase);

    /// <summary>A comma separated cell as a list, ignoring spaces around the items.</summary>
    private static List<string> List(string cell) =>
        Regex.Split(cell, @"\s*,\s*").Where(i => i.Length > 0).ToList();
}

