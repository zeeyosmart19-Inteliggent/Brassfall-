"""Moves pieces that belong to a moving part out of the baked body, without baking again.
Run: Blender -b --factory-startup --python regroup.py -- <weapon.blend> <in.fbx> <out.fbx>"""
import bpy, sys, bmesh, mathutils
blend, src, dst = sys.argv[sys.argv.index("--") + 1:][:3]
KEYS = {"Pump": "Pump", "ActionBar": "Pump", "Bolt": "Bolt", "Trigger": "Trigger", "Lifter": "Lifter", "Magazine": "Magazine", "Charging": "Charging"}
bpy.ops.wm.open_mainfile(filepath=blend); dg = bpy.context.evaluated_depsgraph_get(); want = []
for o in bpy.data.objects:
    base = o.name.rstrip("-.0123456789")
    if o.type not in {"MESH", "CURVE", "FONT"} or o.hide_render or base not in KEYS or base == o.name.rstrip("-0123456789"): continue
    e = o.evaluated_get(dg); m = e.to_mesh(); v = [o.matrix_world @ x.co for x in m.vertices]; e.to_mesh_clear()
    if v: want.append((KEYS[base], mathutils.Vector([min(p[i] for p in v) for i in range(3)]), mathutils.Vector([max(p[i] for p in v) for i in range(3)])))
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src); obs = [o for o in bpy.data.objects if o.type == "MESH"]
for o in obs: bpy.context.view_layer.objects.active = o; o.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True); moved = 0
for o in [o for o in obs if o.name.startswith("Body_")]:
    side = o.name[-1]; me = o.data; n = len(me.vertices); parent = list(range(n))
    def root(i):
        while parent[i] != i: parent[i] = parent[parent[i]]; i = parent[i]
        return i
    for e in me.edges:
        a, b = root(e.vertices[0]), root(e.vertices[1])
        if a != b: parent[a] = b
    isl = {}
    for i in range(n): isl.setdefault(root(i), []).append(i)
    # Pieces split along seams: a piece belongs to a part when every point lies in that part's exact box and the group fills the box.
    take = {}
    for g, lo, hi in want:
        pick = [k for k, vs in isl.items() if all(lo[a] - 1e-4 <= me.vertices[i].co[a] <= hi[a] + 1e-4 for i in vs for a in range(3))]
        if not pick: continue
        pts = [me.vertices[i].co for k in pick for i in isl[k]]
        if all(abs(min(p[a] for p in pts) - lo[a]) < 4e-4 and abs(max(p[a] for p in pts) - hi[a]) < 4e-4 for a in range(3)): take.setdefault(g, set()).update(i for k in pick for i in isl[k]); moved += 1
    for g, vs in take.items():
        bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_mode(type="VERT"); bpy.ops.mesh.select_all(action="DESELECT"); bpy.ops.object.mode_set(mode="OBJECT"); cur = o.data
        # Indices change after each split, so match by position.
        for v in cur.vertices: v.select = False
        for g2, lo, hi in want:
            if g2 != g: continue
            isl2 = {}; par = list(range(len(cur.vertices)))
            def r2(i):
                while par[i] != i: par[i] = par[par[i]]; i = par[i]
                return i
            for e in cur.edges:
                a, b = r2(e.vertices[0]), r2(e.vertices[1])
                if a != b: par[a] = b
            for i in range(len(cur.vertices)): isl2.setdefault(r2(i), []).append(i)
            pick = [q for q in isl2.values() if all(lo[a] - 1e-4 <= cur.vertices[i].co[a] <= hi[a] + 1e-4 for i in q for a in range(3))]
            pts = [cur.vertices[i].co for q in pick for i in q]
            if pts and all(abs(min(p[a] for p in pts) - lo[a]) < 4e-4 and abs(max(p[a] for p in pts) - hi[a]) < 4e-4 for a in range(3)):
                for q in pick:
                    for i in q: cur.vertices[i].select = True
        before = set(bpy.data.objects); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.separate(type="SELECTED"); bpy.ops.object.mode_set(mode="OBJECT"); new = [x for x in bpy.data.objects if x not in before]
        if not new: continue
        old = bpy.data.objects.get(f"{g}_{side}")
        if old is None: new[0].name = f"{g}_{side}"; new[0].data.name = new[0].name; continue
        bpy.ops.object.select_all(action="DESELECT"); new[0].select_set(True); old.select_set(True); bpy.context.view_layer.objects.active = old; bpy.ops.object.join()
bpy.ops.object.select_all(action="DESELECT")
for o in bpy.data.objects:
    if o.type == "MESH": o.select_set(True)
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y", apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True, use_tspace=True, mesh_smooth_type="OFF", bake_anim=False)
print("REGROUP_OK", dst.split("/")[-1], f"moved {moved} of {len(want)}", sorted((o.name, len(o.data.polygons)) for o in bpy.data.objects if o.type == "MESH"))
