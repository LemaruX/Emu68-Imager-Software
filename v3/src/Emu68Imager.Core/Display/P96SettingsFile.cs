// Writes a Picasso96 settings file (Devs:Picasso96Settings): an IFF "FORM P96S" holding one
// board, "Videocore", with each resolution in 8, 16, 24 and 32 bit. The same bytes as the
// current imager's Get-P96Settings and Export-P96Settings.
using System.Buffers.Binary;
using System.Text;

namespace Emu68Imager.Core.Display;

public static class P96SettingsFile
{
    private const uint FirstDisplayId = 0x50001000, DisplayIdStep = 0x10000;
    private const int RefreshHz = 60;
    private static readonly int[] Depths = [8, 16, 24, 32];

    /// <summary>
    /// The resolutions in the order they go in the file, each with its screen mode number: the
    /// numbers count up in the order of the resolutions' values, as the current imager sorts them.
    /// </summary>
    public static IReadOnlyList<(uint DisplayId, P96Resolution Resolution)> Number(IEnumerable<P96Resolution> resolutions) =>
        resolutions
            .OrderBy(r => r.Value, StringComparer.InvariantCultureIgnoreCase)
            .Select((r, i) => (FirstDisplayId + (uint)i * DisplayIdStep, r))
            .ToList();

    /// <param name="version3">
    /// True for Picasso96 3.x (the full version), false for 2.x (the shareware one). They differ
    /// only in the board type number.
    /// </param>
    public static byte[] Write(IEnumerable<P96Resolution> resolutions, bool version3)
    {
        var body = new MemoryStream();

        Chunk(body, "ANNO", "p96p"u8.ToArray());

        var header = new MemoryStream();
        U32(header, version3 ? 39u : 14u);      // board type
        U16(header, 0);                         // local ordering
        U16(header, 0);                         // last selected
        Text(header, "Videocore", 30);
        Chunk(body, "STHD", header.ToArray());

        Chunk(body, "MNTR", new byte[48]);      // no monitor limits

        var board = new MemoryStream();
        Text(board, "Videocore", 32);
        Chunk(body, "BDNM", board.ToArray());

        foreach (var (displayId, r) in Number(resolutions))
        {
            var resolution = new MemoryStream();
            U32(resolution, displayId);
            U16(resolution, r.Width);
            U16(resolution, r.Height);
            U16(resolution, 0xFFFF);            // active
            U16(resolution, 0);                 // last selected
            U16(resolution, 2);                 // flags: public
            Text(resolution, $"Videocore:{r.Width}x{r.Height}", 22);
            Chunk(body, "RSHD", resolution.ToArray());

            foreach (var depth in Depths)
                Chunk(body, "MIHD", Mode(r.Width, r.Height, depth));
        }

        var file = new MemoryStream();
        file.Write("FORM"u8);
        U32(file, (uint)body.Length + 4);
        file.Write("P96S"u8);
        body.WriteTo(file);
        return file.ToArray();
    }

    private static byte[] Mode(int width, int height, int depth)
    {
        // Horizontal timings are multiples of 8, as Picasso96 drivers need.
        static int Porch(int width, double share, int min) => Math.Max(min, (int)(Math.Round(width * share / 8.0) * 8));
        int hFront = Porch(width, 0.04, 16), hSync = Porch(width, 0.08, 32), hBack = Porch(width, 0.12, 48);
        int hBlank = hFront + hSync + hBack;
        const int vFront = 3, vSync = 4, vBack = 20, vBlank = vFront + vSync + vBack;

        var mode = new MemoryStream();
        U16(mode, 0);                           // open count
        U16(mode, 0xFFFF);                      // active
        U16(mode, width);
        U16(mode, height);
        mode.WriteByte((byte)depth);
        mode.WriteByte(0);                      // flags
        U16(mode, width + hBlank);
        U16(mode, hBlank);
        U16(mode, hFront);
        U16(mode, hSync);
        U16(mode, 0);                           // sync and enable skew
        U16(mode, height + vBlank);
        U16(mode, vBlank);
        U16(mode, vFront);
        U16(mode, vSync);
        U16(mode, 0);                           // numerator and denominator
        U32(mode, (uint)((width + hBlank) * (height + vBlank) * (long)RefreshHz));   // pixel clock
        return mode.ToArray();
    }

    // Numbers are big-endian, as on the Amiga.
    private static void U16(Stream s, int value)
    {
        Span<byte> bytes = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(bytes, (ushort)value);
        s.Write(bytes);
    }

    private static void U32(Stream s, uint value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, value);
        s.Write(bytes);
    }

    private static void Text(Stream s, string text, int length)
    {
        var bytes = new byte[length];
        var encoded = Encoding.Latin1.GetBytes(text);
        encoded.AsSpan(0, Math.Min(encoded.Length, length)).CopyTo(bytes);
        s.Write(bytes);
    }

    private static void Chunk(Stream s, string name, byte[] data)
    {
        s.Write(Encoding.ASCII.GetBytes(name));
        U32(s, (uint)data.Length);
        s.Write(data);
        if (data.Length % 2 != 0)
            s.WriteByte(0);
    }
}
