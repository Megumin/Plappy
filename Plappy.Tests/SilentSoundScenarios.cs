using System.Buffers.Binary;
using System.Text;
using Plappy.Library;
using static Plappy.Tests.Support;

namespace Plappy.Tests;

/// <summary>Which sounds the mute setting takes away, over made-up files with the parts that name them.</summary>
internal static class SilentSoundScenarios
{
    public static void Named()
    {
        Same("sound/noff/plap.scd|sound/moan.scd", Said(Timeline("sound/noff/plap.scd", "Sound/Moan.scd")), "a TMB, as Penumbra keys the paths");
        Same("sound/a.scd|sound/second.scd|sound/c.scd", Said(Pap(["sound/a.scd"], ["sound/second.scd", "sound/c.scd"])), "every timeline of a PAP");
        Same("", Said(Pap([], [])), "a PAP without sounds");
        Same("", Said([]), "an empty file");
        Same("", Said("pap "u8.ToArray()), "a PAP's first bytes only");
    }

    public static void Rule()
    {
        foreach (var muted in (string[])["sound/mittplaps.scd", "sound/vfx/noff/goodkittenva.scd", "vfx/amon/moan.scd", "sounds/plap.scd", "sound/voice/vo_emote/7523005.scd", "sound/battle/enpc/se_enpc_sexybath_a.scd"])
            Check(SilentSound.Mutes(muted), $"{muted} is muted");
        foreach (var left in (string[])["sound/vfx/ability/se_vfx_abi_mch_flamethrowerloop_c.scd", "sound/battle/etc/se_bt_etc_clap.scd", "sound/battle/mon/13113.scd", "music/ffxiv/bgm_system_title.scd", "vfx/amon/glow.avfx", ""])
            Check(!SilentSound.Mutes(left), $"{left} is left alone");
    }

    public static void Damaged()
    {
        var sound = Pap(["sound/a.scd"], ["sound/b.scd"]);
        for (var at = 0; at < sound.Length; at++)
        {
            foreach (var value in (byte[])[0, 0x7F, 0x80, 0xFF])
            {
                var broken = (byte[])sound.Clone();
                broken[at] = value;
                SilentSound.Named(broken);
            }
            SilentSound.Named(sound[..at]);
        }
        Check(true, "a damaged file is no reason to stop");
    }

    public static void Mute()
    {
        const string Clap = "sound/battle/etc/se_bt_etc_clap.scd", Hug = "chara/human/c0101/animation/a0001/bt_common/emote/hug.pap";
        var root = Directory.CreateTempSubdirectory("plappy-tests").FullName;
        try
        {
            string Put(string name, byte[] bytes)
            {
                var path = Path.Combine(root, name);
                File.WriteAllBytes(path, bytes);
                return path;
            }

            var (pap, tmb) = (Put("hug.pap", Pap(["sound/library/plap.scd", Clap], ["sound/shipped.scd"])), Put("extra.tmb", Timeline("sound/from_tmb.scd")));
            var before = File.ReadAllBytes(pap);
            var files = new RoleFiles("emote/hug", new Dictionary<string, string> { ["emote/hug"] = pap }, new Dictionary<string, string>
            {
                ["sound/shipped.scd"] = @"C:\M\shipped.scd", ["sound/vfx/etc/se_own.scd"] = @"C:\M\own.scd", ["vfx/glow.avfx"] = @"C:\M\glow.avfx", ["chara/action/extra.tmb"] = tmb, ["chara/action/gone.tmb"] = @"C:\M\gone.tmb",
            }, "");
            Dictionary<string, string> Wanted() => new(files.Extra) { [Hug] = pap };

            var own = Path.Combine(root, ".plappy");
            SilentSound.Root = () => root;
            var wanted = Wanted();
            SilentSound.On = false;
            Check(SilentSound.Mute(wanted, files) && wanted.Count == 6 && wanted.All(pair => !pair.Value.StartsWith(own)), "nothing changes while it is off");
            var others = Wanted();
            Check(SilentSound.Mute(others, files, true) && others.Any(pair => pair.Value.StartsWith(own)), "someone else's setting mutes too");
            SilentSound.On = true;
            Check(SilentSound.Mute(wanted, files), "written");
            Check(new DirectoryInfo(own).Attributes.HasFlag(FileAttributes.Hidden), "hidden, so Penumbra doesn't take it for a mod");
            var silent = wanted.Where(pair => pair.Value.StartsWith(own)).ToList();
            Same("sound/from_tmb.scd|sound/library/plap.scd|sound/shipped.scd|sound/vfx/etc/se_own.scd", string.Join('|', silent.Select(pair => pair.Key).Order(StringComparer.Ordinal)),
                "the mod's own sounds, one of the game's it replaces too, and those its files name");
            Check(!wanted.ContainsKey(Clap), "the game's clapping stays");
            Check(wanted[Hug] == pap && wanted["vfx/glow.avfx"] == @"C:\M\glow.avfx" && File.ReadAllBytes(pap).AsSpan().SequenceEqual(before), "the clip and the effects stay");
            Check(silent.Select(pair => pair.Value).Distinct().Single() is var file && File.Exists(file) && Path.GetExtension(file) == ".scd", "one silent file");
            var length = new FileInfo(file).Length;
            File.WriteAllBytes(file, new byte[10]);
            Check(SilentSound.Mute(Wanted(), files) && new FileInfo(file).Length == length, "one cut off is written again");
            Check(Directory.GetFiles(own).Length == 1, "nothing left beside it");
            SilentSound.Root = null;
            Check(!SilentSound.Mute(Wanted(), files), "without Penumbra's folder it says it couldn't");
        }
        finally
        {
            (SilentSound.On, SilentSound.Root) = (false, null);
            Directory.Delete(root, true);
        }
    }

