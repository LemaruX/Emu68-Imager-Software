// The packages the user can tick on the Software page, worked out from the input data the way
// the current imager does (Get-SelectablePackages and Get-ConfigurablePackages):
// - Rows of the Packages table whose KickstartVersion list has the chosen Workbench version.
// - "Selectable Package" rows are always offered. Rows with "- DefaultInstall" start ticked.
// - "Selectable Package - Network" rows are offered when the chosen network stack installs them
//   (NetworkStackVersions table, matched on the Emu68 version type and the stack).
// - "Selectable Package - USB" rows are offered when USB is on and the USB stack for the chosen
//   Emu68 version type and Poseidon version installs them (USBStackVersions table).
// - Sorted by the name shown.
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
    string KickstartVersion, string Emu68VersionType, string NetworkStack, bool UsbEnabled, string PoseidonVersion);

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

    private static HashSet<string> NetworkPackages(InputDataSheet sheet, PackageContext context)
    {
        if (context.NetworkStack.Length == 0)
            return [];
        return sheet["NetworkStackVersions"]
            .Where(r => List(r["Emu68VersionType"]).Contains(context.Emu68VersionType) && List(r["NetworkStack"]).Contains(context.NetworkStack))
            .SelectMany(r => List(r["Packages"]))
            .ToHashSet();
    }

    private static HashSet<string> UsbPackages(InputDataSheet sheet, PackageContext context)
    {
        if (!context.UsbEnabled)
            return [];
        return sheet["USBStackVersions"]
            .Where(r => List(r["Emu68VersionType"]).Contains(context.Emu68VersionType) && List(r["PoseidonVersion"]).Contains(context.PoseidonVersion))
            .SelectMany(r => List(r["Packages"]))
            .ToHashSet();
    }

    /// <summary>A comma separated cell as a list, ignoring spaces around the items.</summary>
    private static List<string> List(string cell) =>
        Regex.Split(cell, @"\s*,\s*").Where(i => i.Length > 0).ToList();
}
