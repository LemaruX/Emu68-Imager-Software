param(
    # A checkout of the current imager's upstream Development code (it has Confirm-UserFiles).
    [Parameter(Mandatory)][string]$Repo,
    # A saved copy of the whole input data spreadsheet.
    [Parameter(Mandatory)][string]$Sheet,
    # Folders to search, each tried for Roadshow, Picasso96 and Miami.
    [Parameter(Mandatory)][string[]]$Folders,
    # The Workbench chosen on the OS page; the Picasso96 check depends on it.
    [Parameter(Mandatory)][string]$Kickstart
)
# Runs the current imager's Confirm-UserFiles (the search for the user's own Roadshow, Picasso96
# and Miami files) on each folder and prints what it finds.

. (Join-Path $PSScriptRoot 'Import-OriginalInputData.ps1')
$fn = Join-Path $Repo 'Assets\Functions'
foreach ($f in 'Confirm-UserFiles', 'Get-LhaObject') { . (Get-ChildItem $fn -Recurse -Filter "$f.ps1" | Select-Object -First 1).FullName }
. (Join-Path $fn 'CSharp\LHAEngine.ps1')

# What the app has chosen by the time it looks: Get-InputFileCSV filters the rows by these.
$Script:GUIActions = [pscustomobject]@{
    KickstartVersiontoUse = $Kickstart; Emu68VersionType = 'Release'; SelectedIconSet = 'Standard'
    Languages = [System.Collections.Generic.List[string]]::new(); AvailablePackages = New-PackageTable
}
$Script:GUIActions.Languages.Add('English')

foreach ($folder in $Folders -split ',') {
    "=== $(Split-Path $folder -Leaf) (Workbench $Kickstart)"
    foreach ($kind in 'Roadshow', 'Picasso96', 'Miami') {
        $switch = @{ $kind = $true }
        $found = Confirm-UserFiles -FilesPath $folder @switch
        "  ${kind}: " + $(if ($found) { "$($found.SourceType) | $($found.SourceLocation.Replace($folder, '.'))" } else { 'not found' })
    }
}
