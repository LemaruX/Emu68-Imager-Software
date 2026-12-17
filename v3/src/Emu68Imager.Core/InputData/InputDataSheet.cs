// The input data spreadsheet the imager reads its choices from: screen modes, versions,
// packages and so on. Read the way the current imager reads it (Get-InputFiles and
// Get-InputFileCSV): each table starts with a "#START_<name>" line, then a header line, then
// rows, all split by ";". Rows whose Include column isn't TRUE, or whose version range
// doesn't cover the imager's version, are left out.
using System.Reflection;

namespace Emu68Imager.Core.InputData;

public sealed class InputDataSheet
{
    private readonly Dictionary<string, List<InputDataRow>> _tables = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The imager version rows are chosen for. v3 matches the current imager's format version.</summary>
    public static Version ImagerVersion => Settings.SettingsFile.FormatVersion;

    public IReadOnlyList<InputDataRow> this[string table] =>
        _tables.TryGetValue(table, out var rows) ? rows : [];

    public static InputDataSheet Parse(string text, Version imagerVersion)
    {
        var sheet = new InputDataSheet();
        List<InputDataRow>? rows = null;
        string[]? header = null;

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.StartsWith("#START_", StringComparison.Ordinal))
            {
                rows = [];
                sheet._tables[line[7..].Trim()] = rows;
                header = null;
            }
            else if (rows is null || line.StartsWith('#'))
            {
                // Before the first table, or a comment.
            }
            else if (header is null)
            {
                header = line.Split(';').Select(h => h.Trim()).Where(h => h.Length > 0).ToArray();
            }
            else
            {
                var row = new InputDataRow(header, line.Split(';'));
                if (row.IsIncludedFor(imagerVersion))
                    rows.Add(row);
            }
        }
        return sheet;
    }

    /// <summary>
    /// The copy of the screen mode tables kept with v3 (InputData/snapshot.txt), until v3
    /// downloads the spreadsheet itself.
    /// </summary>
    public static InputDataSheet LoadSnapshot()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Emu68Imager.Core.InputData.snapshot.txt")
            ?? throw new InvalidOperationException("The input data snapshot is missing from the build.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd(), ImagerVersion);
    }
}

public sealed class InputDataRow(string[] header, string[] fields)
{
    /// <summary>The trimmed value in a column, or "" if the row doesn't have it.</summary>
    public string this[string column]
    {
        get
        {
            var i = Array.FindIndex(header, h => string.Equals(h, column, StringComparison.OrdinalIgnoreCase));
            return i >= 0 && i < fields.Length ? fields[i].Trim() : "";
        }
    }

    /// <summary>Whether the table has the column.</summary>
    public bool Has(string column) => header.Contains(column, StringComparer.OrdinalIgnoreCase);

    public int? GetInt(string column) => int.TryParse(this[column], out var v) ? v : null;

    public bool GetBool(string column) => string.Equals(this[column], "TRUE", StringComparison.OrdinalIgnoreCase);

    internal bool IsIncludedFor(Version imagerVersion)
    {
        if (header.Contains("Include", StringComparer.OrdinalIgnoreCase) && !GetBool("Include"))
            return false;
        var minimum = Version.TryParse(this["MinimumInstallerVersion"], out var min) ? min : new Version(0, 0, 0);
        var lessThan = Version.TryParse(this["InstallerVersionLessThan"], out var max) ? max : new Version(99, 9, 9);
        return imagerVersion >= minimum && imagerVersion < lessThan;
    }
}
