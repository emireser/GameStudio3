# Shared helpers for building 2D pixel-art sprites from Blender models for GameStudio3.
# Load in Blender with: exec(open(r"...\Blender\pixlib.py").read())
import bpy, bmesh, math, random, os
import numpy as np
from mathutils import Vector

OUTLINE = (0.07, 0.07, 0.13)


def reset_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.cameras, bpy.data.lights, bpy.data.textures, bpy.data.curves):
        for d in list(coll):
            if d.users == 0:
                coll.remove(d)
    for img in list(bpy.data.images):
        if img.name.startswith("_px_"):
            bpy.data.images.remove(img)


def setup_render(res_x, res_y, ortho_scale, cam_loc=(0, -20, 0), sun_rot=(math.radians(50), math.radians(-35), 0), sun_energy=4.0, ambient=0.35):
    sc = bpy.context.scene
    for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            sc.render.engine = eng
            break
        except TypeError:
            pass
    sc.render.resolution_x, sc.render.resolution_y = res_x, res_y
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = True
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    cam_data = bpy.data.cameras.new("PixCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = ortho_scale
    cam = bpy.data.objects.new("PixCam", cam_data)
    sc.collection.objects.link(cam)
    cam.location = cam_loc
    cam.rotation_euler = (math.radians(90), 0, 0)  # looks along +Y, Z up, X right
    sc.camera = cam
    sun_data = bpy.data.lights.new("PixSun", "SUN")
    sun_data.energy = sun_energy
    sun = bpy.data.objects.new("PixSun", sun_data)
    sc.collection.objects.link(sun)
    sun.rotation_euler = sun_rot
    if sc.world is None:
        sc.world = bpy.data.worlds.new("World")
    sc.world.use_nodes = True
    bg = sc.world.node_tree.nodes.get("Background")
    bg.inputs[0].default_value = (ambient, ambient, ambient, 1)
    bg.inputs[1].default_value = 1.0
    return cam


def toon_mat(name, color, steps=(0.42, 0.72, 1.0), emit=0.0):
    """Cel-shaded material: diffuse light -> 3 flat bands -> times base colour, output as emission."""
    # Colours are given in sRGB (as picked in an image editor); the shader works in linear
    color = tuple(c ** 2.2 for c in color)
    steps = tuple(s ** 2.2 for s in steps)
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(em.outputs[0], out.inputs[0])
    if emit > 0:
        em.inputs[0].default_value = (*color, 1)
        em.inputs[1].default_value = emit
        return m
    diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
    s2r = nt.nodes.new("ShaderNodeShaderToRGB")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    mul = nt.nodes.new("ShaderNodeMix")
    mul.data_type = "RGBA"
    mul.blend_type = "MULTIPLY"
    mul.inputs[0].default_value = 1.0
    nt.links.new(diff.outputs[0], s2r.inputs[0])
    nt.links.new(s2r.outputs[0], ramp.inputs[0])
    cr = ramp.color_ramp
    cr.interpolation = "CONSTANT"
    cr.elements[0].position = 0.0
    cr.elements[0].color = (steps[0],) * 3 + (1,)
    cr.elements[1].position = 0.25
    cr.elements[1].color = (steps[1],) * 3 + (1,)
    e = cr.elements.new(0.62)
    e.color = (steps[2],) * 3 + (1,)
    nt.links.new(ramp.outputs[0], mul.inputs[6])
    mul.inputs[7].default_value = (*color, 1)
    nt.links.new(mul.outputs[2], em.inputs[0])
    return m


def assign(obj, mat):
    obj.data.materials.clear()
    obj.data.materials.append(mat)


def apply_mods(obj):
    bpy.context.view_layer.objects.active = obj
    for o in bpy.context.selected_objects:
        o.select_set(False)
    obj.select_set(True)
    for md in list(obj.modifiers):
        bpy.ops.object.modifier_apply(modifier=md.name)


def render_array(tmp_path):
    sc = bpy.context.scene
    sc.render.filepath = tmp_path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(tmp_path, check_existing=False)
    img.name = "_px_render"
    w, h = img.size
    a = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1]  # top-down
    bpy.data.images.remove(img)
    return a


