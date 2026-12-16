// One entry in a drop-down: the value saved in the settings file and the text shown for it.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Emu68Imager.App.ViewModels;

/// <param name="Value">What the settings file stores, e.g. "6.0".</param>
/// <param name="Label">What the drop-down shows, e.g. "AHI 6.0".</param>
/// <param name="FriendlyName">The name the settings file stores next to the value, where it stores one.</param>
public sealed record Choice(string Value, string Label, string? FriendlyName = null)
{
    public override string ToString() => Label;

    /// <summary>
    /// The choice with this saved value. A value the list doesn't have (from a settings file
    /// made with other input data) is added, so it is shown and saved back unchanged.
    /// Null, and empty when no choice means "none", give <paramref name="current"/>.
    /// </summary>
    public static Choice Pick(IList<Choice> choices, string? value, Choice current, string? friendlyName = null)
    {
        if (value is null)
            return current;
        var found = choices.FirstOrDefault(c => string.Equals(c.Value, value, StringComparison.OrdinalIgnoreCase));
        if (found is not null)
            return found;
        if (value.Length == 0)
            return current;
        var added = new Choice(value, string.IsNullOrEmpty(friendlyName) ? value : friendlyName, friendlyName);
        choices.Add(added);
        return added;
    }

    /// <summary>The same for lists of plain names, such as icon sets.</summary>
    public static string PickText(IList<string> choices, string? value, string current)
    {
        if (string.IsNullOrEmpty(value))
            return current;
        var found = choices.FirstOrDefault(c => string.Equals(c, value, StringComparison.OrdinalIgnoreCase));
        if (found is not null)
            return found;
        choices.Add(value);
        return value;
    }
}
