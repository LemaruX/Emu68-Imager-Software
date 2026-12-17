param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # A saved copy of the whole input data spreadsheet (%LOCALAPPDATA%\Emu68 Imager\input-data.tsv).
    [Parameter(Mandatory)][string]$Sheet,
    # An AmigaOS 3.9 CD image the imager recognises (optional).
    [string]$Os39Iso
)
# Runs the current imager's own Compare-CDHashes (Kickstart 3.9, the only version installed from a
# CD) on an empty folder and, if an OS 3.9 CD is given, on a folder holding only that CD (a hard
# link to it, on the same drive as the temporary folder), and shows what is reported missing.
# Compare-ADFHashes for 3.1 on the empty folder is shown beside it.
# Run with Windows PowerShell 5.1.

. (Join-Path $PSScriptRoot 'Import-OriginalInputData.ps1')
foreach ($f in 'Compare-CDHashes', 'Compare-ADFHashes', 'Get-OSSources') {
    . (Get-ChildItem $fn -Recurse -Filter "$f.ps1" | Select-Object -First 1).FullName
}
. (Join-Path $Repo 'Assets\Functions\CSharp\ISOExtractor.ps1')
function Show-WarningorError { }

function Test-Folder($Kickstart, $Folder, $Label) {
    $Script:GUIActions = [pscustomobject]@{
        KickstartVersiontoUse = $Kickstart; Emu68VersionType = 'Release'; InstallOSFiles = $true; NetworkStack = 'Roadshow - Demo'
        EnableUSBStack = $false; PoseidonVersion = ''; MUIVersion = '3.8'; AHIVersion = ''; DiskType = 'MBR'
        SelectedIconSet = ''; Languages = [System.Collections.Generic.List[PSCustomObject]]::new(); AvailablePackages = New-PackageTable
    }
    $Script:GUICurrentStatus = [pscustomobject]@{ AvailablePackagesNeedingGeneration = 'TRUE' }
    $needed = @(Get-OSSources | Select-Object -ExpandProperty SourceLocation -Unique)
    $found = if ($Kickstart -eq '3.9') { Compare-CDHashes -MaximumFilestoCheck 500 -PathtoADFFiles $Folder }
             else { Compare-ADFHashes -MaximumFilestoCheck 500 -PathtoADFFiles $Folder }
    "Kickstart $Kickstart, $Label"
    "  needed:           $($needed -join ', ')"
    "  found:            $((@($found | Where-Object IsMatched).ADF_Name) -join ', ')"
    "  reported missing: $((@($found | Where-Object { -not $_.IsMatched }).ADF_Name) -join ', ')"
}

$folder = Join-Path ([IO.Path]::GetTempPath()) "media-$([guid]::NewGuid())"
New-Item -ItemType Directory $folder | Out-Null
Test-Folder '3.9' $folder 'empty folder'
Test-Folder '3.1' $folder 'empty folder'
if ($Os39Iso) {
    New-Item -ItemType HardLink -Path (Join-Path $folder (Split-Path $Os39Iso -Leaf)) -Target $Os39Iso | Out-Null
    Test-Folder '3.9' $folder 'only the CD'
}
Remove-Item -LiteralPath $folder -Recurse -Force   # removes the link, not the CD image
