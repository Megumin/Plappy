"""Writes Plappy/Resources/silent.scd, the sound "Mute the animation's sounds" puts in place of a mod's own.

    python make_silent_scd.py

Every byte is written here, nothing is copied from a game or mod file. The layout follows VFXEditor's ScdFormat, and the parts and their values
are those of the game's own short one-shots (such as sound/battle/etc/se_bt_etc_bedin_man_jump.scd): a point source, a track that waits for the
audio and lets go, and mono MS-ADPCM. The audio is a tenth of a second of zeros.
"""
import math
import pathlib
import struct

OUT = pathlib.Path(__file__).resolve().parent.parent / "Plappy" / "Resources" / "silent.scd"

# A timeline picks one of a file's sounds by number, and mods use up to 14, so there are 16, all silent.
SOUNDS = 16
RATE = 44100
# As in every MS-ADPCM sound of the game: 128 samples in a block of 70 bytes.
BLOCK_SAMPLES, BLOCK_BYTES, BLOCKS = 128, 70, 35
MILLISECONDS = math.ceil(BLOCKS * BLOCK_SAMPLES * 1000 / RATE)


def pad(data: bytes) -> bytes:
    return data + bytes(-len(data) % 16)


def layout() -> bytes:
    """Where a sound comes from: a point on the actor."""
    return struct.pack(
        "<HBBBBhiBBh4f" "4f2f2f4f4f2ffBBHfhhf4x",
        0x80, 3, 1, 4, 0, 0, 0, 0, 0, 0,  # size, point, version, first inactive, group, id, bank, flags, reverb, AB group
        1, 1, 1, 1,  # volume
        0, 0, 0, 1,  # position
        10, 40, 10, 0,  # range, height
        1, 1, 1, 1,  # range volume, volume, pitch, reverb
        0, 0, 0, 0,  # Doppler, center, interior, direction
        0, 0, 0,  # near fade, far delay
        0, 0, 0, 0,  # environment, flags, reserved, lower limit
        2000, 2000, 0)  # fade in and out, convergence


def sound() -> bytes:
    """What a timeline plays: track 0 with audio 0."""
    head = struct.pack("<BBBBifhBb", 1, 2, 99, 1, 0x2000, 1, 0, 0, -1)  # tracks, bus, priority, normal, has a play length, volume, number, user, history
    length = struct.pack("<BBHiif", 0, 0, 0x10, MILLISECONDS, 0x200, 0)
    return pad(head + length + struct.pack("<hh", 0, 0))


def track() -> bytes:
    commands = [
        (0x2F, struct.pack("<H", 0x0B)),  # version
        (0x05, struct.pack("<i", 0)),  # release rate
        (0x1D, struct.pack("<i", 3)), (0x1D, struct.pack("<i", 2)), (0x1D, struct.pack("<i", 1)),  # modulation off
        (0x01, struct.pack("<fi", 1, 0)),  # volume
        (0x02, struct.pack("<fi", 1, 0)),  # pitch
        (0x06, struct.pack("<fi", 0, 0)),  # panning
        (0x21, struct.pack("<fi", 0, 0)),  # front to rear panning
        (0x3F, struct.pack("<BBHh", 0, 0, 6, 0)),  # volume by channel: none
        (0x07, b""),  # key on
        (0x03, struct.pack("<i", MILLISECONDS)),  # wait
        (0x0C, b""),  # key off
        (0x00, b""),  # end
    ]
    return pad(b"".join(struct.pack("<H", kind) + data for kind, data in commands))


def attribute() -> bytes:
    """No conditions on what else plays: 0x40 is none."""
    return pad(struct.pack("<B27x", 2) + struct.pack("<BB22x", 0x40, 0x40) * 4)


def audio() -> bytes:
    # Predictor 0, the smallest step, two samples and 126 half bytes of zero: that decodes to nothing but zeros.
    data = (struct.pack("<BHhh", 0, 16, 0, 0) + bytes(BLOCK_BYTES - 7)) * BLOCKS
    coefficients = [(256, 0), (512, -256), (0, 0), (192, 64), (240, 0), (460, -208), (392, -232)]
    wave = struct.pack("<HHiiHHHHH", 2, 1, RATE, RATE * BLOCK_BYTES // BLOCK_SAMPLES, BLOCK_BYTES, 4, 32, BLOCK_SAMPLES, len(coefficients))
    wave += b"".join(struct.pack("<hh", *pair) for pair in coefficients)
    head = struct.pack("<iiiiiiii", len(data), 1, RATE, 0x0C, 0, 0, len(wave), 0x01000000)  # length, channels, rate, MS-ADPCM, no loop, format size, flags
    return pad(head + wave + data)


def build() -> bytes:
    # The tables, then the parts they point at, in the game's order.
    at = 0x50
    tables = {}
    for name, count in (("sounds", SOUNDS), ("tracks", 1), ("audio", 1), ("layouts", SOUNDS), ("attributes", 1)):
        tables[name] = at
        at += len(pad(bytes(4 * count)))
    offsets, parts = {}, b""
    for name, part, count in (("layouts", layout(), SOUNDS), ("sounds", sound(), SOUNDS), ("tracks", track(), 1), ("attributes", attribute(), 1), ("audio", audio(), 1)):
        offsets[name] = [at + len(parts) + i * len(part) for i in range(count)]
        parts += part * count
    size = at + len(parts)
    header = struct.pack("<8siBBHi28x", b"SEDBSSCF", 3, 0, 4, 0x30, size)
    header += struct.pack("<HHHHiiiiii", SOUNDS, 1, 1, 0, tables["tracks"], tables["audio"], tables["layouts"], 0, tables["attributes"], 0)
    body = b"".join(pad(struct.pack(f"<{len(offsets[name])}i", *offsets[name])) for name in tables)
    return header + body + parts


if __name__ == "__main__":
    OUT.parent.mkdir(exist_ok=True)
    OUT.write_bytes(build())
    print(f"{OUT}: {OUT.stat().st_size} bytes")
