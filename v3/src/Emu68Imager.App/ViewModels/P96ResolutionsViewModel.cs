// The "P96 resolutions" window: choose which resolutions go into the Picasso96 settings file,
// as the current imager's P96 Resolution Manager does. Works on a copy of the list; the page
// only uses it when Save is pressed.
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Emu68Imager.Core.Display;

namespace Emu68Imager.App.ViewModels;

/// <summary>A resolution in one of the two lists. The Workbench screen mode's own resolution is marked.</summary>
public sealed record P96Item(P96Resolution Resolution, bool IsWorkbenchMode)
{
    public override string ToString() => IsWorkbenchMode ? $"{Resolution.Display} [Workbench screen mode]" : Resolution.Display;
}

public partial class P96ResolutionsViewModel : ObservableObject
{
    private readonly (int Width, int Height)? _workbench;

    public P96ResolutionsViewModel(P96ResolutionSet current, (int Width, int Height)? workbenchResolution)
    {
        Set = current.Clone();
        _workbench = workbenchResolution;
        Refresh();
    }

    /// <summary>The list being edited.</summary>
    public P96ResolutionSet Set { get; }

    public ObservableCollection<P96Item> Available { get; } = [];
    public ObservableCollection<P96Item> Included { get; } = [];

    [ObservableProperty]
    private string _customWidth = "1280";

    [ObservableProperty]
    private string _customHeight = "800";

    /// <summary>What went wrong with the last action, shown in red. Empty when nothing did.</summary>
    [ObservableProperty]
    private string _problem = "";

    public bool CanSave => Set.Included.Count > 0;

    public void Add(IEnumerable<P96Item> items)
    {
        Set.Add(items.Select(i => i.Resolution).ToList());
        Problem = "";
        Refresh();
    }

    public void Remove(IEnumerable<P96Item> items)
    {
        Problem = Set.Remove(items.Select(i => i.Resolution).ToList(), _workbench)
            ? ""
            : "That is the resolution of the Workbench screen mode you chose, so it can't be removed.";
        Refresh();
    }

    public void ClearIncluded()
    {
        Set.Clear(_workbench);
        Problem = "";
        Refresh();
    }

    public void ResetToDefaults()
    {
        Set.Reset(_workbench);
        Problem = "";
        Refresh();
    }

    public void AddCustom()
    {
        Problem = Set.AddCustom(CustomWidth, CustomHeight) ?? "";
        Refresh();
    }

    private void Refresh()
    {
        Replace(Available, Set.Available);
        Replace(Included, Set.Included);
        OnPropertyChanged(nameof(CanSave));
    }

    private void Replace(ObservableCollection<P96Item> list, IEnumerable<P96Resolution> items)
    {
        list.Clear();
        foreach (var r in items)
            list.Add(new P96Item(r, _workbench is { } wb && r.Width == wb.Width && r.Height == wb.Height));
    }
}
