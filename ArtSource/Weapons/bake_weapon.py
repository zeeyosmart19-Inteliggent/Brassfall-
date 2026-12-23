"""Turns a procedural weapon .blend into game-ready meshes and 4K HDRP textures. Reusable for every weapon.
Run: Blender -b weapon.blend --python bake_weapon.py -- <CollectionName> <outDir> <size>"""
import bpy, sys, os, math, time
import numpy as np
import functools, faulthandler
faulthandler.enable(); print = functools.partial(print, flush=True)
name, out, size = sys.argv[sys.argv.index("--") + 1:][:3]; size = int(size); os.makedirs(out, exist_ok=True)
scene = bpy.context.scene; col = bpy.data.collections[name]; t0 = time.time()
# Parts that animate stay separate. Everything else joins the body.
MOVING = {"Pump": ["Pump", "ActionBar"], "Bolt": ["Bolt"], "Trigger": ["Trigger"], "Lifter": ["Lifter"], "Magazine": ["Magazine"], "Charging": ["Charging"]}
SET_B = {"P12_Blued", "P12_Steel", "P12_Polymer", "P12_Rubber"}
def group_of(n):
    for g, keys in MOVING.items():
        if any(n.rstrip("-.0123456789") == k for k in keys): return g
    return "Body"

for o in list(col.objects):
    if o.hide_render: continue
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.convert(target="MESH"); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
for o in [o for o in col.objects if o.hide_render]: bpy.data.objects.remove(o, do_unlink=True)
groups = {}
for o in list(col.objects): groups.setdefault((group_of(o.name), "B" if o.data.materials[0].name in SET_B else "A"), []).append(o)
parts = {"A": [], "B": []}
for (g, s), objs in groups.items():
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1: bpy.ops.object.join()
    j = bpy.context.view_layer.objects.active; j.name = f"{g}_{s}"; j.data.name = j.name; parts[s].append(j)

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
from baker import bake_set
for s, objs in parts.items():
    if objs: bake_set(objs, s, name, out, size)
bpy.ops.object.select_all(action="DESELECT")
for o in col.objects: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=f"{out}/{name}.fbx", use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y", apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True, use_tspace=True, mesh_smooth_type="OFF", bake_anim=False)
print("PARTS", sorted(o.name for o in col.objects), "TRIS", sum(len(o.data.loop_triangles) or (o.data.calc_loop_triangles() or len(o.data.loop_triangles)) for o in col.objects), f"{time.time() - t0:.0f}s")
