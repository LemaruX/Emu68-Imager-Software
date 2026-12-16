// Step 2: icon set, AHI, MUI, network, USB and the package list.
// Dummy data for now; later the choices come from the spreadsheet data.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.ViewModels;

// One installable package. Settings: AvailablePackagesUserSelectedDetails
public partial class PackageItem(string name, string description, bool selected, string drive, string path) : ObservableObject
{
    public string Name { get; } = name;
    public string Description { get; } = description;

    /// <summary>The package's PackageName in a loaded settings file, which identifies its row there.</summary>
    public string? Key { get; init; }

    [ObservableProperty]
    private bool _selected = selected;

    [ObservableProperty]
    private string _installDrive = drive;

    [ObservableProperty]
    private string _installPath = path;
}

public partial class SoftwareViewModel : StepViewModel
{
    public SoftwareViewModel() : base(2, "Software", "Choose your software",
        "Pick the icon set, AHI and MUI versions, network and USB, then the packages to install.")
    {
        _selectedAhi = AhiVersions[2];
        _selectedMui = MuiVersions[1];
        _selectedNetworkStack = NetworkStacks[1];
        _selectedUsbStack = UsbStacks[0];
    }

    // Setting: SelectedIconSet
    public ObservableCollection<string> IconSets { get; } = ["MagicWB", "GlowIcons", "Default (OS 3.2)"];

    [ObservableProperty]
    private string _selectedIconSet = "GlowIcons";

    // Setting: AHIVersion
    public ObservableCollection<Choice> AhiVersions { get; } =
        [new("", "None"), new("4.18", "AHI 4.18"), new("6.0", "AHI 6.0")];

    [ObservableProperty]
    private Choice _selectedAhi;

    // Setting: MUIVersion
    public ObservableCollection<Choice> MuiVersions { get; } = [new("3.8", "MUI 3.8"), new("5.0", "MUI 5.0")];

    [ObservableProperty]
    private Choice _selectedMui;

    // Setting: Languages
    public IReadOnlyList<string> AvailableLanguages { get; } = ["English", "Deutsch", "Français", "Italiano", "Español", "Svenska"];

    [ObservableProperty]
    private string _languagesText = "English";

    // Settings: NetworkStack, SSID, WifiPassword. Placeholder values until the list comes from the input data.
    public ObservableCollection<Choice> NetworkStacks { get; } =
        [new("", "None"), new("Roadshow", "Roadshow"), new("Genesis", "Genesis"), new("Miami", "Miami")];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNetwork))]
    private Choice _selectedNetworkStack;

    public bool HasNetwork => SelectedNetworkStack.Value.Length > 0;

    [ObservableProperty]
    private string _ssid = "";

    [ObservableProperty]
    private string _wifiPassword = "";

    // Settings: EnableUSBStack, PoseidonVersion, CreateCustomKickstart
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UsbOptionsVisible))]
    private bool _enableUsbStack = true;

    public bool UsbOptionsVisible => EnableUsbStack;

    public ObservableCollection<Choice> UsbStacks { get; } = [new("4.x", "Poseidon 4.5"), new("6.x", "Neptune 6.x")];

    [ObservableProperty]
    private Choice _selectedUsbStack;

    [ObservableProperty]
    private bool _addUsbToKickstart = true;

    public ObservableCollection<string> Drives { get; } = ["System", "Work", "Apps"];

    public ObservableCollection<PackageItem> Packages { get; } =
    [
        new("Directory Opus 4", "Classic file manager", true, "System", "Tools"),
        new("MUI Preferences", "Settings for MUI", true, "System", "Prefs"),
        new("Hippoplayer", "Module player", false, "Apps", "Music"),
        new("IBrowse", "Web browser", true, "Apps", "Internet"),
        new("Scout", "System inspector", false, "System", "Tools"),
        new("WHDLoad", "Run games from disk", true, "Work", "WHD"),
    ];

    public override void LoadSettings(SettingsFile file, ICollection<string> warnings)
    {
        SelectedIconSet = Choice.PickText(IconSets, file.Get("SelectedIconSet"), SelectedIconSet);
        // An empty AHI version means none, so it is read even when empty.
        SelectedAhi = Choice.Pick(AhiVersions, file.Get("AHIVersion"), SelectedAhi);
        SelectedMui = Choice.Pick(MuiVersions, file.Get("MUIVersion"), SelectedMui);
        if (file.Languages.Count > 0)
            LanguagesText = string.Join(", ", file.Languages);

        SelectedNetworkStack = Choice.Pick(NetworkStacks, file.Get("NetworkStack"), SelectedNetworkStack);
        Ssid = file.Get("SSID") ?? Ssid;
        WifiPassword = file.Get("WifiPassword") ?? WifiPassword;

        EnableUsbStack = file.GetBool("EnableUSBStack") ?? EnableUsbStack;
        SelectedUsbStack = Choice.Pick(UsbStacks, file.Get("PoseidonVersion"), SelectedUsbStack);
        AddUsbToKickstart = file.GetBool("CreateCustomKickstart") ?? AddUsbToKickstart;

        // The file lists every package the input data had; the page shows the ones that apply.
        if (file.Packages.Rows.Count > 0)
        {
            Packages.Clear();
            foreach (var row in file.Packages.Rows.Where(r => SettingsFile.ParseBool(r["PackageinScope"]) == true))
            {
                var drive = row["PackageUserDrive"] ?? "";
                if (drive.Length > 0 && !Drives.Contains(drive))
                    Drives.Add(drive);
                Packages.Add(new PackageItem(
                    NonEmpty(row["PackageNameFriendlyName"]) ?? row["PackageName"] ?? "",
                    row["PackageNameDescription"] ?? "",
                    SettingsFile.ParseBool(row["PackageNameUserSelected"]) ?? false,
                    drive,
                    row["PackageUserPath"] ?? "") { Key = row["PackageName"] });
            }
        }
    }

    public override void SaveSettings(SettingsFile file)
    {
        file.Set("SelectedIconSet", SelectedIconSet);
        file.Set("AHIVersion", SelectedAhi.Value);
        file.Set("MUIVersion", SelectedMui.Value);
        file.Languages.Clear();
        file.Languages.AddRange(LanguagesText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

        file.Set("NetworkStack", SelectedNetworkStack.Value);
        file.Set("SSID", Ssid);
        file.Set("WifiPassword", WifiPassword);

        file.SetBool("EnableUSBStack", EnableUsbStack);
        file.Set("PoseidonVersion", SelectedUsbStack.Value);
        file.SetBool("CreateCustomKickstart", AddUsbToKickstart);

        // Only packages that came from the file have a row to update; the dummy list has none.
        foreach (var package in Packages.Where(p => p.Key is not null))
        {
            var row = file.Packages.Rows.FirstOrDefault(r => r["PackageName"] == package.Key);
            if (row is null)
                continue;
            row["PackageNameUserSelected"] = SettingsFile.FormatBool(package.Selected);
            row["PackageUserDrive"] = package.InstallDrive;
            row["PackageUserPath"] = package.InstallPath;
        }
    }

    private static string? NonEmpty(string? text) => string.IsNullOrEmpty(text) ? null : text;
}
