// Questions and pickers a view model needs from the user. The page that shows the view model
// sets the real ones; tests set their own answers.
using System.Threading.Tasks;

namespace Emu68Imager.App.ViewModels;

public interface IUserDialogs
{
    /// <summary>Asks OK or Cancel. True for OK.</summary>
    Task<bool> ConfirmAsync(string title, string message);

    /// <summary>Tells the user something; returns when they press OK.</summary>
    Task TellAsync(string title, string message);

    /// <summary>Lets the user choose a folder, starting in <paramref name="startFolder"/>. Null if they cancel.</summary>
    Task<string?> PickFolderAsync(string title, string startFolder);

    /// <summary>Lets the user choose where to save the image file (.vhd or .img). Null if they cancel.</summary>
    Task<string?> PickImageFileAsync(string startFolder);
}

/// <summary>Before a page is shown: every question is answered OK and nothing is picked.</summary>
public sealed class NoDialogs : IUserDialogs
{
    public Task<bool> ConfirmAsync(string title, string message) => Task.FromResult(true);
    public Task TellAsync(string title, string message) => Task.CompletedTask;
    public Task<string?> PickFolderAsync(string title, string startFolder) => Task.FromResult<string?>(null);
    public Task<string?> PickImageFileAsync(string startFolder) => Task.FromResult<string?>(null);
}
