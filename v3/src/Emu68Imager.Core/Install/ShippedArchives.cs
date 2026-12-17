// The archives that come with the imager (the "Local - Archive" rows), kept in Shipped/ and built
// into the program, so they are there offline. Roadshow-Demo.lha is the copy the current imager
// ships in Assets/AmigaFiles/LocalAmigaPackages.
using System.Reflection;

namespace Emu68Imager.Core.Install;

public static class ShippedArchives
{
    private const string Prefix = "Emu68Imager.Core.Shipped.";

    /// <summary>Writes the archives into a folder, for <see cref="UserFiles.LocalSources"/>.</summary>
    public static void WriteTo(string folder)
    {
        Directory.CreateDirectory(folder);
        var assembly = Assembly.GetExecutingAssembly();
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)))
        {
            using var from = assembly.GetManifestResourceStream(name)!;
            using var to = File.Create(Path.Combine(folder, name[Prefix.Length..]));
            from.CopyTo(to);
        }
    }
}
