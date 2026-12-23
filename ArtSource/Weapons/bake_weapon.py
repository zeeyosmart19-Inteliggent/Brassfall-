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
        if any(n.rstrip("-0123456789") == k for k in keys): return g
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

scene.render.engine = "CYCLES"; scene.cycles.use_denoising = False
try:
    p = bpy.context.preferences.addons["cycles"].preferences; p.compute_device_type = "METAL"; p.get_devices()
    for d in p.devices: d.use = True
    scene.cycles.device = "GPU"
except Exception as e: print("GPU not used:", e)
scene.render.bake.margin = 16; scene.render.bake.use_clear = True

def bsdf_of(m): return next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
def out_of(m): return next(n for n in m.node_tree.nodes if n.type == "OUTPUT_MATERIAL")
def route(m, socket):
    """Shows one material input as plain light, so it bakes without shading."""
    nt = m.node_tree; b = bsdf_of(m).inputs[socket]; e = nt.nodes.new("ShaderNodeEmission")
    if b.links: nt.links.new(b.links[0].from_socket, e.inputs[0])
    else: v = b.default_value; e.inputs[0].default_value = tuple(v) if hasattr(v, "__len__") else (v, v, v, 1)
    nt.links.new(e.outputs[0], out_of(m).inputs[0]); return e

def pixels(img): a = np.empty(size * size * 4, np.float32); img.pixels.foreach_get(a); return a.reshape(size, size, 4)
def save(path, arr, srgb):
    i = bpy.data.images.new("o", size, size, alpha=True, float_buffer=False); i.colorspace_settings.name = "sRGB" if srgb else "Non-Color"; i.alpha_mode = "CHANNEL_PACKED"
    i.pixels.foreach_set(arr.astype(np.float32).ravel()); i.filepath_raw = path; i.file_format = "PNG"; i.save(); bpy.data.images.remove(i)

for s, objs in parts.items():
    if not objs: continue
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
        while o.data.uv_layers: o.data.uv_layers.remove(o.data.uv_layers[0])
        o.data.uv_layers.new(name="UVMap")
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.smart_project(angle_limit=math.radians(55), island_margin=0.0015, area_weight=0.2)
    bpy.ops.uv.select_all(action="SELECT"); bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(rotate=True, margin=0.0015); bpy.ops.object.mode_set(mode="OBJECT")
    mats = {m for o in objs for m in o.data.materials}; res = {}
    def bake(key, kind, samples, socket=None, **kw):
        img = bpy.data.images.new(f"{s}_{key}", size, size, alpha=False, float_buffer=True); img.colorspace_settings.name = "Non-Color"; undo = []
        for m in mats:
            n = m.node_tree.nodes.new("ShaderNodeTexImage"); n.image = img; m.node_tree.nodes.active = n; undo.append((m, n))
            if socket: undo.append((m, route(m, socket)))
        scene.cycles.samples = samples; bpy.ops.object.bake(type=kind, **kw); res[key] = pixels(img)
        for m, n in undo: m.node_tree.nodes.remove(n)
        for m in mats: m.node_tree.links.new(bsdf_of(m).outputs[0], out_of(m).inputs[0])
        print(f"BAKED {s} {key} {time.time() - t0:.0f}s")
    bake("base", "EMIT", 6, "Base Color"); bake("metal", "EMIT", 6, "Metallic"); bake("rough", "EMIT", 6, "Roughness")
    bake("normal", "NORMAL", 6, normal_space="TANGENT"); bake("ao", "AO", 32)
    lin = np.clip(res["base"][..., :3], 0, 1); srgb = np.where(lin <= 0.0031308, lin * 12.92, 1.055 * np.power(np.maximum(lin, 1e-8), 1 / 2.4) - 0.055)
    one = np.ones((size, size, 1), np.float32); save(f"{out}/{name}_{s}_BaseColor.png", np.concatenate([srgb, one], 2), True)
    save(f"{out}/{name}_{s}_Normal.png", np.concatenate([res["normal"][..., :3], one], 2), False)
    save(f"{out}/{name}_{s}_Mask.png", np.stack([res["metal"][..., 0], res["ao"][..., 0], np.ones((size, size), np.float32), 1 - res["rough"][..., 0]], 2), False)
    final = bpy.data.materials.new(f"{name}_{s}")
    for o in objs:
        o.data.materials.clear(); o.data.materials.append(final)
        for p in o.data.polygons: p.material_index = 0
bpy.ops.object.select_all(action="DESELECT")
for o in col.objects: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=f"{out}/{name}.fbx", use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y", apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True, use_tspace=True, mesh_smooth_type="OFF", bake_anim=False)
print("PARTS", sorted(o.name for o in col.objects), "TRIS", sum(len(o.data.loop_triangles) or (o.data.calc_loop_triangles() or len(o.data.loop_triangles)) for o in col.objects), f"{time.time() - t0:.0f}s")
