// Reads the files out of a downloaded package archive (.lha, .lzx or .zip), with the current
// imager's own readers (copied unchanged into Original/), the way Write-PackageInstallLines uses
// them. The input data's paths use "\" between folders; on macOS and Linux the readers use "/",
// so paths are converted before they're looked up. On Windows nothing changes.
using System.Text;

namespace Emu68Imager.Core.Archives;

/// <summary>An open archive. Dispose it when done: a .zip keeps its file open until then.</summary>
public sealed class PackageArchive : IDisposable
{
    // Old .zip files name their entries in code page 437, which .NET only has once this is registered.
    static PackageArchive() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    private readonly AmigaLha.LhaArchive? _lha;
    private readonly AmigaLzx.LzxArchive? _lzx;
    private readonly PowerShellZip.ZipArchiveSession? _zip;

    private PackageArchive(AmigaLha.LhaArchive? lha, AmigaLzx.LzxArchive? lzx, PowerShellZip.ZipArchiveSession? zip) =>
        (_lha, _lzx, _zip) = (lha, lzx, zip);

    /// <summary>Opens an archive by its extension.</summary>
    /// <param name="password">For a .zip that needs one (ArchiveinArchivePassword).</param>
    /// <exception cref="NotSupportedException">It isn't a .lha, .lzx or .zip, as the current imager refuses.</exception>
    public static PackageArchive Open(string path, string? password = null) =>
        Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".lha" => new(AmigaLha.LhaEngine.OpenArchive(path, '_', false), null, null),
            ".lzx" => new(null, AmigaLzx.LzxEngine.Open(path, "_"), null),
            ".zip" => new(null, null, PowerShellZip.ZipDecryptor.Open(path, password)),
            _ => throw new NotSupportedException($"{Path.GetFileName(path)} isn't a .lha, .lzx or .zip file."),
        };

    /// <summary>Opens a .lha held in memory, as for a file that is itself inside an archive (ArchiveinArchiveName).</summary>
    public static PackageArchive OpenLha(byte[] bytes) => new(AmigaLha.LhaEngine.OpenArchive(bytes, '_', false), null, null);

    /// <summary>
    /// The names a SourcePath with "*" in it is matched against, with "\" between folders: the files'
    /// own names in a .lha, and the entries of a .zip.
    /// </summary>
    /// <exception cref="NotSupportedException">For a .lzx, which the current imager can't match "*" in either.</exception>
    public IReadOnlyList<string> NamesForWildcards =>
        _lha is not null ? _lha.Files.Select(f => f.OriginalPath.Replace('/', '\\')).ToList()
        : _zip is not null ? _zip.Entries.Select(e => e.Name.Replace('/', '\\')).ToList()
        : throw new NotSupportedException("A path with * can't be matched in a .lzx file.");

    /// <summary>The bytes of a file, found by its SourcePath the way the current imager finds it.</summary>
    /// <exception cref="FileNotFoundException">The archive has no such file.</exception>
    public byte[] Read(string sourcePath)
    {
        if (_zip is not null)
            return (_zip.GetEntry(sourcePath) ?? throw NotFound(sourcePath)).GetBytes();

        var path = sourcePath.Replace('\\', Path.DirectorySeparatorChar);
        if (_lha is not null)
            return (FindLha(sourcePath) ?? _lha[path] ?? throw NotFound(sourcePath)).ReadAllBytes();
        return _lzx!.GetEntry(path) is { } entry ? _lzx.ExtractBytes(entry) : throw NotFound(sourcePath);
    }

    // The file by its stored name, whichever way round the slashes are. The reader's own lookup compares
    // with a cleaned name, where letters like the "ñ" in "DOpus\catalogs\español" become "_", and with the
    // stored name once its "\" are turned into the system's separator, which on Linux and macOS is "/".
    private AmigaLha.LhaEntry? FindLha(string sourcePath)
    {
        var wanted = Slashes(sourcePath);
        return _lha!.Entries.FirstOrDefault(e => string.Equals(Slashes(e.OriginalPath), wanted, StringComparison.OrdinalIgnoreCase));
    }

    private static string Slashes(string path) => path.Replace('\\', '/').Trim('/');

    public void Dispose() => _zip?.Dispose();

    private static FileNotFoundException NotFound(string sourcePath) => new($"{sourcePath} isn't in the archive.");
}
