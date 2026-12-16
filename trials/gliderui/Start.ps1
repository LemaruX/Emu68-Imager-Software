# Emu68 Imager trial (PowerShell 7 + GliderUI).
# Run with:  pwsh ./Start.ps1
#
# Loads the window from MainWindow.axaml and wires up what each part does: this is the
# equivalent of Main.ps1 and the UIActions scripts in the current imager.

using namespace GliderUI.Avalonia.Markup.Xaml

#Requires -Version 7.4

# The downloadable build includes GliderUI in a Modules folder next to this script.
# Running from source, GliderUI is installed with Install-Module instead (see README.md).
# Use only that copy: GliderUI fails if it finds its server installed in two places.
if (Test-Path "$PSScriptRoot/Modules") {
    $env:PSModulePath = "$PSScriptRoot/Modules" + [IO.Path]::PathSeparator + "$PSHOME/Modules"
}
Import-Module GliderUI

$Script:AppFolder = $PSScriptRoot
Get-ChildItem "$PSScriptRoot/Functions/*.ps1" | ForEach-Object { . $_.FullName }

# Load the window and find every named control, so they can be used as $Script:UI.<Name>
$window = [AvaloniaRuntimeXamlLoader]::Parse((Get-Content "$PSScriptRoot/MainWindow.axaml" -Raw), $null)
$Script:UI = @{}
foreach ($name in 'DiskBar', 'BootBlock', 'BootLabel', 'AmigaBlock', 'AmigaLabel', 'FreeBlock', 'FreeLabel',
                  'BootGrip', 'AmigaGrip', 'SizesText', 'ReleasesTitle', 'ReleasesGrid',
                  'ListDisksButton', 'HstOutput') {
    $Script:UI[$name] = $window.FindControl($name)
}

# 1. Partition bar: a 32 GB disk with a 1 GB FAT32 boot partition, a 24 GB Amiga partition
#    and the rest left free (see Functions/PartitionBar.ps1).
Register-PartitionBarEvents

# 3. List disks button. The button is disabled while HST Imager runs.
$Script:UI.ListDisksButton.AddClick([GliderUI.EventCallback]@{
    DisabledControlsWhileProcessing = $Script:UI.ListDisksButton
    ScriptBlock = {
        $Script:UI.HstOutput.Text = 'Running HST Imager...'
        $Script:UI.HstOutput.Text = Get-DiskList
    }
})

$window.Show()

# 2. Load the releases table once the window is showing.
Show-SoftwareReleases

$window.WaitForClosed()
