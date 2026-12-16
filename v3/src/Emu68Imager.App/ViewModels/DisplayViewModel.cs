// Step 3: Pi screen mode, Workbench output, Unicam and the SD card and chipset options.
// The screen modes are the real ones from the input data (Core/Display/ScreenModes.cs), with
// the current imager's rules for which Workbench modes and colour depths can be chosen.
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Emu68Imager.Core.Display;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.ViewModels;

/// <summary>A Workbench screen mode in the drop-down, with which Amigas can show it.</summary>
public sealed record WorkbenchModeChoice(WorkbenchScreenMode Mode)
{
    public override string ToString() =>
        Mode.IsRtg ? Mode.FriendlyName : $"{Mode.FriendlyName} · {Mode.ChipsetText}";
}

/// <summary>A colour depth the chosen Workbench mode can use, with the Amigas that can show it.</summary>
public sealed record DepthChoice(int Bits, string Label)
{
    public override string ToString() => Label;
}

public partial class DisplayViewModel : StepViewModel
{
    private static readonly ScreenModes Modes = ScreenModes.FromSheet(InputDataStore.Current);

    // One choice per Workbench mode, made once, so a mode stays selected when the list is refilled.
    private static readonly Dictionary<WorkbenchScreenMode, WorkbenchModeChoice> ModeChoices =
        Modes.WorkbenchModes.ToDictionary(m => m, m => new WorkbenchModeChoice(m));

    private bool _loading;
    private bool _refreshing;

    /// <summary>The resolutions that go into Devs:Picasso96Settings. RTG Workbench modes must be one of them.</summary>
    public P96ResolutionSet P96 { get; private set; } = P96ResolutionSet.FromSheet(InputDataStore.Current);

    /// <summary>The resolution of the chosen RTG Workbench mode, which has to stay in the P96 list.</summary>
    public (int Width, int Height)? WorkbenchResolution =>
        IsRtg && SelectedWorkbenchScreenMode?.Mode is { } mode ? (mode.Width, mode.Height) : null;

    /// <summary>Use the list the user made in the P96 resolutions window.</summary>
    public void ApplyP96(P96ResolutionSet set)
    {
        P96 = set;
        RefreshWorkbenchModes();
    }

    public DisplayViewModel() : base(3, "Display & Pi", "Display and Raspberry Pi settings",
        "Screen modes for the Pi and Workbench, Unicam, and the SD card and chipset options.")
    {
        foreach (var mode in Modes.PiModes)
            PiScreenModes.Add(new Choice(mode.Name, mode.FriendlyName, mode.FriendlyName));
        PiScreenModes.Add(new Choice(ScreenModes.CustomName, "Custom resolution...", ScreenModes.CustomFriendlyName));

        _selectedPiScreenMode = PiScreenModes[0];   // Automatic, as the current imager starts
        _selectedOutputType = OutputTypes[0];       // Native, as the current imager starts
        _customAspect = CustomAspects[2];           // 16:9
        _customMargins = CustomMarginChoices[0];
        _customScan = CustomScanChoices[0];
        _customBlanking = CustomBlankingChoices[0];
        _unicamScaling = UnicamScalingTypes[1];
        _selectedSdSpeed = SdSpeeds.First(s => s.Value == "50");
        _selectedAgnus = AgnusTypes[0];
        _sdLowSpeed = true;   // as the current imager starts: low speed on, DMA and IRQ off
        _enableBupTest = StableEmu68Row()?.GetBool("EnableBupTest") ?? false;
        RefreshWorkbenchModes();
    }

