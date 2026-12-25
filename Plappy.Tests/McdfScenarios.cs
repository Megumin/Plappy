using System.Buffers.Binary;
using System.Text;
using K4os.Compression.LZ4.Legacy;
using Plappy.Library;
using static Plappy.Tests.Support;

namespace Plappy.Tests;

/// <summary>MCDF files made in memory, after Instant Pose's scenarios.</summary>
internal static class McdfScenarios
{
    // SHA-1 as Mare writes it (lower case) and BLAKE3 as Brio writes it (upper case).
    private const string Sha1 = "0123456789abcdef0123456789abcdef01234567";
    private const string Blake3 = "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF";

    private const string Sample = $$"""
        {
          "Description": "A look", "GlamourerData": "R0xBTQ==", "CustomizePlusData": "eyJCb25lcyI6e319", "ManipulationData": "META",
          "Files": [
            { "GamePaths": [ "Chara/Human/c0101/A.tex", "chara/b.tex" ], "Length": 3, "Hash": "{{Sha1}}" },
            { "GamePaths": [], "Length": 2, "Hash": "{{Blake3}}" },
            { "GamePaths": [ "chara/c.mdl" ], "Length": 4, "Hash": "{{Blake3}}" }
          ],
          "FileSwaps": [ { "GamePaths": [ "chara/b.tex", "chara/d.tex" ], "FileSwapPath": "Chara/Swapped/E.tex" } ]
        }
        """;

    private static readonly byte[][] SampleFiles = [[1, 2, 3], [9, 9], [4, 5, 6, 7]];

