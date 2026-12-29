// Moving a clip to another timeline adapted from Universal Mod Converter, whose file layouts follow VFXEditor (GPL-3.0).
// See THIRD-PARTY-NOTICES.md.
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Plappy.Library;

/// <summary>
/// Has a PAP play in place of another: the game looks a clip up by its name, so the clip gets the other one's, both in the file's list and in the
/// timeline that comes with it. Everything else stays byte for byte. No game access: the offline tests compile this file.
/// </summary>
internal static partial class ClipMove
{
    private const int HeaderSize = 26, EntrySize = 40, NameSize = 32;

    // The third letter tells what a clip moves: m is the whole body, p and a are laid over another.
    [GeneratedRegex("^cb[a-z]m_[a-z0-9_]+$")]
    private static partial Regex WholeBody();

    /// <summary>The name of the first clip of a PAP that moves the whole body: the one its emote plays. Null when it has none.</summary>
    public static string? Name(byte[] pap) => Names(pap).Find(name => WholeBody().IsMatch(name));

    /// <summary>
    /// A timing hint for the scan only. In single-clip hk_2014 tagfiles the animation node starts with a field mask, the compression
    /// type and the duration in seconds. Recognise only the layouts we know, within the first 4 KiB. Zero means unknown.
    /// </summary>
    public static ClipTiming Timing(ReadOnlySpan<byte> prefix, long length, Stream? file = null)
    {
        if (prefix.Length < HeaderSize || length > Sync.PairPacket.MaxFile || !prefix.StartsWith("pap "u8) || BinaryPrimitives.ReadInt32LittleEndian(prefix[4..]) != 0x00020001 ||
            BinaryPrimitives.ReadInt16LittleEndian(prefix[8..]) != 1)
            return default;
        var info = BinaryPrimitives.ReadInt32LittleEndian(prefix[14..]);
        var start = BinaryPrimitives.ReadInt32LittleEndian(prefix[18..]);
        var end = BinaryPrimitives.ReadInt32LittleEndian(prefix[22..]);
        if (info < HeaderSize || (long)info + EntrySize > start || start >= end || end > length || start >= Math.Min(prefix.Length, 4096) ||
            !prefix[info..].StartsWith("cb"u8) || !prefix[(info + 3)..].StartsWith("m_"u8))
            return default;
        var tag = prefix[start..Math.Min(end, Math.Min(prefix.Length, 4096))];
        ReadOnlySpan<byte> header = [0x1e, 0x0d, 0xb0, 0xca, 0xce, 0xfa, 0x11, 0xd0, 2, 10, 28];
        if (!tag.StartsWith(header) || !tag[header.Length..].StartsWith("hk_2014."u8))
            return default;
        // Remembered object, class 36, first mask byte. Other class tables or masks need the full Havok reader.
        ReadOnlySpan<byte> node = [0x08, 0x48, 0x8e];
        var at = tag.IndexOf(node);
        if (at < 0 || at > tag.Length - 10)
            return default;
        var seconds = tag[(at + 3)..] switch
        {
            [0, 2, ..] when tag[..at].IndexOf("hkaInterleavedUncompressedAnimation"u8) >= 0 => at + 5,
            [0, 8, ..] when tag[..at].IndexOf("hkaQuantizedAnimation"u8) >= 0 => at + 5,
            [0xdf, 0, 10, ..] when tag[..at].IndexOf("hkaPredictiveCompressedAnimation"u8) >= 0 => at + 6,
            [0xff, 4, 6, ..] when tag[..at].IndexOf("hkaSplineCompressedAnimation"u8) >= 0 => at + 6,
            _ => 0,
        };
        if (seconds == 0)
            return default;
        var value = BinaryPrimitives.ReadSingleLittleEndian(tag[seconds..]);
        var model = BinaryPrimitives.ReadUInt16LittleEndian(prefix[10..]);
        if (value is not (>= .01f and < 10000) || Race.Of(model) == null)
            return default;
        // Moving the timeline can leave a zero byte after the tagfile's end node. A padded copy is still the same motion.
        // Older caches have the original hash. Only read the body again when it actually ends with that padding.
        var timing = new ClipTiming(value, model);
        if (end > prefix.Length && file != null)
        {
            file.Position = end - 2;
            if (file.ReadByte() != 0x0e || file.ReadByte() != 0)
                return timing;
            file.Position = start;
            var bytes = new byte[end - start - 1];
            file.ReadExactly(bytes);
            return timing with { Unpadded = Convert.ToHexString(SHA1.HashData(bytes)) };
        }
        return end <= prefix.Length && prefix[end - 2] == 0x0e && prefix[end - 1] == 0
            ? timing with { Unpadded = Convert.ToHexString(SHA1.HashData(prefix[start..(end - 1)])) } : timing;
    }

