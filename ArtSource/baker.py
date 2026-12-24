"""Shared 4K baker: turns procedural materials into HDRP base color, normal and mask maps."""
import bpy, math, time, functools, os
import numpy as np
print = functools.partial(print, flush=True)
scene = bpy.context.scene; t0 = time.time()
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
    nt = m.node_tree; e = nt.nodes.new("ShaderNodeEmission")
    if socket == "MetalRough":   # both plain numbers in one pass: red and green
        c = nt.nodes.new("ShaderNodeCombineColor"); c.name = "PackMR"
        for k, n in enumerate(("Metallic", "Roughness")):
            b = bsdf_of(m).inputs[n]
            if b.links: nt.links.new(b.links[0].from_socket, c.inputs[k])
            else: c.inputs[k].default_value = b.default_value
        nt.links.new(c.outputs[0], e.inputs[0]); nt.links.new(e.outputs[0], out_of(m).inputs[0]); return e
    b = bsdf_of(m).inputs[socket]
    if b.links: nt.links.new(b.links[0].from_socket, e.inputs[0])
    else: v = b.default_value; e.inputs[0].default_value = tuple(v) if hasattr(v, "__len__") else (v, v, v, 1)
    nt.links.new(e.outputs[0], out_of(m).inputs[0]); return e

class S: size = 4096
def pixels(img): a = np.empty(S.size * S.size * 4, np.float32); img.pixels.foreach_get(a); return a.reshape(S.size, S.size, 4)
def save(path, arr, srgb):
    i = bpy.data.images.new("o", S.size, S.size, alpha=True, float_buffer=False); i.colorspace_settings.name = "sRGB" if srgb else "Non-Color"; i.alpha_mode = "CHANNEL_PACKED"
    i.pixels.foreach_set(arr.astype(np.float32).ravel()); i.filepath_raw = path; i.file_format = "PNG"; i.save(); bpy.data.images.remove(i)

def bake_set(objs, s, name, out, size, keep_uv=False):
    """Unwraps (unless keep_uv), bakes and swaps in one final material. Writes <name>_<s>_BaseColor/Normal/Mask.png"""
    S.size = size
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
        if keep_uv: continue
        while o.data.uv_layers: o.data.uv_layers.remove(o.data.uv_layers[0])
        o.data.uv_layers.new(name="UVMap")
    bpy.context.view_layer.objects.active = objs[0]
    if not keep_uv:
        bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.smart_project(angle_limit=math.radians(55), island_margin=0.0015, area_weight=0.2)
        bpy.ops.uv.select_all(action="SELECT"); bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(rotate=True, margin=0.0015); bpy.ops.object.mode_set(mode="OBJECT")
    mats = {m for o in objs for m in o.data.materials}; res = {}
    # One joined copy stands in for the parts, because each selected object costs a whole pass of its own.
    whole = None
    if len(objs) > 1:
        copies = []
        for o in objs: q = o.copy(); q.data = o.data.copy(); o.users_collection[0].objects.link(q); copies.append(q); o.hide_render = True
        bpy.ops.object.select_all(action="DESELECT")
        for q in copies: q.select_set(True)
        bpy.context.view_layer.objects.active = copies[0]; bpy.ops.object.join(); whole = bpy.context.view_layer.objects.active
    def bake(key, kind, samples, socket=None, px=None, **kw):
        px = px or size; S.size = px; img = bpy.data.images.new(f"{s}_{key}", px, px, alpha=False, float_buffer=True); img.colorspace_settings.name = "Non-Color"; undo = []
        for m in mats:
            n = m.node_tree.nodes.new("ShaderNodeTexImage"); n.image = img; m.node_tree.nodes.active = n; undo.append((m, n))
            if socket: undo.append((m, route(m, socket)))
        scene.cycles.samples = samples; bpy.ops.object.bake(type=kind, **kw); res[key] = pixels(img)
        for m, n in undo: m.node_tree.nodes.remove(n)
        for m in mats: m.node_tree.links.new(bsdf_of(m).outputs[0], out_of(m).inputs[0])
        print(f"BAKED {s} {key} {time.time() - t0:.0f}s")
    n = 3 if os.environ.get("QUICK") else 6; bake("base", "EMIT", n, "Base Color"); bake("mr", "EMIT", n, "MetalRough"); res["metal"] = res["mr"][..., 0:1]; res["rough"] = res["mr"][..., 1:2]
    for m in mats: m.node_tree.nodes.remove(m.node_tree.nodes["PackMR"])
    bake("normal", "NORMAL", n, normal_space="TANGENT"); bake("ao", "AO", 16 if n == 3 else 32, px=size // 2)   # occlusion is soft, so half size loses nothing and is four times faster
    if whole:
        bpy.data.objects.remove(whole, do_unlink=True)
        for o in objs: o.hide_render = False
    S.size = size; a = res["ao"].repeat(2, 0).repeat(2, 1); res["ao"] = (a + np.roll(a, 1, 0) + np.roll(a, 1, 1) + np.roll(a, (1, 1), (0, 1))) / 4
    lin = np.clip(res["base"][..., :3], 0, 1); srgb = np.where(lin <= 0.0031308, lin * 12.92, 1.055 * np.power(np.maximum(lin, 1e-8), 1 / 2.4) - 0.055)
    one = np.ones((size, size, 1), np.float32); save(f"{out}/{name}_{s}_BaseColor.png", np.concatenate([srgb, one], 2), True)
    save(f"{out}/{name}_{s}_Normal.png", np.concatenate([res["normal"][..., :3], one], 2), False)
    save(f"{out}/{name}_{s}_Mask.png", np.stack([res["metal"][..., 0], res["ao"][..., 0], np.ones((size, size), np.float32), 1 - res["rough"][..., 0]], 2), False)
    final = bpy.data.materials.new(f"{name}_{s}")
    for o in objs:
        o.data.materials.clear(); o.data.materials.append(final)
        for p in o.data.polygons: p.material_index = 0
