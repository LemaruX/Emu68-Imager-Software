// Every file in a folder and below it: a folder's own files first, then each subfolder's, hidden
// ones too. The order decides which file is used when two would do.
namespace Emu68Imager.Core.Install;

internal static class FileSearch
{
    public static IEnumerable<FileInfo> Below(string folder)
    {
        var options = new EnumerationOptions { AttributesToSkip = 0 };
        var info = new DirectoryInfo(folder);
        foreach (var file in info.EnumerateFiles("*", options).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
            yield return file;
        foreach (var sub in info.EnumerateDirectories("*", options).OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase))
            foreach (var file in Below(sub.FullName))
                yield return file;
    }
}
