// Step 3: Pi screen mode, Workbench output, Unicam and the SD card and chipset options.
// Dummy data for now; later the screen modes come from the spreadsheet data.
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Emu68Imager.App.ViewModels;

public partial class DisplayViewModel : StepViewModel
{
    public DisplayViewModel() : base(3, "Display & Pi", "Display and Raspberry Pi settings",
        "Screen modes for the Pi and Workbench, Unicam, and the SD card and chipset options.")
    {
    }

    // ---- Raspberry Pi screen mode. Settings: ScreenModetoUse, CustomScreenMode_* ----
    public IReadOnlyList<string> PiScreenModes { get; } =
        ["1920x1080 @ 60Hz", "1280x720 @ 60Hz", "1024x768 @ 60Hz", "800x600 @ 60Hz", "Custom resolution..."];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustomMode))]
    private string _selectedPiScreenMode = "1920x1080 @ 60Hz";

    public bool IsCustomMode => SelectedPiScreenMode == "Custom resolution...";

    [ObservableProperty] private string _customWidth = "1920";
    [ObservableProperty] private string _customHeight = "1080";
    [ObservableProperty] private string _customFramerate = "60";
    [ObservableProperty] private string _customAspect = "16:9";
    [ObservableProperty] private string _customMargins = "0";
    [ObservableProperty] private bool _customInterlace;
    [ObservableProperty] private bool _customReducedBlanking;

    // ---- Workbench output. Settings: ScreenModeType, ScreenModetoUseWB, ScreenModeWBColourDepth,
    //      WorkbenchBackDropEnabled, P96 resolutions ----
    public IReadOnlyList<string> OutputTypes { get; } = ["Native (Amiga chipset)", "RTG (Picasso96)"];

    [ObservableProperty]
    private string _selectedOutputType = "RTG (Picasso96)";

    public IReadOnlyList<string> WorkbenchScreenModes { get; } =
        ["1920x1080", "1280x720", "1024x768", "800x600", "640x480"];

    [ObservableProperty]
    private string _selectedWorkbenchScreenMode = "1280x720";

    public IReadOnlyList<int> ColourDepths { get; } = [8, 16, 24, 32];

    // The slider moves between 0 and 3; this shows what it means.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ColourDepthText))]
    private double _colourDepthIndex = 1;

    public string ColourDepthText => $"{ColourDepths[(int)ColourDepthIndex]}-bit colour";

    [ObservableProperty]
    private bool _backdrop = true;

    // ---- Unicam. Settings: Unicam* ----
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UnicamOptionsVisible))]
    private bool _unicamEnabled;

    public bool UnicamOptionsVisible => UnicamEnabled;

    [ObservableProperty] private bool _unicamStartOnBoot;
    public IReadOnlyList<string> UnicamScalingTypes { get; } = ["None", "Scale to fit", "Custom size"];
    [ObservableProperty] private string _unicamScaling = "Scale to fit";
    [ObservableProperty] private string _unicamAspectRatio = "4:3";
    [ObservableProperty] private string _unicamSizeX = "720";
    [ObservableProperty] private string _unicamSizeY = "576";
    [ObservableProperty] private string _unicamOffsetX = "0";
    [ObservableProperty] private string _unicamOffsetY = "0";
    [ObservableProperty] private string _unicamPhase = "0";
    [ObservableProperty] private string _unicamBParameter = "0";
    [ObservableProperty] private string _unicamCParameter = "0";
    [ObservableProperty] private string _unicamScanLinesLaced = "0";
    [ObservableProperty] private string _unicamScanLinesNonLaced = "0";

    // ---- SD card. Settings: SDLowSpeed, SDOverClock, SDOverClockSpeed ----
    [ObservableProperty] private bool _sdLowSpeed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SdSpeedVisible))]
    private bool _sdOverclock;

    public bool SdSpeedVisible => SdOverclock;

    public IReadOnlyList<string> SdSpeeds { get; } = ["50 MHz", "75 MHz", "100 MHz", "125 MHz"];
    [ObservableProperty] private string _selectedSdSpeed = "100 MHz";

    // ---- Chipset and boot. Settings: EnableBupTest, SCSIDeviceDisabled, AgnusType, DMAEnabled, IRQEnabled ----
    [ObservableProperty] private bool _enableBupTest;
    [ObservableProperty] private bool _disableScsiDevice;
    public IReadOnlyList<string> AgnusTypes { get; } = ["Automatic", "NTSC", "PAL"];
    [ObservableProperty] private string _selectedAgnus = "Automatic";
    [ObservableProperty] private bool _enableDma = true;
    [ObservableProperty] private bool _enableIrq = true;
}
