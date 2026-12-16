// Step 2: icon set, AHI, MUI, network, USB and the package list.
// Dummy data for now; later the choices come from the spreadsheet data.
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Emu68Imager.App.ViewModels;

// One installable package. Settings: DefaultPackagesSelected, AvailablePackagesUserSelectedDetails
public partial class PackageItem(string name, string description, bool selected, string drive, string path) : ObservableObject
{
    public string Name { get; } = name;
    public string Description { get; } = description;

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
    }

    // Setting: SelectedIconSet
    public IReadOnlyList<string> IconSets { get; } = ["MagicWB", "GlowIcons", "Default (OS 3.2)"];

    [ObservableProperty]
    private string _selectedIconSet = "GlowIcons";

    // Setting: AHIVersion
    public IReadOnlyList<string> AhiVersions { get; } = ["None", "AHI 4.x", "AHI 6.x"];

    [ObservableProperty]
    private string _selectedAhi = "AHI 6.x";

    // Setting: MUIVersion
    public IReadOnlyList<string> MuiVersions { get; } = ["MUI 3.8", "MUI 5.0"];

    [ObservableProperty]
    private string _selectedMui = "MUI 5.0";

    // Setting: Languages
    public IReadOnlyList<string> AvailableLanguages { get; } = ["English", "Deutsch", "Français", "Italiano", "Español", "Svenska"];

    [ObservableProperty]
    private string _languagesText = "English";

    // Settings: NetworkStack, SSID, WifiPassword
    public IReadOnlyList<string> NetworkStacks { get; } = ["None", "Roadshow", "Genesis", "Miami"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNetwork))]
    private string _selectedNetworkStack = "Roadshow";

    public bool HasNetwork => SelectedNetworkStack != "None";

    [ObservableProperty]
    private string _ssid = "";

    [ObservableProperty]
    private string _wifiPassword = "";

    // Settings: EnableUSBStack, PoseidonVersion, CreateCustomKickstart
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UsbOptionsVisible))]
    private bool _enableUsbStack = true;

    public bool UsbOptionsVisible => EnableUsbStack;

    public IReadOnlyList<string> UsbStacks { get; } = ["Poseidon 4.5", "Neptune 6.x"];

    [ObservableProperty]
    private string _selectedUsbStack = "Poseidon 4.5";

    [ObservableProperty]
    private bool _addUsbToKickstart = true;

    public IReadOnlyList<string> Drives { get; } = ["System", "Work", "Apps"];

    public IReadOnlyList<PackageItem> Packages { get; } =
    [
        new("Directory Opus 4", "Classic file manager", true, "System", "Tools"),
        new("MUI Preferences", "Settings for MUI", true, "System", "Prefs"),
        new("Hippoplayer", "Module player", false, "Apps", "Music"),
        new("IBrowse", "Web browser", true, "Apps", "Internet"),
        new("Scout", "System inspector", false, "System", "Tools"),
        new("WHDLoad", "Run games from disk", true, "Work", "WHD"),
    ];
}
