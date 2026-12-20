// The disk steps (DiskWritePlan) against the current imager's commands, and a real image written
// with Hst.Imager.Core and read back.
using System.Security.Cryptography;
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.Disk.Writing;
using Emu68Imager.Core.InputData;
using Hst.Imager.Core;
using Hst.Imager.Core.Commands;
using Hst.Imager.Core.Commands.FsCommands;
using Microsoft.Extensions.Logging.Abstractions;

namespace Emu68Imager.Core.Tests.Disk;

[Collection("Writes change the current folder")]
public class DiskWriteTests
{
    private static readonly InputDataSheet Sheet = InputDataStore.Current;
    private const long MB = 1024 * 1024;

    private static DiskLayout DefaultLayout(DiskType type, long size) =>
        DiskLayout.CreateDefault(DiskSetup.For(type, Sheet), size);

    private static readonly Dictionary<string, string> Pfs3 = new() { [@"PFS\3"] = @"C:\fs\pfs3aio" };

    [Fact]
    public void An_MBR_image_gets_the_current_imagers_commands_in_its_order()
    {
        var layout = DefaultLayout(DiskType.Mbr, 2048 * MB);
        var boot = layout.Area.Partitions[0];
        var host = layout.Area.Partitions[1];
        var wb = host.Children!.Partitions[0];
        var work = host.Children.Partitions[1];
        const string img = @"C:\out\disk.img";
        string hostPath = Path.Combine(img, "mbr", "2");

        var plan = DiskWritePlan.ForImage(layout, img, Pfs3);

        Assert.Empty(plan.Problems);
        Assert.Equal(new[]
        {
            $"create disk \"{img}\" {2048 * MB}",
            $"mbr init \"{img}\"",
            $"mbr part add \"{img}\" 0xB {boot.SizeBytes} --start-sector 2048",
            $"mbr part format \"{img}\" 1 Emu68Boot",
            $"mbr part add \"{img}\" 0x76 {host.SizeBytes} --start-sector {2048 + host.StartBytes / 512}",
            $"rdb init \"{hostPath}\"",
            $"rdb filesystem add \"{hostPath}\" \"C:\\fs\\pfs3aio\" PFS3",
            // As the current imager writes it (sheet DiskDefaults: System and Work rows).
            $"rdb part add \"{hostPath}\" SDH0 PFS3 {wb.SizeBytes} --buffers 300 --max-transfer 0xffffff --mask 0x7ffffffe --no-mount False --bootable True --boot-priority 1",
            $"rdb part format \"{hostPath}\" 1 Workbench",
            $"rdb part add \"{hostPath}\" SDH1 PFS3 {work.SizeBytes} --buffers 300 --max-transfer 0xffffff --mask 0x7ffffffe --no-mount False --bootable False --boot-priority 99",
            $"rdb part format \"{hostPath}\" 2 Work",
        }, plan.Steps.Select(s => s.CommandText));
    }

    [Fact]
    public void GPT_partitions_get_a_name_and_a_format_type_which_the_current_imager_leaves_out()
    {
        var plan = DiskWritePlan.ForImage(DefaultLayout(DiskType.Gpt, 2048 * MB), "disk.img", Pfs3);

        Assert.Empty(plan.Problems);
        var commands = plan.Steps.Select(s => s.CommandText).ToList();
        Assert.Contains("gpt part add \"disk.img\" C12A7328-F81F-11D2-BA4B-00A0C93EC93B Emu68Boot 209715200 --start-sector 2048", commands);
        Assert.Contains("gpt part format \"disk.img\" 1 Fat32 Emu68Boot", commands);
        Assert.Contains(commands, c => c.StartsWith("gpt part add \"disk.img\" EBD0A0A2-B9E5-4433-87C0-68B6B72699C7 Shared ", StringComparison.Ordinal));
        Assert.Contains(commands, c => c.StartsWith("gpt part add \"disk.img\" 3F82EEBC-87C9-4097-8165-89D6540557C0 Amiga ", StringComparison.Ordinal));
        Assert.Contains($"rdb init \"{Path.Combine("disk.img", "gpt", "3")}\"", commands);
    }

