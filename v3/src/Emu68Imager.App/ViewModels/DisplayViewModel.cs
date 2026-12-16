// Step 3: Pi screen mode, Workbench output, Unicam and the SD card and chipset options.
// Dummy data for now; later the screen modes come from the spreadsheet data.
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.ViewModels;

public partial class DisplayViewModel : StepViewModel
{
    // How the current imager saves the custom mode.
    private const string CustomModeValue = "Custom";

    public DisplayViewModel() : base(3, "Display & Pi", "Display and Raspberry Pi settings",
        "Screen modes for the Pi and Workbench, Unicam, and the SD card and chipset options.")
    {
        _selectedPiScreenMode = PiScreenModes[0];
        _selectedOutputType = OutputTypes[1];
        _unicamScaling = UnicamScalingTypes[1];
        _selectedSdSpeed = SdSpeeds.First(s => s.Value == "50");
        _selectedAgnus = AgnusTypes[0];
    }

    // ---- Raspberry Pi screen mode. Settings: ScreenModetoUse, ScreenModetoUseFriendlyName, CustomScreenMode_* ----
    // Placeholder values until the list comes from the input data.
    public ObservableCollection<Choice> PiScreenModes { get; } =
    [
        new("1920x1080p60", "1920x1080 @ 60Hz"),
        new("1280x720p60", "1280x720 @ 60Hz"),
        new("1024x768p60", "1024x768 @ 60Hz"),
        new("800x600p60", "800x600 @ 60Hz"),
        new(CustomModeValue, "Custom resolution...", "Custom ScreenMode"),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustomMode))]
    private Choice _selectedPiScreenMode;

    public bool IsCustomMode => SelectedPiScreenMode.Value == CustomModeValue;

    [ObservableProperty] private string _customWidth = "1920";
    [ObservableProperty] private string _customHeight = "1080";
    [ObservableProperty] private string _customFramerate = "60";
    [ObservableProperty] private string _customAspect = "16:9";
    [ObservableProperty] private string _customMargins = "0";
    [ObservableProperty] private bool _customInterlace;
    [ObservableProperty] private bool _customReducedBlanking;

    // ---- Workbench output. Settings: ScreenModeType, ScreenModetoUseWB, ScreenModeWBColourDepth,
    //      WorkbenchBackDropEnabled. (The P96 resolutions aren't saved in settings files.) ----
    public ObservableCollection<Choice> OutputTypes { get; } =
        [new("Native", "Native (Amiga chipset)"), new("RTG", "RTG (Picasso96)")];

    [ObservableProperty]
    private Choice _selectedOutputType;

    public ObservableCollection<string> WorkbenchScreenModes { get; } =
        ["1920x1080", "1280x720", "1024x768", "800x600", "640x480"];

    [ObservableProperty]
    private string _selectedWorkbenchScreenMode = "1280x720";

    // Colour depth in bits, 1 to 24, as the current imager's slider.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ColourDepthText))]
    private double _colourDepth = 16;

    public string ColourDepthText
    {
        get
        {
            var bits = (int)ColourDepth;
            return $"{bits}-bit · {(1L << bits).ToString("N0", CultureInfo.CurrentCulture)} colours";
        }
    }

    [ObservableProperty]
    private bool _backdrop = true;

    // ---- Unicam. Settings: Unicam* ----
    // Empty means the Unicam default, as in the current imager.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UnicamOptionsVisible))]
    private bool _unicamEnabled;

    public bool UnicamOptionsVisible => UnicamEnabled;

    [ObservableProperty] private bool _unicamStartOnBoot;
    public ObservableCollection<Choice> UnicamScalingTypes { get; } = [new("Integer", "Integer"), new("Smooth", "Smooth")];
    [ObservableProperty] private Choice _unicamScaling;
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

    // ---- SD card. Settings: SDLowSpeed, SDOverClock, SDOverClockSpeed ----
    [ObservableProperty] private bool _sdLowSpeed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SdSpeedVisible))]
    private bool _sdOverclock;

    public bool SdSpeedVisible => SdOverclock;

    // 30 to 100 MHz in steps of 10, as the current imager's slider.
    public ObservableCollection<Choice> SdSpeeds { get; } =
        new(Enumerable.Range(3, 8).Select(i => new Choice((i * 10).ToString(CultureInfo.InvariantCulture), $"{i * 10} MHz")));

    [ObservableProperty] private Choice _selectedSdSpeed;

    // ---- Chipset and boot. Settings: EnableBupTest, SCSIDeviceDisabled, AgnusType, DMAEnabled, IRQEnabled ----
    [ObservableProperty] private bool _enableBupTest;
    [ObservableProperty] private bool _disableScsiDevice;
    public ObservableCollection<Choice> AgnusTypes { get; } = [new("", "Automatic"), new("NTSC", "NTSC"), new("PAL", "PAL")];
    [ObservableProperty] private Choice _selectedAgnus;
    [ObservableProperty] private bool _enableDma = true;
    [ObservableProperty] private bool _enableIrq = true;

    public override void LoadSettings(SettingsFile file, ICollection<string> warnings)
    {
        var mode = file.Get("ScreenModetoUse");
        if (!string.IsNullOrEmpty(mode))
            SelectedPiScreenMode = Choice.Pick(PiScreenModes, mode, SelectedPiScreenMode, file.Get("ScreenModetoUseFriendlyName"));
        CustomWidth = TextOr(file, "CustomScreenMode_Width", CustomWidth);
        CustomHeight = TextOr(file, "CustomScreenMode_Height", CustomHeight);
        CustomFramerate = TextOr(file, "CustomScreenMode_Framerate", CustomFramerate);
        CustomAspect = TextOr(file, "CustomScreenMode_Aspect", CustomAspect);
        CustomMargins = TextOr(file, "CustomScreenMode_Margins", CustomMargins);
        CustomInterlace = file.GetBool("CustomScreenMode_Interlace") ?? CustomInterlace;
        CustomReducedBlanking = file.GetBool("CustomScreenMode_RB") ?? CustomReducedBlanking;

        var outputType = file.Get("ScreenModeType");
        if (!string.IsNullOrEmpty(outputType))
            SelectedOutputType = Choice.Pick(OutputTypes, outputType, SelectedOutputType);
        SelectedWorkbenchScreenMode = Choice.PickText(WorkbenchScreenModes, file.Get("ScreenModetoUseWB"), SelectedWorkbenchScreenMode);
        if (file.GetInt("ScreenModeWBColourDepth") is { } depth)
            ColourDepth = System.Math.Clamp(depth, 1, 24);
        Backdrop = file.GetBool("WorkbenchBackDropEnabled") ?? Backdrop;

        UnicamEnabled = file.GetBool("UnicamEnabled") ?? UnicamEnabled;
        UnicamStartOnBoot = file.GetBool("UnicamStartonBoot") ?? UnicamStartOnBoot;
        var scaling = file.Get("UnicamScalingType");
        if (!string.IsNullOrEmpty(scaling))
            UnicamScaling = Choice.Pick(UnicamScalingTypes, scaling, UnicamScaling);
        UnicamAspectRatio = file.Get("UnicamAspectRatio") ?? UnicamAspectRatio;
        UnicamSizeX = file.Get("UnicamSizeX") ?? UnicamSizeX;
        UnicamSizeY = file.Get("UnicamSizeY") ?? UnicamSizeY;
        UnicamOffsetX = file.Get("UnicamOffsetX") ?? UnicamOffsetX;
        UnicamOffsetY = file.Get("UnicamOffsetY") ?? UnicamOffsetY;
        UnicamPhase = file.Get("UnicamPhase") ?? UnicamPhase;
        UnicamBParameter = file.Get("UnicamBParameter") ?? UnicamBParameter;
        UnicamCParameter = file.Get("UnicamCParameter") ?? UnicamCParameter;
        UnicamScanLinesLaced = file.Get("UnicamScanLinesLaced") ?? UnicamScanLinesLaced;
        UnicamScanLinesNonLaced = file.Get("UnicamScanLinesNonLaced") ?? UnicamScanLinesNonLaced;

        SdLowSpeed = file.GetBool("SDLowSpeed") ?? SdLowSpeed;
        SdOverclock = file.GetBool("SDOverClock") ?? SdOverclock;
        var speed = file.Get("SDOverClockSpeed");
        if (!string.IsNullOrEmpty(speed))
            SelectedSdSpeed = Choice.Pick(SdSpeeds, speed, SelectedSdSpeed, $"{speed} MHz");

        EnableBupTest = file.GetBool("EnableBupTest") ?? EnableBupTest;
        DisableScsiDevice = file.GetBool("SCSIDeviceDisabled") ?? DisableScsiDevice;
        // An empty Agnus type means automatic, so it is read even when empty.
        SelectedAgnus = Choice.Pick(AgnusTypes, file.Get("AgnusType"), SelectedAgnus);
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
            file.Set("CustomScreenMode_Margins", CustomMargins);
            file.SetBool("CustomScreenMode_Interlace", CustomInterlace);
            file.SetBool("CustomScreenMode_RB", CustomReducedBlanking);
        }

        file.Set("ScreenModeType", SelectedOutputType.Value);
        file.Set("ScreenModetoUseWB", SelectedWorkbenchScreenMode);
        file.SetInt("ScreenModeWBColourDepth", (int)ColourDepth);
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
}
