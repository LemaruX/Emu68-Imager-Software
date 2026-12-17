// Small archives made on the spot for tests: a .lha written by hand (stored, level 0 headers, as old
// MS-DOS and Amiga LHA write) and a .zip made with .NET.
using System.IO.Compression;
using System.Text;

namespace Emu68Imager.Core.Tests.Archives;

internal static class TestArchives
{
    public static byte[] Lha(params (string Name, byte[] Data)[] files)
    {
        var archive = new List<byte>();
        foreach (var (name, data) in files)
        {
            var nameBytes = Encoding.Latin1.GetBytes(name);
            var header = new List<byte>();
            header.AddRange(Encoding.ASCII.GetBytes("-lh0-"));
            header.AddRange(BitConverter.GetBytes((uint)data.Length));   // packed size
            header.AddRange(BitConverter.GetBytes((uint)data.Length));   // original size
            header.AddRange(BitConverter.GetBytes(0x5A210000u));         // DOS date and time
            header.Add(0x20);                                            // attributes
            header.Add(0);                                               // header level
            header.Add((byte)nameBytes.Length);
            header.AddRange(nameBytes);
            header.AddRange(BitConverter.GetBytes(Crc16(data)));

            archive.Add((byte)header.Count);
            archive.Add((byte)header.Sum(b => b));
            archive.AddRange(header);
            archive.AddRange(data);
        }
        archive.Add(0);
        return [.. archive];
    }

    public static void Zip(string path, params (string Name, byte[] Data)[] files)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, data) in files)
        {
            using var stream = zip.CreateEntry(name).Open();
            stream.Write(data);
        }
    }

    private static ushort Crc16(byte[] data)
    {
        ushort crc = 0;
        foreach (var b in data)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
                crc = (ushort)((crc & 1) != 0 ? (crc >> 1) ^ 0xA001 : crc >> 1);
        }
        return crc;
    }
}
