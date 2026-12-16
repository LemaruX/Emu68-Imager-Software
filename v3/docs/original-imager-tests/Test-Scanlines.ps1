param([Parameter(Mandatory)][string]$Repo)   # folder of the current imager's code
# Runs the current imager's own Unicam window code (real XAML, real handlers), without showing it,
# to see what unticking "Enable Scanlines" does to the saved values and the boot files.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Net.Http
Add-Type -AssemblyName System.IO.Compression.FileSystem
Set-Location $Repo; [System.IO.Directory]::SetCurrentDirectory($Repo)
Get-ChildItem -Path '.\Assets\Variables\' -File -Recurse | ForEach-Object { . ($_).fullname }
Get-ChildItem -Path '.\Assets\Functions\' -File -Recurse | ForEach-Object { . ($_).fullname }
function Write-InformationMessage { param($Message) }

function Invoke-Case($Name, $NonLaced, $Laced, [bool]$UntickAfter) {
    $Script:GUIActions.UnicamEnabled = $true
    $Script:GUIActions.UnicamScalingType = 'Integer'
    $Script:GUIActions.UnicamScanLinesNonLaced = $null
    $Script:GUIActions.UnicamScanLinesLaced = $null

    # As WPF_StartPage_Unicam_button does, without ShowDialog.
    Remove-Variable -Name 'WPF_EditUnicamSettingsWindow_*' -Scope Script -ErrorAction SilentlyContinue
    $Script:WPF_EditUnicamSettingsWindow = Get-XAML -WPFPrefix 'WPF_EditUnicamSettingsWindow_' -XMLFile '.\Assets\WPF\Window_EditUnicamSettings.xaml' -ActionsPath '.\Assets\UIActions\EditUnicamSettings\' -AddWPFVariables
    $WPF_EditUnicamSettingsWindow_Unicam_IntegerScaling_radioButton.IsChecked = $true

    # What the user does.
    $WPF_EditUnicamSettingsWindow_Unicam_EnableScanLines_checkBox.IsChecked = $true
    $WPF_EditUnicamSettingsWindow_Scanlines_slider.Value = $NonLaced
    $WPF_EditUnicamSettingsWindow_ScanlinesInterlaced_slider.Value = $Laced
    if ($UntickAfter) { $WPF_EditUnicamSettingsWindow_Unicam_EnableScanLines_checkBox.IsChecked = $false }
    $Visible = $WPF_EditUnicamSettingsWindow_Unicam_Scanlines_Groupbox.Visibility
    $WPF_EditUnicamSettingsWindow_OK_Button.RaiseEvent([System.Windows.RoutedEventArgs]::new([System.Windows.Controls.Button]::ClickEvent))

    "=== $Name"
    "checkbox ticked: $($WPF_EditUnicamSettingsWindow_Unicam_EnableScanLines_checkBox.IsChecked); sliders shown: $Visible"
    "saved: UnicamScanLinesNonLaced=[$($Script:GUIActions.UnicamScanLinesNonLaced)] UnicamScanLinesLaced=[$($Script:GUIActions.UnicamScanLinesLaced)]"
    "cmdline.txt: " + ((Get-CmdlineTXT -CmdlineTxt @('[CMDLINE]') -NoBuptest) | Select-Object -Last 1)
    "config.txt:  " + (((Get-ConfigTXT -ConfigTxt @('[DTOVERLAY_UNICAM]')) | Where-Object { $_ -like 'dtparam=*' }) -join ' | ')
}

Invoke-Case 'A: sliders 2 and 3, box ticked' 2 3 $false
Invoke-Case 'B: sliders 2 and 3, then box unticked' 2 3 $true
Invoke-Case 'C: sliders 0 and 0, box ticked' 0 0 $false
