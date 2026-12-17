// Finding the address of a download whose newest version changes: GitHub releases (from the list
// the supporting files publish), an Aminet search and the WHDLoadWrapper search. The same
// searches as the current imager's Find-LatestAminetPackage and Find-WHDLoadWrapperURL.
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Emu68Imager.Core.Downloads;

public sealed record GithubFile(string Release, string Url, string? Sha256);

public static partial class SourceLookups
{
    public const string GithubReleaseListUrl =
        "https://github.com/mja65/Emu68-Imager-SupportingFiles/releases/download/GithubReleaseCSV/SoftwareReleases.csv";

    /// <summary>The release list: a ";" CSV with quoted fields, keyed by the name the file is saved as.</summary>
    public static IReadOnlyDictionary<string, GithubFile> ParseGithubReleases(string csv)
    {
        var rows = csv.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(Fields).ToList();
        var header = rows[0];
        int name = header.IndexOf("SourceLocation"), tag = header.IndexOf("Release_TagName"),
            digest = header.IndexOf("Digest"), url = header.IndexOf("DownloadURL");
        if (name < 0 || tag < 0 || digest < 0 || url < 0)
            throw new FormatException("This isn't the list of GitHub releases.");

        var files = new Dictionary<string, GithubFile>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows.Skip(1).Where(r => r.Count == header.Count))
            files[row[name]] = new GithubFile(row[tag], row[url],
                row[digest].StartsWith("sha256:", StringComparison.Ordinal) ? row[digest][7..] : null);
        return files;
    }

    private static List<string> Fields(string line)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] == '"' && quoted && i + 1 < line.Length && line[i + 1] == '"')
                field.Append(line[++i]);
            else if (line[i] == '"')
                quoted = !quoted;
            else if (line[i] == ';' && !quoted)
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else
                field.Append(line[i]);
        }
        fields.Add(field.ToString());
        return fields;
    }

    public static string AminetSearchPath(string term, string minimumDate) =>
        $"/search?name={Uri.EscapeDataString(term)}&o_date=newer&date={Uri.EscapeDataString(minimumDate)}&arch[]=m68k-amigaos";

    /// <summary>The first .lha on a search results page that the exclusion doesn't match.</summary>
    public static string? AminetResult(string page, string exclusion)
    {
        var href = Links(page)
            .Where(l => l.Href.Contains(".lha", StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault(l => exclusion.Length == 0 || !Regex.IsMatch(l.Element, exclusion, RegexOptions.IgnoreCase))
            .Href;
        return href is null ? null : new Uri(new Uri("http://aminet.net"), href).ToString();
    }

    public const string WhdLoadWrapperSearchUrl =
        "http://ftp2.grandis.nu/turransearch/search.php?_search_=1&search=WHDLoadWrapper&category_id=&exclude=&limit=10&httplinks=on&username=ftp%2Cany&filesonly=on";

    /// <summary>The newest (last by name) WHDLoadWrapper on the search results page.</summary>
    public static string? WhdLoadWrapperResult(string page)
    {
        var newest = Links(page)
            .Where(l => l.Element.Contains("WHDLoadWrapper", StringComparison.OrdinalIgnoreCase))
            .Select(l => l.Href)
            .Where(h => h.StartsWith("/turran", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(h => h, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        return newest is null ? null : "http://ftp2.grandis.nu" + newest;
    }

    private static IEnumerable<(string Element, string Href)> Links(string page) =>
        Anchor().Matches(page).Select(m => (m.Value, WebUtility.HtmlDecode(m.Groups["href"].Value)));

    [GeneratedRegex("""<a\b[^>]*?\bhref\s*=\s*"(?<href>[^"]*)"[^>]*>.*?</a>""", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Anchor();
}
