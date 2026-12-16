// One table in a .e68 settings file, such as the package list or the partitions.
// Columns and fields are kept exactly as they were read, so a file loads and saves again
// unchanged even where v3 doesn't use a column.
namespace Emu68Imager.Core.Settings;

public sealed class SettingsTable
{
    public SettingsTable(string headerType, string rowType, bool typeColumn, bool headerAlwaysWritten,
        IEnumerable<string>? columns = null)
    {
        HeaderType = headerType;
        RowType = rowType;
        HasTypeColumn = typeColumn;
        HeaderAlwaysWritten = headerAlwaysWritten;
        if (columns != null)
            Columns.AddRange(columns);
    }

    /// <summary>First field of the header line, e.g. "GPTMBRPartitionHeader".</summary>
    public string HeaderType { get; }

    /// <summary>First field of each row line, e.g. "GPTMBRPartitionDetails".</summary>
    public string RowType { get; }

    /// <summary>
    /// True when the header names the row type as its first column ("…Header;Type;Name;…").
    /// The old reader reads those lines whole; for the others it removes the row type first.
    /// Either way, <see cref="Columns"/> and row fields here leave the row type out.
    /// </summary>
    public bool HasTypeColumn { get; }

    /// <summary>
    /// The disk and settings tables always write their header, even with no rows; the
    /// package, icon set and found-file tables write one only when they have rows.
    /// </summary>
    public bool HeaderAlwaysWritten { get; }

    /// <summary>Column names in file order, as written (one has a trailing space).</summary>
    public List<string> Columns { get; } = [];

    public List<SettingsRow> Rows { get; } = [];

    public int IndexOf(string column)
    {
        for (var i = 0; i < Columns.Count; i++)
        {
            if (string.Equals(Columns[i].Trim(), column, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    public SettingsRow AddRow()
    {
        var row = new SettingsRow(this);
        Rows.Add(row);
        return row;
    }
}

public sealed class SettingsRow
{
    internal SettingsRow(SettingsTable table) => Table = table;

    public SettingsTable Table { get; }

    /// <summary>Field values in column order. May be shorter than the columns, as the old imager writes some rows short.</summary>
    public List<string> Fields { get; } = [];

    /// <summary>The value in a column, or null if the row has no such column or field.</summary>
    public string? this[string column]
    {
        get
        {
            var i = Table.IndexOf(column);
            return i >= 0 && i < Fields.Count ? Fields[i] : null;
        }
        set
        {
            var i = Table.IndexOf(column);
            if (i < 0)
                throw new ArgumentException($"The {Table.RowType} table has no column \"{column}\".", nameof(column));
            while (Fields.Count <= i)
                Fields.Add("");
            Fields[i] = value ?? "";
        }
    }
}
