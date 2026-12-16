# Downloads SoftwareReleases.csv (the same file the current imager uses) and shows it in the
# table.

$Script:ReleasesCsvUrl = 'https://github.com/mja65/Emu68-Imager-SupportingFiles/releases/download/GithubReleaseCSV/SoftwareReleases.csv'

function Get-SoftwareReleases {
    # Columns: SourceLocation;Release_TagName;Digest;Name;DownloadURL
    (Invoke-RestMethod -Uri $Script:ReleasesCsvUrl) | ConvertFrom-Csv -Delimiter ';'
}

function Show-SoftwareReleases {
    $ui = $Script:UI
    try {
        $releases = @(Get-SoftwareReleases)
    }
    catch {
        $ui.ReleasesTitle.Text = "Software releases: could not download the list - $($_.Exception.Message)"
        return
    }

    # The table can only show GliderUI DataSource objects.
    $rows = [GliderUI.System.Collections.ObjectModel.ObservableCollection[GliderUI.DataSource]]::new()
    foreach ($release in $releases) {
        $rows.Add([GliderUI.DataSource]@{
            Package  = $release.SourceLocation
            Version  = $release.Release_TagName
            FileName = $release.Name
        })
    }
    $ui.ReleasesGrid.ItemsSource = $rows
    $ui.ReleasesTitle.Text = "Software releases ($($releases.Count), from SoftwareReleases.csv)"
}
