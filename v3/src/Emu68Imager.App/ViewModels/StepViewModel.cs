// What every step has in common: its number and the texts shown in the sidebar and at the
// top of the page.
using CommunityToolkit.Mvvm.ComponentModel;

namespace Emu68Imager.App.ViewModels;

public abstract class StepViewModel(int number, string navTitle, string title, string description) : ObservableObject
{
    public int Number { get; } = number;
    public string NavTitle { get; } = navTitle;       // short name in the sidebar
    public string Title { get; } = title;             // heading on the page
    public string Description { get; } = description; // text under the heading
}
