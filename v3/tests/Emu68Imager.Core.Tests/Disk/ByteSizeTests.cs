using Emu68Imager.Core.Disk;
using static Emu68Imager.Core.Disk.ByteSize;

namespace Emu68Imager.Core.Tests.Disk;

public class ByteSizeTests
{
    [Theory]
    [InlineData("512", 512 * MiB)]
    [InlineData("512 MB", 512 * MiB)]
    [InlineData("512MiB", 512 * MiB)]
    [InlineData("1.5G", 1536 * MiB)]
    [InlineData("2 GiB", 2 * GiB)]
    [InlineData(" 1 tb ", TiB)]
    public void Parses_sizes(string text, long expected)
    {
        Assert.True(ByteSize.TryParse(text, out var bytes));
        Assert.Equal(expected, bytes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("big")]
    [InlineData("-5 GB")]
    public void Rejects_text_that_is_not_a_size(string text)
    {
        Assert.False(ByteSize.TryParse(text, out _));
    }

    [Theory]
    [InlineData(512 * MiB, "512 MiB")]
    [InlineData(1536 * MiB, "1.50 GiB")]
    public void Formats_sizes(long bytes, string expected)
    {
        Assert.Equal(expected, ByteSize.Format(bytes));
    }
}
