# The disk bar: positions the partition blocks and lets you drag the right-hand edge of each
# one. Sizes are kept in MB, so the bar can be any width: it is simply redrawn when the
# window changes size.

$Script:MinPartitionMB = 100   # smallest size a partition can be dragged to

$Script:Disk = @{
    SizeMB   = 32 * 1024
    BootMB   = 1024
    AmigaMB  = 24 * 1024
    Dragging = $null           # $null, 'BootEnd' or 'AmigaEnd'
}

function Get-FreeMB {
    $Script:Disk.SizeMB - $Script:Disk.BootMB - $Script:Disk.AmigaMB
}

# Converts between MB and pixels across the width of the bar.
function ConvertTo-Pixels ($MB) {
    $Script:UI.DiskBar.Bounds.Width * $MB / $Script:Disk.SizeMB
}
function ConvertTo-MB ($Pixels) {
    [Math]::Round($Pixels / $Script:UI.DiskBar.Bounds.Width * $Script:Disk.SizeMB)
}

function Set-Block ($Block, $Label, $Left, $Right) {
    $width = [Math]::Max(0, $Right - $Left)
    [GliderUI.Avalonia.Controls.Canvas]::SetLeft($Block, $Left)
    $Block.Width = $width
    $Label.IsVisible = ($width -gt 90)   # only show the label if it fits
}

function Update-PartitionBar {
    $ui = $Script:UI
    $bootEnd = ConvertTo-Pixels $Script:Disk.BootMB
    $amigaEnd = ConvertTo-Pixels ($Script:Disk.BootMB + $Script:Disk.AmigaMB)

    Set-Block $ui.BootBlock $ui.BootLabel 0 $bootEnd
    Set-Block $ui.AmigaBlock $ui.AmigaLabel $bootEnd $amigaEnd
    Set-Block $ui.FreeBlock $ui.FreeLabel $amigaEnd $ui.DiskBar.Bounds.Width

    # Grab handles sit centred on each edge.
    [GliderUI.Avalonia.Controls.Canvas]::SetLeft($ui.BootGrip, $bootEnd - 6)
    [GliderUI.Avalonia.Controls.Canvas]::SetLeft($ui.AmigaGrip, $amigaEnd - 6)

    $ui.SizesText.Text = "Boot (FAT32): $(Format-GB $Script:Disk.BootMB)     " +
                         "Amiga (ID 76): $(Format-GB $Script:Disk.AmigaMB)     " +
                         "Free: $(Format-GB (Get-FreeMB))"
}

function Format-GB ($MB) {
    '{0:0.00} GB' -f ($MB / 1024)
}

# Called as the mouse moves while an edge is held down.
function Move-PartitionEdge ($MouseX) {
    $mouseMB = ConvertTo-MB $MouseX
    if ($Script:Disk.Dragging -eq 'BootEnd') {
        # Boot partition grows or shrinks; the Amiga partition keeps its size and moves.
        $max = $Script:Disk.SizeMB - $Script:Disk.AmigaMB
        $Script:Disk.BootMB = [Math]::Clamp($mouseMB, $Script:MinPartitionMB, $max)
    }
    elseif ($Script:Disk.Dragging -eq 'AmigaEnd') {
        # Amiga partition grows into, or gives back, free space.
        $max = $Script:Disk.SizeMB - $Script:Disk.BootMB
        $Script:Disk.AmigaMB = [Math]::Clamp($mouseMB - $Script:Disk.BootMB, $Script:MinPartitionMB, $max)
    }
    Update-PartitionBar
}

function Register-PartitionBarEvents {
    $ui = $Script:UI
    foreach ($grip in @(@{ Control = $ui.BootGrip; Edge = 'BootEnd' }, @{ Control = $ui.AmigaGrip; Edge = 'AmigaEnd' })) {
        $grip.Control.AddPointerPressed({
            param ($edge)
            $Script:Disk.Dragging = $edge
        }, $grip.Edge)
        $grip.Control.AddPointerReleased({
            param ($argumentList, $sender, $e)
            # Mouse moves are handled one after another, so finish at the exact release point.
            if ($Script:Disk.Dragging) {
                Move-PartitionEdge ($e.GetPosition($Script:UI.DiskBar).X)
            }
            $Script:Disk.Dragging = $null
        })
        $grip.Control.AddPointerMoved({
            param ($argumentList, $sender, $e)
            if ($Script:Disk.Dragging) {
                Move-PartitionEdge ($e.GetPosition($Script:UI.DiskBar).X)
            }
        })
    }

    # Redraw when the window (and so the bar) changes size.
    $ui.DiskBar.AddSizeChanged({ Update-PartitionBar })
}
