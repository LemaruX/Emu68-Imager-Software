param(
    # The current imager's repository (for Get-CmdlineTxt.ps1).
    [Parameter(Mandatory)][string]$Repo,
    # The cmdline.txt template from the SupportingFiles zip (AmigaFiles/Emu68Boot/cmdline.txt).
    [Parameter(Mandatory)][string]$Template
)
# Runs the current imager's Get-CmdlineTXT the way Write-PackageInstallLines.ps1 (lines 150-160)
# uses it, and shows which file gets the buptest options:
#   $CmdlineNoBupTest = Get-CmdlineTXT -CmdlineTxt $CmdlineTxt            # no -NoBuptest switch
#   if (EnableBupTest) { cmdline.txt     = Get-CmdlineTXT ... -NoBuptest
#                        cmdline.txt.bak = $CmdlineNoBupTest }
#   else               { cmdline.txt     = $CmdlineNoBupTest }
# Kickstart 3.2 with the OS installed (Get-CmdlineTXT only adds buptest then).

function Write-InformationMessage { param($Message) }
. (Join-Path $Repo 'Assets\Functions\ProcessInstallFiles\Get-CmdlineTxt.ps1')

$Script:Settings = [pscustomobject]@{ Version = 'test' }
$CmdlineTxt = ([IO.File]::ReadAllText($Template)).Split("`n")

function Show([string]$Name, $Lines) {
    $line = $Lines | Where-Object { $_ -match 'unit0' }
    "  {0,-16} {1}" -f $Name, $line
}

foreach ($enable in $true, $false) {
    $Script:GUIActions = [pscustomobject]@{
        InstallOSFiles = $true; KickstartVersiontoUse = [version]'3.2.2'; EnableBupTest = $enable
        SDLowSpeed = $false; UnicamEnabled = $false
    }
    "=== Enable Buptest ticked: $enable"
    $CmdlineNoBupTest = Get-CmdlineTXT -CmdlineTxt $CmdlineTxt
    if ($Script:GUIActions.EnableBupTest -eq $true) {
        $Cmdline = Get-CmdlineTXT -CmdlineTxt $CmdlineTxt -NoBuptest
        Show 'cmdline.txt' $Cmdline
        Show 'cmdline.txt.bak' $CmdlineNoBupTest
    }
    else {
        Show 'cmdline.txt' $CmdlineNoBupTest
    }
}
