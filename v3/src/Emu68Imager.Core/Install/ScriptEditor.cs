// Changes the Amiga scripts on the System drive, as the current imager's Write-UpdatedAmigaScripts
// does, then writes the scripts whose [PATH] is the folder a package was put in.
//
// The ScriptModify rows are sorted by script, action, InstallOrder, start point and end point.
// Rows with the same script, action, start and end in a row become one change, whose lines are
// the rows' lines files in order, between "Lines added by Emu68 Imager" comments. Each script
// starts from the copy the Workbench install kept (OsInstaller's Scripts), or is new. Then, in
// order:
//   - Add: the lines go at the end.
//   - InjectBefore / InjectAfter: the lines go before / after every line equal to the start point
//     (ignoring case).
//   - Remove: from the line containing the start point to the line containing the end point
//     (both included, letter case counts) becomes one "Lines removed" comment.
// Scripts are written as ISO-8859-1 with LF line ends.
//
// Deliberate differences from the current imager (issue 24):
// - Every block of added lines ends with its own "Lines added by Emu68 Imager … - END" comment,
//   in the block's own comment style. The current imager uses the next row's style and wording
//   for it, so some blocks have none or the wrong one, and the last one starts with a stray "'".
// - The comments for a new or changed ARexx script are ARexx comments (the current imager always
//   uses ";"; no current row hits this).
// - The scripts kept from the Workbench install are read as ISO-8859-1, as they're written
//   (the current imager reads them as UTF-8).
// - Rows that sort the same keep the input data's order (Windows PowerShell's sort isn't stable;
//   only the order of the User-Startup blocks can differ).
// - A package put at the top of a drive gives "SYS:" for [PATH], not "SYS:/".
using System.Text;
using Emu68Imager.Core.Archives;
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Install;

public static class ScriptEditor
{
    private const string Drive = ScreenModeInstaller.WorkbenchDrive;

