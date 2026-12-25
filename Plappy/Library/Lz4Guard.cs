namespace Plappy.Library;

/// <summary>
/// Stands between a file and K4os's legacy <c>LZ4Stream</c>, which makes room for whatever length a block names before it reads any of it: eight
/// bytes could take 2 GB. Everything passes through as it is, and a length over <see cref="MaxBlock"/> is refused as it is read. The stream is
/// blocks to its end, each three numbers of seven bits a byte, lowest first: its flags, its length unpacked, and only when it is packed (the
/// first flag) its length in the file; then its bytes. No game access: the offline tests compile this file.
/// </summary>
internal sealed class Lz4Guard(Stream inner) : Stream
{
    /// <summary>Mare and Brio write blocks of 1 MB.</summary>
    public const int MaxBlock = 16 * 1024 * 1024;

    private const int Packed = 1;
    // Five bytes hold any length; the decoder reads up to ten and drops what is over 32 bits.
    private const int MaxBits = 35;

    private enum Part
    {
        Flags,
        Length,
        PackedLength,
        Bytes,
    }

    private Part part;
    private bool packed;
    private ulong number;
    private int bits;
    private int left;

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        var read = inner.Read(buffer);
        for (var at = 0; at < read;)
        {
            if (part != Part.Bytes)
            {
                Take(buffer[at++]);
                continue;
            }
            var passed = Math.Min(left, read - at);
            at += passed;
            left -= passed;
            if (left == 0)
                part = Part.Flags;
        }
        return read;
    }

    /// <summary>One byte of a number, and what its last one makes of it.</summary>
    private void Take(byte value)
    {
        number |= (ulong)(value & 0x7F) << bits;
        bits += 7;
        if (number > MaxBlock || bits > MaxBits)
            throw new InvalidDataException($"A block of it is larger than {MaxBlock >> 20} MB.");
        if ((value & 0x80) != 0)
            return;
        var whole = (int)number;
        (number, bits) = (0, 0);
        switch (part)
        {
            case Part.Flags:
                (packed, part) = ((whole & Packed) != 0, Part.Length);
                break;
            case Part.Length when packed:
                part = Part.PackedLength;
                break;
            default:
                (left, part) = (whole, Part.Bytes);
                break;
        }
    }

    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            inner.Dispose();
        base.Dispose(disposing);
    }
}