    /// <summary>
    /// <paramref name="pap"/> with its clip called <paramref name="name"/>; null when it has none that moves the whole body. A damaged file throws
    /// <see cref="InvalidDataException"/>.
    /// </summary>
    public static byte[]? To(byte[] pap, string name)
    {
        if (!WholeBody().IsMatch(name) || name.Length >= NameSize)
            throw new InvalidDataException("That isn't a clip's name.");
        var names = Names(pap);
        var index = names.FindIndex(clip => WholeBody().IsMatch(clip));
        if (index < 0)
            return null;
        var from = names[index];
        if (from == name)
            return pap;
        if (names.Contains(name))
            throw new InvalidDataException("The animation file has a clip of that name already.");
        var timelines = Int(pap, 22);
        var moved = new MemoryStream();
        moved.Write(pap, 0, timelines);
        var entry = moved.GetBuffer().AsSpan(Int(pap, 14) + index * EntrySize, NameSize);
        entry.Clear();
        Encoding.ASCII.GetBytes(name, entry);
        // One timeline per clip, each starting on a multiple of four from the first.
        var at = timelines;
        for (var i = 0; i < names.Count; i++)
        {
            var length = at <= pap.Length - 12 && pap.AsSpan(at, 4).SequenceEqual("TMLB"u8) ? Int(pap, at + 4) : 0;
            if (length < 12 || length > pap.Length - at)
                throw new InvalidDataException("The animation file's timeline is damaged.");
            moved.Write(Renamed(pap[at..(at + length)], from, name));
            at += length;
            if (i + 1 == names.Count)
                break;
            at += (timelines - at) & 3;
            moved.Write(new byte[(int)((timelines - moved.Length) & 3)]);
        }
        return moved.ToArray();
    }

    /// <summary>
    /// A timeline that plays <paramref name="to"/> wherever it played <paramref name="from"/>. A name that fits goes over the old one, a longer
    /// one at the end: what an entry points at is counted from the entry, so no other one moves.
    /// </summary>
    private static byte[] Renamed(byte[] timeline, string from, string to)
    {
        var bytes = new List<byte>(timeline);
        var entries = Int(timeline, 8);
        var at = 12;
        for (var i = 0; i < entries; i++)
        {
            var size = at <= timeline.Length - 8 ? Int(timeline, at + 4) : 0;
            if (size < 8 || size > timeline.Length - at)
                throw new InvalidDataException("The animation file's timeline is damaged.");
            // C009 plays a body clip, C010 any.
            var field = timeline.AsSpan(at, 4).SequenceEqual("C009"u8) ? 20 : timeline.AsSpan(at, 4).SequenceEqual("C010"u8) ? 32 : -1;
            if (field >= 0 && field <= size - 4 && Int(timeline, at + field) is not 0 and var away)
            {
                var text = (long)at + 8 + away;
                if (text < 12 || text >= timeline.Length)
                    throw new InvalidDataException("The animation file's timeline is damaged.");
                if (Text(timeline.AsSpan((int)text)) == from)
                {
                    var written = Encoding.ASCII.GetBytes(to + '\0');
                    if (to.Length <= from.Length)
                        for (var c = 0; c < written.Length; c++)
                            bytes[(int)text + c] = written[c];
                    else
                    {
                        Set(bytes, at + field, bytes.Count - at - 8);
                        bytes.AddRange(written);
                    }
                }
            }
            at += size;
        }
        Set(bytes, 4, bytes.Count);
        return [.. bytes];
    }

    private static List<string> Names(byte[] pap)
    {
        if (pap.Length < HeaderSize || !pap.AsSpan(0, 4).SequenceEqual("pap "u8) || Int(pap, 4) != 0x00020001)
            throw new InvalidDataException("This isn't an animation file.");
        var count = BinaryPrimitives.ReadInt16LittleEndian(pap.AsSpan(8));
        var (info, havok, timelines) = (Int(pap, 14), Int(pap, 18), Int(pap, 22));
        if (count is < 1 or > 4096 || info < HeaderSize || (long)info + count * EntrySize > havok || havok > timelines || timelines > pap.Length)
            throw new InvalidDataException("The animation file is damaged.");
        return [.. Enumerable.Range(0, count).Select(i => Text(pap.AsSpan(info + i * EntrySize, NameSize)))];
    }

    private static string Text(ReadOnlySpan<byte> bytes) =>
        bytes.IndexOf((byte)0) is >= 0 and var end ? Encoding.UTF8.GetString(bytes[..end]) : throw new InvalidDataException("A name in the animation file has no end.");

    private static int Int(byte[] bytes, int at) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at));

    private static void Set(List<byte> bytes, int at, int value)
    {
        for (var i = 0; i < 4; i++)
            bytes[at + i] = (byte)(value >> (8 * i));
    }
}
