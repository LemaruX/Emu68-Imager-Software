# Makes .e68 test files with the current imager's own save code (Get-SettingsDataforSave) and
# its own Out-File call, using stand-in data in place of the running GUI.
# Run with Windows PowerShell 5.1:  powershell -NoProfile -File Make-Fixtures.ps1 <repo> <outdir>
param([string]$Repo, [string]$OutDir)

. (Join-Path $Repo 'Assets\Functions\LoadandSaveSettings\Get-SettingsDataforSave .ps1')

# Stand-in for the GUI function the save code calls when there are no Amiga partitions.
function Get-AllGUIPartitionBoundaries { param([switch]$Amiga) @() }

function New-Tables {
    $icons = New-Object System.Data.DataTable
    [void]$icons.Columns.Add((New-Object System.Data.DataColumn "IconSet",([String])))
    [void]$icons.Columns.Add((New-Object System.Data.DataColumn "IconSetDescription",([String])))
    [void]$icons.Columns.Add((New-Object System.Data.DataColumn "IconSetDefaultInstall",([Bool])))

    $pk = New-Object System.Data.DataTable
    foreach ($c in @(
        @("PackageNameUserSelected",[bool]), @("PackageNameDefaultInstall",[bool]), @("PackageName",[string]),
        @("PackageType",[string]), @("PackageNameFriendlyName",[string]), @("PackageNameGroup",[string]),
        @("PackageNameDescription",[string]), @("PackageURL",[string]), @("PackageAuthor",[string]),
        @("UserDefinableInstallPath",[bool]), @("PackageDefaultDrive",[string]), @("PackageUserDrive",[string]),
        @("PackageDefaultPath",[string]), @("PackageUserPath",[string]), @("PackageinScope",[bool]))) {
        [void]$pk.Columns.Add((New-Object System.Data.DataColumn $c[0], ($c[1])))
    }
    return ,@($icons, $pk)
}

function Reset-State {
    $t = New-Tables
    $Script:Settings = @{ Version = [system.version]'2.3' }
    $Script:GUICurrentStatus = @{
        AvailablePackagesNeedingGeneration = 'FALSE'
        GPTMBRPartitionsandBoundaries = $null
        AmigaPartitionsandBoundaries = $null
    }
    $Script:GUIActions = @{
        DeleteAllDownloadedFiles = $null; RunParallel = $false; InstallType = 'PiStorm'
        AvailableIconSets = $t[0]; AvailablePackages = $t[1]
        Languages = [System.Collections.Generic.List[PSCustomObject]]::New()
        InstallOSFiles = $true; CreateCustomKickstart = $false; UnicamEnabled = $false; UnicamStartonBoot = [bool]$null
    }
    Get-Variable -Scope Script -Name '*_AmigaDisk' -ErrorAction SilentlyContinue | ForEach-Object { Remove-Variable -Scope Script -Name $_.Name }
    Remove-Variable -Scope Script -Name 'WPF_DP_Disk_GPTMBR' -ErrorAction SilentlyContinue
}

function Save-Fixture($Name) {
    $path = Join-Path $OutDir $Name
    $data = Get-SettingsDataforSave
    if (Test-Path $path) { Remove-Item $path }
    $data | Out-File $path          # exactly as WPF_Window_Button_SaveSettings.ps1 does
}

New-Item -ItemType Directory -Force $OutDir | Out-Null

# 1. A fresh start: nothing chosen yet, no disk.
Reset-State
Save-Fixture 'fresh-start.e68'

