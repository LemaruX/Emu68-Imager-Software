// The resolutions that go into the Picasso96 settings file (Devs:Picasso96Settings). The input
// data's P96Resolutions table lists the presets, 57 of them selected to start with; the user can
// add presets, add their own width and height, and take resolutions out, as in the current
// imager's "P96 Resolution Manager" window (Window_P96Resolutions.xaml and its UIActions).
//
// Rules from there:
// - A custom resolution is 320x200 up to 8192x8192, and mustn't be a preset or already included.
// - The resolution of the Workbench screen mode can't be taken out, or Workbench would have no
//   screen mode to open ("RTG Screenmode not found!").
// - At least one resolution must be included.
// - The list isn't saved in .e68 files (the current imager doesn't save it either).
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Display;

/// <param name="Value">What the imager writes the settings from: "RTG:1280x720" for a preset, "1280x720" for a custom one.</param>
public sealed record P96Resolution(string Value, string Display, int Width, int Height, bool IsCustom);

public sealed class P96ResolutionSet
{
    public const int MinWidth = 320, MinHeight = 200, MaxSize = 8192;

    private readonly List<P96Resolution> _presets;
    private readonly List<P96Resolution> _included = [];

    private P96ResolutionSet(List<P96Resolution> presets) => _presets = presets;

    /// <summary>Every preset, in the order the table has them.</summary>
    public IReadOnlyList<P96Resolution> Presets => _presets;

    /// <summary>What goes into the file, including custom resolutions.</summary>
    public IReadOnlyList<P96Resolution> Included => _included;

    /// <summary>The presets that aren't included.</summary>
    public IEnumerable<P96Resolution> Available => _presets.Where(p => !IsIncluded(p.Width, p.Height));

    public static P96ResolutionSet FromSheet(InputDataSheet sheet)
    {
        var rows = sheet["P96Resolutions"];
        var presets = rows
            .Where(r => r.GetInt("Horizontal") is not null && r.GetInt("Vertical") is not null)
            .Select(r => new P96Resolution(r["Value"], r["Display"], r.GetInt("Horizontal")!.Value, r.GetInt("Vertical")!.Value, false))
            .ToList();
        var set = new P96ResolutionSet(presets);
        set.Reset(null, rows.Where(r => r.GetBool("Selected")).Select(r => r["Value"]).ToHashSet());
        return set;
    }

    public P96ResolutionSet Clone()
    {
        var copy = new P96ResolutionSet(_presets) { _defaultValues = _defaultValues };
        copy._included.AddRange(_included);
        return copy;
    }

    public bool IsIncluded(int width, int height) => _included.Any(r => r.Width == width && r.Height == height);

    /// <summary>Go back to the table's selected presets. A resolution that must stay is added if it isn't one.</summary>
    public void Reset((int Width, int Height)? mustKeep) => Reset(mustKeep, _defaultValues);

    private HashSet<string> _defaultValues = [];

    private void Reset((int Width, int Height)? mustKeep, HashSet<string> defaults)
    {
        _defaultValues = defaults;
        _included.Clear();
        _included.AddRange(_presets.Where(p => defaults.Contains(p.Value)));
        if (mustKeep is { } keep && !IsIncluded(keep.Width, keep.Height))
            _included.AddRange(_presets.Where(p => p.Width == keep.Width && p.Height == keep.Height).Take(1));
    }

    public void Add(IEnumerable<P96Resolution> resolutions)
    {
        foreach (var r in resolutions)
            if (!IsIncluded(r.Width, r.Height))
                _included.Add(r);
    }

    /// <summary>Take resolutions out. Returns false (and takes none out) if one of them must stay.</summary>
    public bool Remove(IEnumerable<P96Resolution> resolutions, (int Width, int Height)? mustKeep)
    {
        var list = resolutions.ToList();
        if (mustKeep is { } keep && list.Any(r => r.Width == keep.Width && r.Height == keep.Height))
            return false;
        foreach (var r in list)
            _included.Remove(r);
        return true;
    }

    /// <summary>Take out everything except the resolution that must stay.</summary>
    public void Clear((int Width, int Height)? mustKeep) =>
        _included.RemoveAll(r => mustKeep is not { } keep || r.Width != keep.Width || r.Height != keep.Height);

    /// <summary>Add a resolution of the user's own. Returns what's wrong with it, or null when it was added.</summary>
    public string? AddCustom(string widthText, string heightText)
    {
        if (!int.TryParse(widthText.Trim(), out var width) || !int.TryParse(heightText.Trim(), out var height))
            return "Width and Height must be valid whole numbers.";
        if (width <= 0 || height <= 0)
            return "Width and Height must be greater than zero.";
        if (width < MinWidth || height < MinHeight)
            return $"Resolution is too small. Minimum supported resolution is {MinWidth}x{MinHeight}.";
        if (width > MaxSize || height > MaxSize)
            return $"Resolution is too large. Maximum supported resolution is {MaxSize}x{MaxSize}.";
        if (_presets.Any(p => p.Width == width && p.Height == height))
            return "This resolution already exists in the Available Presets. Please select it from the preset list instead.";
        if (IsIncluded(width, height))
            return "This resolution is already included in the target list.";

        _included.Add(new P96Resolution($"{width}x{height}", $"{width}x{height} [Custom]", width, height, true));
        return null;
    }
}
