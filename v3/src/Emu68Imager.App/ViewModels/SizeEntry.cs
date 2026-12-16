// A size typed as a number with a unit chosen from a list, as in the current imager
// (Window_SetImageSize and the partition size boxes: TiB, GiB, MiB, KiB, B).
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Emu68Imager.Core.Disk;

namespace Emu68Imager.App.ViewModels;

public record SizeUnit(string Label, long Bytes)
{
    public override string ToString() => Label;
}

public partial class SizeEntry(string defaultUnit = "GiB") : ObservableObject
{
    public static IReadOnlyList<SizeUnit> Units { get; } =
    [
        new("TiB", ByteSize.TiB),
        new("GiB", ByteSize.GiB),
        new("MiB", ByteSize.MiB),
        new("KiB", ByteSize.KiB),
        new("B", 1),
    ];

    [ObservableProperty]
    private string _text = "";

    [ObservableProperty]
    private SizeUnit _unit = Find(defaultUnit);

    public bool IsEmpty => string.IsNullOrWhiteSpace(Text);

    /// <summary>The size in bytes. False, with the current imager's message, when the box isn't a number.</summary>
    public bool TryGetBytes(out long bytes, out string problem)
    {
        bytes = 0;
        problem = "";
        if (IsEmpty)
        {
            problem = "No value entered!";
            return false;
        }
        if (!decimal.TryParse(Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out var value) &&
            !decimal.TryParse(Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out value) || value <= 0)
        {
            problem = "Size must be a number!";
            return false;
        }
        bytes = (long)(value * Unit.Bytes);
        return true;
    }

    /// <summary>Shows a size in the largest unit that gives a whole number of at least 1, or two decimals of GiB/TiB.</summary>
    public void Show(long bytes)
    {
        foreach (var unit in Units)
        {
            if (bytes < unit.Bytes) continue;
            Unit = unit;
            Text = (bytes / (decimal)unit.Bytes).ToString(bytes % unit.Bytes == 0 ? "0" : "0.##", CultureInfo.CurrentCulture);
            return;
        }
        Unit = Find("B");
        Text = bytes.ToString(CultureInfo.CurrentCulture);
    }

    public void Clear() => Text = "";

    private static SizeUnit Find(string label) => Units.First(u => u.Label == label);
}
