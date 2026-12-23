"""Frag, flash and smoke grenades and the breach charge, as small multi-material models. Run: Blender -b --factory-startup --python throwables.py -- <outDir>"""
import bpy, math, sys, os
OUT = sys.argv[sys.argv.index("--") + 1]; os.makedirs(OUT, exist_ok=True)
def clear(): bpy.ops.object.select_all(action="SELECT"); bpy.ops.object.delete()
def mat(n): return bpy.data.materials.get(n) or bpy.data.materials.new(n)
def done(o, m, bevel=0.0008):
    o.data.materials.clear(); o.data.materials.append(mat(m)); [setattr(p, "use_smooth", True) for p in o.data.polygons]
    if bevel: b = o.modifiers.new("b", "BEVEL"); b.width = bevel; b.segments = 2; b.limit_method = "ANGLE"
    return o
def lathe(p, m, seg=40, bevel=0.0):
    v, f = [], []; n = len(p)
    for i in range(seg): a = i * math.tau / seg; v += [(r * math.cos(a), r * math.sin(a), z) for z, r in p]
    for i in range(seg):
        for k in range(n - 1): a, b = i * n + k, ((i + 1) % seg) * n + k; f.append((a, b, b + 1, a + 1))
    me = bpy.data.meshes.new("l"); me.from_pydata(v, [], f); o = bpy.data.objects.new("l", me); bpy.context.scene.collection.objects.link(o); return done(o, m, bevel)
def box(at, size, m, bevel=0.002): bpy.ops.mesh.primitive_cube_add(size=1, location=at); o = bpy.context.object; o.scale = size; bpy.ops.object.transform_apply(scale=True); return done(o, m, bevel)
def fuze(z, r=0.011): lathe([(z, r), (z + 0.004, r), (z + 0.005, r * 0.8), (z + 0.018, r * 0.8), (z + 0.020, r * 0.95), (z + 0.027, r * 0.9), (z + 0.028, 0.0001)], "Steel"); box((0.012, 0, z + 0.024), (0.026, 0.011, 0.002), "Steel", 0.0005); box((0.0245, 0, z - 0.008), (0.002, 0.011, 0.066), "Steel", 0.0005); bpy.ops.mesh.primitive_torus_add(major_radius=0.011, minor_radius=0.001, location=(-0.012, 0, z + 0.016), rotation=(math.pi / 2, 0.3, 0)); done(bpy.context.object, "Steel", 0)
def save(name): [o.select_set(True) for o in bpy.context.scene.objects]; bpy.context.view_layer.objects.active = bpy.context.scene.objects[0]; bpy.ops.object.convert(target="MESH"); bpy.ops.object.join(); bpy.context.object.name = name; bpy.ops.export_scene.fbx(filepath=f"{OUT}/{name}.fbx", use_selection=True, axis_forward="-Z", axis_up="Y", bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL"); print("THROW_OK", name, len(bpy.context.object.data.polygons)); clear()
clear()
p = [(-0.030, 0.0001), (-0.030, 0.014)]
for i in range(6): a = -1.05 + i * 0.42; z, r = 0.030 * math.sin(a), 0.031 * math.cos(a) + 0.002; p += [(z - 0.0042, r - 0.0012), (z - 0.003, r), (z + 0.003, r), (z + 0.0042, r - 0.0012)]
lathe(p + [(0.034, 0.012), (0.036, 0.010)], "Olive"); lathe([(-0.004, 0.0335), (0.004, 0.0335)], "Yellow"); fuze(0.034); save("Frag")
lathe([(-0.052, 0.0001), (-0.052, 0.017), (-0.049, 0.021), (-0.042, 0.021), (-0.041, 0.017), (0.036, 0.017), (0.037, 0.021), (0.044, 0.021), (0.047, 0.017), (0.048, 0.008)], "Slate"); [box((0.0165 * math.cos(a), 0.0165 * math.sin(a), z), (0.004, 0.004, 0.010), "Black", 0.001) for z in (-0.026, -0.006, 0.016) for a in [k * math.tau / 6 for k in range(6)]]; fuze(0.046); save("Flash")
lathe([(-0.062, 0.0001), (-0.062, 0.028), (-0.060, 0.0305), (-0.056, 0.0295), (0.052, 0.0295), (0.056, 0.0305), (0.058, 0.028), (0.059, 0.010)], "Slate"); lathe([(0.018, 0.0299), (0.034, 0.0299)], "White"); fuze(0.057); save("Smoke")
box((0, 0, 0.045), (0.34, 0.22, 0.09), "Olive", 0.008); box((0, 0, 0.092), (0.30, 0.18, 0.006), "Black", 0.003); [box((-0.10 + k * 0.066, -0.055, 0.108), (0.058, 0.055, 0.030), "Tan", 0.005) for k in range(4)]; box((-0.06, 0.045, 0.102), (0.12, 0.07, 0.018), "Slate", 0.003); [box((-0.095 + (k % 4) * 0.018, 0.028 + (k // 4) * 0.016, 0.113), (0.013, 0.011, 0.005), "White", 0.001) for k in range(12)]; box((0.07, 0.05, 0.103), (0.07, 0.035, 0.016), "Black", 0.002); [bpy.ops.mesh.primitive_torus_add(major_radius=0.034 + k * 0.006, minor_radius=0.0022, location=(0.05 + k * 0.03, -0.004, 0.104), rotation=(0.5 + k, 0.2, k)) or done(bpy.context.object, ("Yellow", "White", "Black")[k], 0) for k in range(3)]; save("Charge")
