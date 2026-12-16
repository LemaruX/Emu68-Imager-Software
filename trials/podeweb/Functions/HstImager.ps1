# Runs HST Imager's read-only "list" command and returns what it printed.

function Get-HstImagerPath {
    # HST Imager is expected in a tools/hst-imager folder next to the app.
    # While developing, the shared trials/tools folder is used instead.
    $root = Get-PodeServerPath
    $isWin = ($PSVersionTable.PSEdition -eq 'Desktop') -or $IsWindows
    $name = if ($isWin) { 'hst.imager.exe' } else { 'hst.imager' }
    foreach ($folder in (Join-Path $root 'tools/hst-imager'), (Join-Path $root '../tools/hst-imager')) {
        if (Test-Path (Join-Path $folder $name)) { return (Resolve-Path (Join-Path $folder $name)).Path }
    }
    return (Join-Path $root "tools/hst-imager/$name")
}

function Get-DiskList {
    $exe = Get-HstImagerPath
    if (-not (Test-Path $exe)) {
        return "HST Imager not found at $exe`nSee trials/README.md for how to add it."
    }
    try {
        Push-Location (Split-Path $exe)
        (& $exe list 2>&1 | Out-String)
    }
    catch {
        "Could not run HST Imager: $($_.Exception.Message)"
    }
    finally {
        Pop-Location
    }
}
