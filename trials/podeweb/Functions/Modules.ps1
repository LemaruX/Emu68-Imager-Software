# Downloads Pode and Pode.Web from the PowerShell Gallery into the app's Modules folder the
# first time it runs, so nothing has to be installed. Works on PowerShell 5.1 and 7.

$Script:TrialModules = @(
    @{ Name = 'Pode';     Version = '2.14.2' }
    @{ Name = 'Pode.Web'; Version = '1.0.0-rc1' }
)

function Install-TrialModules ($Folder) {
    foreach ($module in $Script:TrialModules) {
        $target = Join-Path $Folder $module.Name
        if (Test-Path (Join-Path $target "$($module.Name).psd1")) { continue }

        Write-Host "Downloading $($module.Name) $($module.Version)..."
        New-Item -ItemType Directory -Path $target -Force | Out-Null
        $zip = Join-Path ([IO.Path]::GetTempPath()) "$($module.Name).zip"
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $url = "https://www.powershellgallery.com/api/v2/package/$($module.Name)/$($module.Version)"
        foreach ($try in 1..5) {
            try { Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $zip; break }
            catch { if ($try -eq 5) { throw }; Start-Sleep -Seconds (5 * $try) }
        }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [IO.Compression.ZipFile]::ExtractToDirectory($zip, $target)
        Remove-Item $zip

        # Remove package files that aren't needed, including a second copy of the module in 'src'.
        foreach ($extra in 'src', 'package', '_rels', '[Content_Types].xml', "$($module.Name).nuspec") {
            $path = Join-Path $target $extra
            if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse -Force }
        }
    }

    # Let Import-Module find them.
    $separator = [IO.Path]::PathSeparator
    if (($env:PSModulePath -split $separator) -notcontains $Folder) {
        $env:PSModulePath = $Folder + $separator + $env:PSModulePath
    }
}
