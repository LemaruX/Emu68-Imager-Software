// Turning byte counts into text like "1.50 GiB", and text the user types back into bytes.
using System;
using System.Globalization;

namespace Emu68Imager.Core.Disk;

public static class ByteSize
{
    public const long KiB = 1024;
    public const long MiB = 1024 * KiB;
    public const long GiB = 1024 * MiB;
    public const long TiB = 1024 * GiB;

    public static string Format(long bytes)
    {
        if (bytes >= TiB) return $"{bytes / (double)TiB:0.00} TiB";
        if (bytes >= GiB) return $"{bytes / (double)GiB:0.00} GiB";
        if (bytes >= MiB) return $"{bytes / (double)MiB:0} MiB";
        if (bytes >= KiB) return $"{bytes / (double)KiB:0} KiB";
        return $"{bytes} B";
    }

    // Reads "512", "512 MB", "1.5G", "2 GiB" and so on. A number on its own means MiB.
    // Returns false when the text is not a size.
    public static bool TryParse(string? text, out long bytes)
    {
        bytes = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var s = text.Trim().ToUpperInvariant().Replace(" ", "");
        long unit = MiB;
        string[] suffixes = ["TIB", "TB", "T", "GIB", "GB", "G", "MIB", "MB", "M", "KIB", "KB", "K", "B"];
        foreach (var suffix in suffixes)
        {
            if (!s.EndsWith(suffix)) continue;
            unit = suffix[0] switch { 'T' => TiB, 'G' => GiB, 'M' => MiB, 'K' => KiB, _ => 1 };
            s = s[..^suffix.Length];
            break;
        }

        if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            && !double.TryParse(s, NumberStyles.Float, CultureInfo.CurrentCulture, out value))
            return false;
        if (value < 0 || double.IsNaN(value) || double.IsInfinity(value)) return false;

        bytes = (long)Math.Round(value * unit);
        return true;
    }
}
