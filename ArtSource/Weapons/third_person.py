"""Light copies of a finished gun for other players' hands: same materials, far fewer triangles. Blender -b --factory-startup --python third_person.py -- in.fbx out.fbx"""
import bpy, sys
src, out = sys.argv[sys.argv.index("--") + 1:][:2]; bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src)
ms = [o for o in bpy.context.scene.objects if o.type == "MESH"]; keep = []
print("IN", {o.name: len(o.data.polygons) for o in ms})
for tag in ("A", "B"):
    part = [o for o in ms if (o.name.split(".")[0].endswith("_B")) == (tag == "B")]
    if not part: continue
    bpy.ops.object.select_all(action="DESELECT"); [o.select_set(True) for o in part]; bpy.context.view_layer.objects.active = part[0]; bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM"); bpy.ops.object.join(); o = bpy.context.object; bpy.ops.object.transform_apply(location=True, rotation=True, scale=True); keep.append((tag, o))
total = sum(len(p.vertices) - 2 for _, o in keep for p in o.data.polygons); outs = []
for tag, o in keep:
    full = o.data.copy()
    for lod, goal in ((0, 14000), (1, 3200), (2, 700)):
        q = o if lod == 0 else o.copy(); q.data = full.copy()
        if lod: bpy.context.scene.collection.objects.link(q)
        q.name = f"Gun_LOD{lod}_{tag}"; bpy.context.view_layer.objects.active = q; m = q.modifiers.new("d", "DECIMATE"); m.ratio = min(1, goal / total); m.use_collapse_triangulate = True; bpy.ops.object.select_all(action="DESELECT"); q.select_set(True); bpy.ops.object.modifier_apply(modifier="d"); outs.append(q)
bpy.ops.object.select_all(action="DESELECT"); [q.select_set(True) for q in outs]
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y", apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", use_tspace=True, bake_anim=False); print("TP_OK", {q.name: len(q.data.polygons) for q in outs})