    /// <summary>The embedded sound: its parts are where its tables say, and the audio is nothing but zeros.</summary>
    public static void Silence()
    {
        using var stream = typeof(SilentSound).Assembly.GetManifestResourceStream("silent.scd")!;
        var scd = new byte[stream.Length];
        stream.ReadExactly(scd);
        Check(scd.AsSpan(0, 8).SequenceEqual("SEDBSSCF"u8) && Int(scd, 8) == 3 && Int(scd, 16) == scd.Length, "a sound file of its stated size");
        var (sounds, tracks, audios) = (Short(scd, 0x30), Short(scd, 0x32), Short(scd, 0x34));
        Same((16, 1, 1), (sounds, tracks, audios), "sixteen sounds of one silence");
        for (var i = 0; i < sounds; i++)
        {
            var (sound, layout) = (Int(scd, 0x50 + i * 4), Int(scd, Int(scd, 0x40) + i * 4));
            Check(scd[sound] == 1 && scd[sound + 3] == 1 && Int(scd, sound + 32) == 0, $"sound {i} plays track 0 with audio 0");
            Same(0x80, (int)Short(scd, layout), $"sound {i} has its place");
        }
        Same(0x2F, (int)Short(scd, Int(scd, Int(scd, 0x38))), "the track begins with its version");
        var audio = Int(scd, Int(scd, 0x3C));
        var (length, format) = (Int(scd, audio), audio + 32);
        Check(Int(scd, audio + 4) == 1 && Int(scd, audio + 12) == 0x0C && Int(scd, audio + 24) == 50 && Short(scd, format + 12) == 70 && length % 70 == 0, "whole blocks of mono MS-ADPCM");
        var data = scd.AsSpan(format + 50, length);
        var silent = true;
        for (var at = 0; at < length; at += 70)
            // Predictor 0, a step of 16, then two samples and the steps between the rest.
            silent &= data[at] == 0 && Short(data, at + 1) == 16 && !data.Slice(at + 3, 67).ContainsAnyExcept((byte)0);
        Check(silent, "nothing to hear");
    }

    private static string Said(byte[] file) => string.Join('|', SilentSound.Named(file));

    /// <summary>One with a clip, then a sound entry per path.</summary>
    private static byte[] Timeline(params string[] sounds)
    {
        var texts = new List<byte>();
        var entries = new List<byte>();
        var end = 24 + sounds.Length * 32;
        byte[] Entry(string kind, int size, int field, string text)
        {
            var entry = new byte[size];
            Encoding.ASCII.GetBytes(kind, entry);
            BitConverter.GetBytes(size).CopyTo(entry, 4);
            // Counted from eight bytes into the entry to the texts after all of them.
            BitConverter.GetBytes(end + texts.Count - entries.Count - 8).CopyTo(entry, field);
            texts.AddRange(Encoding.ASCII.GetBytes(text + '\0'));
            return entry;
        }

        entries.AddRange(Entry("C009", 24, 20, "cbem_sp04"));
        foreach (var sound in sounds)
            entries.AddRange(Entry("C063", 32, 20, sound));
        return [.. "TMLB"u8, .. BitConverter.GetBytes(12 + end + texts.Count), .. BitConverter.GetBytes(1 + sounds.Length), .. entries, .. texts];
    }

    /// <summary>A PAP with a clip per timeline.</summary>
    private static byte[] Pap(params string[][] timelines)
    {
        var havok = 26 + timelines.Length * 40;
        var first = havok + 7;
        var file = new List<byte>([.. "pap "u8, .. BitConverter.GetBytes(0x00020001), (byte)timelines.Length, 0, 101, 0, 0, 0, .. BitConverter.GetBytes(26), .. BitConverter.GetBytes(havok), .. BitConverter.GetBytes(first)]);
        file.AddRange(new byte[first - file.Count]);
        foreach (var sounds in timelines)
        {
            file.AddRange(new byte[(first - file.Count) & 3]);
            file.AddRange(Timeline(sounds));
        }
        return [.. file];
    }

    private static int Int(ReadOnlySpan<byte> bytes, int at) => BinaryPrimitives.ReadInt32LittleEndian(bytes[at..]);

    private static short Short(ReadOnlySpan<byte> bytes, int at) => BinaryPrimitives.ReadInt16LittleEndian(bytes[at..]);
}
