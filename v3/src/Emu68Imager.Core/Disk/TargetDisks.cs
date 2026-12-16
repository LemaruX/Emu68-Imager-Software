// The disks the imager may write to, as the current imager's Get-RemovableMedia chooses them:
// removable media or USB, not a virtual disk, with media in it, and never the disk the imager
// runs from. v3 also never offers the disk the operating system runs from. The size offered is
// the disk's size less 3076 KiB, as the current imager leaves.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Emu68Imager.Core.Disk;

/// <summary>A disk the imager may write to.</summary>
/// <param name="Name">"Disk 2" on Windows; the device name (sdb, disk4) on Linux and macOS.</param>
/// <param name="SizeBytes">The size the partitions may use: the disk's size less 3076 KiB.</param>
/// <param name="OutputPath">The disk as the disk writer names it, saved as OutputPath: \disk2 on Windows, /dev/sdb elsewhere.</param>
public sealed record TargetDisk(string Name, string Model, long SizeBytes, string OutputPath)
{
    /// <summary>As the current imager shows it: "Disk 2 Generic SD Card 14.832GiB".</summary>
    public string FriendlyName =>
        $"{Name} {Model} {Math.Round(SizeBytes / (double)ByteSize.GiB, 3).ToString(CultureInfo.InvariantCulture)}GiB";

    public override string ToString() => FriendlyName;
}

/// <summary>A disk as the operating system reports it, before the imager's rules are applied.</summary>
public sealed record FoundDisk(string Name, string Model, long SizeBytes, bool IsRemovable, bool IsUsb, string OutputPath,
    bool HoldsSystemOrImager);

public static class TargetDisks
{
    /// <summary>Space the current imager leaves unused at the end of a disk.</summary>
    public const long LeftUnusedBytes = 3076 * 1024;

    private static readonly Regex Virtual = new("Virtual|VMware|VBOX|osfdisk|Loop", RegexOptions.IgnoreCase);

    /// <summary>The imager's rules: which of the found disks may be written to, and how big they are.</summary>
    public static IReadOnlyList<TargetDisk> From(IEnumerable<FoundDisk> disks) =>
        disks.Where(d => !d.HoldsSystemOrImager && d.SizeBytes > 0 && (d.IsRemovable || d.IsUsb) && !Virtual.IsMatch(d.Model))
             .Select(d => new TargetDisk(d.Name, d.Model, d.SizeBytes - LeftUnusedBytes, d.OutputPath))
             .ToList();

    /// <summary>The disks on this computer the imager may write to. Empty if they can't be listed.</summary>
    public static IReadOnlyList<TargetDisk> List()
    {
        try
        {
            if (OperatingSystem.IsWindows()) return From(FindWindows());
            if (OperatingSystem.IsLinux()) return From(FindLinux());
            if (OperatingSystem.IsMacOS()) return From(FindMac());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException
                                      or System.ComponentModel.Win32Exception or System.Management.ManagementException
                                      or System.Xml.XmlException or FormatException)
        {
        }
        return [];
    }

    // ---- Windows: the same WMI classes the current imager reads ----

    [SupportedOSPlatform("windows")]
    private static IEnumerable<FoundDisk> FindWindows()
    {
        // The disks holding Windows and the imager: drive letter -> "Disk #n, Partition #m".
        var letters = new[] { Path.GetPathRoot(Environment.SystemDirectory), Path.GetPathRoot(AppContext.BaseDirectory) }
            .Where(r => r is { Length: >= 2 } && r[1] == ':').Select(r => r![..2].ToUpperInvariant()).ToHashSet();
        var busy = new HashSet<int>();
        using (var links = new System.Management.ManagementObjectSearcher("SELECT Antecedent, Dependent FROM Win32_LogicalDiskToPartition"))
            foreach (var link in links.Get())
            {
                var dependent = link["Dependent"]?.ToString() ?? "";
                var antecedent = link["Antecedent"]?.ToString() ?? "";
                if (letters.Any(l => dependent.Contains($"DeviceID=\"{l}\"", StringComparison.OrdinalIgnoreCase)) &&
                    Regex.Match(antecedent, @"Disk #(\d+)") is { Success: true } m)
                    busy.Add(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture));
            }

