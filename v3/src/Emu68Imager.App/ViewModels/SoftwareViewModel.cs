// Step 2: icon set, AHI, MUI, network, USB and the package list.
// The icon sets, AHI, MUI, network, USB, language and package choices all come from the input
// data. The package list follows the Workbench version, Emu68 version, network stack and USB
// choices (Core/InputData/PackageCatalog.cs).
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Emu68Imager.Core.Network;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.ViewModels;

// One installable package. Settings: AvailablePackagesUserSelectedDetails
public partial class PackageItem(string name, string description, bool selected, string drive, string path) : ObservableObject
{
    public string Name { get; } = name;
    public string Description { get; } = description;

    /// <summary>Whether the drive and folder can be changed. Some packages have to go in one place.</summary>
    public bool CanChangeLocation { get; init; } = true;

    /// <summary>Ticked when the input data says the package installs by default.</summary>
    public bool DefaultSelected { get; init; }

    public string DefaultDrive { get; init; } = drive;
    public string DefaultPath { get; init; } = path;

    /// <summary>Whether the network and USB choices install this package. Saved as PackageinScope.</summary>
    public bool InScope { get; init; } = true;

    /// <summary>The package's PackageName in a loaded settings file, which identifies its row there.</summary>
    public string? Key { get; init; }

    [ObservableProperty]
    private bool _selected = selected;

    [ObservableProperty]
    private string _installDrive = drive;

    [ObservableProperty]
    private string _installPath = path;
}

/// <summary>A language the user can tick. English is always on.</summary>
public partial class LanguageItem(string name, bool selected) : ObservableObject
{
    public string Name { get; } = name;
    public bool CanChange { get; init; } = true;

    [ObservableProperty]
    private bool _isSelected = selected;
}

public partial class SoftwareViewModel : StepViewModel
{
    public SoftwareViewModel() : base(2, "Software", "Choose your software",
        "Pick the icon set, AHI and MUI versions, network and USB, then the packages to install.")
    {
        var sheet = InputDataStore.Current;

        _selectedIconSet = "";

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

        // Every Poseidon version is offered whatever the Emu68 version, as in the current imager;
        // "None" is saved as an empty value.
        UsbStacks.Add(new Choice("", "None"));
        foreach (var row in sheet["PoseidonVersions"].Where(r => r["PoseidonVersion"].Length > 0))
            if (UsbStacks.All(c => c.Value != row["PoseidonVersion"]))
                UsbStacks.Add(new Choice(row["PoseidonVersion"], row["PoseidonVersionFriendlyName"]));
        _selectedUsbStack = UsbStacks[0];

        foreach (var row in sheet["DiskDefaults"].Where(r => r["Type"] == "Amiga"))
            Drives.Add(row["Disk"]);
        RefreshVersionChoices();

        RefreshOsChoices();
    }

    // Setting: SelectedIconSet. The icon sets on offer depend on the Workbench version, and
    // choosing another version selects that version's default set, as in the current imager.
    public ObservableCollection<string> IconSets { get; } = [];

    /// <summary>What the chosen icon set is like (IconSets table), shown under the list.</summary>
    public string IconSetDescription =>
        InputDataStore.Current["IconSets"].FirstOrDefault(r => r["IconSet"] == SelectedIconSet && Items(r["KickstartVersion"]).Contains(_kickstartVersion))
            ?["IconSetDescription"] ?? "";

    partial void OnSelectedIconSetChanged(string value) => OnPropertyChanged(nameof(IconSetDescription));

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

    // Setting: Languages. English is always installed; the others on offer depend on the Workbench
    // version (OSLanguages table) and the packages (PackageLanguages table), as in the current imager.
    public ObservableCollection<LanguageItem> Languages { get; } = [];

    /// <summary>Languages in a loaded file that this version doesn't offer. They are kept and saved back unchanged.</summary>
    private List<string> _unknownLanguages = [];

