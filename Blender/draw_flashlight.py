# Hand-placed pixel-art diving flashlight, at the diver's pixel size (40 px per unit).
# Writes Assets/Resources/Flashlight/flashlight.png (lens on the right) and a 10x preview.
# Run with plain Python (no Blender needed): python Blender/draw_flashlight.py
import zlib, struct, os
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ROWS = [
    ".......KKKKKKK........",
    "......KhhhhhhhK.......",
    "......KhK...KhK.......",
    "..KKKKKYKKKKKYKKKKK...",
    ".KDdKLLLLLLLLLLLKbgKK.",
    ".KDdKYYYYYYYYYYYKbbKcK",
    ".KDdKYYYYYYYYYYYKbbKCK",
    ".KDdKYYKKKKKYYYYKbbKCK",
    ".KDdKYYYYYYYYYYYKbbKcK",
    ".KDdKyyyyyyyyyyyKbbKcK",
    ".KDdKyyyyyyyyyyyKbgKK.",
    "..KKKKKKKKKKKKKKKKKK..",
]
PAL = {
    'K': (20, 22, 30), 'h': (52, 55, 64), 'D': (98, 104, 115), 'd': (62, 66, 76),
    'Y': (250, 192, 40), 'y': (204, 132, 22), 'L': (255, 234, 140),
    'b': (38, 40, 48), 'g': (100, 106, 120), 'c': (90, 240, 255), 'C': (220, 255, 255),
}
assert all(len(r) == len(ROWS[0]) for r in ROWS), [len(r) for r in ROWS]

def png(path, rows, scale):
    w, h = len(rows[0]) * scale, len(rows) * scale
    raw = b""
    for r in rows:
        line = b"".join(bytes(PAL[c] + (255,)) if c in PAL else b"\0\0\0\0" for c in r for _ in range(scale))
        raw += (b"\0" + line) * scale
    def chunk(t, d): return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    data = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)) \
        + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")
    open(path, "wb").write(data)

png(os.path.join(ROOT, "Assets", "Resources", "Flashlight", "flashlight.png"), ROWS, 1)
png(os.path.join(ROOT, "Blender", "previews", "flashlight.png"), ROWS, 10)
print(len(ROWS[0]), len(ROWS))
