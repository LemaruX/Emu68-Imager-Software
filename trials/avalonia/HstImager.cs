// Runs HST Imager's read-only "list" command and returns what it printed.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace Emu68Trial;

public static class HstImager
{
    // HST Imager is expected in a tools/hst-imager folder next to the app.
    static string ExePath => Path.Combine(AppContext.BaseDirectory, "tools", "hst-imager",
        OperatingSystem.IsWindows() ? "hst.imager.exe" : "hst.imager");

    public static async Task<string> ListDisksAsync()
    {
        if (!File.Exists(ExePath))
            return "HST Imager not found at " + ExePath + Environment.NewLine +
                   "See trials/README.md for how to add it.";

        var start = new ProcessStartInfo(ExePath, "list")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(ExePath)!,
        };

        try
        {
            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            return (await output) + (await errors);
        }
        catch (Exception ex)
        {
            return "Could not run HST Imager: " + ex.Message;
        }
    }
}
