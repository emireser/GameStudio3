# Builds rocky, mossy cave-wall formations in Blender and renders them as pixel-art sprites into
# Assets/Resources/CaveWalls/*.png (same look and scale as Resources/ReefWalls, a bit darker for depth).
# Run inside Blender: exec(open(r"...\Blender\make_cave.py").read())
import bpy, math, random, os
import numpy as np

ROOT = r"C:\Users\USER\Desktop\GameStudio3-main"
exec(open(os.path.join(ROOT, "Blender", "pixlib.py")).read())
TMP = os.path.join(ROOT, "Blender", "_render_tmp.png")
PPU = 66          # Pixels per Blender unit (3x the first version: sharp detail)
SCALE = 1         # Saved 1:1, no blocky upscaling


def mats():
    return {
        "rock": toon_mat("Cave_Rock", (0.27, 0.28, 0.4)),
        "rock2": toon_mat("Cave_RockDark", (0.2, 0.21, 0.31)),
        "moss": toon_mat("Cave_Moss", (0.44, 0.72, 0.22)),
        "moss2": toon_mat("Cave_MossDark", (0.24, 0.48, 0.2)),
        "glow": toon_mat("Cave_Glow", (0.45, 1.0, 0.9), emit=1.0),
        "stem": toon_mat("Cave_Stem", (0.75, 0.78, 0.7)),
    }


def mossy_rock(M, name, loc, size, seed, dark=False, thr=0.5, rough=0.35, subdiv=3, tex=0.9):
    o = rock(name, loc, size, seed, rough=rough, subdiv=subdiv, tex_scale=tex)
    paint_top(o, M["rock2" if dark else "rock"], M["moss"], threshold=thr)
    return o


def strand(M, x, y, z_top, length, r=0.07, seed=0):
    """Hanging moss: a tapered, slightly kinked strand."""
    random.seed(seed)
    cd = bpy.data.curves.new("Strand", "CURVE")
    cd.dimensions = "3D"
    sp = cd.splines.new("POLY")
    n = 4
    sp.points.add(n - 1)
    for i, p in enumerate(sp.points):
        t = i / (n - 1)
        p.co = (x + random.uniform(-0.08, 0.08) * t, y, z_top - length * t, 1)
        p.radius = 1.0 - 0.75 * t
    cd.bevel_depth = r
    cd.materials.append(M["moss2"])
    o = bpy.data.objects.new("Strand", cd)
    bpy.context.scene.collection.objects.link(o)
    return o


def mushroom(M, x, y, z, s=1.0):
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.04 * s, depth=0.22 * s, location=(x, y, z + 0.11 * s))
    assign(bpy.context.active_object, M["stem"])
    bpy.ops.mesh.primitive_uv_sphere_add(segments=10, ring_count=6, radius=0.13 * s, location=(x, y, z + 0.24 * s))
    cap = bpy.context.active_object
    cap.scale.z = 0.55
    assign(cap, M["glow"])


def tuft(M, x, y, z, s=0.25, seed=0):
    o = rock("Tuft", (x, y, z), (s * 1.3, s, s * 0.55), seed, rough=0.12, subdiv=2)
    assign(o, M["moss"])


# ------------------------------------------------------------------ formations
def cave_column(M):
    random.seed(11)
    z = 0.0
    for i, (w, h) in enumerate([(0.95, 0.75), (0.8, 0.65), (0.72, 0.7), (0.6, 0.6), (0.5, 0.5)]):
        x = random.uniform(-0.15, 0.15)
        mossy_rock(M, f"C{i}", (x, 0, z + h * 0.8), (w, 0.7, h), 100 + i, dark=i % 2 == 1)
        z += h * 1.45
    for i, (x, zt, L) in enumerate([(-0.55, 2.1, 0.9), (0.45, 1.3, 0.7), (0.3, 3.0, 0.8), (-0.35, 3.6, 0.55)]):
        strand(M, x, -0.6, zt, L, seed=i)
    tuft(M, 0.1, -0.1, z + 0.05, 0.3, 5)


def cave_ledge(M):
    # Overhang: a wide shelf resting on a narrower base, moss on top dripping over the lip
    mossy_rock(M, "Base1", (-0.35, 0.1, 0.55), (0.75, 0.7, 0.65), 21, dark=True)
    mossy_rock(M, "Base2", (0.25, 0.15, 0.35), (0.55, 0.6, 0.45), 22)
    mossy_rock(M, "Shelf", (0.1, 0, 1.55), (1.7, 0.75, 0.48), 23, thr=0.35, rough=0.28)
    mossy_rock(M, "Cap", (-0.6, 0, 2.05), (0.6, 0.55, 0.4), 24, thr=0.4)
    for i, x in enumerate([-1.3, -0.95, -0.2, 0.5, 0.95, 1.45]):
        strand(M, x, -0.55, 1.35, random.uniform(0.45, 1.0), seed=30 + i)
    mushroom(M, 0.55, -0.3, 1.85, 1.0)
    mushroom(M, 0.8, -0.25, 1.82, 0.75)


