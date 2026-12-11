# Builds the deep-water background fish in Blender and renders 8-frame pixel-art swim cycles
# into Assets/Resources/BG<Name>/fish_0..7.png (same layout as BGFish / BGBlueFish).
# Run inside Blender: exec(open(r"...\Blender\make_fish.py").read())
import bpy, bmesh, math, os
import numpy as np

ROOT = r"C:\Users\USER\Desktop\GameStudio3-main"
exec(open(os.path.join(ROOT, "Blender", "pixlib.py")).read())
TMP = os.path.join(ROOT, "Blender", "_render_tmp.png")


def body(name, L, H, W, taper=0.55, hump=0.0, belly=0.0, segs=32):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segs, ring_count=16, radius=1.0)
    o = bpy.context.active_object
    o.name = name
    for v in o.data.vertices:
        x, y, z = v.co
        f = 1.0 - taper * max(0.0, -x) ** 1.4
        zz = z * H * f
        if z > 0:
            zz += hump * (1 - x * x) * z
        else:
            zz += belly * (1 - x * x) * z
        v.co = (x * L / 2, y * W * f, zz)
    for p in o.data.polygons:
        p.use_smooth = False
    return o


def fin(name, pts, thick=0.04, loc=(0, 0, 0)):
    """Flat fin in the XZ plane from a 2D outline, origin at loc (its pivot)."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    vs = [bm.verts.new((x, 0, z)) for x, z in pts]
    bm.faces.new(vs)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    o.location = loc
    md = o.modifiers.new("solid", "SOLIDIFY")
    md.thickness = thick
    md.offset = 0
    apply_mods(o)
    return o


def sphere(name, r, loc, mat, segs=12):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segs, ring_count=8, radius=r, location=loc)
    o = bpy.context.active_object
    o.name = name
    assign(o, mat)
    return o


def split_mat(o, mats, key):
    """Give each face a material index from key(face_center_local)."""
    o.data.materials.clear()
    for m in mats:
        o.data.materials.append(m)
    for p in o.data.polygons:
        p.material_index = key(p.center)


def eye(x, z, r, y_front):
    white = toon_mat("EyeWhite", (0.95, 0.95, 0.9), steps=(0.9, 1, 1))
    black = toon_mat("EyeBlack", (0.02, 0.02, 0.04), steps=(1, 1, 1))
    sphere("Eye", r, (x, y_front, z), white)
    sphere("Pupil", r * 0.6, (x + r * 0.15, y_front - r * 0.55, z + r * 0.05), black)


# --------------------------------------------------------------------------------------------
def build_lantern():
    back = toon_mat("LF_Back", (0.13, 0.2, 0.42))
    belly = toon_mat("LF_Belly", (0.62, 0.7, 0.8))
    finm = toon_mat("LF_Fin", (0.25, 0.38, 0.62))
    glow = toon_mat("LF_Glow", (0.35, 1.0, 0.95), emit=1.0)
    b = body("LF_Body", L=2.2, H=0.42, W=0.3, taper=0.6, hump=0.05)
    split_mat(b, [back, belly], lambda c: 1 if c.z < -0.02 + 0.06 * c.x else 0)
    tail = fin("Tail", [(0, 0.08), (-0.55, 0.42), (-0.42, 0.0), (-0.55, -0.42), (0, -0.08)], loc=(-1.02, 0, 0.0))
    assign(tail, finm)
    d = fin("Dorsal", [(0.2, 0.0), (-0.1, 0.3), (-0.45, 0.02)], loc=(0.0, 0, 0.36))
    assign(d, finm)
    a = fin("Anal", [(-0.25, 0.0), (-0.45, -0.22), (-0.7, -0.0)], loc=(0.0, 0, -0.26))
    assign(a, finm)
    pec = fin("Pectoral", [(0, 0), (-0.38, 0.12), (-0.32, -0.12)], loc=(0.45, -0.32, -0.08))
    assign(pec, finm)
    # Photophores: a row of glowing dots along the belly
    for i in range(7):
        x = 0.7 - i * 0.26
        f = 1.0 - 0.6 * max(0.0, -x / 1.1) ** 1.4
        sphere(f"Dot{i}", 0.055, (x, -0.24 * f, -0.3 * f + 0.02), glow, segs=8)
    eye(0.78, 0.06, 0.16, -0.17)
    return {"tail": tail, "pec": pec, "ortho": 3.4, "px": 54}


def build_angler():
    skin = toon_mat("AF_Skin", (0.36, 0.2, 0.32))
    under = toon_mat("AF_Under", (0.52, 0.34, 0.4))
    finm = toon_mat("AF_Fin", (0.28, 0.14, 0.26))
    tooth = toon_mat("AF_Tooth", (0.95, 0.93, 0.85), steps=(0.85, 1, 1))
    mouth = toon_mat("AF_Mouth", (0.08, 0.02, 0.06), steps=(1, 1, 1))
    glow = toon_mat("AF_Glow", (1.0, 0.92, 0.45), emit=1.0)
    stalk = toon_mat("AF_Stalk", (0.45, 0.28, 0.38))
    b = body("AF_Body", L=1.9, H=0.78, W=0.6, taper=0.5, hump=0.1, belly=0.05)
    split_mat(b, [skin, under], lambda c: 1 if c.z < -0.35 else 0)
    # Gaping mouth: dark wedge on the front with teeth along the edge (pushed towards the camera so it shows)
    FRONT = -0.7
    m = fin("Mouth", [(0.08, 0.12), (-0.55, 0.02), (0.02, -0.34)], thick=0.02, loc=(0.92, FRONT, -0.12))
    assign(m, mouth)
    for i in range(4):
        x = 0.96 - i * 0.15
        t = fin(f"ToothU{i}", [(0.04, 0), (-0.04, 0), (0.0, -0.13)], thick=0.02, loc=(x, FRONT - 0.02, 0.0 - i * 0.025))
        assign(t, tooth)
        t = fin(f"ToothL{i}", [(0.04, 0), (-0.04, 0), (0.0, 0.13)], thick=0.02, loc=(x + 0.04, FRONT - 0.02, -0.45 + i * 0.09))
        assign(t, tooth)
    tail = fin("Tail", [(0, 0.15), (-0.45, 0.4), (-0.35, 0.0), (-0.45, -0.4), (0, -0.15)], loc=(-0.88, 0, 0.0))
    assign(tail, finm)
    d = fin("Dorsal", [(0.0, 0.0), (-0.3, 0.2), (-0.5, 0.0)], loc=(-0.2, 0, 0.6))
    assign(d, finm)
    pec = fin("Pectoral", [(0, 0), (-0.35, 0.18), (-0.3, -0.18)], loc=(0.15, -0.62, -0.15))
    assign(pec, finm)
    # Lure: curved stalk from the forehead with a glowing bulb
    cd = bpy.data.curves.new("Lure", "CURVE")
    cd.dimensions = "3D"
    sp = cd.splines.new("POLY")
    pts = [(0.35, 0.68), (0.55, 1.05), (0.8, 1.22), (1.05, 1.2), (1.22, 1.05)]
    sp.points.add(len(pts) - 1)
    for p, (x, z) in zip(sp.points, pts):
        p.co = (x, -0.1, z, 1)
    cd.bevel_depth = 0.065
    cd.materials.append(stalk)
    c = bpy.data.objects.new("Lure", cd)
    bpy.context.scene.collection.objects.link(c)
    sphere("Bulb", 0.14, (1.25, -0.1, 0.93), glow)
    eye(0.5, 0.25, 0.13, -0.7)
    return {"tail": tail, "pec": pec, "ortho": 3.4, "px": 54, "cam_z": 0.22}


def build_gramma():
    purple = toon_mat("GR_Purple", (0.55, 0.22, 0.85))
    yellow = toon_mat("GR_Yellow", (1.0, 0.82, 0.15))
    finp = toon_mat("GR_FinP", (0.45, 0.16, 0.72))
    finy = toon_mat("GR_FinY", (0.95, 0.7, 0.1))
    stripe = toon_mat("GR_Stripe", (0.15, 0.05, 0.25))
    b = body("GR_Body", L=1.9, H=0.6, W=0.32, taper=0.45, hump=0.06)
    split_mat(b, [purple, yellow], lambda c: 1 if c.x < -0.05 + 0.15 * c.z else 0)
    tail = fin("Tail", [(0, 0.14), (-0.5, 0.38), (-0.42, 0.0), (-0.5, -0.38), (0, -0.14)], loc=(-0.86, 0, 0.0))
    assign(tail, finy)
    d = fin("Dorsal", [(0.45, 0.0), (0.2, 0.28), (-0.4, 0.26), (-0.7, 0.0)], loc=(0.0, 0, 0.5))
    split_mat(d, [finp, finy], lambda c: 1 if c.x < -0.1 else 0)
    a = fin("Anal", [(-0.1, 0.0), (-0.4, -0.25), (-0.7, -0.0)], loc=(0.0, 0, -0.45))
    assign(a, finy)
    pec = fin("Pectoral", [(0, 0), (-0.35, 0.14), (-0.3, -0.14)], loc=(0.3, -0.34, -0.12))
    assign(pec, finp)
    # Dark eye stripe
    s = fin("EyeStripe", [(0.0, 0.3), (0.12, 0.3), (0.1, -0.3), (-0.02, -0.3)], thick=0.02, loc=(0.6, -0.27, 0.0))
    assign(s, stripe)
    eye(0.66, 0.1, 0.13, -0.3)
    return {"tail": tail, "pec": pec, "ortho": 3.1, "px": 50}


def render_fish(folder, spec, frames=8, scale=1, palette=20):
    # 3x the old resolution, saved 1:1: same size in game, sharp detail instead of 3x3 blocks
    block = 4
    px = spec["px"] * 3
    aspect = 0.72
    cam = setup_render(px * block, int(px * aspect) * block, spec["ortho"])
    cam.location.x = -0.1
    cam.location.z = spec.get("cam_z", 0.0)
    tail, pec = spec["tail"], spec["pec"]
    lows = []
    for i in range(frames):
        t = i / frames * 2 * math.pi
        tail.rotation_euler = (0, 0, math.radians(55) * math.sin(t))
        pec.rotation_euler = (math.radians(25) * math.sin(t + 1.2), 0, math.radians(-20) * math.sin(t))
        lows.append(downsample(render_array(TMP), block))
    lows = quantize(lows, k=palette)
    lows = [outline(outline(a)) for a in lows]  # 2 px outline at the finer resolution
    box = bbox(lows)
    out = os.path.join(ROOT, "Assets", "Resources", folder)
    sizes = [save_png(a, os.path.join(out, f"fish_{i}.png"), scale, box) for i, a in enumerate(lows)]
    # Big contact sheet of all frames for review (outside Assets)
    y0, y1, x0, x1 = box
    sheet = np.concatenate([np.pad(a[y0:y1, x0:x1], ((2, 2), (2, 2), (0, 0))) for a in lows], axis=1)
    save_png(sheet, os.path.join(ROOT, "Blender", "previews", folder + ".png"), 2)
    return sizes[0]


def make(kind):
    reset_scene()
    spec = {"lantern": build_lantern, "angler": build_angler, "gramma": build_gramma}[kind]()
    folder = {"lantern": "BGLanternFish", "angler": "BGAnglerFish", "gramma": "BGGrammaFish"}[kind]
    return render_fish(folder, spec)