    [Fact]
    public void A_missing_file_system_is_a_problem()
    {
        var plan = DiskWritePlan.ForImage(DefaultLayout(DiskType.Mbr, 2048 * MB), "disk.img", new Dictionary<string, string>());
        Assert.Contains(@"No file system was found for DOS type PFS\3.", plan.Problems);
    }

    [Fact]
    public async Task An_MBR_image_written_with_hst_imager_core_reads_back_as_planned()
    {
        string pfs3 = await TestFileSystems.Pfs3Aio();
        string folder = Path.Combine(Path.GetTempPath(), "Emu68ImagerTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string img = Path.Combine(folder, "disk.img");
            var layout = DefaultLayout(DiskType.Mbr, 1024 * MB);
            var plan = DiskWritePlan.ForImage(layout, img, new Dictionary<string, string> { [@"PFS\3"] = pfs3 });
            Assert.Empty(plan.Problems);

            var log = new List<string>();
            var writer = new HstDiskWriter();
            writer.Message += (_, m) => log.Add(m);
            var error = await writer.Run(plan.Steps);
            Assert.True(error is null, error + "\n" + string.Join("\n", log));

            // The MBR: the boot partition and the ID 76 partition where the plan put them.
            var mbr = (await Info(img, rdb: false)).DiskInfo.PartitionTables.Single(t => t.Type == PartitionTableType.MasterBootRecord);
            var parts = mbr.Partitions.ToList();
            Assert.Equal(2, parts.Count);
            Assert.Equal(0x0b, parts[0].BiosType);
            Assert.Equal(2048, parts[0].StartSector);
            Assert.Equal(layout.Area.Partitions[0].SizeBytes, parts[0].Size);
            Assert.Equal(0x76, parts[1].BiosType);
            Assert.Equal(2048 + layout.Area.Partitions[1].StartBytes / 512, parts[1].StartSector);

            // The Rigid Disk Block: PFS3 and the two Amiga partitions.
            var rdb = (await Info(Path.Combine(img, "mbr", "2"), rdb: true)).DiskInfo.RigidDiskBlock;
            Assert.Single(rdb.FileSystemHeaderBlocks);
            Assert.Equal(new[] { "SDH0", "SDH1" }, rdb.PartitionBlocks.Select(p => p.DriveName));
            Assert.True(rdb.PartitionBlocks.First().Bootable);

            // Both Amiga partitions are formatted: their folders can be listed.
            foreach (var device in new[] { "SDH0", "SDH1" })
            {
                using var helper = new CommandHelper(NullLogger<ICommandHelper>.Instance, false);
                var dir = new FsDirCommand(NullLogger<FsDirCommand>.Instance, helper, [],
                    DiskWritePlan.AmigaPartitionPath(Path.Combine(img, "mbr", "2"), device), recursive: false);
                var result = await dir.Execute(CancellationToken.None);
                Assert.False(result.IsFaulted, $"{device}: {result.Error}");
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_GPT_image_written_with_hst_imager_core_reads_back_as_planned()
    {
        string pfs3 = await TestFileSystems.Pfs3Aio();
        string folder = Path.Combine(Path.GetTempPath(), "Emu68ImagerTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string img = Path.Combine(folder, "disk.img");
            var layout = DefaultLayout(DiskType.Gpt, 2048 * MB);
            var plan = DiskWritePlan.ForImage(layout, img, new Dictionary<string, string> { [@"PFS\3"] = pfs3 });
            Assert.Empty(plan.Problems);

            var log = new List<string>();
            var writer = new HstDiskWriter();
            writer.Message += (_, m) => log.Add(m);
            var error = await writer.Run(plan.Steps);
            Assert.True(error is null, error + "\n" + string.Join("\n", log));

            using (var helper = new CommandHelper(NullLogger<ICommandHelper>.Instance, false))
            {
                MediaInfo? info = null;
                var gptInfo = new Hst.Imager.Core.Commands.GptCommands.GptInfoCommand(
                    NullLogger<Hst.Imager.Core.Commands.GptCommands.GptInfoCommand>.Instance, helper, [], img);
                gptInfo.GptInfoRead += (_, e) => info = e.MediaInfo;
                var result = await gptInfo.Execute(CancellationToken.None);
                Assert.False(result.IsFaulted, result.Error?.ToString());
                var parts = info!.DiskInfo.PartitionTables.Single(t => t.Type == PartitionTableType.GuidPartitionTable)
                    .Partitions.ToList();
                Assert.Equal(3, parts.Count);
                Assert.Equal(Guid.Parse("C12A7328-F81F-11D2-BA4B-00A0C93EC93B"), parts[0].GuidType);
                Assert.Equal(2048, parts[0].StartSector);
                Assert.Equal(Guid.Parse("EBD0A0A2-B9E5-4433-87C0-68B6B72699C7"), parts[1].GuidType);
                Assert.Equal(Guid.Parse("3F82EEBC-87C9-4097-8165-89D6540557C0"), parts[2].GuidType);
            }

            var rdb = (await Info(Path.Combine(img, "gpt", "3"), rdb: true)).DiskInfo.RigidDiskBlock;
            Assert.Equal(new[] { "SDH0", "SDH1" }, rdb.PartitionBlocks.Select(p => p.DriveName));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Files_are_copied_from_each_partitions_interim_folder_as_the_current_imager_does()
    {
        var layout = DefaultLayout(DiskType.Mbr, 2048 * MB);
        const string img = @"C:\out\disk.img", interim = @"C:\interim";
        string hostPath = Path.Combine(img, "mbr", "2");

        var copies = DiskWritePlan.ForImage(layout, img, Pfs3, new InterimFiles(interim, InstallOsFiles: true))
            .Steps.OfType<CopyFilesStep>().Select(s => s.CommandText).ToList();

        // Get-CopyFilestoDiskCommands: FAT32 first, then the Amiga partitions ("System" for Workbench).
        Assert.Equal(new[]
        {
            $"fs copy \"{Path.Combine(interim, "Emu68Boot", "*")}\" \"{Path.Combine(img, "mbr", "1")}\" --makedir TRUE --recursive TRUE --uaemetadata UaeFsDb --force TRUE",
            $"fs copy \"{Path.Combine(interim, "System", "*")}\" \"{Path.Combine(hostPath, "rdb", "SDH0")}\" --makedir TRUE --recursive TRUE --uaemetadata UaeFsDb --force TRUE",
            $"fs copy \"{Path.Combine(interim, "Work", "*")}\" \"{Path.Combine(hostPath, "rdb", "SDH1")}\" --makedir TRUE --recursive TRUE --uaemetadata UaeFsDb --force TRUE",
        }, copies);

        // Without the OS install, only the FAT32 files are copied.
        var fatOnly = DiskWritePlan.ForImage(layout, img, Pfs3, new InterimFiles(interim, InstallOsFiles: false))
            .Steps.OfType<CopyFilesStep>().ToList();
        Assert.Single(fatOnly);
    }

    [Fact]
    public async Task Interim_files_end_up_on_the_FAT32_and_Amiga_partitions()
    {
        string pfs3 = await TestFileSystems.Pfs3Aio();
        string folder = Path.Combine(Path.GetTempPath(), "Emu68ImagerTests", Guid.NewGuid().ToString("N"));
        string interim = Path.Combine(folder, "interim");
        try
        {
            void Put(string relative, string text)
            {
                string path = Path.Combine(interim, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, text);
            }
            Put(Path.Combine("Emu68Boot", "config.txt"), "arm_64bit=1");
            Put(Path.Combine("System", "S", "Startup-Sequence"), "; test");
            Put(Path.Combine("Work", "ReadMe"), "work");

            string img = Path.Combine(folder, "disk.img");
            var plan = DiskWritePlan.ForImage(DefaultLayout(DiskType.Mbr, 1024 * MB), img,
                new Dictionary<string, string> { [@"PFS\3"] = pfs3 }, new InterimFiles(interim, InstallOsFiles: true));
            var log = new List<string>();
            var writer = new HstDiskWriter();
            writer.Message += (_, m) => log.Add(m);
            var error = await writer.Run(plan.Steps);
            Assert.True(error is null, error + "\n" + string.Join("\n", log));

            string host = Path.Combine(img, "mbr", "2");
            Assert.Contains("config.txt", await List(Path.Combine(img, "mbr", "1")));
            Assert.Contains("Startup-Sequence", await List(Path.Combine(host, "rdb", "SDH0", "S")));
            Assert.Contains("ReadMe", await List(Path.Combine(host, "rdb", "SDH1")));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    private static async Task<List<string>> List(string path)
    {
        using var helper = new CommandHelper(NullLogger<ICommandHelper>.Instance, false);
        var names = new List<string>();
        var dir = new FsDirCommand(NullLogger<FsDirCommand>.Instance, helper, [], path, recursive: false);
        dir.EntriesRead += (_, e) => names.AddRange(e.EntriesInfo.Entries.Select(x => x.Name));
        var result = await dir.Execute(CancellationToken.None);
        Assert.False(result.IsFaulted, $"{path}: {result.Error}");
        return names;
    }

    private static async Task<MediaInfo> Info(string path, bool rdb)
    {
        using var helper = new CommandHelper(NullLogger<ICommandHelper>.Instance, false);
        MediaInfo? info = null;
        CommandBase command;
        if (rdb)
        {
            var c = new RdbInfoCommand(NullLogger<RdbInfoCommand>.Instance, helper, [], path);
            c.RdbInfoRead += (_, e) => info = e.MediaInfo;
            command = c;
        }
        else
        {
            var c = new MbrInfoCommand(NullLogger<MbrInfoCommand>.Instance, helper, [], path);
            c.MbrInfoRead += (_, e) => info = e.MediaInfo;
            command = c;
        }
        var result = await command.Execute(CancellationToken.None);
        Assert.False(result.IsFaulted, result.Error?.ToString());
        return info!;
    }
}

/// <summary>
/// Amiga file systems for the tests, fetched the way the current imager fetches them: the sheet's
/// Aminet archive, checked by its MD5, then the file inside picked by its MD5. Kept in a cache
/// folder outside the repository (the file systems aren't in the repository).
/// </summary>
internal static class TestFileSystems
{
    private const string Pfs3AioUrl = "http://aminet.net/disk/misc/pfs3aio.lha";
    private const string Pfs3AioLhaMd5 = "7AED5D42E9977C1DF3B2B51244D00644";
    private const string Pfs3AioMd5 = "2912D39E917903CA5D3CC9E9BDB6FB33";
    private static readonly SemaphoreSlim Lock = new(1, 1);

    public static async Task<string> Pfs3Aio()
    {
        string cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Emu68Imager-v3-tests");
        string target = Path.Combine(cache, "pfs3aio");
        await Lock.WaitAsync();
        try
        {
            if (File.Exists(target) && Md5(target) == Pfs3AioMd5) return target;
            Directory.CreateDirectory(cache);

            string lha = Path.Combine(cache, "pfs3aio.lha");
            if (!File.Exists(lha) || Md5(lha) != Pfs3AioLhaMd5)
            {
                using var http = new HttpClient();
                await File.WriteAllBytesAsync(lha, await http.GetByteArrayAsync(Pfs3AioUrl));
                Assert.True(Md5(lha) == Pfs3AioLhaMd5, $"{Pfs3AioUrl} doesn't match the sheet's MD5.");
            }

            string extracted = Path.Combine(cache, "pfs3aio-lha");
            if (Directory.Exists(extracted)) Directory.Delete(extracted, recursive: true);
            using (var helper = new CommandHelper(NullLogger<ICommandHelper>.Instance, false))
            {
                var copy = new FsExtractCommand(NullLogger<FsExtractCommand>.Instance, helper, [], lha,
                    extracted, recursive: true, skipAttributes: true, quiet: true, makeDirectory: true);
                var result = await copy.Execute(CancellationToken.None);
                Assert.False(result.IsFaulted, result.Error?.ToString());
            }

            var found = Directory.EnumerateFiles(extracted, "*", SearchOption.AllDirectories).FirstOrDefault(f => Md5(f) == Pfs3AioMd5);
            Assert.True(found is not null, "pfs3aio with the sheet's MD5 isn't in the archive.");
            File.Copy(found, target, overwrite: true);
            return target;
        }
        finally
        {
            Lock.Release();
        }
    }

    private static string Md5(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(MD5.HashData(stream));
    }
}
