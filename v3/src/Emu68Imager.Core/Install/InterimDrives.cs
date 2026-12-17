// The folders the Amiga drives are built in before they go onto the disk (InterimAmigaDrives in the
// current imager): one folder per drive, named after it (System, Work, Emu68Boot …). Like
// Copy-BytestoFile and Export-TextFile, it remembers every file written, ignoring case as the Amiga
// does, so a file written twice can be reported.
//
// Amiga names ignore case, and so do Windows and macOS: "Libs\x" and "LIBS\X" are one file, kept
// under the name it was first written with. Linux tells them apart, so every folder and file is
// written under the spelling it was first given, which gives the same result there.
namespace Emu68Imager.Core.Install;

public sealed class InterimDrives(string root)
{
    private readonly HashSet<string> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _overwritten = [];
    private readonly Dictionary<string, string> _firstSpelling = new(StringComparer.OrdinalIgnoreCase);

    public string Root { get; } = root;

    /// <summary>Every file written, as full paths.</summary>
    public IReadOnlyCollection<string> Files => _files;

    /// <summary>Files written more than once, in order (the current imager warns about each; it's expected for locale files).</summary>
    public IReadOnlyList<string> Overwritten => _overwritten;

    /// <summary>Where a file goes: the drive's folder, then the Amiga path ("\" between folders).</summary>
    public string PathOf(string drive, string amigaPath) =>
        Path.Combine(Root, drive, amigaPath.Replace('\\', Path.DirectorySeparatorChar));

    public void Write(string path, byte[] bytes)
    {
        path = AsFirstSpelt(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (!_files.Add(path))
            _overwritten.Add(path);
        File.WriteAllBytes(path, bytes);
    }

    /// <summary>Makes a folder (and the folders above it) if it isn't there (Add-InstallDirectory).</summary>
    public void CreateFolder(string folder) => Directory.CreateDirectory(AsFirstSpelt(folder));

    /// <summary>
    /// Records a file's Amiga protection bits (e.g. "RWED", "SRWED") in the _UAEFSDB.___ file of
    /// its folder, which the disk copy reads (Get-UAEFSDB and Update-UAEFSDB). An existing record
    /// for the same name is replaced.
    /// </summary>
    public void SetProtection(string path, string bits)
    {
        path = AsFirstSpelt(path);
        var name = Path.GetFileName(path);
        var record = UaeFsDbRecord(bits, name);
        var database = Path.Combine(Path.GetDirectoryName(path)!, "_UAEFSDB.___");
        Directory.CreateDirectory(Path.GetDirectoryName(database)!);
        if (!File.Exists(database))
        {
            File.WriteAllBytes(database, record);
            return;
        }
        var bytes = File.ReadAllBytes(database);
        for (var i = 0; i + UaeFsDbRecordSize <= bytes.Length; i += UaeFsDbRecordSize)
        {
            var nameField = bytes.AsSpan(i + 5, 257);
            var end = nameField.IndexOf((byte)0);
            var existing = System.Text.Encoding.ASCII.GetString(end >= 0 ? nameField[..end] : nameField);
            if (existing.Length > 0 && existing.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                record.CopyTo(bytes, i);
                File.WriteAllBytes(database, bytes);
                return;
            }
        }
        using var stream = new FileStream(database, FileMode.Append, FileAccess.Write);
        stream.Write(record);
    }

    private const int UaeFsDbRecordSize = 600;

    // One record: 1, 0, 0, 0, the protection byte, then the Amiga name and the host name (257 bytes
    // each) and the comment (81 bytes), ASCII and ending in 0. Read, write, execute and delete are
    // set when the bit is clear, as on the Amiga.
    private static byte[] UaeFsDbRecord(string bits, string name)
    {
        bits = bits.ToUpperInvariant();
        byte mask = 0;
        if (bits.Contains('H')) mask |= 0x80;
        if (bits.Contains('S')) mask |= 0x40;
        if (bits.Contains('P')) mask |= 0x20;
        if (bits.Contains('A')) mask |= 0x10;
        if (!bits.Contains('R')) mask |= 0x08;
        if (!bits.Contains('W')) mask |= 0x04;
        if (!bits.Contains('E')) mask |= 0x02;
        if (!bits.Contains('D')) mask |= 0x01;

        var record = new byte[UaeFsDbRecordSize];
        record[0] = 1;
        record[4] = mask;
        var nameBytes = System.Text.Encoding.ASCII.GetBytes(name);
        var length = Math.Min(nameBytes.Length, 256);
        nameBytes.AsSpan(0, length).CopyTo(record.AsSpan(5));
        nameBytes.AsSpan(0, length).CopyTo(record.AsSpan(262));
        return record;
    }

    private string AsFirstSpelt(string path)
    {
        var current = Root;
        foreach (var part in Path.GetRelativePath(Root, path).Split(Path.DirectorySeparatorChar))
        {
            var next = Path.Combine(current, part);
            current = _firstSpelling.TryGetValue(next, out var first) ? first : _firstSpelling[next] = next;
        }
        return current;
    }
}
