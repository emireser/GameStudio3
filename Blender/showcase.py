# Builds every fish and cave piece side by side in a new scene "GameStudio3_Assets" so they can be
# viewed and edited in Blender, then saves a copy as Blender/GameStudio3_Assets.blend.
# Run inside Blender: exec(open(r"...\Blender\showcase.py").read())
import bpy, os

ROOT = r"C:\Users\USER\Desktop\GameStudio3-main"
ns = {}
exec(open(os.path.join(ROOT, "Blender", "make_fish.py")).read(), ns)
fish = ns
ns2 = {}
exec(open(os.path.join(ROOT, "Blender", "make_cave.py")).read(), ns2)
cave = ns2

sc = bpy.data.scenes.get("GameStudio3_Assets")
if sc:
    for o in list(sc.objects):
        bpy.data.objects.remove(o, do_unlink=True)
else:
    sc = bpy.data.scenes.new("GameStudio3_Assets")
bpy.context.window.scene = sc


def group(name, build, x, z):
    before = set(bpy.data.objects)
    build()
    new = [o for o in bpy.data.objects if o not in before]
    coll = bpy.data.collections.new(name)
    sc.collection.children.link(coll)
    for o in new:
        if o.type == "EMPTY":
            continue
        for c in list(o.users_collection):
            c.objects.unlink(o)
        coll.objects.link(o)
        if o.parent is None:
            o.location.x += x
            o.location.z += z
    return len(new)


counts = {}
# Fish on the upper row
for i, (n, f) in enumerate([("Fish_Lantern", fish["build_lantern"]), ("Fish_Angler", fish["build_angler"]), ("Fish_Gramma", fish["build_gramma"])]):
    counts[n] = group(n, f, i * 4.0, 5.0)
# Cave pieces on the lower row
M = cave["mats"]()
for i, n in enumerate(["cave_column", "cave_ledge", "cave_crag", "cave_boulders", "cave_wall"]):
    counts[n] = group(n, lambda n=n: cave["PIECES"][n](M), i * 4.0 - 2.0, -1.0)

# Show colours in the viewport and frame everything
for area in bpy.context.window.screen.areas:
    if area.type == "VIEW_3D":
        area.spaces[0].shading.type = "MATERIAL"
        with bpy.context.temp_override(area=area, region=[r for r in area.regions if r.type == "WINDOW"][0]):
            bpy.ops.view3d.view_axis(type="FRONT")
            bpy.ops.view3d.view_all()

path = os.path.join(ROOT, "Blender", "GameStudio3_Assets.blend")
bpy.ops.wm.save_as_mainfile(filepath=path, copy=True)
result = {"counts": counts, "saved": path, "main_file": bpy.data.filepath}
