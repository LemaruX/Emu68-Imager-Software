param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # A saved copy of the whole input data spreadsheet (%LOCALAPPDATA%\Emu68 Imager\input-data.tsv).
    [Parameter(Mandatory)][string]$Sheet,
    # The folder with the downloaded Emu68Documentation.zip and SupportingFiles.zip.
    [Parameter(Mandatory)][string]$Downloads
)
# Issue 18: installs the "Emu68 Imager Documentation" package into a temporary folder the way the
# current imager's Write-PackageInstallLines does (its ZIP reader, Update-Emu68ImagerDocumentation
# and Export-TextFile), then checks every relative link and image in the installed pages.
# Run with Windows PowerShell 5.1.

. (Join-Path $PSScriptRoot 'Import-OriginalInputData.ps1')
foreach ($f in 'Update-Emu68ImagerDocumentation', 'Export-TextFile', 'Copy-BytestoFile') {
    . (Get-ChildItem $fn -Recurse -Filter "$f.ps1" | Select-Object -First 1).FullName
}
. (Join-Path $Repo 'Assets\Functions\CSharp\ZipDecryptor.ps1')

$Script:GUIActions = [pscustomobject]@{
    KickstartVersiontoUse = '3.2.3'; Emu68VersionType = 'Release'; SelectedIconSet = ''
    Languages = [System.Collections.Generic.List[PSCustomObject]]::new(); AvailablePackages = New-PackageTable
}
$Script:GUICurrentStatus = [pscustomobject]@{ FilesInstalledOnImage = [System.Collections.Generic.HashSet[string]]::new() }
$rows = (Get-InputFileCSV -CSV 'PackagestoInstall').Where({ $_.PackageName -eq 'Emu68 Imager Documentation' })

$root = Join-Path ([IO.Path]::GetTempPath()) "docs-$([guid]::NewGuid())"
foreach ($line in $rows) {
    $destination = Join-Path $root (Join-Path $line.DrivetoInstall $line.DestinationPath)
    [void][IO.Directory]::CreateDirectory((Split-Path $destination -Parent))
    $zipObject = [PowerShellZip.ZipDecryptor]::Open((Join-Path $Downloads $line.SourceLocation), $null)
    $bytes = $zipObject.GetEntry($line.SourcePath).GetBytes()
    $zipObject.Dispose()
    # As in Write-PackageInstallLines.ps1, "Web - Github Emu68 Documentation".
    if ($line.SourceType -ne "Web - Github Emu68 Documentation") { Copy-BytestoFile -Bytes $bytes -DestinationPath $destination }
    elseif ([IO.Path]::GetExtension($line.SourcePath) -eq ".png") { Copy-BytestoFile -Bytes $bytes -DestinationPath $destination }
    else {
        $content = ([Text.Encoding]::UTF8.GetString($bytes)).split("`n")
        $revised = Update-Emu68ImagerDocumentation -Emu68ImagerDocumentationContent $content
        Export-TextFile -PC -DatatoExport $revised -ExportFile $destination -AddLineFeeds
    }
}
$broken = 0; $good = 0
foreach ($page in Get-ChildItem $root -Recurse -Filter *.html) {
    $text = [IO.File]::ReadAllText($page.FullName)
    foreach ($m in [regex]::Matches($text, '(?:href|src)="(?![a-zA-Z]+:|#|/)([^"#?]+)')) {
        $target = [IO.Path]::GetFullPath((Join-Path $page.DirectoryName ($m.Groups[1].Value -replace '/', '\')))
        if (Test-Path -LiteralPath $target) { $good++ }
        else {
            $broken++
            "$($page.FullName.Substring($root.Length + 1)): $($m.Groups[1].Value) -> missing $($target.Substring($root.Length + 1))"
        }
    }
}
"links that work: $good, broken: $broken"
Remove-Item -LiteralPath $root -Recurse -Force
