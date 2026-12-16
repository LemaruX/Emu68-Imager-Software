# Runs the current imager's own save and load lines for three settings-file quirks.
# Run with Windows PowerShell 5.1: powershell -File Test-SettingsQuirks.ps1
# Languages: what the save code writes with no languages, then what the load code reads back.
$Languages = @()
$DetailRow = "LanguagesDetails;"
if ($Languages) { $Languages | ForEach-Object { $DetailRow += "$($_);" } }
$DetailRow = $DetailRow.TrimEnd(';')
"Saved row: [$DetailRow]"
$FoundLanguages = $DetailRow.replace('LanguagesDetails;','').split(';')
$Loaded = [System.Collections.Generic.List[PSCustomObject]]::New()
if ($FoundLanguages){ foreach ($Language in $FoundLanguages) { $Loaded.Add($Language) } }
"Languages after load: $($Loaded.Count) -> [$($Loaded -join ',')]"

# Wi-Fi password containing ';'
$WifiPassword = 'abc;def'
$line = "Setting;WifiPassword;$WifiPassword"
"Saved row: [$line]"
$r = ConvertFrom-Csv -InputObject $line -Delimiter ';' -Header ('Type','Setting','Value')
"Password after load: [$($r.Value)]"

# Amiga disk row: Get-Variable returns PSVariable objects, which have no PartitionName or Partition.
$Test_AmigaDisk = [PSCustomObject]@{ DiskType='RDB'; DiskSizeBytes=123 }
Get-Variable -Name '*_AmigaDisk' | ForEach-Object { "RDB row: [RDBDetails;$($_.PartitionName);$($_.Partition.DiskType);$($_.Partition.DiskSizeBytes);$($_.Partition.CanAddPartition);$($_.Partition.RDBOverheadBytes);$($_.Partition.NextPartitionNumber);$($_.Partition.ID76PartitionParent)]" }
