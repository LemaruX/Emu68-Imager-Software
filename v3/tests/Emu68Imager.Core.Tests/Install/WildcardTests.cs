// PowerShell's -like, as the current imager matches archive names with it.
using Emu68Imager.Core.Install;

namespace Emu68Imager.Core.Tests.Install;

public sealed class WildcardTests
{
    [Theory]
    [InlineData(@"Neptune-6.3\C\USBList", @"Neptune-6.*\C\USBList", true)]
    [InlineData(@"AmiSSL\Certs\More\b.pem", @"AmiSSL\Certs\*", true)]           // "*" crosses folders
    [InlineData(@"XSYSINFO-1.2\xSysInfo", @"xSysInfo-*\xSysInfo", true)]         // case is ignored
    [InlineData(@"xSysInfo-1.2\xSysInfo.info", @"xSysInfo-*\xSysInfo", false)]  // the whole name must match
    [InlineData(@"amissl_v5.library", "amissl_v?.library", true)]
    [InlineData(@"amissl_v55.library", "amissl_v?.library", false)]
    [InlineData("disk3", "disk[1-4]", true)]
    [InlineData("disk5", "disk[1-4]", false)]
    [InlineData("a.b", "a.b", true)]                                            // "." is just a dot
    [InlineData("axb", "a.b", false)]
    [InlineData("a*b", "a`*b", true)]                                           // "`" makes "*" plain
    [InlineData("axb", "a`*b", false)]
    public void Matches_as_powershell_like_does(string name, string pattern, bool expected) =>
        Assert.Equal(expected, Wildcard.IsLike(name, pattern));
}
