// What happens when you use the window: this is the equivalent of the UIActions scripts
// in the current imager.
using System;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Emu68Trial;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // 1. Partition bar: a 32 GB disk with a 1 GB FAT32 boot partition, a 24 GB Amiga
        //    partition and the rest left free.
        DiskBar.SetDisk(diskSizeMB: 32 * 1024, bootMB: 1024, amigaMB: 24 * 1024);
        DiskBar.SizesChanged += ShowSizes;
        ShowSizes();

        // 2. Load the releases table once the window is open.
        Opened += async (_, _) =>
        {
            try
            {
                var releases = await ReleaseList.DownloadAsync();
                ReleasesGrid.ItemsSource = releases;
                ReleasesTitle.Text = $"Software releases ({releases.Count}, from SoftwareReleases.csv)";
            }
            catch (Exception ex)
            {
                ReleasesTitle.Text = "Software releases: could not download the list - " + ex.Message;
            }
        };

        // 3. List disks button.
        ListDisksButton.Click += ListDisks_Click;
    }

    private void ShowSizes()
    {
        SizesText.Text = $"Boot (FAT32): {Gb(DiskBar.BootMB)}     " +
                         $"Amiga (ID 76): {Gb(DiskBar.AmigaMB)}     " +
                         $"Free: {Gb(DiskBar.FreeMB)}";
    }

    private static string Gb(long mb) => $"{mb / 1024.0:0.00} GB";

    private async void ListDisks_Click(object? sender, RoutedEventArgs e)
    {
        ListDisksButton.IsEnabled = false;
        HstOutput.Text = "Running HST Imager...";
        HstOutput.Text = await HstImager.ListDisksAsync();
        ListDisksButton.IsEnabled = true;
    }
}
