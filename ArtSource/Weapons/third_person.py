"""Light copies of a finished gun for other players' hands: same materials, far fewer triangles. Close up, the parts that move while reloading and
cycling stay separate. Blender -b --factory-startup --python third_person.py -- in.fbx out.fbx"""
import bpy, sys
src, out = sys.argv[sys.argv.index("--") + 1:][:2]; bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src)
MOVING = {0: {"Magazine", "Pump", "Bolt", "Charging"}, 1: {"Magazine", "Pump"}, 2: set()}
def only(objects, active=None): bpy.ops.object.select_all(action="DESELECT"); [o.select_set(True) for o in objects]; bpy.context.view_layer.objects.active = active or objects[0]
ms = [o for o in bpy.context.scene.objects if o.type == "MESH"]; print("IN", {o.name: len(o.data.polygons) for o in ms})
only(ms); bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM"); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
total = sum(len(p.vertices) - 2 for o in ms for p in o.data.polygons); outs = []
for lod, goal in ((0, 22000), (1, 5000), (2, 1100)):
    piles = {}
    for o in ms: n = o.name.split(".")[0]; g = n.split("_")[0]; piles.setdefault((g if g in MOVING[lod] else "Gun", "B" if n.endswith("_B") else "A"), []).append(o)
    for (g, tag), objects in sorted(piles.items()):
        copies = []
        for o in objects: q = o.copy(); q.data = o.data.copy(); bpy.context.scene.collection.objects.link(q); copies.append(q)
        only(copies); bpy.ops.object.join() if len(copies) > 1 else None; q = bpy.context.view_layer.objects.active; q.name = q.data.name = f"{g}_LOD{lod}_{tag}"
        m = q.modifiers.new("d", "DECIMATE"); m.ratio = min(1, goal / total); m.use_collapse_triangulate = True; only([q]); bpy.ops.object.modifier_apply(modifier="d"); outs.append(q)
only(outs)
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y", apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", use_tspace=True, bake_anim=False); print("TP_OK", {q.name: len(q.data.polygons) for q in outs})
