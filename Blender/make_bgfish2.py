# Turns the team's fish sheet (source_art/fish_frames.webp: clownfish row on top, pufferfish row below, 3 frames
# each) into true-size pixel-art frames for the Level 1 background fish. The sheet is an enlarged picture of pixel
# art, so each fish's pixel grid is found (pitch + offset, from where the colour edges line up) and every grid cell
# is sampled once: the result is the original pixels, not a blurry downscale. Bubbles are dropped, and the frames
# of a fish are placed on one canvas lined up on the body's centre, so the animation doesn't jitter.
# Run inside Blender: exec(open(r"...\Blender\make_bgfish2.py", encoding="utf-8").read())
import bpy, numpy as np, os
from collections import deque

SRC = r"C:\Users\USER\Desktop\GameStudio3-main\Blender\source_art\fish_frames.webp"
OUT = r"C:\Users\USER\Desktop\GameStudio3-main\Assets\Resources"
ROWS = {"BGClownFish": (69, 350), "BGPufferFish": (447, 684)}
COLS = [(33, 427), (463, 883), (944, 1307)]


def load():
    img = bpy.data.images.load(SRC, check_existing=False)
    w, h = img.size
    a = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1]   # top row first
    bpy.data.images.remove(img)
    return a


def grid(edge_profile, lo=5.4, hi=7.6):
    """Pitch and offset whose grid lines sit on the most colour edges."""
    n = len(edge_profile)
    best = (0, 6.0, 0.0)
    for p in np.arange(lo, hi, 0.01):
        for off in np.arange(0, p, 0.25):
            lines = np.round(np.arange(off, n - 1, p)).astype(int)
            score = edge_profile[lines].sum() / len(lines)
            if score > best[0]:
                best = (score, p, off)
    return best[1], best[2]


def sample(cell):
    h, w, _ = cell.shape
    rgb, al = cell[..., :3], cell[..., 3]
    dx = np.abs(np.diff(rgb, axis=1)).sum(2) * np.minimum(al[:, 1:], al[:, :-1])
    dy = np.abs(np.diff(rgb, axis=0)).sum(2) * np.minimum(al[1:], al[:-1])
    px, ox = grid(dx.sum(0))
    py, oy = grid(dy.sum(1))
    nx, ny = int((w - ox) / px), int((h - oy) / py)
    out = np.zeros((ny, nx, 4), np.float32)
    for j in range(ny):
        for i in range(nx):
            x0, x1 = ox + (i + 0.3) * px, ox + (i + 0.7) * px
            y0, y1 = oy + (j + 0.3) * py, oy + (j + 0.7) * py
            block = cell[int(y0):max(int(y1), int(y0) + 1), int(x0):max(int(x1), int(x0) + 1)].reshape(-1, 4)
            if (block[:, 3] > 0.5).mean() < 0.5:
                continue
            solid = block[block[:, 3] > 0.5]
            out[j, i, :3] = np.median(solid[:, :3], axis=0)
            out[j, i, 3] = 1.0
    return out, (px, py)


def keep_body(a):
    """Drop little separate bits (bubbles): keep components at least 4% of the largest."""
    op = a[..., 3] > 0.5
    lab = np.zeros(op.shape, int)
    sizes = []
    for y, x in zip(*np.where(op)):
        if lab[y, x]:
            continue
        n = len(sizes) + 1
        q = deque([(y, x)])
        lab[y, x] = n
        c = 0
        while q:
            cy, cx = q.popleft()
            c += 1
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    yy, xx = cy + dy, cx + dx
                    if 0 <= yy < op.shape[0] and 0 <= xx < op.shape[1] and op[yy, xx] and not lab[yy, xx]:
                        lab[yy, xx] = n
                        q.append((yy, xx))
        sizes.append(c)
    big = max(sizes)
    for n, c in enumerate(sizes, 1):
        if c < big * 0.04:
            a[lab == n, 3] = 0
    return a


def save(arr, path):
    hh, ww, _ = arr.shape
    im = bpy.data.images.new("_fish", ww, hh, alpha=True)
    im.pixels.foreach_set(np.ascontiguousarray(arr[::-1]).ravel())
    im.filepath_raw = path
    im.file_format = "PNG"
    im.save()
    bpy.data.images.remove(im)


sheet = load()
RESULT = {}
for name, (r0, r1) in ROWS.items():
    frames, pitches = [], []
    for c0, c1 in COLS:
        f, p = sample(sheet[r0 - 4:r1 + 4, c0 - 4:c1 + 4])
        frames.append(keep_body(f))
        pitches.append([round(p[0], 2), round(p[1], 2)])
    # Common canvas, frames lined up on the centre of their opaque pixels
    cents = []
    for f in frames:
        ys, xs = np.where(f[..., 3] > 0.5)
        cents.append((ys.mean(), xs.mean(), ys.min(), ys.max(), xs.min(), xs.max()))
    up = int(max(c[0] - c[2] for c in cents)) + 2
    down = int(max(c[3] - c[0] for c in cents)) + 2
    left = int(max(c[1] - c[4] for c in cents)) + 2
    right = int(max(c[5] - c[1] for c in cents)) + 2
    H, W = up + down + 1, left + right + 1
    os.makedirs(os.path.join(OUT, name), exist_ok=True)
    for i, (f, c) in enumerate(zip(frames, cents)):
        canvas = np.zeros((H, W, 4), np.float32)
        oy, ox = up - int(round(c[0])), left - int(round(c[1]))
        ys, xs = np.where(f[..., 3] > 0.5)
        canvas[ys + oy, xs + ox] = f[ys, xs]
        save(canvas, os.path.join(OUT, name, f"fish_{i}.png"))
    RESULT[name] = {"size": [W, H], "pitch": pitches}