    /// <param name="changes">From <see cref="PackageFiles.ScriptChanges"/>.</param>
    /// <param name="pathScripts">From <see cref="PackageFiles.PathScripts"/>.</param>
    /// <param name="kept">The scripts the Workbench install kept (<see cref="OsInstallResult.Scripts"/>).</param>
    /// <param name="supportingFiles">SupportingFiles.zip.</param>
    /// <param name="imagerVersion">For the comments, e.g. "2.3".</param>
    public static void Write(IReadOnlyList<ScriptChange> changes, IReadOnlyList<PathScript> pathScripts,
        IEnumerable<ScriptToChange> kept, PackageArchive supportingFiles, InterimDrives drives, string imagerVersion)
    {
        var mark = $"Emu68 Imager v{imagerVersion}";
        var keptScripts = new Dictionary<string, ScriptToChange>(StringComparer.OrdinalIgnoreCase);
        foreach (var script in kept)
            keptScripts[script.ScriptSource] = script;          // the last copy is the one on the drive

        var text = StringComparer.InvariantCultureIgnoreCase;
        var ordered = changes
            .OrderBy(c => c.Script, text).ThenBy(c => c.Action, text).ThenBy(c => c.InstallOrder, text)
            .ThenBy(c => c.StartPoint, text).ThenBy(c => c.EndPoint, text)
            .ToList();

        // One block per run of rows with the same script, action, start and end.
        var blocks = new List<(ScriptChange Change, List<string> Lines)>();
        foreach (var change in ordered)
        {
            var last = blocks.Count > 0 ? blocks[^1].Change : null;
            if (last is null || !SameBlock(last, change))
                blocks.Add((change, []));
            if (!IsRemove(change))
                blocks[^1].Lines.AddRange(Encoding.UTF8.GetString(
                    supportingFiles.Read(@"AmigaFiles\System\" + change.LinesFile)).Split('\n'));
        }

        foreach (var script in blocks.GroupBy(b => b.Change.Script, StringComparer.OrdinalIgnoreCase))
        {
            var first = script.First().Change;
            List<string> lines = keptScripts.TryGetValue(script.Key, out var existing)
                ? [.. Encoding.Latin1.GetString(existing.Bytes).Split('\n')]
                : [.. Comment(first.Arexx, $"Script created by {mark}")];

            foreach (var (change, added) in script)
            {
                if (IsRemove(change))
                {
                    lines = Remove(lines, change, Comment(change.Arexx, $"Lines removed by {mark}", ' '));
                    continue;
                }
                List<string> block = [.. Comment(change.Arexx, $"Lines added by {mark} - BEGIN"), .. added,
                                      .. Comment(change.Arexx, $"Lines added by {mark} - END")];
                lines = change.Action.ToLowerInvariant() switch
                {
                    "add" => [.. lines, .. block],
                    "injectbefore" => Inject(lines, change.StartPoint, block, before: true),
                    "injectafter" => Inject(lines, change.StartPoint, block, before: false),
                    _ => throw new InvalidOperationException($"Unknown script change \"{change.Action}\" for {change.Script}."),
                };
            }
            Save(drives, script.Key, lines);
        }

        foreach (var pathScript in pathScripts)
        {
            if (!pathScript.SourceType.Equals("Local - Files", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Can't change [PATH] in {pathScript.DestinationPath}: its source type is \"{pathScript.SourceType}\".");
            var drive = pathScript.Drive.Equals(Drive, StringComparison.OrdinalIgnoreCase) ? "SYS:" : pathScript.Drive + ":";
            var folder = pathScript.Path.Replace('\\', '/').TrimEnd('/', '\\');
            var path = folder.Length == 0 ? drive : drive + folder + "/";
            var lines = Encoding.UTF8.GetString(supportingFiles.Read(@"AmigaFiles\" + pathScript.SourcePath)).Split('\n')
                .Select(l => l.Replace("[PATH]", path, StringComparison.Ordinal));
            Save(drives, pathScript.DestinationPath, lines);
        }
    }

    private static bool IsRemove(ScriptChange change) => change.Action.Equals("Remove", StringComparison.OrdinalIgnoreCase);

    private static bool SameBlock(ScriptChange a, ScriptChange b) =>
        a.Script.Equals(b.Script, StringComparison.OrdinalIgnoreCase) && a.Action.Equals(b.Action, StringComparison.OrdinalIgnoreCase)
        && a.StartPoint.Equals(b.StartPoint, StringComparison.OrdinalIgnoreCase) && a.EndPoint.Equals(b.EndPoint, StringComparison.OrdinalIgnoreCase);

    private static string[] Comment(bool arexx, string text, char gap = '\0') =>
        arexx ? ["/*", text, "*/"] : [gap == ' ' ? "; " + text : ";" + text];

    private static List<string> Inject(List<string> lines, string startPoint, List<string> block, bool before)
    {
        var result = new List<string>();
        foreach (var line in lines)
        {
            var match = line.Equals(startPoint, StringComparison.OrdinalIgnoreCase);
            if (match && before) result.AddRange(block);
            result.Add(line);
            if (match && !before) result.AddRange(block);
        }
        return result;
    }

    // As the current imager: lines from the start point are dropped; the end point's line becomes
    // the comment and dropping stops.
    private static List<string> Remove(List<string> lines, ScriptChange change, string[] comment)
    {
        var result = new List<string>();
        var removing = false;
        foreach (var line in lines)
        {
            if (line.Contains(change.StartPoint, StringComparison.Ordinal))
                removing = true;
            if (line.Contains(change.EndPoint, StringComparison.Ordinal))
            {
                result.AddRange(comment);
                removing = false;
            }
            else if (!removing)
                result.Add(line);
        }
        return result;
    }

    private static void Save(InterimDrives drives, string script, IEnumerable<string> lines) =>
        drives.Write(drives.PathOf(Drive, script),
            Encoding.Latin1.GetBytes(string.Join('\n', lines.Select(l => l.Replace("\r", "")))));
}
