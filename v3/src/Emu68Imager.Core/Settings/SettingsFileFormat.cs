// Reads and writes .e68 settings files byte for byte as the current imager does:
// UTF-16 (little-endian, with a byte order mark), Windows line endings, one line per row,
// fields split by ";". The current imager reads lines with PowerShell's ConvertFrom-Csv, which
// understands double quotes, so a value holding ";" or starting with a quote is written in
// quotes and both imagers read it back whole. (The current imager doesn't quote, so such a
// value breaks its own files.)
using System.Text;

namespace Emu68Imager.Core.Settings;

public sealed class SettingsFileException(string message) : Exception(message);

public static class SettingsFileFormat
{
    private const char Delimiter = ';';
    private const string NotAvailable = "NOTAVAILABLE";
    private const string LanguagesRowType = "LanguagesDetails";

    // The label line written before each table, as the current imager writes them.
    private static readonly Dictionary<string, string> Labels = new()
    {
        ["GPTMBRHeader"] = "GPTMBR Disk Details:",
        ["RDBHeader"] = "Amiga Disk Details:",
        ["GPTMBRPartitionHeader"] = "GPTMBR Partition Details:",
        ["RDBPartitionHeader"] = "RDB Partition Details:",
        ["AvailableIconSetsUserSelectedHeader"] = "AvailableIconSetsUserSelected:",
        ["AvailablePackagesUserSelectedHeader"] = "AvailablePackagesUserSelected:",
        ["FoundInstallMediatoUseHeader"] = "Found InstallMedia:",
        ["FoundKickstarttoUseHeader"] = "Found Kickstart:",
    };

    public static SettingsFile Load(string path)
    {
        using var stream = File.OpenRead(path);
        return Read(stream);
    }

    public static void Save(SettingsFile file, string path)
    {
        // Write to a temporary file first so a failed save doesn't destroy the old one.
        var temp = path + ".saving";
        using (var stream = File.Create(temp))
            Write(file, stream);
        File.Move(temp, path, overwrite: true);
    }

    public static SettingsFile Read(Stream stream)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var lines = Decode(buffer.ToArray()).Split('\n').Select(l => l.TrimEnd('\r')).ToList();

        if (lines.Count < 2 || !lines[0].Split(':')[0].Trim().Equals("Version", StringComparison.Ordinal)
            || lines[1] != SettingsFile.WarningLine)
        {
            throw new SettingsFileException("This is not an Emu68 Imager settings file.");
        }
        if (!Version.TryParse(lines[0].Split(':')[^1].Trim(), out var version))
            throw new SettingsFileException("The settings file has no readable version number.");

        var file = new SettingsFile { Version = version };
        var byHeader = file.Tables.ToDictionary(t => t.HeaderType);
        var byRow = file.Tables.ToDictionary(t => t.RowType);

        // The current imager reads every header before any row, so the order of lines doesn't matter.
        foreach (var line in lines.Skip(2))
        {
            var fields = SplitFields(line);
            if (byHeader.TryGetValue(fields[0], out var table))
            {
                table.Columns.Clear();
                table.Columns.AddRange(fields.Skip(table.HasTypeColumn ? 2 : 1));
            }
        }

        foreach (var line in lines.Skip(2))
        {
            var fields = SplitFields(line);
            if (fields[0] == LanguagesRowType)
            {
                file.Languages.AddRange(fields.Skip(1).Where(l => l.Length > 0));
            }
            else if (byRow.TryGetValue(fields[0], out var table))
            {
                if (fields.Count == 2 && fields[1] == NotAvailable)
                    continue;
                var row = table.AddRow();
                row.Fields.AddRange(fields.Skip(1));
            }
        }
        return file;
    }

    public static void Write(SettingsFile file, Stream stream)
    {
        using var writer = new StreamWriter(stream, new UnicodeEncoding(bigEndian: false, byteOrderMark: true),
            leaveOpen: true);
        writer.NewLine = "\r\n";

        writer.WriteLine($"Version: {SettingsFile.FormatVersion}");
        writer.WriteLine(SettingsFile.WarningLine);
        WriteTable(writer, file.Settings);
        WriteTable(writer, file.GptMbrDisk);
        WriteTable(writer, file.AmigaDisks);
        WriteTable(writer, file.GptMbrPartitions);
        WriteTable(writer, file.AmigaPartitions);
        WriteTable(writer, file.IconSets);
        WriteTable(writer, file.Packages);
        WriteTable(writer, file.InstallMedia);

        // The languages sit between the install media and the Kickstart tables.
        writer.WriteLine(Join([LanguagesRowType, .. file.Languages]));
        WriteTable(writer, file.Kickstarts);
    }

    private static void WriteTable(StreamWriter writer, SettingsTable table)
    {
        if (Labels.TryGetValue(table.HeaderType, out var label))
            writer.WriteLine(label);

        var hasRows = table.Rows.Count > 0;
        if (table.HeaderAlwaysWritten || hasRows)
        {
            List<string> header = [table.HeaderType];
            if (table.HasTypeColumn)
                header.Add("Type");
            header.AddRange(table.Columns);
            writer.WriteLine(Join(header));
        }

        if (!hasRows)
        {
            writer.WriteLine(Join([table.RowType, NotAvailable]));
            return;
        }
        foreach (var row in table.Rows)
            writer.WriteLine(Join([table.RowType, .. row.Fields]));
    }

    private static string Join(IEnumerable<string> fields) => string.Join(Delimiter, fields.Select(Quote));

    private static string Quote(string field)
    {
        field = field.Replace("\r", "").Replace("\n", " ");
        if (field.Contains(Delimiter) || field.StartsWith('"'))
            return "\"" + field.Replace("\"", "\"\"") + "\"";
        return field;
    }

    /// <summary>Splits a line the way ConvertFrom-Csv does: a field that starts with a quote runs to its closing quote.</summary>
    internal static List<string> SplitFields(string line)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var i = 0;
        while (true)
        {
            current.Clear();
            if (i < line.Length && line[i] == '"')
            {
                i++;
                while (i < line.Length)
                {
                    if (line[i] == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"')
                        {
                            current.Append('"');
                            i += 2;
                            continue;
                        }
                        i++;
                        break;
                    }
                    current.Append(line[i++]);
                }
            }
            while (i < line.Length && line[i] != Delimiter)
                current.Append(line[i++]);
            fields.Add(current.ToString());
            if (i >= line.Length)
                return fields;
            i++; // past the delimiter
        }
    }

    /// <summary>
    /// Uses the byte order mark when there is one. Without one, the current imager would read
    /// the file in the Windows code page; v3 tries UTF-8 first and falls back to Latin-1.
    /// </summary>
    private static string Decode(byte[] bytes)
    {
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(bytes);
        }
    }
}