    private static byte[] Head(byte version, int length)
    {
        var head = new byte[9];
        BinaryPrimitives.WriteUInt32LittleEndian(head, McdfFiles.Magic);
        head[4] = version;
        BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(5), length);
        return head;
    }

    /// <summary>The unpacked stream as Mare and Brio write it: "MCDF", the version, the header's length, the header, the files.</summary>
    private static byte[] Raw(string json, params byte[][] files)
    {
        var text = Encoding.UTF8.GetBytes(json);
        return [.. Head(McdfFiles.Version, text.Length), .. text, .. files.SelectMany(file => file)];
    }

    private static byte[] Compress(byte[] raw)
    {
        var output = new MemoryStream();
        using (var lz4 = new LZ4Stream(output, LZ4StreamMode.Compress, LZ4StreamFlags.HighCompression))
            lz4.Write(raw);
        return output.ToArray();
    }

    private static string Json(string files = "", string swaps = "") => $$"""{ "Files": [ {{files}} ], "FileSwaps": [ {{swaps}} ] }""";

    private static string OneFile(string paths = "\"chara/a.tex\"", string length = "1", string hash = $"\"{Sha1}\"") =>
        $$"""{ "GamePaths": [ {{paths}} ], "Length": {{length}}, "Hash": {{hash}} }""";

    private static string OneSwap(string target) => $$"""{ "GamePaths": [ "chara/a.tex" ], "FileSwapPath": "{{target}}" }""";

    private static void Refused(string json, string why) => Refused(Raw(json), why);

    private static void Refused(byte[] raw, string why)
    {
        var header = McdfFiles.ReadHeader(new MemoryStream(raw), out var problem);
        Check(header == null && problem?.Contains(why, StringComparison.Ordinal) == true, $"refused, \"{why}\": {problem}");
    }

    private static void Accepted(string json, string name)
    {
        var header = McdfFiles.ReadHeader(new MemoryStream(Raw(json)), out var problem);
        Check(header != null && problem == null, $"{name}: {problem}");
    }

    private static void InFolder(Action<string> scenario)
    {
        var folder = Directory.CreateTempSubdirectory("plappy-tests").FullName;
        try { scenario(folder); }
        finally { Directory.Delete(folder, true); }
    }

    public static void Header()
    {
        var stream = new MemoryStream(Raw(Sample, SampleFiles));
        var header = McdfFiles.ReadHeader(stream, out var problem)!;
        Same(null, problem, "a whole file");
        Check(header is { Description: "A look", Glamourer: "R0xBTQ==", CustomizePlus: "{\"Bones\":{}}", Manipulations: "META" }, "its texts, Customize+'s decoded");
        Same("chara/human/c0101/a.tex+chara/b.tex||chara/c.mdl", string.Join('|', header.Files.Select(file => string.Join('+', file.GamePaths))), "the files' paths in lower case");
        Same($"{Sha1.ToUpperInvariant()}|{Blake3}|{Blake3}", string.Join('|', header.Files.Select(file => file.Hash)), "both kinds of hash, in upper case");
        Same("chara/b.tex+chara/d.tex>chara/swapped/e.tex", string.Join('|', header.Swaps.Select(swap => $"{string.Join('+', swap.GamePaths)}>{swap.Target}")), "the swap");
        Same((9L, 5), (header.Bytes, header.Paths), "bytes and paths");
        Same(stream.Length - 9, stream.Position, "the stream is left at the first file");
        foreach (var empty in new[] { "{}", """{ "Description": null, "GlamourerData": null, "CustomizePlusData": null, "ManipulationData": null, "Files": null, "FileSwaps": null }""" })
            Check(McdfFiles.ReadHeader(new MemoryStream(Raw(empty)), out _) is { Description: "", Glamourer: "", CustomizePlus: null, Manipulations: "", Files.Count: 0, Swaps.Count: 0 }, "nothing in it is fine");
    }

    public static void Refusals()
    {
        Refused([], "isn't an MCDF file");
        Refused([.. "MCDX"u8, 1, 1, 0, 0, 0, (byte)'{'], "isn't an MCDF file");
        Refused([.. "MCDF"u8], "ends before its version");
        Refused([.. Head(2, 2), .. "{}"u8], "version is 2");
        Refused([.. "MCDF"u8, 1, 2, 0], "ends before its header length");
        Refused(Head(1, 0), "header length 0");
        Refused(Head(1, -1), "header length -1");
        Refused(Head(1, McdfFiles.MaxHeaderBytes + 1), "larger than 16 MB");
        Refused(Head(1, McdfFiles.MaxHeaderBytes), "ends inside its header (0 of 16777216 bytes)");
        Refused([.. Head(1, 3), .. "{}"u8], "ends inside its header (2 of 3 bytes)");

        Refused("{", "isn't valid JSON");
        Refused("[]", "isn't a JSON object");
        Refused(new string('[', 20) + new string(']', 20), "isn't valid JSON");
        Refused("""{ "Description": 3 }""", "Its Description isn't text");
        Refused("""{ "GlamourerData": {} }""", "Its GlamourerData isn't text");
        Refused("""{ "ManipulationData": true }""", "Its ManipulationData isn't text");
        Refused("""{ "Files": {} }""", "Its Files isn't a JSON array");
        Refused(Json("3"), "File 1 isn't a JSON object");
        Refused(Json(OneFile(paths: "3")), "File 1 has a game path that isn't text");
        Refused("""{ "CustomizePlusData": "not base64!" }""", "Customize+ data isn't base64");
        Refused($$"""{ "CustomizePlusData": "{{Convert.ToBase64String([0xFF, 0xFE, 0x41])}}" }""", "Customize+ data isn't UTF-8 text");

        Refused(Json(OneFile(paths: "\"../../plugins/a.dll\"")), "File 1's game path \"../../plugins/a.dll\" climbs out of its folder");
        Refused(Json(OneFile(paths: "\"chara/../a.tex\"")), "climbs out of its folder");
        Refused(Json(OneFile(paths: "\"chara\\\\a.tex\"")), "uses a backslash");
        Refused(Json(OneFile() + "," + OneFile(paths: "\"/chara/a.tex\"")), "File 2's game path \"/chara/a.tex\" is rooted");
        Refused(Json(OneFile(paths: "\"c:/windows/a.dll\"")), "names a drive");
        Refused(Json(OneFile(paths: "\"\"")), "is empty");
        Refused(Json(OneFile(paths: "\"chara//a.tex\"")), "has an empty folder name");
        Refused(Json(OneFile(paths: "\"chara/./a.tex\"")), "has a '.' folder");
        Refused(Json(OneFile(paths: "\"chara/a?.tex\"")), "Windows refuses");
        Refused(Json(OneFile(paths: "\"chara/\u00e9.tex\"")), "outside printable ASCII");
        Accepted(Json(OneFile(paths: $"\"{new string('a', McdfFiles.MaxPathLength)}\"")), "a path of 260 characters");
        Refused(Json(OneFile(paths: $"\"{new string('a', McdfFiles.MaxPathLength + 1)}\"")), "is longer than 260 characters");
        Refused(Json(swaps: OneSwap("../../a.tex")), "Swap 1's target \"../../a.tex\" climbs out of its folder");
        Refused(Json(swaps: OneSwap("C:/Users/a.tex")), "names a drive");
        Refused(Json(swaps: """{ "GamePaths": [ "chara/a.tex" ] }"""), "Swap 1's target \"\" is empty");

        foreach (var hash in new[] { "", Sha1[..39], Sha1 + "0", Blake3[..63], Sha1[..39] + "g", "../../../../../../../../../../windows/a.dll"[..40] })
            Refused(Json(OneFile(hash: $"\"{hash}\"")), "File 1's hash isn't 40 or 64 hex digits");
        Refused(Json(OneFile(hash: "40")), "Its Hash isn't text");

        string Many(int count, string one) => string.Join(',', Enumerable.Repeat(one, count));
        string Paths(int count) => string.Join(',', Enumerable.Range(0, count).Select(i => $"\"chara/{i}.tex\""));
        Accepted(Json(OneFile(paths: Paths(McdfFiles.MaxPathsPerEntry))), "1000 paths to a file");
        Refused(Json(OneFile(paths: Paths(McdfFiles.MaxPathsPerEntry + 1))), "1001 game paths in file 1; the limit is 1000");
        var none = OneFile(paths: "", length: "0");
        Accepted(Json(Many(McdfFiles.MaxFiles, none)), "20000 files");
        Refused(Json(Many(McdfFiles.MaxFiles + 1, none)), "20001 files; the limit is 20000");
        Refused(Json(swaps: Many(McdfFiles.MaxSwaps + 1, OneSwap("chara/b.tex"))), "20001 swaps; the limit is 20000");
        var gigabyte = OneFile(length: McdfFiles.MaxFileBytes.ToString());
        Accepted(Json(Many(8, gigabyte)), "8 GB in all");
        Refused(Json(Many(8, gigabyte) + "," + OneFile()), "add up to more than 8 GB");
        Refused(Json(OneFile(length: (McdfFiles.MaxFileBytes + 1).ToString())), "larger than 1 GB");
        Refused(Json(OneFile(length: "-1")), "length -1 is negative");
        Refused(Json(OneFile(length: "1.5")), "no whole-number Length");
    }

    public static void Extracted() => InFolder(folder =>
    {
        var raw = Raw(Sample, SampleFiles);
        var stream = new MemoryStream(raw);
        var header = McdfFiles.ReadHeader(stream, out _)!;
        Same(null, McdfFiles.Extract(stream, header, folder, CancellationToken.None, out var redirects), "extracted");
        var (first, third) = (Path.Combine(folder, "00000.tmp"), Path.Combine(folder, "00002.tmp"));
        Check(Directory.GetFiles(folder).Order().SequenceEqual([first, third]) && File.ReadAllBytes(first).SequenceEqual(SampleFiles[0]) &&
            File.ReadAllBytes(third).SequenceEqual(SampleFiles[2]), "the files by their position, the one without paths read past");
        Same($"chara/b.tex=chara/swapped/e.tex, chara/c.mdl={third}, chara/d.tex=chara/swapped/e.tex, chara/human/c0101/a.tex={first}",
            string.Join(", ", redirects.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key}={pair.Value}")), "each path to its file, a swap over a file");

        foreach (var (cut, why) in new[] { (1, "ends inside file 3 (3 of 4 bytes)"), (5, "ends inside file 2 (1 of 2 bytes)"), (9, "ends inside file 1 (0 of 3 bytes)") })
        {
            stream = new MemoryStream(raw[..^cut]);
            header = McdfFiles.ReadHeader(stream, out _)!;
            var problem = McdfFiles.Extract(stream, header, folder, CancellationToken.None, out _);
            Check(problem?.Contains(why, StringComparison.Ordinal) == true, $"cut short, \"{why}\": {problem}");
        }
        Same(null, McdfFiles.FileIn(folder, -1), "no file has a negative position");
    });

    public static void Loaded() => InFolder(root =>
    {
        var folders = McdfProcessFolders.Own(root);
        var path = Path.Combine(root, "look.mcdf");
        foreach (var (raw, name) in new[] { (Raw(Sample, SampleFiles), "a whole file"), (Raw(Sample, [.. SampleFiles, [0, 0]]), "bytes after the last file") })
        {
            File.WriteAllBytes(path, Compress(raw));
            var load = McdfFiles.Load(path, folders, CancellationToken.None, out var problem);
            Check(load is { Source: "look.mcdf", Header.Files.Count: 3, Redirects.Count: 4 } && load.FullPath == path && folders.Owns(load.Folder) &&
                File.ReadAllBytes(load.Redirects["chara/c.mdl"]).SequenceEqual(SampleFiles[2]), $"{name}: {problem}");
            if (load != null)
                Same(null, folders.Drop(load.Folder), $"{name} dropped");
        }

        var whole = Compress(Raw(Sample, SampleFiles));
        Bad(Compress([.. Head(2, 2), .. "{}"u8]), "version is 2");
        Bad(Compress(Raw(Json(OneFile(paths: "\"../a.tex\"")))), "climbs out");
        Bad(Compress(Raw(Sample, SampleFiles)[..^2]), "ends inside file 3");
        Bad(whole[..(whole.Length / 2)], "");
        Bad(Raw("{}"), "");
        Bad(whole, "was cancelled", new CancellationToken(true));
        File.Delete(path);
        Check(McdfFiles.Load(path, folders, CancellationToken.None, out var missing) == null && missing?.StartsWith("Couldn't read the MCDF file", StringComparison.Ordinal) == true, "a missing file");

        void Bad(byte[] bytes, string why, CancellationToken token = default)
        {
            File.WriteAllBytes(path, bytes);
            var load = McdfFiles.Load(path, folders, token, out var problem);
            Check(load == null && problem?.Contains(why, StringComparison.Ordinal) == true && folders.Count == 0, $"no folder left of a refused file, \"{why}\": {problem}");
        }
    });

    /// <summary>What passes the guard, in blocks of every kind K4os writes.</summary>
    public static void Blocks()
    {
        // Runs that pack well, then noise that doesn't.
        var raw = new byte[5_300_000];
        new Random(5).NextBytes(raw.AsSpan(2_600_000));
        foreach (var (flags, block) in new[] { (LZ4StreamFlags.HighCompression, 1 << 20), (LZ4StreamFlags.None, 1 << 20), (LZ4StreamFlags.None, 100), (LZ4StreamFlags.None, 1 << 22) })
        {
            var packed = new MemoryStream();
            using (var lz4 = new LZ4Stream(packed, LZ4StreamMode.Compress, flags, block))
                lz4.Write(raw);
            var plain = new MemoryStream();
            using (var data = McdfFiles.Decompress(new MemoryStream(packed.ToArray())))
                data.CopyTo(plain, 7777);
            Check(plain.ToArray().AsSpan().SequenceEqual(raw), $"comes through whole: {flags}, blocks of {block}");
        }
    }

    /// <summary>Files of a few bytes that name a huge block.</summary>
    public static void Forged() => InFolder(root =>
    {
        var folders = McdfProcessFolders.Own(root);
        var path = Path.Combine(root, "look.mcdf");
        var whole = Compress(Raw(Sample, SampleFiles));
        Refuse([0, .. Number(1_500_000_000), 1, 2], "unpacked");
        Refuse([3, .. Number(1_500_000_000), .. Number(2), 1, 2], "packed");
        Refuse([3, .. Number(100), .. Number(1_500_000_000), 1, 2], "packed to more than it holds");
        Refuse([0, .. Number(Lz4Guard.MaxBlock + 1)], "a byte too large");
        Refuse([0, .. Number(uint.MaxValue)], "negative as the decoder reads it");
        Refuse([0, 0x80, 0x80, 0x80, 0x80, 0x90, 0x80, 0x80, 0], "a number of too many bytes");
        Refuse([.. whole, 0, .. Number(1_500_000_000)], "after a whole file, where nothing is read any more", false);
        // The header is whole, and the block after it is forged: the folder is made by then.
        var raw = Raw(Sample, SampleFiles);
        Refuse([.. Compress(raw[..^4]), 0, .. Number(1_500_000_000)], "in the middle of the files");

        void Refuse(byte[] bytes, string name, bool refused = true)
        {
            File.WriteAllBytes(path, bytes);
            McdfFiles.Load(path, folders, CancellationToken.None, out _);
            var before = GC.GetAllocatedBytesForCurrentThread();
            var load = McdfFiles.Load(path, folders, CancellationToken.None, out var problem);
            var took = GC.GetAllocatedBytesForCurrentThread() - before;
            Check(took < 2_000_000, $"{name}: no room is made for it, {took} bytes");
            if (refused)
                Check(load == null && problem?.Contains("larger than 16 MB", StringComparison.Ordinal) == true && folders.Count == 0, $"{name}: refused, {problem}");
            else
                Check(load != null && folders.Clear() == null, $"{name}: {problem}");
        }

        static byte[] Number(uint value)
        {
            var bytes = new List<byte>();
            for (; value > 0x7F; value >>= 7)
                bytes.Add((byte)(value | 0x80));
            return [.. bytes, (byte)value];
        }
    });

    public static void Folders() => InFolder(parent =>
    {
        // Process 40 runs, but started later than the one its folder names.
        bool Running(int pid, long started) => (pid, started) is (10, 111) or (20, 222) or (40, 999);
        string Import(McdfFolders folders)
        {
            var folder = folders.Create();
            File.WriteAllBytes(Path.Combine(folder, "00000.tmp"), [1]);
            return folder;
        }
        var own = McdfProcessFolders.For(parent, 10, 111);
        Same(Path.Combine(parent, "10-111", "mcdf"), own.Root, "a process's folder");
        var mine = Import(own);
        Check(own.Drop(parent) != null && own.Drop(own.Root) != null && own.Drop(Path.Combine(mine, "deeper")) != null && Directory.Exists(mine), "only an import folder is dropped");
        var other = Import(McdfProcessFolders.For(parent, 20, 222));
        Import(McdfProcessFolders.For(parent, 30, 333));
        Import(McdfProcessFolders.For(parent, 40, 444));
        foreach (var name in new[] { "notes", "12-abc", "-5-6", "9-10-11" })
            Import(new McdfFolders(Path.Combine(parent, name, McdfFolders.LeafName)));
        Same(0, McdfProcessFolders.ClearLeft(parent, own, Running).Count, "nothing in the way");
        Same("-5-6|12-abc|20-222|9-10-11|notes", string.Join('|', Directory.GetDirectories(parent).Select(Path.GetFileName).Order(StringComparer.Ordinal)),
            "gone: this process's, and those whose process ended; a folder named otherwise stays");
        Check(File.Exists(Path.Combine(other, "00000.tmp")), "another client's files stay");

        Import(own);
        Check(McdfProcessFolders.Clear(own) == null && McdfProcessFolders.Clear(own) == null && !Directory.Exists(Path.Combine(parent, "10-111")), "an unload takes its own, also twice");
        Import(own);
        var beside = Path.Combine(parent, "10-111", "keep.bin");
        File.WriteAllBytes(beside, [1]);
        Check(McdfProcessFolders.Clear(own) != null && !Directory.Exists(own.Root) && File.Exists(beside), "a file beside the MCDF folder isn't deleted with it");

        using var self = System.Diagnostics.Process.GetCurrentProcess();
        var started = self.StartTime.ToFileTimeUtc();
        Check(McdfProcessFolders.Running(self.Id, started) && !McdfProcessFolders.Running(self.Id, started + 1) && !McdfProcessFolders.Running(-1, started),
            "a process runs while both its id and start time match");
        Same(McdfProcessFolders.For(parent, self.Id, started).Root, McdfProcessFolders.Own(parent).Root, "this process's own");
        Same(Path.Combine(Path.GetTempPath(), "Plappy"), McdfProcessFolders.Parent, "in the temp folder");
    });
}
