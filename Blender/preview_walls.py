# Preview of the Level 1 cave walls as the game stacks them: a 1920 x 1080 screen (camera size 5),
# every wall pixel 2 screen pixels, left pieces flush with the left edge, mirrored ones on the right.
import bpy, numpy as np

BASE = r"C:\Users\USER\Desktop\GameStudio3-main\Assets\Resources\CaveShaft\\"
OUT = r"C:\Users\USER\Desktop\GameStudio3-main\Blender\previews\level1_cave_walls.png"
W, H, S = 1920, 1080, 2
TUCK = 0
OVERLAP = 12 * S


def load(p):
    img = bpy.data.images.load(p, check_existing=False)
    w, h = img.size
    a = np.array(img.pixels[:]).reshape(h, w, 4)[::-1]
    bpy.data.images.remove(img)
    return np.repeat(np.repeat(a, S, 0), S, 1)


pieces = [load(BASE + "cave_wall_left.png"), load(BASE + "cave_wall_right.png")]
scr = np.zeros((H, W, 4), np.float32)
scr[...] = [0.05, 0.22, 0.36, 1]
for y in range(H):
    scr[y, :, :3] *= 1 - 0.35 * y / H


def blit(p, x0, ytop, flip):
    if flip:
        p = p[:, ::-1]
    h, w, _ = p.shape
    for yy in range(max(0, ytop), min(H, ytop + h)):
        xs0, xs1 = max(0, x0), min(W, x0 + w)
        seg = p[yy - ytop, xs0 - x0:xs1 - x0]
        a = seg[:, 3:4]
        scr[yy, xs0:xs1, :3] = scr[yy, xs0:xs1, :3] * (1 - a) + seg[:, :3] * a


for side, start in ((0, -700), (1, -300)):
    y, i = start, side
    while y < H:
        p = pieces[i % 2]
        x = -TUCK if side == 0 else W + TUCK - p.shape[1]
        blit(p, x, y, side == 1)
        y += p.shape[0] - OVERLAP
        i += 1

img = bpy.data.images.new("_prev", W, H, alpha=True)
img.pixels.foreach_set(np.ascontiguousarray(scr[::-1]).ravel())
img.filepath_raw = OUT
img.file_format = "PNG"
img.save()
bpy.data.images.remove(img)