def downsample(a, block):
    """Box-filter the render into big pixels; alpha is hard (no anti-aliasing)."""
    h, w, _ = a.shape
    h2, w2 = h // block, w // block
    a = a[: h2 * block, : w2 * block].reshape(h2, block, w2, block, 4)
    alpha = a[..., 3]
    cov = alpha.mean(axis=(1, 3))
    rgb = (a[..., :3] * alpha[..., None]).sum(axis=(1, 3)) / np.maximum(alpha.sum(axis=(1, 3)), 1e-6)[..., None]
    out = np.zeros((h2, w2, 4), np.float32)
    out[..., :3] = rgb
    out[..., 3] = (cov > 0.45).astype(np.float32)
    return out


def quantize(arrays, k=12, seed=1):
    """Shared k-means palette over several low-res frames (keeps animations flicker-free)."""
    pts = np.concatenate([a[a[..., 3] > 0][:, :3] for a in arrays])
    rng = np.random.default_rng(seed)
    lum = pts @ np.array([0.3, 0.59, 0.11])
    order = np.argsort(lum)
    cent = pts[order[np.linspace(0, len(pts) - 1, k).astype(int)]].copy()
    for _ in range(15):
        d = ((pts[:, None, :] - cent[None]) ** 2).sum(-1)
        lab = d.argmin(1)
        for i in range(k):
            sel = pts[lab == i]
            if len(sel):
                cent[i] = sel.mean(0)
    res = []
    for a in arrays:
        b = a.copy()
        m = b[..., 3] > 0
        c = b[m][:, :3]
        d = ((c[:, None, :] - cent[None]) ** 2).sum(-1)
        b[m, :3] = cent[d.argmin(1)]
        res.append(b)
    return res


def outline(a, color=OUTLINE):
    m = a[..., 3] > 0
    p = np.pad(m, 1)
    near = p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]
    ring = near & ~m
    b = a.copy()
    b[ring, :3] = color
    b[ring, 3] = 1.0
    # Darken the outermost row of opaque pixels a touch, like the hand-drawn pieces
    return b


def bbox(arrays, pad=1):
    m = np.zeros(arrays[0].shape[:2], bool)
    for a in arrays:
        m |= a[..., 3] > 0
    ys, xs = np.where(m)
    return max(ys.min() - pad, 0), ys.max() + pad + 1, max(xs.min() - pad, 0), xs.max() + pad + 1


def save_png(a, path, scale, box=None):
    if box:
        y0, y1, x0, x1 = box
        a = a[y0:y1, x0:x1]
    a = np.repeat(np.repeat(a, scale, 0), scale, 1)
    h, w, _ = a.shape
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img = bpy.data.images.new("_px_out", w, h, alpha=True)
    img.pixels.foreach_set(np.ascontiguousarray(a[::-1]).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)
    return w, h


def rock(name, loc, size, seed, rough=0.35, subdiv=3, flat=True, tex_scale=0.9):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdiv, radius=1.0, location=loc)
    o = bpy.context.active_object
    o.name = name
    o.scale = size
    tex = bpy.data.textures.new(name + "_tex", "VORONOI")
    tex.noise_scale = tex_scale
    md = o.modifiers.new("disp", "DISPLACE")
    md.texture = tex
    md.strength = rough
    md.texture_coords = "OBJECT"
    random.seed(seed)
    empty = bpy.data.objects.new(name + "_off", None)
    bpy.context.scene.collection.objects.link(empty)
    empty.location = (random.uniform(-50, 50), random.uniform(-50, 50), random.uniform(-50, 50))
    md.texture_coords_object = empty
    apply_mods(o)
    bpy.data.objects.remove(empty)
    if flat:
        for p in o.data.polygons:
            p.use_smooth = False
    return o


def paint_top(obj, base_mat, top_mat, threshold=0.55):
    """Faces facing up get the moss material."""
    obj.data.materials.clear()
    obj.data.materials.append(base_mat)
    obj.data.materials.append(top_mat)
    mw = obj.matrix_world.to_3x3()
    for p in obj.data.polygons:
        n = (mw @ p.normal).normalized()
        p.material_index = 1 if n.z > threshold else 0
