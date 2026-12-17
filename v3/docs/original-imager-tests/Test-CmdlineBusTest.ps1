param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # A saved copy of the whole input data spreadsheet (%LOCALAPPDATA%\Emu68 Imager\input-data.tsv).
    [Parameter(Mandatory)][string]$Sheet,
    # The folder with the downloaded SupportingFiles.zip.
    [Parameter(Mandatory)][string]$Downloads
)
# Issue 13: runs the current imager's own Write-PackageInstallLines for the "Emu68 Cmdline" package
# (Emu68 Release with Kickstart 3.2 and the OS installed), with the bus test on and then off, and
# shows which file gets the bus test: cmdline.txt (read on the first boot) or cmdline.txt.bak (put in
# place by S/OneTimeRun/Pi4vsPi3_Pistorm after the first boot).
# Run with Windows PowerShell 5.1.

. (Join-Path $PSScriptRoot 'Import-OriginalInputData.ps1')
foreach ($f in 'Write-PackageInstallLines', 'Get-CmdlineTXT', 'Export-TextFile', 'Copy-BytestoFile',
               'Add-InstallDirectory', 'Get-ZipObject', 'Join-PathMulti') {
    . (Get-ChildItem $fn -Recurse -Filter "$f.ps1" | Select-Object -First 1).FullName
}
. (Join-Path $Repo 'Assets\Functions\CSharp\ZipDecryptor.ps1')

foreach ($busTest in $true, $false) {
    $root = Join-Path ([IO.Path]::GetTempPath()) "cmdline-$([guid]::NewGuid())"
    $Script:Settings = [pscustomobject]@{ Version = [version]'2.3'; InterimAmigaDrives = $root }
    $Script:GUIActions = [pscustomobject]@{
        KickstartVersiontoUse = [version]'3.2.3'; Emu68VersionType = 'Release'; SelectedIconSet = ''
        Languages = [System.Collections.Generic.List[PSCustomObject]]::new(); AvailablePackages = New-PackageTable
        InstallOSFiles = $true; EnableBupTest = $busTest; SDLowSpeed = $false; UnicamEnabled = $false
    }
    $zip = Join-Path $Downloads 'SupportingFiles.zip'
    $rows = [System.Collections.Generic.List[psobject]]::new()
    (Get-InputFileCSV -CSV 'PackagestoInstall').Where({ $_.PackageName -eq 'Emu68 Cmdline' -and $_.SourceLocation -eq 'SupportingFiles.zip' }) | ForEach-Object { $rows.Add($_) }
    $lists = [System.Collections.Generic.Dictionary[string, System.Collections.Generic.List[psobject]]]::new([StringComparer]::OrdinalIgnoreCase)
    $lists[$zip] = $rows
    $Script:GUICurrentStatus = [pscustomobject]@{
        ListofPackageFilestoInstall = $lists
        FilesInstalledOnImage = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
        CreatedDirectoriesonImage = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    }

    Write-PackageInstallLines -SourceLocationToProcess $zip -SourceType 'Local - Files - Cmdline.txt'

    "Bus test ticked: $busTest"
    foreach ($file in Get-ChildItem (Join-Path $root 'Emu68Boot') | Sort-Object Name) {
        $line = (Get-Content -LiteralPath $file.FullName | Where-Object { $_ -notlike '#*' }) -join ' '
        "  {0,-16} {1}" -f $file.Name, $line
    }
    Remove-Item -LiteralPath $root -Recurse -Force
}
