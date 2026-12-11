# Cuts the team's cave image (magara duvarı.png) into a left and a right wall piece for Level 1.
# Each piece keeps only the rock column that touches its own screen edge (plus the ledges growing out of it);
# the other wall's ledges and the dark back wall in the middle are dropped. Both pieces are saved with the
# outer edge on the LEFT (the right piece is mirrored), so the game flips them for the right side.
# Run inside Blender: exec(open(r"...\Blender\make_shaft.py").read())
import bpy, numpy as np, os
from collections import deque

SRC = r"C:\Users\USER\Desktop\game studio 3 assets - final , bunlar kullanılmalı\magara duvarı.png"
OUT = r"C:\Users\USER\Desktop\GameStudio3-main\Assets\Resources\CaveShaft"
F = 3            # Downscale factor: keeps the art pixels close to the diver's pixel size in game
REGION = 0.58    # A piece may reach at most this far across the picture
LUM = 0.33       # Brighter = front rock
OUTER_PERCENTILE = 40  # How far the outer side is cut away: the column reaches the edge in this share of rows


def load():
    img = bpy.data.images.load(SRC, check_existing=False)
    w, h = img.size
    a = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1]   # top row first
    bpy.data.images.remove(img)
    h3, w3 = h // F, w // F
    b = a[:h3 * F, :w3 * F].reshape(h3, F, w3, F, 4)
    al = b[..., 3]
    rgb = (b[..., :3] * al[..., None]).sum((1, 3)) / np.maximum(al.sum((1, 3)), 1e-6)[..., None]
    small = np.dstack([rgb, (al.mean((1, 3)) > 0.5).astype(np.float32)]).astype(np.float32)
    return small


def piece(small):
    H, W, _ = small.shape
    op = small[..., 3] > 0.5
    light = op & ((small[..., :3] @ np.array([0.3, 0.59, 0.11])) > LUM)
    region = np.zeros_like(op)
    region[:, :int(W * REGION)] = True
    near = light.copy()                      # Dark outline pixels close to front rock may join pieces (ledges)
    for _ in range(3):
        p = np.pad(near, 1)
        near |= p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]
    allow = op & near & region
    kept = np.zeros_like(op)
    q = deque()
    for y in range(H):                       # Seed: the first rock pixel of every row near the edge
        row = np.where(light[y, :int(W * 0.3)])[0]
        if len(row):
            kept[y, row[0]] = True
            q.append((y, row[0]))
    while q:
        y, x = q.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < H and 0 <= nx < W and allow[ny, nx] and not kept[ny, nx]:
                kept[ny, nx] = True
                q.append((ny, nx))
    k = kept.copy()
    for _ in range(3):                       # Dark outline / shadow pixels hugging the kept rock
        p = np.pad(k, 1)
        k |= (p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]) & op & region
    for y in range(H):                       # Solid from the edge to the end of the main column
        xs = np.where(kept[y, :int(W * 0.45)])[0]
        if len(xs):
            end = xs[0]
            for x in xs:
                if x - end > 8:
                    break
                end = x
            k[y, :end + 1] |= op[y, :end + 1]
    out = small.copy()
    out[~k, 3] = 0
    # Where the column's outer side is, per row, smoothed (median of nearby rows) so ledges don't count
    first = np.array([np.argmax(kept[y]) if kept[y].any() else -1 for y in range(H)])
    valid = first >= 0
    side = np.zeros(H, int)
    for y in range(H):
        lo, hi = max(0, y - 30), min(H, y + 31)
        win = first[lo:hi][valid[lo:hi]]
        side[y] = int(np.median(win)) if len(win) else 0
    # No fill behind the column: instead the piece is cut on its outer side so the column itself touches the
    # screen edge (in most rows; where the column bends inward a little water shows, like a real cave wall)
    cut = int(np.percentile(side, OUTER_PERCENTILE))
    out = out[:, cut:]
    k = k[:, cut:]
    light = light[:, cut:]
    # Cut the top and bottom at a neck between boulders, so pieces stack without a straight seam through rock
    # (counting everything of the wall: rock, ledges and plants, so the cut runs through as little art as possible)
    rock = k.sum(1).astype(float) + (k & light).sum(1) * 0.5
    top = int(np.argmin(rock[:160]))
    bottom = H - 160 + int(np.argmin(rock[H - 160:]))
    out = out[top:bottom + 1]
    return clean_ends(out)


def clean_ends(out, band=70):
    """A piece's top and bottom would cut straight through boulders and plants. Instead each end is cut along a
    seam: a left-to-right path (seam carving) through the cheapest pixels in the last `band` rows, where empty water
    and the dark outlines between shapes are cheap and the bright insides of boulders are expensive. Everything
    beyond the seam goes, so a piece ends along the outlines of whole boulders rather than a straight line."""
    Hc, Wc, _ = out.shape
    op = out[..., 3] > 0.5
    lum = out[..., :3] @ np.array([0.3, 0.59, 0.11])
    cost = np.where(op, 0.05 + lum ** 2 * 4.0, 0.0)

    def seam(c):
        """Row index per column of the cheapest path through c (rows x cols), moving at most 2 rows per column."""
        h, w = c.shape
        acc = c.copy()
        back = np.zeros((h, w), int)
        for x in range(1, w):
            prev = acc[:, x - 1]
            best = np.full(h, np.inf)
            arg = np.zeros(h, int)
            for d in (-2, -1, 0, 1, 2):
                shifted = np.full(h, np.inf)
                if d >= 0:
                    shifted[d:] = prev[:h - d] if d else prev
                else:
                    shifted[:d] = prev[-d:]
                better = shifted + abs(d) * 0.02 < best
                best[better] = shifted[better] + abs(d) * 0.02
                arg[better] = (np.arange(h) - d)[better]
            acc[:, x] = c[:, x] + best
            back[:, x] = arg
        path = np.zeros(w, int)
        path[-1] = int(np.argmin(acc[:, -1]))
        for x in range(w - 1, 0, -1):
            path[x - 1] = back[path[x], x]
        return path

    top = seam(cost[:band])                    # Rows above this go
    bot = seam(cost[Hc - band:]) + Hc - band   # Rows below this go
    for x in range(Wc):
        out[:top[x], x, 3] = 0
        out[bot[x] + 1:, x, 3] = 0
    rows = np.where((out[..., 3] > 0.5).any(1))[0]
    return out[rows[0]:rows[-1] + 1]


def save(arr, name):
    m = arr[..., 3] > 0.5
    xs = np.where(m.any(0))[0]
    arr = arr[:, :xs[-1] + 1]
    hh, ww, _ = arr.shape
    im = bpy.data.images.new("_shaft", ww, hh, alpha=True)
    im.pixels.foreach_set(np.ascontiguousarray(arr[::-1]).ravel())
    im.filepath_raw = os.path.join(OUT, name)
    im.file_format = "PNG"
    im.save()
    bpy.data.images.remove(im)
    return [ww, hh]


small = load()
RESULT = {
    "left": save(piece(small), "cave_wall_left.png"),
    "right": save(piece(small[:, ::-1].copy()), "cave_wall_right.png"),
}