    // Settings: NetworkStack, SSID, WifiPassword
    public ObservableCollection<Choice> NetworkStacks { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNetwork))]
    [NotifyPropertyChangedFor(nameof(HasWifiWarning))]
    private Choice _selectedNetworkStack;

    public bool HasNetwork => SelectedNetworkStack.Value.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WifiWarning))]
    [NotifyPropertyChangedFor(nameof(HasWifiWarning))]
    private string _ssid = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WifiWarning))]
    [NotifyPropertyChangedFor(nameof(HasWifiWarning))]
    private string _wifiPassword = "";

    /// <summary>What's risky about the Wi-Fi name or password, or "" when nothing is.</summary>
    public string WifiWarning
    {
        get
        {
            var risky = new (string Field, string Characters)[] { ("name", WirelessPrefs.RiskyCharacters(Ssid)), ("password", WirelessPrefs.RiskyCharacters(WifiPassword)) }
                .Where(f => f.Characters.Length > 0)
                .ToList();
            if (risky.Count == 0)
                return "";
            // The password's characters aren't repeated here: it is hidden on screen.
            var what = string.Join(" and ", risky.Select(f =>
                f.Field == "name" ? $"The Wi-Fi name contains {string.Join(" ", f.Characters.ToCharArray())}" : "The Wi-Fi password contains a special character"));
            return $"{what}. The Amiga may not receive this correctly, and then Wi-Fi won't connect. " +
                   "Plain English letters, numbers and punctuation are safe.";
        }
    }

    public bool HasWifiWarning => HasNetwork && WifiWarning.Length > 0;

    // Settings: EnableUSBStack, PoseidonVersion, CreateCustomKickstart
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UsbOptionsVisible))]
    private bool _enableUsbStack;

    public bool UsbOptionsVisible => EnableUsbStack;

    public ObservableCollection<Choice> UsbStacks { get; } = [];

    [ObservableProperty]
    private Choice _selectedUsbStack;

    [ObservableProperty]
    private bool _addUsbToKickstart;

    public ObservableCollection<string> Drives { get; } = [];

    // The packages on offer. Rebuilt when the Workbench version, Emu68 version, network stack or
    // USB choices change; what the user ticked or moved is kept for the packages that stay.
    public ObservableCollection<PackageItem> Packages { get; } = [];

    private string _kickstartVersion = "3.2.3";
    private string _emu68VersionType = "Release";
    private string? _appliedEmu68Type;
    private bool _loading;

    /// <summary>Make the package list follow the Workbench and Emu68 versions chosen on the Amiga OS page.</summary>
    public void Follow(AmigaOsViewModel os)
    {
        ApplyOs(os);
        os.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is not (nameof(AmigaOsViewModel.SelectedOs) or nameof(AmigaOsViewModel.SelectedEmu68Version)
                or nameof(AmigaOsViewModel.InstallOsFiles)))
                return;
            ApplyOs(os);
        };
    }

    /// <summary>False when only the Emu68 boot files are installed, so there is no Workbench to set up.</summary>
    [ObservableProperty]
    private bool _installOsFiles = true;

    private void ApplyOs(AmigaOsViewModel os)
    {
        InstallOsFiles = os.InstallOsFiles;
        var versionChanged = _kickstartVersion != (os.SelectedOs?.Version ?? _kickstartVersion);
        _kickstartVersion = os.SelectedOs?.Version ?? _kickstartVersion;
        _emu68VersionType = os.SelectedEmu68Version.Value;
        OnPropertyChanged(nameof(CanAddUsbToKickstart));
        if (!CanAddUsbToKickstart)
            AddUsbToKickstart = false;
        if (versionChanged)
            RefreshOsChoices();
        RefreshVersionChoices();
    }

    /// <summary>The USB-in-Kickstart option only exists for Workbench 3.2.3, as in the current imager.</summary>
    public bool CanAddUsbToKickstart => _kickstartVersion == "3.2.3";

    partial void OnSelectedNetworkStackChanged(Choice value) => RebuildPackages();
    partial void OnEnableUsbStackChanged(bool value)
    {
        // Ticking it picks the Emu68 version's usual Poseidon version (none for a stable release);
        // unticking clears it. Loading a file sets both itself.
        if (!_loading)
            SelectedUsbStack = value ? UsbStacks.FirstOrDefault(c => c.Value == DefaultPoseidon()) ?? UsbStacks[0] : UsbStacks[0];
        RebuildPackages();
    }

    private string DefaultPoseidon() =>
        InputDataStore.Current["Emu68Versions"].FirstOrDefault(r => r["Emu68VersionType"] == _emu68VersionType)?["PoseidonVersionDefault"] ?? "";
    partial void OnSelectedUsbStackChanged(Choice value) => RebuildPackages();

    // The MUI and network stack choices depend on the Emu68 version, as in the current imager
    // (Emu68Versions, MUIVersions and NetworkStackVersions tables). A choice that is no longer offered
    // goes back to the Emu68 version's default. Changing the Emu68 version also resets USB: a stable
    // release switches it off, a beta switches it on with its usual Poseidon version.
    private void RefreshVersionChoices()
    {
        var sheet = InputDataStore.Current;
        var type = _emu68VersionType;
        var emu68 = sheet["Emu68Versions"].FirstOrDefault(r => r["Emu68VersionType"] == type);
        bool ForType(InputDataRow r) => Items(r["Emu68VersionType"]).Contains(type);

        var allowedMui = emu68 is null ? null : Items(emu68["MUIVersion"]);
        var mui = sheet["MUIVersions"].Where(r => ForType(r) && (allowedMui is null || allowedMui.Contains(r["MUIVersion"])))
            .Select(r => new Choice(r["MUIVersion"], r["MUIVersionFriendlyName"])).ToList();
        Refill(MuiVersions, mui);
        if (mui.Count > 0 && MuiVersions.All(c => c.Value != SelectedMui?.Value))
            SelectedMui = MuiVersions.FirstOrDefault(c => c.Value == emu68?["MUIVersionDefault"]) ?? MuiVersions[0];

        var network = new List<Choice> { new("", "None") };
        foreach (var row in sheet["NetworkStackVersions"].Where(r => r.GetBool("IncludeforUserSelection") && ForType(r)))
            if (network.All(c => c.Value != row["NetworkStack"]))
                network.Add(new Choice(row["NetworkStack"], row["NetworkStackFriendlyName"]));
        Refill(NetworkStacks, network);
        if (NetworkStacks.All(c => c.Value != SelectedNetworkStack?.Value))
        {
            var defaultStack = sheet["NetworkStackVersions"].FirstOrDefault(r => r.GetBool("Default") && ForType(r))?["NetworkStack"];
            SelectedNetworkStack = NetworkStacks.FirstOrDefault(c => c.Value == emu68?["NetworkStackDefault"])
                                   ?? NetworkStacks.FirstOrDefault(c => c.Value == defaultStack) ?? NetworkStacks[0];
        }

        if (_appliedEmu68Type != type)
        {
            var first = _appliedEmu68Type is null;
            _appliedEmu68Type = type;
            if (!first && !_loading)
            {
                var poseidon = DefaultPoseidon();
                SelectedUsbStack = UsbStacks.FirstOrDefault(c => c.Value == poseidon) ?? UsbStacks[0];
                EnableUsbStack = emu68 is not null && !emu68.GetBool("Default") && poseidon.Length > 0;
            }
        }

        RebuildPackages();
    }

    private static void Refill(ObservableCollection<Choice> list, List<Choice> items)
    {
        if (list.SequenceEqual(items))
            return;
        list.Clear();
        foreach (var item in items)
            list.Add(item);
    }

    private static List<string> Items(string cell) =>
        cell.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    // The icon sets and languages follow the Workbench version. Switching version selects the default icon
    // set and drops languages the new version doesn't have.
    private void RefreshOsChoices()
    {
        var sheet = InputDataStore.Current;

        var sets = sheet["IconSets"].Where(r => Items(r["KickstartVersion"]).Contains(_kickstartVersion)).ToList();
        IconSets.Clear();
        foreach (var name in sets.Select(r => r["IconSet"]).Distinct())
            IconSets.Add(name);
        SelectedIconSet = sets.FirstOrDefault(r => r.GetBool("IconsDefaultInstall"))?["IconSet"] ?? IconSets.FirstOrDefault() ?? "";
        OnPropertyChanged(nameof(IconSetDescription));

        var ticked = Languages.Where(l => l.IsSelected).Select(l => l.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var available = sheet["OSLanguages"].Where(r => Items(r["KickstartVersion"]).Contains(_kickstartVersion)).Select(r => r["Language"])
            .Concat(sheet["PackageLanguages"].Select(r => r["Language"]))
            .Where(l => l.Length > 0 && !l.Equals("English", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase);
        Languages.Clear();
        Languages.Add(new LanguageItem("English", true) { CanChange = false });
        foreach (var name in available)
            Languages.Add(new LanguageItem(name, ticked.Contains(name)));
    }

    private void RebuildPackages()
    {
        if (_loading)
            return;

        // What the user changed on the packages that were showing.
        var kept = Packages.ToDictionary(p => p.Key!, p => (p.Selected, p.InstallDrive, p.InstallPath));

        var context = new PackageContext(_kickstartVersion, _emu68VersionType,
            SelectedNetworkStack?.Value ?? "", EnableUsbStack, SelectedUsbStack?.Value ?? "");
        _catalog = PackageCatalog.Selectable(InputDataStore.Current, context);

        Packages.Clear();
        foreach (var info in _catalog.Where(c => c.InScope))
        {
            var item = ItemFor(info);
            if (kept.TryGetValue(info.Name, out var state))
                (item.Selected, item.InstallDrive, item.InstallPath) = state;
            Packages.Add(item);
        }
    }

    private IReadOnlyList<PackageInfo> _catalog = [];

    private static PackageItem ItemFor(PackageInfo info) =>
        new(info.DisplayName, info.Description, info.DefaultSelected, info.DefaultDrive, info.DefaultPath)
        {
            Key = info.Name,
            CanChangeLocation = info.UserDefinablePath,
            DefaultSelected = info.DefaultSelected,
            InScope = info.InScope,
        };

    public override void LoadSettings(SettingsFile file, ICollection<string> warnings)
    {
        _loading = true;
        _kickstartVersion = TextOr(file, "KickstartVersiontoUse", _kickstartVersion);
        OnPropertyChanged(nameof(CanAddUsbToKickstart));
        _emu68VersionType = TextOr(file, "Emu68VersionType", _emu68VersionType);
        RefreshOsChoices();
        RefreshVersionChoices();
        SelectedIconSet = Choice.PickText(IconSets, file.Get("SelectedIconSet"), SelectedIconSet);
        // An empty AHI version means none, so it is read even when empty.
        SelectedAhi = Choice.Pick(AhiVersions, file.Get("AHIVersion"), SelectedAhi);
        SelectedMui = Choice.Pick(MuiVersions, file.Get("MUIVersion"), SelectedMui);
        if (file.Languages.Count > 0)
        {
            _unknownLanguages = [];
            foreach (var name in file.Languages)
            {
                var item = Languages.FirstOrDefault(l => l.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (item is not null)
                    item.IsSelected = true;
                else
                {
                    _unknownLanguages.Add(name);
                    warnings.Add($"The language \"{name}\" isn't offered for this Workbench version, so it won't be installed.");
                }
            }
        }

        SelectedNetworkStack = Choice.Pick(NetworkStacks, file.Get("NetworkStack"), SelectedNetworkStack);
        Ssid = file.Get("SSID") ?? Ssid;
        WifiPassword = file.Get("WifiPassword") ?? WifiPassword;

        EnableUsbStack = file.GetBool("EnableUSBStack") ?? EnableUsbStack;
        SelectedUsbStack = Choice.Pick(UsbStacks, file.Get("PoseidonVersion"), SelectedUsbStack);
        AddUsbToKickstart = file.GetBool("CreateCustomKickstart") ?? AddUsbToKickstart;

        // The packages on offer come from the file's Workbench and Emu68 versions; what the file
        // says about each one (ticked, drive, folder) is then shown on top.
        _loading = false;
        Packages.Clear();
        RebuildPackages();

        foreach (var item in Packages)
        {
            var row = FindRow(file, item.Key);
            if (row is null)
                continue;
            item.Selected = SettingsFile.ParseBool(row["PackageNameUserSelected"]) ?? item.Selected;
            if (item.CanChangeLocation)
            {
                var drive = row["PackageUserDrive"];
                if (!string.IsNullOrEmpty(drive))
                {
                    if (!Drives.Contains(drive))
                        Drives.Add(drive);
                    item.InstallDrive = drive;
                }
                item.InstallPath = row["PackageUserPath"] ?? item.InstallPath;
            }
        }

        foreach (var row in file.Packages.Rows)
        {
            var name = row["PackageName"] ?? "";
            if (SettingsFile.ParseBool(row["PackageNameUserSelected"]) == true && SettingsFile.ParseBool(row["PackageinScope"]) == true
                && _catalog.All(c => c.Name != name))
                warnings.Add($"The package \"{name}\" in the file isn't available for these settings, so it won't be installed.");
        }
    }

    public override void SaveSettings(SettingsFile file)
    {
        file.Set("SelectedIconSet", SelectedIconSet);
        file.Set("AHIVersion", SelectedAhi.Value);
        file.Set("MUIVersion", SelectedMui.Value);
        file.Languages.Clear();
        file.Languages.AddRange(Languages.Where(l => l.IsSelected).Select(l => l.Name));
        file.Languages.AddRange(_unknownLanguages);

        file.Set("NetworkStack", SelectedNetworkStack.Value);
        file.Set("SSID", Ssid);
        file.Set("WifiPassword", WifiPassword);

        file.SetBool("EnableUSBStack", EnableUsbStack);
        file.Set("PoseidonVersion", SelectedUsbStack.Value);
        file.SetBool("CreateCustomKickstart", AddUsbToKickstart);

        // A file with no package rows (a new one) gets a row for every package, as the current
        // imager writes. A loaded file keeps its own rows and has the ones shown here updated.
        var newFile = file.Packages.Rows.Count == 0;
        foreach (var info in _catalog)
        {
            var shown = Packages.FirstOrDefault(p => p.Key == info.Name);
            var row = FindRow(file, info.Name);
            if (row is null)
            {
                if (!newFile)
                    continue;
                row = file.Packages.AddRow();
                row["PackageName"] = info.Name;
                row["PackageType"] = info.Type;
                row["PackageNameFriendlyName"] = info.FriendlyName;
                row["PackageNameGroup"] = info.Group;
                row["PackageNameDescription"] = info.Description;
                row["PackageURL"] = info.Url;
                row["PackageAuthor"] = info.Author;
                row["UserDefinableInstallPath"] = SettingsFile.FormatBool(info.UserDefinablePath);
                row["PackageDefaultDrive"] = info.DefaultDrive;
                row["PackageDefaultPath"] = info.DefaultPath;
                row["PackageNameDefaultInstall"] = SettingsFile.FormatBool(info.DefaultSelected);
                row["PackageNameUserSelected"] = SettingsFile.FormatBool(info.DefaultSelected);
                row["PackageUserDrive"] = info.DefaultDrive;
                row["PackageUserPath"] = info.DefaultPath;
            }
            row["PackageinScope"] = SettingsFile.FormatBool(info.InScope);
            if (shown is null)
                continue;
            row["PackageNameUserSelected"] = SettingsFile.FormatBool(shown.Selected);
            row["PackageUserDrive"] = shown.InstallDrive;
            row["PackageUserPath"] = shown.InstallPath;
        }
    }

    private static SettingsRow? FindRow(SettingsFile file, string? name) =>
        name is null ? null : file.Packages.Rows.FirstOrDefault(r => r["PackageName"] == name);

    private static string? NonEmpty(string? text) => string.IsNullOrEmpty(text) ? null : text;
}
