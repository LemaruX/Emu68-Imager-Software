// Step 2: icon set, AHI, MUI, network, USB and the package list.
// The icon sets, AHI, MUI, network, USB and language choices come from the input data; the
// package list is still dummy data until the Packages table is read.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Emu68Imager.Core.InputData;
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
        var sheet = InputDataStore.Current;

        foreach (var set in sheet["IconSets"].Select(r => r["IconSet"]).Where(n => n.Length > 0).Distinct())
            IconSets.Add(set);
        _selectedIconSet = IconSets.Contains("GlowIcons") ? "GlowIcons" : IconSets.FirstOrDefault() ?? "";

        // "None" is saved as an empty value, as the current imager does.
        AhiVersions.Add(new Choice("", "None"));
        foreach (var row in sheet["AHIVersions"].Where(r => r["AHIVersion"] != "None"))
            AhiVersions.Add(new Choice(row["AHIVersion"], $"AHI {row["AHIVersion"]}"));
        _selectedAhi = AhiVersions.FirstOrDefault(c => c.Value == sheet["AHIVersions"].FirstOrDefault(r => r.GetBool("Default"))?["AHIVersion"])
                       ?? AhiVersions[0];

        foreach (var row in sheet["MUIVersions"])
            MuiVersions.Add(new Choice(row["MUIVersion"], row["MUIVersionFriendlyName"]));
        _selectedMui = MuiVersions.FirstOrDefault(c => c.Value == sheet["MUIVersions"].FirstOrDefault(r => r.GetBool("Default"))?["MUIVersion"])
                       ?? MuiVersions.FirstOrDefault() ?? new Choice("3.8", "MUI 3.8");

        NetworkStacks.Add(new Choice("", "None"));
        foreach (var row in sheet["NetworkStackVersions"].Where(r => r.GetBool("IncludeforUserSelection")))
            if (NetworkStacks.All(c => c.Value != row["NetworkStack"]))
                NetworkStacks.Add(new Choice(row["NetworkStack"], row["NetworkStackFriendlyName"]));
        _selectedNetworkStack = NetworkStacks.FirstOrDefault(c => c.Value == sheet["NetworkStackVersions"].FirstOrDefault(r => r.GetBool("Default"))?["NetworkStack"])
                                ?? NetworkStacks[0];

        foreach (var row in sheet["PoseidonVersions"].Where(r => r["PoseidonVersion"].Length > 0))
            if (UsbStacks.All(c => c.Value != row["PoseidonVersion"]))
                UsbStacks.Add(new Choice(row["PoseidonVersion"], row["PoseidonVersionFriendlyName"]));
        _selectedUsbStack = UsbStacks.FirstOrDefault() ?? new Choice("4.x", "Poseidon 4.x");

        AvailableLanguages = ["English", .. sheet["OSLanguages"].Select(r => r["Language"]).Where(l => l.Length > 0).Distinct().OrderBy(l => l)];
    }

    // Setting: SelectedIconSet
    public ObservableCollection<string> IconSets { get; } = [];

    [ObservableProperty]
    private string _selectedIconSet;

    // Setting: AHIVersion
    public ObservableCollection<Choice> AhiVersions { get; } = [];

    [ObservableProperty]
    private Choice _selectedAhi;

    // Setting: MUIVersion
    public ObservableCollection<Choice> MuiVersions { get; } = [];

    [ObservableProperty]
    private Choice _selectedMui;

    // Setting: Languages
    public IReadOnlyList<string> AvailableLanguages { get; }

    [ObservableProperty]
    private string _languagesText = "English";

    // Settings: NetworkStack, SSID, WifiPassword
    public ObservableCollection<Choice> NetworkStacks { get; } = [];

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

    public ObservableCollection<Choice> UsbStacks { get; } = [];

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
