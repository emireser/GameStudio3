# Imports a Tripo AI GLB into its own scene, lightens the mesh, gives its texture the game's cel shading and
# renders it from the side as a sprite for Assets/Resources/CaveWalls.
# Run inside Blender: exec(open(r"...\Blender\tripo_import.py").read()); then call import_and_render(...)
import bpy, math, os
import numpy as np

ROOT = r"C:\Users\USER\Desktop\GameStudio3-main"
exec(open(os.path.join(ROOT, "Blender", "pixlib.py")).read())
TMP = os.path.join(ROOT, "Blender", "_render_tmp.png")


def toonify(mat):
    """Keep the model's colour texture, but light it in 3 flat bands like the rest of the game's art."""
    nt = mat.node_tree
    bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
    out = next((n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"), None)
    if bsdf is None or out is None:
        return
    base = bsdf.inputs["Base Color"]
    src = base.links[0].from_socket if base.links else None
    diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
    s2r = nt.nodes.new("ShaderNodeShaderToRGB")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    mul = nt.nodes.new("ShaderNodeMix")
    mul.data_type = "RGBA"
    mul.blend_type = "MULTIPLY"
    mul.inputs[0].default_value = 1.0
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(diff.outputs[0], s2r.inputs[0])
    nt.links.new(s2r.outputs[0], ramp.inputs[0])
    cr = ramp.color_ramp
    cr.interpolation = "CONSTANT"
    cr.elements[0].position, cr.elements[0].color = 0.0, (0.2, 0.2, 0.2, 1)
    cr.elements[1].position, cr.elements[1].color = 0.25, (0.5, 0.5, 0.5, 1)
    cr.elements.new(0.62).color = (1, 1, 1, 1)
    nt.links.new(ramp.outputs[0], mul.inputs[6])
    if src is not None:
        nt.links.new(src, mul.inputs[7])
    else:
        mul.inputs[7].default_value = base.default_value
    nt.links.new(mul.outputs[2], em.inputs[0])
    nt.links.new(em.outputs[0], out.inputs[0])


def slate_rock(a):
    """Tone the bright blue stone down to the game's slate-blue rock; greens (moss) and cyan glow stay as they are."""
    rgb = a[..., :3]
    mx, mn = rgb.max(-1), rgb.min(-1)
    blue = (a[..., 3] > 0) & (rgb[..., 2] >= mx - 1e-6) & (rgb[..., 2] > rgb[..., 1] * 1.25)
    lum = rgb @ np.array([0.3, 0.59, 0.11])
    slate = np.array([0.33, 0.35, 0.5])
    # Keep the light/shadow of the texture: brightness relative to a mid-blue
    k = np.clip((mx / 0.75) ** 0.9, 0.25, 1.35)
    out = a.copy()
    out[blue, :3] = np.clip(slate[None, :] * k[blue][:, None], 0, 1)
    return out


def fill_holes(a):
    """Transparent pixels not connected to the image border are pinholes in the mesh: paint them from their neighbours."""
    empty = a[..., 3] == 0
    outside = np.zeros_like(empty)
    outside[0, :], outside[-1, :], outside[:, 0], outside[:, -1] = empty[0, :], empty[-1, :], empty[:, 0], empty[:, -1]
    while True:
        p = np.pad(outside, 1)
        grown = (p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:] | outside) & empty
        if (grown == outside).all():
            break
        outside = grown
    holes = empty & ~outside
    b = a.copy()
    while holes.any():
        filled = ~holes & (b[..., 3] > 0)
        acc = np.zeros(b.shape[:2] + (3,), np.float32)
        cnt = np.zeros(b.shape[:2], np.float32)
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            src = np.roll(np.roll(b[..., :3] * filled[..., None], dy, 0), dx, 1)
            acc += src
            cnt += np.roll(np.roll(filled.astype(np.float32), dy, 0), dx, 1)
        can = holes & (cnt > 0)
        b[can, :3] = acc[can] / cnt[can][:, None]
        b[can, 3] = 1.0
        holes &= ~can
    return b


def despeckle(a, passes=2):
    """Replace pixels that match none of their 8 neighbours with the most common neighbour colour."""
    b = a.copy()
    h, w, _ = b.shape
    for _ in range(passes):
        key = (b[..., 0] * 255).astype(np.int32) * 65536 + (b[..., 1] * 255).astype(np.int32) * 256 + (b[..., 2] * 255).astype(np.int32)
        key[b[..., 3] == 0] = -1
        src = b.copy()
        for y in range(1, h - 1):
            for x in range(1, w - 1):
                k = key[y, x]
                if k < 0:
                    continue
                nb = key[y - 1:y + 2, x - 1:x + 2].ravel()
                nb = np.delete(nb, 4)
                nb = nb[nb >= 0]
                if len(nb) == 0 or (nb == k).sum() >= 2:
                    continue
                vals, counts = np.unique(nb, return_counts=True)
                best = vals[counts.argmax()]
                yy, xx = np.argwhere(key[y - 1:y + 2, x - 1:x + 2] == best)[0]
                b[y, x, :3] = src[y - 1 + yy, x - 1 + xx, :3]
    return b


def import_and_render(glb, out_name, target_px=250, decimate=0.04, rot_z=None):
    sc = bpy.data.scenes.get("Tripo_" + out_name)
    if sc is None:
        sc = bpy.data.scenes.new("Tripo_" + out_name)
    bpy.context.window.scene = sc
    for o in list(sc.objects):
        bpy.data.objects.remove(o, do_unlink=True)

    bpy.ops.import_scene.gltf(filepath=glb)
    meshes = [o for o in sc.objects if o.type == "MESH"]
    faces_before = sum(len(o.data.polygons) for o in meshes)
    for o in meshes:
        md = o.modifiers.new("Decimate", "DECIMATE")
        md.ratio = decimate
        apply_mods(o)
        for p in o.data.polygons:
            p.use_smooth = True  # Smooth normals: clean cel-shading bands instead of speckles on the noisy scan surface
        for m in o.data.materials:
            if m:
                toonify(m)
    faces_after = sum(len(o.data.polygons) for o in meshes)

    # Show the widest side to the camera (camera looks along +Y)
    roots = [o for o in sc.objects if o.parent is None]
    deps = bpy.context.evaluated_depsgraph_get()

    def bounds():
        parts = []
        for o in meshes:
            n = len(o.data.vertices)
            co = np.empty(n * 3, np.float32)
            o.data.vertices.foreach_get("co", co)
            co = np.c_[co.reshape(n, 3), np.ones(n)]
            parts.append((co @ np.array(o.matrix_world).T)[:, :3])
        a = np.concatenate(parts)
        return a.min(0), a.max(0)

    lo, hi = bounds()
    if rot_z is None:
        rot_z = 90.0 if (hi[1] - lo[1]) > (hi[0] - lo[0]) else 0.0
    for r in roots:
        r.rotation_euler.z += math.radians(rot_z)
    bpy.context.view_layer.update()
    lo, hi = bounds()

    w, h = (hi[0] - lo[0]) * 1.06, (hi[2] - lo[2]) * 1.06
    ppu = target_px / w
    pw, ph = math.ceil(w * ppu), math.ceil(h * ppu)
    block = 4
    cam = setup_render(pw * block, ph * block, max(w, h), cam_loc=((lo[0] + hi[0]) / 2, lo[1] - 10, (lo[2] + hi[2]) / 2),
                       sun_rot=(math.radians(40), math.radians(-40), 0))
    low = downsample(render_array(TMP), block)
    low = slate_rock(fill_holes(low))
    low = despeckle(quantize([low], k=24)[0])
    low = outline(outline(low))
    path = os.path.join(ROOT, "Assets", "Resources", "CaveWalls", out_name + ".png")
    size = save_png(low, path, 1, bbox([low]))
    save_png(low, os.path.join(ROOT, "Blender", "previews", out_name + ".png"), 2, bbox([low]))
    if os.path.exists(TMP):
        os.remove(TMP)
    return {"faces_before": faces_before, "faces_after": faces_after, "rot_z": rot_z, "size": size, "scene": sc.name}
