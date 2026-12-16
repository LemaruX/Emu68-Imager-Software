// Steps that aren't built yet: shows what will go on them.
using System.Collections.Generic;

namespace Emu68Imager.App.ViewModels;

public class PlaceholderViewModel(int number, string navTitle, string title, string description,
    IReadOnlyList<string> plannedSettings) : StepViewModel(number, navTitle, title, description)
{
    public IReadOnlyList<string> PlannedSettings { get; } = plannedSettings;
}
