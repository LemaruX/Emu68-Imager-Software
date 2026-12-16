// What every step has in common: its number, the texts shown in the sidebar and at the
// top of the page, and loading and saving its part of a settings file.
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.ViewModels;

public abstract class StepViewModel(int number, string navTitle, string title, string description) : ObservableObject
{
    public int Number { get; } = number;
    public string NavTitle { get; } = navTitle;       // short name in the sidebar
    public string Title { get; } = title;             // heading on the page
    public string Description { get; } = description; // text under the heading

    /// <summary>
    /// Shows the step's settings from a loaded file. A setting the file leaves empty keeps
    /// what the page shows. Problems the user should know about go in <paramref name="warnings"/>.
    /// </summary>
    public virtual void LoadSettings(SettingsFile file, ICollection<string> warnings)
    {
    }

    /// <summary>Writes the step's settings into the file. Settings the step doesn't own stay as they are.</summary>
    public virtual void SaveSettings(SettingsFile file)
    {
    }

    /// <summary>The file's text, or <paramref name="current"/> when the file leaves it empty.</summary>
    protected static string TextOr(SettingsFile file, string name, string current)
    {
        var value = file.Get(name);
        return string.IsNullOrEmpty(value) ? current : value;
    }
}