# 2. A full set-up: OS 3.2.3 on a 16 GB SD card, MBR, an extra FAT32 partition, packages, languages.
Reset-State
$A = $Script:GUIActions
$A.DeleteAllDownloadedFiles = $false
$A.RunParallel = $true
$A.ScreenModetoUse = '1920*1080-50'
$A.ScreenModetoUseFriendlyName = '1080p 50hz'
$A.KickstartVersiontoUse = [system.version]'3.2.3'
$A.Emu68VersionType = 'Release'
$A.KickstartVersiontoUseFriendlyName = 'Workbench 3.2.3'
$A.OSInstallMediaType = 'Disk'
$A.NetworkStack = 'Roadshow - Demo'
$A.AHIVersion = '6.0'
$A.MUIVersion = '5.0'
$A.CreateCustomKickstart = $true
$A.SSID = 'Home Network'
$A.WifiPassword = 'p@ss word!'
$A.DiskType = 'MBR'
$A.OutputPath = '\\.\PhysicalDrive2'
$A.OutputType = 'Disk'
$A.InstallMediaLocation = 'C:\Amiga\OS 3.2.3'
$A.ROMLocation = 'C:\Amiga\Kickstarts'
$A.SelectedIconSet = 'GlowIcons'
$A.InstallOSFiles = $true
$A.DefaultPackagesSelected = $false
$A.ScreenModeType = 'RTG'
$A.ScreenModetoUseWB = 'VideoCore:1920x1080 32bit BGRA (1920*1080)'
$A.WorkbenchBackDropEnabled = $true
$A.ScreenModeWBColourDepth = 24
$A.EnableBupTest = $false
$A.SCSIDeviceDisabled = $false
$A.DMAEnabled = $true
$A.IRQEnabled = $true
$A.AgnusType = 'PAL'
$A.SDLowSpeed = $false
$A.SDOverClock = $true
$A.SDOverClockSpeed = 100
$A.EnableUSBStack = $true
$A.PoseidonVersion = '4.x'
$A.UnicamEnabled = $true
$A.UnicamStartonBoot = $true
$A.UnicamScalingType = 'Smooth'
$A.UnicamBParameter = 0.3
$A.UnicamCParameter = 0.3
$A.UnicamPhase = 63
$A.UnicamAspectRatio = 1000
$A.UnicamScanLinesNonLaced = 0
$A.UnicamScanLinesLaced = 0
$A.UnicamSizeX = 720
$A.UnicamSizeY = 576
$A.UnicamOffsetX = 0
$A.UnicamOffsetY = 0
$A.CustomScreenMode_Width = 1920
$A.CustomScreenMode_Height = 1080
$A.CustomScreenMode_Framerate = 50
$A.CustomScreenMode_Aspect = '16:9'
$A.CustomScreenMode_Margins = 'Disabled'
$A.CustomScreenMode_Interlace = 'Progressive'
$A.CustomScreenMode_RB = 'Normal'
$A.Languages.Add('English')
$A.Languages.Add('French')
$A.Languages.Add('German')

[void]$A.AvailableIconSets.Rows.Add(@('GlowIcons', 'Glow icons (default)', $true))
[void]$A.AvailableIconSets.Rows.Add(@('MagicWB', 'MagicWB icons', $false))

[void]$A.AvailablePackages.Rows.Add(@($true, $true, 'HippoPlayer', 'Selectable Package - DefaultInstall', 'HippoPlayer', 'Music', "Lecteur de modules fran$([char]0xE7)ais", 'https://aminet.net/', 'Patrik Hoglund', $true, 'System', 'System', 'Programs\HippoPlayer', 'Programs\HippoPlayer', $true))
[void]$A.AvailablePackages.Rows.Add(@($true, $false, 'AmigaAmp', 'Selectable Package', 'AmigaAmp', 'Music', 'MP3 player', 'https://aminet.net/', 'Unknown', $true, 'System', 'Work', 'Programs\AmigaAMP', 'Music\AmigaAmp', $true))
[void]$A.AvailablePackages.Rows.Add(@($true, $false, 'Hidden', 'Archive', 'Not offered', 'Other', '', '', '', $false, 'Work', 'Work', '', '', $false))

$A.FoundInstallMediatoUse = @(
    [PSCustomObject]@{ InstallMedia = 'ADF'; ADF_Name = 'Install3.2'; FriendlyName = 'Install 3.2'; Path = 'C:\Amiga\OS 3.2.3\Install3.2.adf'; Hash = '0123456789ABCDEF0123456789ABCDEF' }
    [PSCustomObject]@{ InstallMedia = 'ADF'; ADF_Name = 'Workbench3.2'; FriendlyName = 'Workbench 3.2'; Path = 'C:\Amiga\OS 3.2.3\wb32.adf'; Hash = 'FEDCBA9876543210FEDCBA9876543210' }
)
$A.FoundKickstarttoUse = @(
    [PSCustomObject]@{ ExcludeMessage = ''; Fat32Name = 'kick.rom'; FriendlyName = 'Kickstart 3.2.3 (47.115) A1200'; IncludeorExclude = 'Include'; KickstartPath = 'C:\Amiga\Kickstarts\A1200.47.115.rom'; KickstartVersion = '3.2.3'; Sequence = 1; Status = 'Found'; WHDLoadName = 'kick40068.A1200' }
)

$GB = [int64]1073741824
$MB = [int64]1048576
$WPF_DP_Disk_GPTMBR = [PSCustomObject]@{ DiskType = 'MBR'; DiskSizeBytes = [decimal](15 * $GB + 700 * $MB); GPTMBROverheadBytes = [decimal]$MB; NumberofPartitionsGPTMBR = 3; NextPartitionGPTMBRNumber = 4 }