        using var drives = new System.Management.ManagementObjectSearcher(
            "SELECT DeviceID, Model, Size, MediaType, InterfaceType FROM Win32_DiskDrive");
        foreach (var drive in drives.Get())
        {
            var id = drive["DeviceID"]?.ToString() ?? "";
            if (!int.TryParse(Regex.Replace(id, @"^\\\\\.\\PHYSICALDRIVE", "", RegexOptions.IgnoreCase), out var number)) continue;
            long size = drive["Size"] is { } s ? Convert.ToInt64(s, CultureInfo.InvariantCulture) : 0;
            yield return new FoundDisk($"Disk {number}", drive["Model"]?.ToString()?.Trim() ?? "", size,
                drive["MediaType"]?.ToString() == "Removable Media", drive["InterfaceType"]?.ToString() == "USB",
                $"\\disk{number}", busy.Contains(number));
        }
    }

    // ---- Linux: /sys/block ----

    private static IEnumerable<FoundDisk> FindLinux()
    {
        var busy = LinuxBusyDisks();
        foreach (var dir in Directory.GetDirectories("/sys/block"))
        {
            var name = Path.GetFileName(dir);
            if (Regex.IsMatch(name, @"^(loop|ram|zram|dm-|md|sr|fd|nbd)")) continue;
            long sectors = long.TryParse(Read(Path.Combine(dir, "size")), out var n) ? n : 0;   // always 512-byte units
            var device = new DirectoryInfo(dir).ResolveLinkTarget(true)?.FullName ?? dir;
            var model = $"{Read(Path.Combine(dir, "device", "vendor"))} {Read(Path.Combine(dir, "device", "model"))}".Trim();
            yield return new FoundDisk(name, model, sectors * 512, Read(Path.Combine(dir, "removable")) == "1",
                device.Contains("/usb", StringComparison.Ordinal), $"/dev/{name}", busy.Contains(name));
        }
    }

    // Disks with a partition mounted at the root, /boot or where the imager is.
    private static HashSet<string> LinuxBusyDisks()
    {
        var busy = new HashSet<string>();
        var places = new[] { "/", "/boot", "/boot/efi", "/usr", "/home" };
        var appDir = AppContext.BaseDirectory;
        string? appMount = null;
        var mounts = File.ReadAllLines("/proc/mounts").Select(l => l.Split(' ')).Where(f => f.Length > 2).ToList();
        foreach (var f in mounts)
            if (appDir.StartsWith(f[1], StringComparison.Ordinal) && (appMount is null || f[1].Length > appMount.Length))
                appMount = f[1];
        foreach (var f in mounts.Where(f => places.Contains(f[1]) || f[1] == appMount))
            if (f[0].StartsWith("/dev/", StringComparison.Ordinal) && DiskOfPartition(Path.GetFileName(f[0])) is { } disk)
                busy.Add(disk);
        return busy;
    }

    // sdb1 -> sdb; nvme0n1p2 -> nvme0n1; mmcblk0p1 -> mmcblk0.
    private static string? DiskOfPartition(string partition)
    {
        var link = Path.Combine("/sys/class/block", partition);
        if (!Directory.Exists(link)) return null;
        var full = new DirectoryInfo(link).ResolveLinkTarget(true)?.FullName ?? link;
        return File.Exists(Path.Combine(link, "partition")) ? Path.GetFileName(Path.GetDirectoryName(full)) : partition;
    }

    private static string Read(string path) => File.Exists(path) ? File.ReadAllText(path).Trim() : "";

    // ---- macOS: diskutil ----

    private static IEnumerable<FoundDisk> FindMac()
    {
        var list = Plist(Run("diskutil", "list -plist external physical"));
        var wholeDisks = (list?.Elements("key").FirstOrDefault(k => k.Value == "WholeDisks")?.ElementsAfterSelf().FirstOrDefault()
                          ?.Elements("string").Select(e => e.Value) ?? []).ToList();
        foreach (var name in wholeDisks)
        {
            var info = Plist(Run("diskutil", $"info -plist {name}"));
            if (info is null) continue;
            string Text(string key) => Value(info, key)?.Value ?? "";
            bool Flag(string key) => Value(info, key)?.Name.LocalName == "true";
            long size = long.TryParse(Text("TotalSize") is { Length: > 0 } t ? t : Text("Size"), out var v) ? v : 0;
            yield return new FoundDisk(name, Text("MediaName"), size, Flag("Removable") || Flag("RemovableMedia") || Flag("Ejectable"),
                Text("BusProtocol") == "USB", $"/dev/{name}", Flag("Internal") && !Flag("Ejectable"));
        }
    }

    private static XElement? Value(XElement dict, string key) =>
        dict.Elements("key").FirstOrDefault(k => k.Value == key)?.ElementsAfterSelf().FirstOrDefault();

    private static XElement? Plist(string xml) =>
        xml.Length == 0 ? null : XDocument.Parse(xml).Root?.Element("dict");

    private static string Run(string file, string arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(file, arguments)
        {
            RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true,
        });
        if (process is null) return "";
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit(10_000);
        return output;
    }
}
