# Emu68 Imager trial (PowerShell + Pode.Web).
# Run with:  pwsh ./Start.ps1   or, on Windows, also:  powershell ./Start.ps1
#
# PowerShell runs a small web server on this computer only, and the window is a web page
# shown in Edge's "app" mode on Windows (or the normal browser elsewhere). This is the
# equivalent of Main.ps1 and the WPF windows in the current imager.

$Port = 8068
$ErrorActionPreference = 'Stop'

# Pode and Pode.Web are kept in the Modules folder next to this script, downloaded on first run.
. "$PSScriptRoot/Functions/Modules.ps1"
Install-TrialModules -Folder "$PSScriptRoot/Modules"
Import-Module Pode.Web

Start-PodeServer -RootPath $PSScriptRoot -Threads 2 {
    # localhost only: nothing outside this computer can connect.
    Add-PodeEndpoint -Address localhost -Port $Port -Protocol Http

    # Functions used by the page (they run in Pode's own threads, so they're loaded here).
    Use-PodeScript -Path './Functions/Releases.ps1'
    Use-PodeScript -Path './Functions/HstImager.ps1'

    Initialize-PodeWebTemplates -Title 'Emu68 Imager' -Theme Light -HideSidebar -NoPageFilter
    Import-PodeWebStylesheet -Url '/partition-bar.css'
    Import-PodeWebJavaScript -Url '/partition-bar.js'

    Add-PodeWebPage -Name 'Trial' -Path '/' -DisplayName 'Trial (PowerShell + Pode.Web)' -HomePage -NoTitle -NoBreadcrumb -NoBackArrow -Content @(

        # 1. Partition bar. Drawn and dragged in the browser by public/partition-bar.js.
        New-PodeWebContainer -Content @(
            New-PodeWebHeader -Size 6 -Value 'Disk: 32 GB   (drag the right-hand edge of a partition to resize it)'
            New-PodeWebRaw -Value '<div id="disk-bar" data-size-mb="32768" data-boot-mb="1024" data-amiga-mb="24576"></div><div id="disk-sizes"></div>'
        )

        # 2. Software releases table, filled in once the page has loaded.
        New-PodeWebContainer -Content @(
            New-PodeWebTable -Name 'Releases' -DisplayName 'Software releases (from SoftwareReleases.csv)' -Compact -NoExport -PageSize 100 -ScriptBlock {
                foreach ($release in Get-SoftwareReleases) {
                    [ordered]@{
                        Package = $release.SourceLocation
                        Version = $release.Release_TagName
                        File    = $release.Name
                    }
                }
            }
        )

        # 3. HST Imager.
        New-PodeWebContainer -Content @(
            New-PodeWebButton -Name 'ListDisks' -DisplayName 'List disks (HST Imager)' -ScriptBlock {
                Update-PodeWebCodeBlock -Id 'hst-output' -Value (Get-DiskList)
            }
            New-PodeWebText -Value '  Read only: nothing is written to any disk.'
            New-PodeWebCodeBlock -Id 'hst-output' -Value ' ' -NoHighlight -Scrollable
        )

        New-PodeWebButton -Name 'Close' -DisplayName 'Close the trial' -Colour Grey -Outline -ScriptBlock {
            Show-PodeWebToast -Message 'Closed. You can close this window.'
            Close-PodeServer
        }
    )

    # Open the page once the server is running: a timer that runs once, a second after start.
    Add-PodeTimer -Name 'OpenWindow' -Interval 1 -Limit 1 -ArgumentList $Port -ScriptBlock {
        param ($Port)
        $url = "http://localhost:$Port/"
        $isWin = ($PSVersionTable.PSEdition -eq 'Desktop') -or $IsWindows
        if ($isWin) {
            try { Start-Process 'msedge.exe' "--app=$url" } catch { Start-Process $url }
        }
        elseif ($IsMacOS) { & open $url }
        else { & xdg-open $url }
    }
}
