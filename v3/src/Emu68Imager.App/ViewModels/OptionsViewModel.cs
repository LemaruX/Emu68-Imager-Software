// The Options window: choices about the imager itself on this computer (not about a disk set-up,
// which the settings files hold). Logging, finding the imager's folders, and looking for updates.
using System;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.ViewModels;

public partial class OptionsViewModel : ObservableObject
{
    private readonly AppFolders _folders;
    private readonly AppPreferences _preferences;
    private readonly Func<string, Task<bool>> _openFolder;
    private readonly Func<Task<string>> _checkForUpdate;
    private readonly Func<Task<string>> _updateInputData;

    /// <param name="openFolder">Opens a folder in the computer's file manager; false when it couldn't.</param>
    /// <param name="checkForUpdate">Looks for a newer release; says what it found.</param>
    /// <param name="updateInputData">Downloads the input data again; says what happened.</param>
    public OptionsViewModel(AppFolders folders, AppPreferences preferences, Func<string, Task<bool>> openFolder,
        Func<Task<string>> checkForUpdate, Func<Task<string>> updateInputData)
    {
        _folders = folders;
        _preferences = preferences;
        _openFolder = openFolder;
        _checkForUpdate = checkForUpdate;
        _updateInputData = updateInputData;
    }

    /// <summary>Also keep what the disk-writing library says, in a second log file, for a bug report.</summary>
    public bool DetailedLog
    {
        get => _preferences.DetailedLog;
        set
        {
            _preferences.DetailedLog = value;
            OnPropertyChanged();
        }
    }

    /// <summary>Remove the older logs when a new write starts.</summary>
    public bool KeepNewestLogs
    {
        get => _preferences.KeepNewestLogs;
        set
        {
            _preferences.KeepNewestLogs = value;
            OnPropertyChanged();
        }
    }

    public int LogsToKeep
    {
        get => _preferences.LogsToKeep;
        set
        {
            _preferences.LogsToKeep = value;
            OnPropertyChanged();
        }
    }

    public decimal LogsToKeepMinimum => AppPreferences.FewestLogsToKeep;
    public decimal LogsToKeepMaximum => AppPreferences.MostLogsToKeep;

    // Shown with a break allowed after each "\" or "/", so a long path wraps between folders, not in the middle of a name.
    public string LogsPath => Wrappable(_folders.Logs);
    public string UserFilesPath => Wrappable(_folders.UserFiles);
    public string SettingsPath => Wrappable(_folders.Settings);

    internal static string Wrappable(string path) =>
        path.Replace("\\", "\\\u200B", StringComparison.Ordinal).Replace("/", "/\u200B", StringComparison.Ordinal);

    /// <summary>Where the input data in use came from.</summary>
    public string InputDataText => $"Input data: {Core.InputData.InputDataStore.LatestSource}";

    /// <summary>What the last button did, or why it couldn't.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string? _message;

    public bool HasMessage => !string.IsNullOrEmpty(Message);

    [RelayCommand]
    private Task OpenLogs() => Open("Logs", _folders.Logs);

    [RelayCommand]
    private Task OpenUserFiles() => Open("UserFiles", _folders.UserFiles);

    [RelayCommand]
    private Task OpenSettingsFolder() => Open("Settings", _folders.Settings);

    /// <summary>Makes the folder if it's missing (the imager does at every start), then opens it.</summary>
    private async Task Open(string name, string path)
    {
        try
        {
            Directory.CreateDirectory(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Message = $"Couldn't open the {name} folder, as it doesn't exist and couldn't be made: {e.Message} ({path})";
            return;
        }
        Message = await _openFolder(path) ? null : $"Couldn't open the {name} folder. It is at {path}";
    }

    [RelayCommand]
    private async Task CheckForUpdate()
    {
        Message = "Checking…";
        Message = await _checkForUpdate();
    }

    [RelayCommand]
    private async Task UpdateInputData()
    {
        Message = "Downloading…";
        Message = await _updateInputData();
        OnPropertyChanged(nameof(InputDataText));
    }
}