def cave_crag(M):
    # Jagged, angular rocks: low-detail, strongly displaced
    random.seed(41)
    specs = [((0.0, 0, 0.9), (0.7, 0.6, 1.3)), ((0.55, 0.1, 0.5), (0.55, 0.5, 0.7)), ((-0.45, 0.1, 0.4), (0.5, 0.5, 0.55)),
             ((0.15, 0, 2.2), (0.45, 0.45, 0.8))]
    for i, (loc, size) in enumerate(specs):
        mossy_rock(M, f"G{i}", loc, size, 40 + i, dark=i == 1, rough=0.55, subdiv=1, tex=0.6, thr=0.6)
    strand(M, 0.55, -0.6, 1.6, 0.6, seed=44)
    tuft(M, -0.45, -0.1, 0.9, 0.22, 46)


def cave_boulders(M):
    random.seed(51)
    specs = [((-0.8, 0, 0.5), 0.6), ((0.0, 0.1, 0.6), 0.75), ((0.85, 0, 0.45), 0.55), ((-0.35, 0, 1.3), 0.5), ((0.45, 0, 1.35), 0.48),
             ((0.05, 0, 1.95), 0.38)]
    for i, (loc, r) in enumerate(specs):
        mossy_rock(M, f"B{i}", loc, (r * 1.1, r, r * 0.9), 50 + i, dark=i in (1, 4), rough=0.2, thr=0.55)
    mushroom(M, -0.95, -0.35, 0.95, 0.9)
    mushroom(M, -0.75, -0.4, 0.92, 0.6)
    mushroom(M, 0.75, -0.3, 1.7, 0.7)
    strand(M, 0.9, -0.5, 0.75, 0.35, seed=55)


def cave_wall(M):
    # Tall mossy slab with a curtain of hanging moss
    mossy_rock(M, "Slab", (0, 0.2, 1.7), (0.75, 0.55, 1.8), 61, rough=0.3, thr=0.3)
    mossy_rock(M, "Foot", (0.2, 0, 0.35), (0.65, 0.6, 0.45), 62, dark=True)
    mossy_rock(M, "Top", (-0.15, 0, 3.4), (0.55, 0.5, 0.4), 63, thr=0.35)
    for i in range(7):
        x = -0.6 + i * 0.2
        strand(M, x, -0.55, 3.2 - abs(i - 3) * 0.12, random.uniform(0.7, 1.6), r=0.06, seed=70 + i)
    mushroom(M, 0.45, -0.35, 0.7, 0.8)


PIECES = {"cave_column": cave_column, "cave_ledge": cave_ledge, "cave_crag": cave_crag,
          "cave_boulders": cave_boulders, "cave_wall": cave_wall}


def scene_bounds():
    deps = bpy.context.evaluated_depsgraph_get()
    xs, zs = [], []
    for o in bpy.context.scene.objects:
        if o.type not in ("MESH", "CURVE"):
            continue
        ev = o.evaluated_get(deps)
        me = ev.to_mesh()
        for v in me.vertices:
            w = ev.matrix_world @ v.co
            xs.append(w.x)
            zs.append(w.z)
        ev.to_mesh_clear()
    return min(xs), max(xs), min(zs), max(zs)


def make(name):
    reset_scene()
    random.seed(hash(name) & 0xFFFF)
    M = mats()
    PIECES[name](M)
    x0, x1, z0, z1 = scene_bounds()
    w, h = (x1 - x0) * 1.1, (z1 - z0) * 1.1
    pw, ph = math.ceil(w * PPU), math.ceil(h * PPU)
    block = 4
    cam = setup_render(pw * block, ph * block, max(w, h), sun_rot=(math.radians(40), math.radians(-40), 0))
    cam.location.x, cam.location.z = (x0 + x1) / 2, (z0 + z1) / 2
    low = downsample(render_array(TMP), block)
    low = outline(outline(quantize([low], k=22)[0]))
    path = os.path.join(ROOT, "Assets", "Resources", "CaveWalls", name + ".png")
    size = save_png(low, path, SCALE, bbox([low]))
    save_png(low, os.path.join(ROOT, "Blender", "previews", name + ".png"), 2, bbox([low]))
    return size
