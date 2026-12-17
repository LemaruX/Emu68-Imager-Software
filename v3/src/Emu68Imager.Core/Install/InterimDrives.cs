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
