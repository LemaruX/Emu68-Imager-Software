// Downloads SoftwareReleases.csv (the same file the current imager uses) and turns each
// line into a Release.
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;

namespace Emu68Trial;

public record Release(string Package, string Version, string FileName, string DownloadUrl);

public static class ReleaseList
{
    const string CsvUrl =
        "https://github.com/mja65/Emu68-Imager-SupportingFiles/releases/download/GithubReleaseCSV/SoftwareReleases.csv";

    public static async Task<List<Release>> DownloadAsync()
    {
        using var http = new HttpClient();
        string csv = await http.GetStringAsync(CsvUrl);

        var releases = new List<Release>();
        bool header = true;
        foreach (string line in csv.Split('\n'))
        {
            if (header) { header = false; continue; }
            if (line.Trim() == "") continue;

            // Columns: SourceLocation;Release_TagName;Digest;Name;DownloadURL
            var f = SplitCsvLine(line.TrimEnd('\r'));
            if (f.Count < 5) continue;
            releases.Add(new Release(f[0], f[1], f[3], f[4]));
        }
        return releases;
    }

    // Splits one line on ';', allowing values to be wrapped in "quotes".
    static List<string> SplitCsvLine(string line)
    {
        var fields = new List<string>();
        var current = new System.Text.StringBuilder();
        bool inQuotes = false;
        foreach (char c in line)
        {
            if (c == '"') inQuotes = !inQuotes;
            else if (c == ';' && !inQuotes) { fields.Add(current.ToString()); current.Clear(); }
            else current.Append(c);
        }
        fields.Add(current.ToString());
        return fields;
    }
}
