// The Wi-Fi settings file on the Workbench drive, Prefs/Env-Archive/Sys/wireless.prefs, as the
// current imager's Write-WirelessPrefs makes it: Amiga (Latin-1) text with LF line ends and no
// line end after the last line. A letter that Latin-1 doesn't have is silently replaced, by a similar
// one or "?", as in the current imager, so a password using one would not work.
using System.Text;

namespace Emu68Imager.Core.Network;

public static class WirelessPrefs
{
    public const string Path = "Prefs/Env-Archive/Sys/wireless.prefs";

    /// <summary>
    /// The characters in a name or password that may not reach the router as typed: anything but
    /// plain ASCII. Latin-1 writes "é" as one byte where routers normally use two, and replaces
    /// letters it doesn't have (an iPhone's curly apostrophe becomes a straight one).
    /// </summary>
    public static string RiskyCharacters(string? text) =>
        new((text ?? "").Where(c => c is < ' ' or > '~').Distinct().ToArray());

    /// <summary>Whether a password is outside the 8 to 63 characters WPA allows. Blank is not: nothing is written then.</summary>
    public static bool HasRiskyLength(string? password) =>
        !string.IsNullOrWhiteSpace(password) && password.Length is < 8 or > 63;

    /// <summary>The file, or null when the network name or password is blank and there is none to write.</summary>
    public static byte[]? Build(string? ssid, string? password) =>
        string.IsNullOrWhiteSpace(ssid) || string.IsNullOrWhiteSpace(password)
            ? null
            : Encoding.Latin1.GetBytes($"network={{\n   ssid=\"{ssid}\"\n   psk=\"{password}\"\n}}");
}