    // ---- Raspberry Pi screen mode. Settings: ScreenModetoUse, ScreenModetoUseFriendlyName, CustomScreenMode_* ----
    public ObservableCollection<Choice> PiScreenModes { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustomMode))]
    private Choice _selectedPiScreenMode;

    public bool IsCustomMode => SelectedPiScreenMode.Value == ScreenModes.CustomName;

    partial void OnSelectedPiScreenModeChanged(Choice? oldValue, Choice newValue)
    {
        // Choosing the custom mode starts it from the current imager's starting values.
        if (!_loading && newValue.Value == ScreenModes.CustomName && oldValue?.Value != ScreenModes.CustomName)
        {
            CustomWidth = "";
            CustomHeight = "";
            CustomAspect = "16:9";
            CustomMargins = CustomMarginChoices[0];
            CustomScan = CustomScanChoices[0];
            CustomBlanking = CustomBlankingChoices[0];
        }
        RefreshWorkbenchModes();
    }

    public string CustomWidthHint => $"{ScreenModes.CustomMinWidth} to {ScreenModes.CustomMaxWidth}";
    public string CustomHeightHint => $"{ScreenModes.CustomMinHeight} to {ScreenModes.CustomMaxHeight}";
    public string CustomFramerateHint => $"{ScreenModes.CustomMinFramerate} to {ScreenModes.CustomMaxFramerate}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CustomProblem), nameof(HasCustomProblem))]
    private string _customWidth = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CustomProblem), nameof(HasCustomProblem))]
    private string _customHeight = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CustomProblem), nameof(HasCustomProblem))]
    private string _customFramerate = "";

    partial void OnCustomWidthChanged(string value) => RefreshWorkbenchModes();
    partial void OnCustomHeightChanged(string value) => RefreshWorkbenchModes();

    public IReadOnlyList<string> CustomAspects { get; } = ["4:3", "14:9", "16:9", "5:4", "16:10", "15:9"];
    [ObservableProperty] private string _customAspect;

    public IReadOnlyList<Choice> CustomMarginChoices { get; } = [new("Disabled", "No margins"), new("Enabled", "Margins")];
    [ObservableProperty] private Choice _customMargins;

    public IReadOnlyList<Choice> CustomScanChoices { get; } = [new("Progressive", "Progressive"), new("Interlace", "Interlaced")];
    [ObservableProperty] private Choice _customScan;

    public IReadOnlyList<Choice> CustomBlankingChoices { get; } = [new("Normal", "Normal blanking"), new("Reduced", "Reduced blanking")];
    [ObservableProperty] private Choice _customBlanking;

    private static int? InRange(string text, int min, int max) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var v) && v >= min && v <= max ? v : null;

    private int? ValidCustomWidth => InRange(CustomWidth, ScreenModes.CustomMinWidth, ScreenModes.CustomMaxWidth);
    private int? ValidCustomHeight => InRange(CustomHeight, ScreenModes.CustomMinHeight, ScreenModes.CustomMaxHeight);
    private int? ValidCustomFramerate => InRange(CustomFramerate, ScreenModes.CustomMinFramerate, ScreenModes.CustomMaxFramerate);

    /// <summary>What's wrong with the custom resolution, or null when it's complete and in range.</summary>
    public string? CustomProblem
    {
        get
        {
            var problems = new List<string>();
            if (ValidCustomWidth is null) problems.Add($"a width from {CustomWidthHint}");
            if (ValidCustomHeight is null) problems.Add($"a height from {CustomHeightHint}");
            if (ValidCustomFramerate is null) problems.Add($"a frame rate from {CustomFramerateHint}");
            return problems.Count == 0 ? null : "Enter " + JoinAnd(problems) + ".";
        }
    }

    public bool HasCustomProblem => CustomProblem is not null;

    // ---- Workbench output. Settings: ScreenModeType, ScreenModetoUseWB, ScreenModeWBColourDepth,
    //      WorkbenchBackDropEnabled. (The P96 resolutions aren't saved in settings files.) ----
    public ObservableCollection<Choice> OutputTypes { get; } =
        [new("Native", "Native (Amiga chipset)"), new("RTG", "RTG (Picasso96)")];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRtg), nameof(UnicamAvailable), nameof(UnicamNote))]
    private Choice _selectedOutputType;

    public bool IsRtg => SelectedOutputType.Value == "RTG";

    partial void OnSelectedOutputTypeChanged(Choice value)
    {
        // Unicam needs RTG output; the current imager unticks it for native output.
        if (!IsRtg) UnicamEnabled = false;
        RefreshWorkbenchModes();
    }

    public ObservableCollection<WorkbenchModeChoice> WorkbenchScreenModes { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChooseDepth), nameof(DepthNote))]
    private WorkbenchModeChoice? _selectedWorkbenchScreenMode;

    /// <summary>Why there are no Workbench modes to choose, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWorkbenchProblem))]
    private string? _workbenchProblem;

    public bool HasWorkbenchProblem => WorkbenchProblem is not null;

    partial void OnSelectedWorkbenchScreenModeChanged(WorkbenchModeChoice? oldValue, WorkbenchModeChoice? newValue)
    {
        if (_refreshing && newValue is null) return; // the list is being refilled
        DepthOptions.Clear();
        if (newValue is null)
        {
            SelectedDepth = null;
            return;
        }
        foreach (var bits in newValue.Mode.Depths)
            DepthOptions.Add(new DepthChoice(bits, DepthLabel(newValue.Mode, bits)));
        OnPropertyChanged(nameof(CanChooseDepth));
        // A new mode starts at its default depth, as in the current imager.
        SelectedDepth = DepthOptions.FirstOrDefault(d => d.Bits == newValue.Mode.DefaultDepth) ?? DepthOptions.LastOrDefault();
    }

    // Refills the Workbench modes for the output and Pi mode, keeping the chosen one if it's still offered.
    private void RefreshWorkbenchModes()
    {
        if (_loading) return;
        var piMode = Modes.PiModes.FirstOrDefault(m => m.Name == SelectedPiScreenMode.Value);
        int? width = piMode?.Width, height = piMode?.Height;
        WorkbenchProblem = null;
        if (IsCustomMode)
        {
            width = ValidCustomWidth;
            height = ValidCustomHeight;
            if (width is null || height is null)
                WorkbenchProblem = "Set the custom resolution first.";
        }

        var modes = WorkbenchProblem is null
            ? Modes.WorkbenchModesFor(IsRtg, width, height).Where(m => !m.IsRtg || P96.IsIncluded(m.Width, m.Height)).ToList()
            : [];
        var keep = SelectedWorkbenchScreenMode is { } current && modes.Contains(current.Mode) ? current : null;
        var keptDepth = keep is null ? null : SelectedDepth?.Bits;

        // Refilling the list can make the drop-down clear its selection, so the kept mode and
        // its depth are put back afterwards.
        _refreshing = true;
        WorkbenchScreenModes.Clear();
        foreach (var mode in modes)
            WorkbenchScreenModes.Add(ModeChoices[mode]);
        _refreshing = false;

        var pick = keep?.Mode ?? ScreenModes.DefaultFrom(modes, IsRtg, piIsAutomatic: width is null);
        if (pick is null)
        {
            SelectedWorkbenchScreenMode = null;
            WorkbenchProblem ??= "No Workbench screen mode fits this Raspberry Pi screen mode.";
            return;
        }
        if (SelectedWorkbenchScreenMode == ModeChoices[pick])
            OnPropertyChanged(nameof(SelectedWorkbenchScreenMode));
        else
            SelectedWorkbenchScreenMode = ModeChoices[pick];
        if (keptDepth is { } bits && DepthOptions.FirstOrDefault(d => d.Bits == bits) is { } depth)
            SelectedDepth = depth;
    }

    public ObservableCollection<DepthChoice> DepthOptions { get; } = [];

    [ObservableProperty]
    private DepthChoice? _selectedDepth;

    public bool CanChooseDepth => DepthOptions.Count > 1;

    public string DepthNote => SelectedWorkbenchScreenMode?.Mode switch
    {
        null => "",
        { IsRtg: true } => "The colour depths the Picasso96 settings give every RTG screen mode.",
        _ => "Each depth says which Amigas can show it in this screen mode.",
    };

    private static string DepthLabel(WorkbenchScreenMode mode, int bits)
    {
        var colours = $"{ScreenModes.ColourCount(bits)} colours ({bits}-bit)";
        return mode.IsRtg ? colours : $"{colours} · {ScreenModes.DescribeChipsets(mode.ChipsetsFor(bits))}";
    }

    [ObservableProperty]
    private bool _backdrop = true;

    // ---- Unicam. Settings: Unicam* ----
    // Empty means the Unicam default, as in the current imager.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UnicamOptionsVisible))]
    private bool _unicamEnabled;

    public bool UnicamOptionsVisible => UnicamEnabled;
    public bool UnicamAvailable => IsRtg;
    public string UnicamNote => IsRtg ? "" : "Unicam needs RTG output. Choose RTG under Workbench output to use it.";

    [ObservableProperty] private bool _unicamStartOnBoot;

    // The camera chip. "c790" only works with Emu68 versions that allow it (Emu68Versions.AllowC790).
    // The current imager doesn't save the device type in settings files, so neither does v3.
    public ObservableCollection<Choice> UnicamDevices { get; } = [new("ft", "FT"), new("c790", "C790")];

    [ObservableProperty]
    private Choice _selectedUnicamDevice = new("ft", "FT");

    public bool CanUseC790 =>
        InputDataStore.Current["Emu68Versions"].FirstOrDefault(r => r["Emu68VersionType"] == _emu68VersionType)?.GetBool("AllowC790") ?? false;

    /// <summary>True just after C790 was chosen on an Emu68 version that can't use it (it goes back to FT).</summary>
    [ObservableProperty] private bool _c790Refused;

    partial void OnSelectedUnicamDeviceChanged(Choice value)
    {
        if (value.Value == "c790" && !CanUseC790)
        {
            SelectedUnicamDevice = UnicamDevices[0];
            C790Refused = true;
        }
        else
            C790Refused = false;
    }

    public ObservableCollection<Choice> UnicamScalingTypes { get; } = [new("Integer", "Integer"), new("Smooth", "Smooth")];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UnicamSmooth), nameof(UnicamProblem), nameof(HasUnicamProblem))]
    private Choice _unicamScaling;

    /// <summary>The B and C parameters only apply to smooth scaling.</summary>
    public bool UnicamSmooth => UnicamScaling.Value == "Smooth";

    // Scan lines are 0 to 4, and B and C are 0 to 1000, as the current imager's sliders.
    public IReadOnlyList<Choice> UnicamScanLineChoices { get; } =
        [.. Enumerable.Range(0, 5).Select(i => new Choice(i.ToString(CultureInfo.InvariantCulture), i.ToString(CultureInfo.InvariantCulture)))];

    public string UnicamProblem
    {
        get
        {
            if (!UnicamSmooth)
                return "";
            foreach (var (name, text) in new[] { ("B parameter", UnicamBParameter), ("C parameter", UnicamCParameter) })
                if (text.Length > 0 && !(int.TryParse(text, out var n) && n is >= 0 and <= 1000))
                    return $"{name} must be a whole number from 0 to 1000.";
            return "";
        }
    }

    public bool HasUnicamProblem => UnicamProblem.Length > 0;
    partial void OnUnicamBParameterChanged(string value) { OnPropertyChanged(nameof(UnicamProblem)); OnPropertyChanged(nameof(HasUnicamProblem)); }
    partial void OnUnicamCParameterChanged(string value) { OnPropertyChanged(nameof(UnicamProblem)); OnPropertyChanged(nameof(HasUnicamProblem)); }
    [ObservableProperty] private string _unicamAspectRatio = "";
    [ObservableProperty] private string _unicamSizeX = "";
    [ObservableProperty] private string _unicamSizeY = "";
    [ObservableProperty] private string _unicamOffsetX = "";
    [ObservableProperty] private string _unicamOffsetY = "";
    [ObservableProperty] private string _unicamPhase = "";
    [ObservableProperty] private string _unicamBParameter = "";
    [ObservableProperty] private string _unicamCParameter = "";
    [ObservableProperty] private string _unicamScanLinesLaced = "";
    [ObservableProperty] private string _unicamScanLinesNonLaced = "";

    // "Enable scan lines" is not saved: as in the current imager, it is on when either value is set.
    // Unlike the current imager (which only hides the sliders), turning it off clears both values,
    // so no scan lines are saved or written. Turning it on starts both at 0, as the sliders do.
    [ObservableProperty] private bool _unicamScanLinesEnabled;

    // The Framethrower draws scan lines; Emu68 tells it the level at boot from config.txt
    // (dtparam=sc/scl on the unicam overlay). Only versions that use the 1.1 config.txt template
    // ("Emu68 ConfigTXT - WIP") do that. Emu68 1.0.7 reads options from cmdline.txt and has no
    // scan line option, so the imager's "scanline=" there does nothing (see
    // docs/ORIGINAL-IMAGER-ISSUES.md, item 2). The sheet has no column for this, unlike AllowC790.
    public bool CanUseScanLines =>
        InputDataStore.Current["Emu68Versions"].FirstOrDefault(r => r["Emu68VersionType"] == _emu68VersionType)?["Packages"]
            .Split(',').Contains("Emu68 ConfigTXT - WIP") ?? false;

    /// <summary>The box can be ticked only where scan lines work, but can always be unticked
    /// (a settings file loaded for 1.0.7 may have them on).</summary>
    public bool CanChangeScanLines => CanUseScanLines || UnicamScanLinesEnabled;

    partial void OnUnicamScanLinesEnabledChanged(bool value)
    {
        OnPropertyChanged(nameof(CanChangeScanLines));
        if (value)
        {
            if (UnicamScanLinesNonLaced.Length == 0) UnicamScanLinesNonLaced = "0";
            if (UnicamScanLinesLaced.Length == 0) UnicamScanLinesLaced = "0";
        }
        else
            UnicamScanLinesLaced = UnicamScanLinesNonLaced = "";
    }

    // ---- Emu68 version. The SD card and chipset options follow the chosen Emu68 version, as in the
    // current imager: a stable release ("Release") only has the Buptest and low speed options. ----
    private string _emu68VersionType = "Release";
    private string? _appliedEmu68Type;

    /// <summary>Make the SD card and chipset options follow the Emu68 version chosen on the Amiga OS page.</summary>
    public void Follow(AmigaOsViewModel os)
    {
        ApplyEmu68(os);
        os.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(AmigaOsViewModel.SelectedEmu68Version) or nameof(AmigaOsViewModel.InstallOsFiles))
                ApplyEmu68(os);
        };
    }

    private static InputDataRow? StableEmu68Row() =>
        InputDataStore.Current["Emu68Versions"].FirstOrDefault(r => r["Emu68VersionType"] == "Release")
        ?? InputDataStore.Current["Emu68Versions"].FirstOrDefault(r => r.GetBool("Default"));

    /// <summary>False when only the Emu68 boot files are installed, so there are no Workbench screen settings.</summary>
    [ObservableProperty]
    private bool _installOsFiles = true;

    private void ApplyEmu68(AmigaOsViewModel os)
    {
        InstallOsFiles = os.InstallOsFiles;
        _emu68VersionType = os.SelectedEmu68Version.Value;
        OnPropertyChanged(nameof(ShowBetaOptions));
        OnPropertyChanged(nameof(CanUseScanLines));
        OnPropertyChanged(nameof(CanChangeScanLines));
        OnPropertyChanged(nameof(CanEnableBupTest));
        var first = _appliedEmu68Type is null;
        var changed = _appliedEmu68Type != _emu68VersionType;
        _appliedEmu68Type = _emu68VersionType;
        if (first || !changed || _loading)
            return;

        OnPropertyChanged(nameof(CanUseC790));
        C790Refused = false;
        // A version that can't set scan lines turns them off. (A loaded file keeps what it has.)
        if (!CanUseScanLines)
            UnicamScanLinesEnabled = false;
        if (SelectedUnicamDevice.Value == "c790" && !CanUseC790)
        {
            // This version can't use the C790 camera, so Unicam goes back to off with its defaults.
            SelectedUnicamDevice = UnicamDevices[0];
            UnicamEnabled = false;
            UnicamStartOnBoot = false;
            UnicamScaling = UnicamScalingTypes[1];
            UnicamBParameter = UnicamCParameter = UnicamPhase = UnicamAspectRatio = "";
            UnicamScanLinesEnabled = false;
            UnicamSizeX = UnicamSizeY = UnicamOffsetX = UnicamOffsetY = "";
        }

        // Choosing another Emu68 version puts the options back to how that version starts.
        DisableScsiDevice = false;
        EnableDma = false;
        EnableIrq = false;
        SelectedAgnus = AgnusTypes[0];
        SdLowSpeed = true;
        SdOverclock = false;
        if (!CanEnableBupTest)
            EnableBupTest = false;
    }

    /// <summary>SCSI, Agnus, DMA, IRQ and overclock options are for the beta Emu68 versions, not the stable release.</summary>
    public bool ShowBetaOptions => _emu68VersionType != "Release";

    /// <summary>Some Emu68 versions can't run the Buptest, so the option stays off.</summary>
    public bool CanEnableBupTest =>
        InputDataStore.Current["Emu68Versions"].FirstOrDefault(r => r["Emu68VersionType"] == _emu68VersionType)?.GetBool("EnableBupTest") ?? true;

    partial void OnEnableBupTestChanged(bool value)
    {
        if (value && !CanEnableBupTest)
            EnableBupTest = false;
    }

    // ---- SD card. Settings: SDLowSpeed, SDOverClock, SDOverClockSpeed ----
    // Low speed and overclock exclude each other. Overclock starts at 50 MHz, and anything over 50 is an overclock.
    [ObservableProperty] private bool _sdLowSpeed;

    partial void OnSdLowSpeedChanged(bool value)
    {
        if (value && !_loading)
            SdOverclock = false;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SdSpeedVisible))]
    private bool _sdOverclock;

    partial void OnSdOverclockChanged(bool value)
    {
        if (value && !_loading)
        {
            SdLowSpeed = false;
            SelectedSdSpeed = SdSpeeds.First(s => s.Value == "50");
        }
    }

    public bool SdSpeedVisible => SdOverclock;

    /// <summary>True when the chosen speed is over the normal 50 MHz.</summary>
    public bool SdSpeedIsOverclock => int.TryParse(SelectedSdSpeed.Value, out var mhz) && mhz > 50;

    // 30 to 100 MHz in steps of 10, as the current imager's slider.
    public ObservableCollection<Choice> SdSpeeds { get; } =
        new(Enumerable.Range(3, 8).Select(i => new Choice((i * 10).ToString(CultureInfo.InvariantCulture), $"{i * 10} MHz")));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SdSpeedIsOverclock))]
    private Choice _selectedSdSpeed;

    // ---- Chipset and boot. Settings: EnableBupTest, SCSIDeviceDisabled, AgnusType, DMAEnabled, IRQEnabled ----
    [ObservableProperty] private bool _enableBupTest;
    [ObservableProperty] private bool _disableScsiDevice;
    public ObservableCollection<Choice> AgnusTypes { get; } = [new("", "Automatic"), new("NTSC", "NTSC"), new("PAL", "PAL")];
    [ObservableProperty] private Choice _selectedAgnus;
    // DMA and IRQ go on and off together, and IRQ can't be changed while DMA is on.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChangeIrq))]
    private bool _enableDma;

    [ObservableProperty] private bool _enableIrq;

    public bool CanChangeIrq => !EnableDma;

    partial void OnEnableDmaChanged(bool value)
    {
        if (!_loading)
            EnableIrq = value;
    }

    public override void LoadSettings(SettingsFile file, ICollection<string> warnings)
    {
        _loading = true;
        try
        {
            var mode = file.Get("ScreenModetoUse");
            if (!string.IsNullOrEmpty(mode))
                SelectedPiScreenMode = Find(PiScreenModes, mode, "Raspberry Pi screen mode", SelectedPiScreenMode, warnings);
            CustomWidth = TextOr(file, "CustomScreenMode_Width", CustomWidth);
            CustomHeight = TextOr(file, "CustomScreenMode_Height", CustomHeight);
            CustomFramerate = TextOr(file, "CustomScreenMode_Framerate", CustomFramerate);
            var aspect = file.Get("CustomScreenMode_Aspect");
            if (!string.IsNullOrEmpty(aspect))
            {
                if (CustomAspects.Contains(aspect)) CustomAspect = aspect;
                else warnings.Add($"The custom aspect ratio {aspect} isn't one the imager offers, so 16:9 is used.");
            }
            CustomMargins = FindIfSet(CustomMarginChoices, file.Get("CustomScreenMode_Margins"), "custom margins", CustomMargins, warnings);
            CustomScan = FindIfSet(CustomScanChoices, file.Get("CustomScreenMode_Interlace"), "custom interlace", CustomScan, warnings);
            CustomBlanking = FindIfSet(CustomBlankingChoices, file.Get("CustomScreenMode_RB"), "custom blanking", CustomBlanking, warnings);

            var outputType = file.Get("ScreenModeType");
            if (!string.IsNullOrEmpty(outputType))
                SelectedOutputType = Find(OutputTypes, outputType, "Workbench output", SelectedOutputType, warnings);
        }
        finally
        {
            _loading = false;
        }
        if (!IsRtg) UnicamEnabled = false;
        RefreshWorkbenchModes();

        var wbMode = file.Get("ScreenModetoUseWB");
        if (!string.IsNullOrEmpty(wbMode))
        {
            var found = WorkbenchScreenModes.FirstOrDefault(c => c.Mode.FriendlyName == wbMode);
            if (found is not null)
                SelectedWorkbenchScreenMode = found;
            else
                warnings.Add($"The Workbench screen mode \"{wbMode}\" isn't available with these display settings, " +
                             $"so {SelectedWorkbenchScreenMode?.Mode.FriendlyName ?? "none"} is used.");
        }
        if (file.GetInt("ScreenModeWBColourDepth") is { } bits)
        {
            var depth = DepthOptions.FirstOrDefault(d => d.Bits == bits);
            if (depth is not null)
                SelectedDepth = depth;
            else if (SelectedWorkbenchScreenMode is not null)
                warnings.Add($"{bits}-bit colour isn't possible in {SelectedWorkbenchScreenMode.Mode.FriendlyName}, " +
                             $"so {SelectedDepth?.Bits}-bit is used.");
        }
        Backdrop = file.GetBool("WorkbenchBackDropEnabled") ?? Backdrop;

        UnicamEnabled = (file.GetBool("UnicamEnabled") ?? UnicamEnabled) && UnicamAvailable;
        UnicamStartOnBoot = file.GetBool("UnicamStartonBoot") ?? UnicamStartOnBoot;
        UnicamScaling = FindIfSet(UnicamScalingTypes, file.Get("UnicamScalingType"), "Unicam scaling", UnicamScaling, warnings);
        UnicamAspectRatio = file.Get("UnicamAspectRatio") ?? UnicamAspectRatio;
        UnicamSizeX = file.Get("UnicamSizeX") ?? UnicamSizeX;
        UnicamSizeY = file.Get("UnicamSizeY") ?? UnicamSizeY;
        UnicamOffsetX = file.Get("UnicamOffsetX") ?? UnicamOffsetX;
        UnicamOffsetY = file.Get("UnicamOffsetY") ?? UnicamOffsetY;
        UnicamPhase = file.Get("UnicamPhase") ?? UnicamPhase;
        UnicamBParameter = file.Get("UnicamBParameter") ?? UnicamBParameter;
        UnicamCParameter = file.Get("UnicamCParameter") ?? UnicamCParameter;
        var laced = file.Get("UnicamScanLinesLaced") ?? UnicamScanLinesLaced;
        var nonLaced = file.Get("UnicamScanLinesNonLaced") ?? UnicamScanLinesNonLaced;
        UnicamScanLinesEnabled = laced.Length > 0 || nonLaced.Length > 0;
        UnicamScanLinesLaced = laced;
        UnicamScanLinesNonLaced = nonLaced;

        SdLowSpeed = file.GetBool("SDLowSpeed") ?? SdLowSpeed;
        SdOverclock = file.GetBool("SDOverClock") ?? SdOverclock;
        SelectedSdSpeed = FindIfSet(SdSpeeds, file.Get("SDOverClockSpeed"), "SD speed", SelectedSdSpeed, warnings);

        EnableBupTest = file.GetBool("EnableBupTest") ?? EnableBupTest;
        DisableScsiDevice = file.GetBool("SCSIDeviceDisabled") ?? DisableScsiDevice;
        // An empty Agnus type means automatic, so it is read even when empty.
        if (file.Get("AgnusType") is { } agnus)
            SelectedAgnus = Find(AgnusTypes, agnus, "Agnus type", SelectedAgnus, warnings);
        EnableDma = file.GetBool("DMAEnabled") ?? EnableDma;
        EnableIrq = file.GetBool("IRQEnabled") ?? EnableIrq;
    }

    public override void SaveSettings(SettingsFile file)
    {
        file.Set("ScreenModetoUse", SelectedPiScreenMode.Value);
        file.Set("ScreenModetoUseFriendlyName", SelectedPiScreenMode.FriendlyName ?? SelectedPiScreenMode.Label);
        // The custom mode's numbers, Unicam's and the SD speed are written only while they are
        // switched on; otherwise the file keeps what it had, as the current imager does.
        if (IsCustomMode)
        {
            file.Set("CustomScreenMode_Width", CustomWidth);
            file.Set("CustomScreenMode_Height", CustomHeight);
            file.Set("CustomScreenMode_Framerate", CustomFramerate);
            file.Set("CustomScreenMode_Aspect", CustomAspect);
            file.Set("CustomScreenMode_Margins", CustomMargins.Value);
            file.Set("CustomScreenMode_Interlace", CustomScan.Value);
            file.Set("CustomScreenMode_RB", CustomBlanking.Value);
        }

        file.Set("ScreenModeType", SelectedOutputType.Value);
        file.Set("ScreenModetoUseWB", SelectedWorkbenchScreenMode?.Mode.FriendlyName ?? "");
        file.SetInt("ScreenModeWBColourDepth", SelectedDepth?.Bits);
        file.SetBool("WorkbenchBackDropEnabled", Backdrop);

        file.SetBool("UnicamEnabled", UnicamEnabled);
        if (UnicamEnabled)
        {
            file.SetBool("UnicamStartonBoot", UnicamStartOnBoot);
            file.Set("UnicamScalingType", UnicamScaling.Value);
            file.Set("UnicamAspectRatio", UnicamAspectRatio);
            file.Set("UnicamSizeX", UnicamSizeX);
            file.Set("UnicamSizeY", UnicamSizeY);
            file.Set("UnicamOffsetX", UnicamOffsetX);
            file.Set("UnicamOffsetY", UnicamOffsetY);
            file.Set("UnicamPhase", UnicamPhase);
            file.Set("UnicamBParameter", UnicamBParameter);
            file.Set("UnicamCParameter", UnicamCParameter);
            file.Set("UnicamScanLinesLaced", UnicamScanLinesLaced);
            file.Set("UnicamScanLinesNonLaced", UnicamScanLinesNonLaced);
        }

        file.SetBool("SDLowSpeed", SdLowSpeed);
        file.SetBool("SDOverClock", SdOverclock);
        if (SdOverclock)
            file.Set("SDOverClockSpeed", SelectedSdSpeed.Value);

        file.SetBool("EnableBupTest", EnableBupTest);
        file.SetBool("SCSIDeviceDisabled", DisableScsiDevice);
        file.Set("AgnusType", SelectedAgnus.Value);
        file.SetBool("DMAEnabled", EnableDma);
        file.SetBool("IRQEnabled", EnableIrq);
    }

    // These lists hold every value the imager allows, so a value from a file that isn't in
    // them is reported and replaced rather than added.
    private static Choice Find(IReadOnlyList<Choice> choices, string value, string what, Choice current, ICollection<string> warnings)
    {
        var found = choices.FirstOrDefault(c => string.Equals(c.Value, value, System.StringComparison.OrdinalIgnoreCase));
        if (found is not null) return found;
        warnings.Add($"The {what} \"{value}\" isn't one the imager offers, so {current.Label} is used.");
        return current;
    }

    private static Choice FindIfSet(IReadOnlyList<Choice> choices, string? value, string what, Choice current, ICollection<string> warnings) =>
        string.IsNullOrEmpty(value) ? current : Find(choices, value, what, current, warnings);

    private static string JoinAnd(IReadOnlyList<string> items) =>
        items.Count == 1 ? items[0] : string.Join(", ", items.Take(items.Count - 1)) + " and " + items[^1];
}
