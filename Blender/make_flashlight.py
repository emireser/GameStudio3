# The diver's underwater flashlight (after the team's reference: yellow body, rubber rear cap, black front
# bezel with a steel cage over a cyan lens, carry handle on top, rubber side grip, brass screw).
# Modelled straight side-on and rendered with an orthographic camera, so it isn't skewed like the reference.
# Output: Assets/Resources/Flashlight/flashlight.png (points right, the lens at the right edge) + a big preview.
# Run inside Blender: exec(open(r"...\Blender\make_flashlight.py", encoding="utf-8").read())
import bpy, math, os
import numpy as np

ROOT = r"C:\Users\USER\Desktop\GameStudio3-main"
exec(open(os.path.join(ROOT, "Blender", "pixlib.py")).read())
TMP = os.path.join(ROOT, "Blender", "_render_tmp.png")
OUT_DIR = os.path.join(ROOT, "Assets", "Resources", "Flashlight")
PX_W = 22          # Final sprite width in pixels (the diver is 64 px tall)
BLOCK = 10

YELLOW = (0.98, 0.74, 0.12)
DARK = (0.2, 0.22, 0.26)
BLACK = (0.1, 0.11, 0.13)
STEEL = (0.46, 0.5, 0.56)
BRASS = (0.78, 0.55, 0.22)
CYAN = (0.25, 0.9, 0.95)


def cyl_x(name, x0, x1, r, mat, verts=40, z=0.0, y=0.0):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=x1 - x0,
                                        location=((x0 + x1) / 2, y, z), rotation=(0, math.radians(90), 0))
    o = bpy.context.active_object
    o.name = name
    assign(o, mat)
    return o


def cone_x(name, x0, x1, r0, r1, mat):
    bpy.ops.mesh.primitive_cone_add(vertices=40, radius1=r0, radius2=r1, depth=x1 - x0,
                                    location=((x0 + x1) / 2, 0, 0), rotation=(0, math.radians(90), 0))
    o = bpy.context.active_object
    o.name = name
    assign(o, mat)
    return o


def box(name, loc, size, mat, bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(location=loc)
    o = bpy.context.active_object
    o.name = name
    o.scale = (size[0] / 2, size[1] / 2, size[2] / 2)
    bpy.ops.object.transform_apply(scale=True)
    if bevel > 0:
        md = o.modifiers.new("bev", "BEVEL")
        md.width = bevel
        md.segments = 3
    assign(o, mat)
    return o


def build():
    reset_scene()
    yellow = toon_mat("FL_Yellow", YELLOW, steps=(0.55, 0.8, 1.0))
    dark = toon_mat("FL_Dark", DARK)
    black = toon_mat("FL_Black", BLACK, steps=(0.6, 0.85, 1.0))
    steel = toon_mat("FL_Steel", STEEL, steps=(0.5, 0.78, 1.0))
    brass = toon_mat("FL_Brass", BRASS)
    lens = toon_mat("FL_Lens", CYAN, emit=1.6)

    # Body and its two raised rings
    cyl_x("Body", -1.35, 0.85, 0.78, yellow)
    ring = toon_mat("FL_YellowDeep", (0.86, 0.55, 0.08), steps=(0.55, 0.8, 1.0))
    cyl_x("RingBack", -1.42, -1.22, 0.84, ring)
    cyl_x("RingFront", 0.6, 0.8, 0.84, ring)
    # Rubber rear cap with ribs
    cyl_x("RearCap", -1.95, -1.38, 0.82, dark)
    for i in range(3):
        cyl_x(f"Rib{i}", -1.88 + i * 0.17, -1.8 + i * 0.17, 0.87, black)
    # Front: flare up into the bezel, rubber bumpers, glowing lens and the steel cage in front of it
    cone_x("Flare", 0.82, 1.12, 0.8, 1.02, yellow)
    cyl_x("Bezel", 1.1, 1.85, 1.05, black)
    for z in (-0.62, 0.0, 0.62):
        box(f"Bumper{z}", (1.48, -0.95, z), (0.5, 0.2, 0.26), dark, bevel=0.06)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=0.86, location=(1.84, 0, 0))
    dome = bpy.context.active_object
    dome.name = "Lens"
    dome.scale = (0.55, 1, 1)                 # Bulges out in front of the bezel, so it shows from the side
    assign(dome, lens)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, radius=0.45, location=(2.0, -0.1, 0.05))
    core = bpy.context.active_object
    core.name = "LensCore"                    # Bright centre of the light
    core.scale = (0.6, 1, 1)
    assign(core, toon_mat("FL_LensCore", (0.85, 1.0, 1.0), emit=2.0))
    # Steel cage over the lens: bars running forward over the glass, joined by a front hoop
    for z in (-0.5, 0.0, 0.5):
        reach = 1.84 + 0.47 * math.sqrt(max(0.0, 1 - (z / 0.9) ** 2))
        box(f"CageBar{z}", ((1.8 + reach) / 2, -0.9, z), (reach - 1.8, 0.08, 0.15), steel)
    box("CageFront", (2.3, -0.9, 0), (0.14, 0.08, 1.1), steel)
    box("CageTop", (2.0, -0.9, 0.86), (0.4, 0.08, 0.08), steel)
    box("CageBottom", (2.0, -0.9, -0.86), (0.4, 0.08, 0.08), steel)
    # Carry handle: yellow posts and a black ribbed grip
    box("PostBack", (-0.95, 0, 1.05), (0.32, 0.5, 0.7), yellow, bevel=0.08)
    box("PostFront", (0.45, 0, 1.05), (0.32, 0.5, 0.7), yellow, bevel=0.08)
    cyl_x("Grip", -1.0, 0.5, 0.22, black, z=1.42)
    for i in range(5):
        cyl_x(f"GripRib{i}", -0.8 + i * 0.27, -0.72 + i * 0.27, 0.25, dark, z=1.42)
    # Rubber side panel and a brass screw near the front ring
    box("SidePanel", (-0.4, -0.72, -0.05), (1.3, 0.2, 0.36), black, bevel=0.1)
    cyl_x("Screw", 0.66, 0.74, 0.13, brass, z=-0.35, y=-0.78)
    screw = bpy.context.active_object
    screw.rotation_euler = (math.radians(90), 0, 0)


def render():
    os.makedirs(OUT_DIR, exist_ok=True)
    w = PX_W * BLOCK
    h = int(PX_W * 0.62) * BLOCK
    cam = setup_render(w, h, 4.9, sun_rot=(math.radians(55), math.radians(-30), math.radians(-20)), ambient=0.45)
    cam.location = (0.2, -20, 0.25)
    a = downsample(render_array(TMP), BLOCK)
    a = quantize([a], k=10)[0]
    a = outline(a)
    box_ = bbox([a])
    size = save_png(a, os.path.join(OUT_DIR, "flashlight.png"), 1, box_)
    save_png(a, os.path.join(ROOT, "Blender", "previews", "flashlight.png"), 8, box_)
    return size


build()
RESULT = {"size": render()}
