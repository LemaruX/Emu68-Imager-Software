// PowerShell's -like, which the current imager uses to match a SourcePath with "*" in it against the
// files in an archive: case is ignored, "*" is any run of characters (folder separators included),
// "?" is one character, "[abc]" and "[a-z]" are one of a set, and "`" makes the next character plain.
using System.Text;
using System.Text.RegularExpressions;

namespace Emu68Imager.Core.Install;

public static class Wildcard
{
    public static bool IsLike(string text, string pattern) =>
        Regex.IsMatch(text, ToRegex(pattern), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);

    private static string ToRegex(string pattern)
    {
        var regex = new StringBuilder("^");
        for (var i = 0; i < pattern.Length; i++)
        {
            var c = pattern[i];
            switch (c)
            {
                case '*': regex.Append(".*"); break;
                case '?': regex.Append('.'); break;
                case '`' when i + 1 < pattern.Length: regex.Append(Regex.Escape(pattern[++i].ToString())); break;
                case '[' when pattern.IndexOf(']', i + 1) is var end && end > i + 1:
                    regex.Append('[');
                    foreach (var member in pattern[(i + 1)..end])
                        regex.Append(member == '-' ? "-" : Regex.Escape(member.ToString()));
                    regex.Append(']');
                    i = end;
                    break;
                default: regex.Append(Regex.Escape(c.ToString())); break;
            }
        }
        return regex.Append('$').ToString();
    }
}
