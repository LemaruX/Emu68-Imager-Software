// Changes the icons the install steps kept (OsInstaller and PackageInstaller's icons to change) and
// writes them, as the current imager's Update-Infofiles does. Each icon's InfoFiles row says:
//   - ModifyInfoFileType: "FALSE", or the icon type to give it;
//   - ModifyInfoFileTooltype: "Replace" (the tool types become the file's NewValues, in order) or
//     "Modify" (a tool type equal to an OldValue, ignoring case, becomes its NewValue);
//   - PathtoRevisedToolTypeInfo: the OldValue;NewValue file, under AmigaFiles in SupportingFiles.zip.
//
// Deliberate differences from the current imager:
// - "Modify" changes the tool types (it changes none there, issue 22), so HDToolBoxPi3 and
//   HDToolBoxPi4 use the Pi's SD card device and Directory Opus gets FORCEOPENXAD.
// - An icon is matched to its row on the row's drive, so a package moved to another drive works
//   (the current imager stops there, issue 23).
// - An icon without a row stops with its name, instead of "a null-valued expression".
using AmigaIconKit;
using Emu68Imager.Core.Archives;
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Install;

public static class IconChanges
{
    /// <param name="icons">The icons to change: the Workbench ones, then the packages' (the order they're written in).</param>
    /// <param name="changes">From <see cref="PackageFiles.InfoFileChanges"/>.</param>
    /// <param name="supportingFiles">SupportingFiles.zip.</param>
    /// <exception cref="InvalidOperationException">An icon has no InfoFiles row.</exception>
    public static void Write(IEnumerable<IconToChange> icons, IReadOnlyList<InfoFileChange> changes, PackageArchive supportingFiles,
        InterimDrives drives)
    {
        var byPath = new Dictionary<string, InfoFileChange>(StringComparer.OrdinalIgnoreCase);
        foreach (var change in changes)
            byPath.TryAdd(drives.PathOf(change.Drive, change.DestinationPath), change);

        foreach (var item in icons)
        {
            var change = byPath.GetValueOrDefault(item.DestinationPath)
                ?? throw new InvalidOperationException($"The input data says nothing about how to change the icon {item.DestinationPath}.");
            var values = ToolTypeValues(supportingFiles.Read(@"AmigaFiles\" + change.ToolTypeFile));

            var icon = AmigaIconEngine.ReadIcon(item.Icon);
            if (!change.IconType.Equals("FALSE", StringComparison.OrdinalIgnoreCase))
                icon.IconType = Enum.Parse<AmigaIconType>(change.IconType, ignoreCase: true);
            if (change.ToolTypes.Equals("Replace", StringComparison.OrdinalIgnoreCase))
            {
                icon.ToolTypes.Clear();
                icon.ToolTypes.AddRange(values.Select(v => v.New));
            }
            else if (change.ToolTypes.Equals("Modify", StringComparison.OrdinalIgnoreCase))
            {
                var newValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var (old, @new) in values.Where(v => v.Old.Length > 0))
                    newValues.TryAdd(old, @new);
                for (var i = 0; i < icon.ToolTypes.Count; i++)
                    if (newValues.TryGetValue(icon.ToolTypes[i], out var @new) && @new.Length > 0)
                        icon.ToolTypes[i] = @new;
            }
            drives.Write(item.DestinationPath, AmigaIconEngine.ToBytes(icon));
        }
    }

    // The OldValue;NewValue lines (Import-TextFile -SystemType PC: UTF-8, split at line feeds),
    // less blank lines and the header.
    private static List<(string Old, string New)> ToolTypeValues(byte[] file) =>
        System.Text.Encoding.UTF8.GetString(file).Split('\n')
            .Where(l => !string.IsNullOrWhiteSpace(l) && l != "OldValue;NewValue")
            .Select(l => l.Split(';'))
            .Select(f => (f[0], f.Length > 1 ? f[1] : ""))
            .ToList();
}
