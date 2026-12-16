# Downloads SoftwareReleases.csv (the same file the current imager uses).

function Get-SoftwareReleases {
    $url = 'https://github.com/mja65/Emu68-Imager-SupportingFiles/releases/download/GithubReleaseCSV/SoftwareReleases.csv'
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    # Columns: SourceLocation;Release_TagName;Digest;Name;DownloadURL
    $content = (Invoke-WebRequest -UseBasicParsing -Uri $url).Content
    # GitHub sends the file as binary, so turn the bytes into text first.
    if ($content -is [byte[]]) { $content = [Text.Encoding]::UTF8.GetString($content) }
    $content | ConvertFrom-Csv -Delimiter ';'
}
