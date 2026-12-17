// Is a downloaded file the one that was wanted? Test-ArchiveFileType and Compare-FileHash of the
// current imager, and the SHA-256 that GitHub publishes for release files.
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Emu68Imager.Core.Downloads;

public static partial class FileChecks
{
    public static bool Md5Matches(string path, string md5)
    {
        using var file = File.OpenRead(path);
        return Convert.ToHexString(MD5.HashData(file)).Equals(md5, StringComparison.OrdinalIgnoreCase);
    }

    public static bool Sha256Matches(string path, string sha256)
    {
        using var file = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(file)).Equals(sha256, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Whether an .lha, .lzx or .zip file starts the way one should (a web page saved under that
    /// name doesn't). Other kinds of file can't be told apart, so they pass.
    /// </summary>
    /// <param name="name">The name that says what kind it should be.</param>
    public static bool LooksRight(string path, string name)
    {
        var header = new byte[7];
        int read;
        using (var file = File.OpenRead(path))
            read = file.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);

        return Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".lha" => read == 7 && LhaMethod().IsMatch(Encoding.ASCII.GetString(header, 2, 5)),
            ".lzx" => read >= 3 && header.AsSpan(0, 3).SequenceEqual("LZX"u8),
            ".zip" => read >= 4 && header[0] == 'P' && header[1] == 'K' && (header[2], header[3]) is (3, 4) or (5, 6) or (7, 8),
            _ => read > 0,
        };
    }

    [GeneratedRegex("^-(lh[0-7d]|lz[45s]|pm[02])-$")]
    private static partial Regex LhaMethod();
}