function New-GptMbrEntry($Name, $Props) { [PSCustomObject]@{ PartitionName = $Name; Partition = [PSCustomObject]$Props } }
$Script:GUICurrentStatus.GPTMBRPartitionsandBoundaries = @(
    New-GptMbrEntry 'WPF_DP_Partition_MBR_1' @{ PartitionName = $null; ImportedFilesSpaceBytes = 0; VolumeName = 'EMU68BOOT'; StartingPositionBytes = $MB; PartitionSizeBytes = $GB; PartitionType = 'MBR'; DefaultGPTMBRPartition = $true; PartitionSubType = 'FAT32'; PartitionTypeGPTMBRorAmiga = 'GPTMBR'; Name = 'WPF_DP_Partition_MBR_1'; ImportedFilesPath = $null }
    New-GptMbrEntry 'WPF_DP_Partition_MBR_2' @{ PartitionName = $null; ImportedFilesSpaceBytes = 0; VolumeName = $null; StartingPositionBytes = $MB + $GB; PartitionSizeBytes = 8 * $GB; PartitionType = 'MBR'; DefaultGPTMBRPartition = $true; PartitionSubType = 'ID76'; PartitionTypeGPTMBRorAmiga = 'GPTMBR'; Name = 'WPF_DP_Partition_MBR_2'; ImportedFilesPath = $null }
    New-GptMbrEntry 'WPF_DP_Partition_MBR_3' @{ PartitionName = $null; ImportedFilesSpaceBytes = 0; VolumeName = 'SHARED'; StartingPositionBytes = $MB + 9 * $GB; PartitionSizeBytes = 2 * $GB; PartitionType = 'MBR'; DefaultGPTMBRPartition = $false; PartitionSubType = 'FAT32'; PartitionTypeGPTMBRorAmiga = 'GPTMBR'; Name = 'WPF_DP_Partition_MBR_3'; ImportedFilesPath = $null }
)

$WPF_DP_Partition_MBR_2_AmigaDisk = [PSCustomObject]@{ DiskType = 'Amiga'; DiskSizeBytes = 8 * $GB - 2 * $MB; CanAddPartition = $true; RDBOverheadBytes = 2 * $MB; NextPartitionNumber = 3; ID76PartitionParent = 'WPF_DP_Partition_MBR_2' }

function New-RdbEntry($Name, $Props) { [PSCustomObject]@{ PartitionName = $Name; Partition = [PSCustomObject]$Props } }
$Script:GUICurrentStatus.AmigaPartitionsandBoundaries = @(
    New-RdbEntry 'WPF_DP_Partition_MBR_2_AmigaDisk_Partition_1' @{ ImportedFilesSpaceBytes = 0; StartingPositionBytes = 0; PartitionSizeBytes = $GB; PartitionType = 'Amiga'; ImportedFilesPath = $null; DefaultAmigaWorkbenchPartition = $true; PartitionTypeGPTMBRorAmiga = 'Amiga'; DefaultAmigaWorkPartition = $false; VolumeName = 'Workbench'; VolumeNameOriginalImportedValue = $null; Bootable = $true; BootableOriginalImportedValue = $null; DosType = 'PFS\3'; DosTypeOriginalImportedValue = $null; NoMount = $false; NoMountOriginalImportedValue = $null; Priority = 0; PriorityOriginalImportedValue = $null; MaxTransfer = '0x1FE00'; MaxTransferOriginalImportedValue = $null; DeviceName = 'DH0'; DeviceNameOriginalImportedValue = $null; Buffers = 300; BuffersOriginalImportedValue = $null; Mask = '0x7FFFFFFC'; MaskOriginalImportedValue = $null }
    New-RdbEntry 'WPF_DP_Partition_MBR_2_AmigaDisk_Partition_2' @{ ImportedFilesSpaceBytes = 52428800; StartingPositionBytes = $GB; PartitionSizeBytes = 7 * $GB - 2 * $MB; PartitionType = 'Amiga'; ImportedFilesPath = 'C:\Amiga\My Files'; DefaultAmigaWorkbenchPartition = $false; PartitionTypeGPTMBRorAmiga = 'Amiga'; DefaultAmigaWorkPartition = $true; VolumeName = 'Work'; VolumeNameOriginalImportedValue = $null; Bootable = $false; BootableOriginalImportedValue = $null; DosType = 'PFS\3'; DosTypeOriginalImportedValue = $null; NoMount = $false; NoMountOriginalImportedValue = $null; Priority = -1; PriorityOriginalImportedValue = $null; MaxTransfer = '0x1FE00'; MaxTransferOriginalImportedValue = $null; DeviceName = 'DH1'; DeviceNameOriginalImportedValue = $null; Buffers = 300; BuffersOriginalImportedValue = $null; Mask = '0x7FFFFFFC'; MaskOriginalImportedValue = $null }
)

Save-Fixture 'full-setup.e68'
"done"
