"""Varrow P12: original pump shotgun for Brassfall. Barrel points along +Y, up is +Z, units are metres.
Run: Blender -b --factory-startup --python varrow_p12.py -- <out.blend> <preview.png>"""
import bpy, bmesh, math, sys
from mathutils import Vector
out, preview = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
col = bpy.data.collections.new("VarrowP12"); scene.collection.children.link(col)
MATS = {}

def nodes_mat(name, build):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    build(nt, bsdf); MATS[name] = m; return m

def noise(nt, scale, detail=6, vec=None):
    n = nt.nodes.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = detail
    if vec: nt.links.new(vec, n.inputs["Vector"])
    return n

def ramp(nt, src, stops):
    r = nt.nodes.new("ShaderNodeValToRGB"); e = r.color_ramp.elements
    while len(e) < len(stops): e.new(0.5)
    for el, (p, c) in zip(e, stops): el.position = p; el.color = c if len(c) == 4 else (*c, 1)
    nt.links.new(src, r.inputs["Fac"]); return r

def mix(nt, fac, a, b):
    m = nt.nodes.new("ShaderNodeMix"); m.data_type = "RGBA"
    ca, cb = [s for s in m.inputs if s.type == "RGBA"][:2]
    nt.links.new(fac, m.inputs[0])
    for s, v in ((ca, a), (cb, b)):
        if hasattr(v, "links"): nt.links.new(v, s)
        else: s.default_value = (*v, 1)
    return [o for o in m.outputs if o.type == "RGBA"][0]

def layered(colors, metal_under, rough, bump=0.0002, camo=False, wear=1.0):
    """Base metal shows through paint where edges are sharp and handling would rub."""
    def build(nt, b):
        L = nt.links; co = nt.nodes.new("ShaderNodeTexCoord").outputs["Object"]
        if camo:   # original broken-block finish: stretched, stepped cells in cold grey and bone
            mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (230, 120, 230); L.new(co, mp.inputs["Vector"])
            sn = nt.nodes.new("ShaderNodeVectorMath"); sn.operation = "FLOOR"; L.new(mp.outputs[0], sn.inputs[0])
            n = noise(nt, 0.13, 5, sn.outputs[0]); r = ramp(nt, n.outputs[0], [(0.0, colors[0]), (0.44, colors[1]), (0.53, colors[2]), (0.62, colors[3])]); r.color_ramp.interpolation = "CONSTANT"
            paint = r.outputs[0]
        else:
            paint = ramp(nt, noise(nt, 35, 4, co).outputs[0], [(0.35, colors[0]), (0.65, colors[1])]).outputs[0]
        geo = nt.nodes.new("ShaderNodeNewGeometry"); bev = nt.nodes.new("ShaderNodeBevel"); bev.samples = 6; bev.inputs["Radius"].default_value = 0.0026
        dot = nt.nodes.new("ShaderNodeVectorMath"); dot.operation = "DOT_PRODUCT"; L.new(bev.outputs[0], dot.inputs[0]); L.new(geo.outputs["Normal"], dot.inputs[1])
        inv = nt.nodes.new("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1; L.new(dot.outputs["Value"], inv.inputs[1])
        brk = noise(nt, 160, 8, co); mul = nt.nodes.new("ShaderNodeMath"); mul.operation = "MULTIPLY"; L.new(inv.outputs[0], mul.inputs[0]); L.new(brk.outputs[0], mul.inputs[1])
        w = ramp(nt, mul.outputs[0], [(0.004 / wear, (0, 0, 0)), (0.016 / wear, (1, 1, 1))]).outputs[0]
        ms = nt.nodes.new("ShaderNodeMapping"); ms.inputs["Scale"].default_value = (900, 14, 420); ms.inputs["Rotation"].default_value = (0.25, 0, 0.1); L.new(co, ms.inputs["Vector"])
        scr = ramp(nt, noise(nt, 1.0, 2, ms.outputs[0]).outputs[0], [(0.70, (0, 0, 0)), (0.735, (1, 1, 1))]).outputs[0]
        patch = ramp(nt, noise(nt, 22, 3, co).outputs[0], [(0.52, (0, 0, 0)), (0.66, (1, 1, 1))]).outputs[0]
        ml = nt.nodes.new("ShaderNodeMath"); ml.operation = "MULTIPLY"; L.new(scr, ml.inputs[0]); L.new(patch, ml.inputs[1])
        sc = nt.nodes.new("ShaderNodeMath"); sc.operation = "MULTIPLY"; L.new(ml.outputs[0], sc.inputs[0]); sc.inputs[1].default_value = 0.75 * wear
        mx = nt.nodes.new("ShaderNodeMath"); mx.operation = "MAXIMUM"; L.new(w, mx.inputs[0]); L.new(sc.outputs[0], mx.inputs[1]); w = mx.outputs[0]
        grime = ramp(nt, noise(nt, 14, 9, co).outputs[0], [(0.35, (0.62, 0.58, 0.52)), (0.6, (1, 1, 1))]).outputs[0]
        gm = nt.nodes.new("ShaderNodeMix"); gm.data_type = "RGBA"; gm.blend_type = "MULTIPLY"; gm.inputs[0].default_value = 0.7; ga, gb = [x for x in gm.inputs if x.type == "RGBA"][:2]; L.new(paint, ga); L.new(grime, gb); paint = [o for o in gm.outputs if o.type == "RGBA"][0]
        L.new(mix(nt, w, paint, metal_under), b.inputs["Base Color"]); L.new(w, b.inputs["Metallic"])
        L.new(ramp(nt, noise(nt, 60, 8, co).outputs[0], [(0.3, (rough[0],) * 3), (0.7, (rough[1],) * 3)]).outputs[0], b.inputs["Roughness"])
        bp = nt.nodes.new("ShaderNodeBump"); bp.inputs["Distance"].default_value = bump; bp.inputs["Strength"].default_value = 0.35; L.new(noise(nt, 900, 3, co).outputs[0], bp.inputs["Height"]); L.new(bp.outputs[0], b.inputs["Normal"])
    return build

def steel(c, r0, r1):
    def build(nt, b):
        co = nt.nodes.new("ShaderNodeTexCoord").outputs["Object"]; b.inputs["Metallic"].default_value = 1
        nt.links.new(ramp(nt, noise(nt, 45, 8, co).outputs[0], [(0.3, [x * 0.8 for x in c]), (0.7, c)]).outputs[0], b.inputs["Base Color"])
        nt.links.new(ramp(nt, noise(nt, 120, 8, co).outputs[0], [(0.3, (r0,) * 3), (0.72, (r1,) * 3)]).outputs[0], b.inputs["Roughness"])
    return build

nodes_mat("P12_Paint", layered([(0.055, 0.062, 0.07), (0.17, 0.185, 0.2), (0.36, 0.365, 0.36), (0.56, 0.54, 0.49)], (0.42, 0.41, 0.4), (0.42, 0.62), camo=True, wear=1.7))
nodes_mat("P12_Polymer", layered([(0.018, 0.019, 0.02), (0.035, 0.036, 0.037)], (0.09, 0.09, 0.09), (0.5, 0.72), bump=0.0012, wear=0.5))
nodes_mat("P12_Steel", steel((0.36, 0.355, 0.35), 0.18, 0.4)); nodes_mat("P12_Blued", steel((0.05, 0.053, 0.06), 0.24, 0.45))
nodes_mat("P12_Rubber", layered([(0.012, 0.012, 0.012), (0.02, 0.02, 0.02)], (0.03, 0.03, 0.03), (0.78, 0.92), wear=0.2))

def finish(o, mat, bevel=0.0012, seg=3):
    for c in o.users_collection: c.objects.unlink(o)
    col.objects.link(o); o.data.materials.clear(); o.data.materials.append(MATS[mat])
    for p in o.data.polygons: p.use_smooth = True
    if bevel:
        m = o.modifiers.new("Bevel", "BEVEL"); m.width = bevel; m.segments = seg; m.limit_method = "ANGLE"; m.angle_limit = math.radians(32); m.harden_normals = True
    return o

def prism(name, pts, width, mat, bevel=0.0012, x=0.0):
    """Extrudes a side profile given as (y, z) points."""
    bm = bmesh.new(); f = bm.faces.new([bm.verts.new((x - width / 2, y, z)) for y, z in pts])
    r = bmesh.ops.extrude_face_region(bm, geom=[f]); bmesh.ops.translate(bm, vec=(width, 0, 0), verts=[v for v in r["geom"] if isinstance(v, bmesh.types.BMVert)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); return finish(o, mat, bevel)

def lathe(name, prof, mat, z=0.0, x=0.0, seg=64, bevel=0.0):
    """Spins (y, radius) pairs around the barrel axis."""
    bm = bmesh.new(); rings = [[bm.verts.new((x + r * math.sin(a), y, z + r * math.cos(a))) for a in (i * math.tau / seg for i in range(seg))] for y, r in prof]
    for a, b in zip(rings, rings[1:]):
        for i in range(seg): bm.faces.new((a[i], a[(i + 1) % seg], b[(i + 1) % seg], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); return finish(o, mat, bevel)

def loft(name, sections, mat, seg=40, sub=2):
    """Skins rounded cross-sections: (y, centre z, half width, half height, squareness)."""
    bm = bmesh.new(); rings = []
    for y, z, hw, hh, sq in sections:
        ring = []
        for i in range(seg):
            a = i * math.tau / seg; c, s = math.cos(a), math.sin(a); e = 2 / sq
            ring.append(bm.verts.new((hw * math.copysign(abs(c) ** e, c), y, z + hh * math.copysign(abs(s) ** e, s))))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for i in range(seg): bm.faces.new((a[i], a[(i + 1) % seg], b[(i + 1) % seg], b[i]))
    bm.faces.new(rings[0]); bm.faces.new(rings[-1]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); finish(o, mat, 0)
    m = o.modifiers.new("Sub", "SUBSURF"); m.levels = sub; m.render_levels = sub; return o

def cut(target, cutter):
    m = target.modifiers.new("Cut", "BOOLEAN"); m.object = cutter; m.operation = "DIFFERENCE"; m.solver = "EXACT"
    cutter.hide_render = True; cutter.display_type = "WIRE"

def screw(name, y, z, side, r=0.0036):
    o = lathe(name, [(0, 0.0001), (0, r * 0.5), (0.0011, r * 0.5), (0.0011, r * 0.8), (0.0006, r), (-0.002, r)], "P12_Steel", seg=24)
    o.rotation_euler = (0, 0, -math.pi / 2 * side); o.location = (side * 0.0188, y, z); return o

BZ, TZ = 0.034, 0.004    # heights of barrel and magazine tube
rec = prism("Receiver", [(-0.105, -0.022), (-0.112, 0.012), (-0.098, 0.041), (-0.07, 0.055), (0.085, 0.055), (0.098, 0.05), (0.1, -0.016), (0.07, -0.024), (-0.07, -0.026)], 0.037, "P12_Paint", 0.0035)
bm = bmesh.new(); bm.from_mesh(rec.data)
for v in bm.verts:
    if v.co.z > 0.045: v.co.x *= 0.62
    if v.co.y < -0.09: v.co.x *= 0.88
bm.to_mesh(rec.data); bm.free(); rec.modifiers["Bevel"].width = 0.0055; rec.modifiers["Bevel"].segments = 6; rec.modifiers["Bevel"].angle_limit = math.radians(18)
cut(rec, prism("cut_port", [(-0.012, 0.018), (0.062, 0.018), (0.066, 0.024), (0.066, 0.043), (-0.012, 0.043)], 0.02, "P12_Steel", 0, x=0.0165))
cut(rec, prism("cut_load", [(-0.045, -0.04), (0.05, -0.04), (0.05, -0.012), (-0.045, -0.012)], 0.022, "P12_Steel", 0))
for i in range(4): cut(rec, prism(f"cut_line{i}", [(-0.088 + i * 0.011, 0.0), (-0.084 + i * 0.011, 0.0), (-0.074 + i * 0.011, 0.034), (-0.078 + i * 0.011, 0.034)], 0.0024, "P12_Steel", 0, x=0.0185))
# Rounded edges first, then the cuts, then clean normals: no stretched slivers across the flat sides.
bpy.ops.object.select_all(action="DESELECT"); rec.select_set(True); bpy.context.view_layer.objects.active = rec; bpy.ops.object.convert(target="MESH")
rec.data.set_sharp_from_angle(angle=math.radians(38)); tr = rec.modifiers.new("Tri", "TRIANGULATE"); tr.ngon_method = "BEAUTY"; tr.min_vertices = 5; wn = rec.modifiers.new("Normals", "WEIGHTED_NORMAL"); wn.keep_sharp = True; wn.weight = 80
for c in [o for o in col.objects if o.name.startswith("cut_")]: bpy.data.objects.remove(c, do_unlink=True)

def stamp(name, text, size, y, z, side):
    """Maker's marks, raised a fraction of a millimetre like a real roll stamp."""
    cu = bpy.data.curves.new(name, "FONT"); cu.body = text; cu.size = size; cu.extrude = 0.00022; cu.align_x = "CENTER"; cu.align_y = "CENTER"; cu.space_character = 1.12; cu.resolution_u = 4
    o = bpy.data.objects.new(name, cu); scene.collection.objects.link(o); o.rotation_euler = (math.pi / 2, 0, math.pi / 2 * side); o.location = (side * 0.01858, y, z)
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.convert(target="MESH"); finish(o, "P12_Blued", 0)
    for p in o.data.polygons: p.use_smooth = False
stamp("StampL1", "VARROW", 0.0125, 0.045, 0.030, -1); stamp("StampL2", "P12  12 GA", 0.0052, 0.045, 0.0195, -1); stamp("StampR", "KORROW ARMS CO  NO 04417", 0.0042, 0.028, 0.0095, 1)
prism("Bolt", [(-0.03, 0.019), (0.064, 0.019), (0.064, 0.042), (-0.03, 0.042)], 0.026, "P12_Steel", 0.002)
prism("Lifter", [(-0.042, -0.014), (0.046, -0.02), (0.046, -0.017), (-0.042, -0.009)], 0.019, "P12_Steel", 0.0008)
lathe("Barrel", [(0.09, 0.0145), (0.13, 0.0145), (0.15, 0.0125), (0.545, 0.0112), (0.553, 0.0112), (0.556, 0.0108), (0.556, 0.0095), (0.553, 0.0092), (0.40, 0.0092)], "P12_Paint", BZ)
lathe("Clamp", [(0.448, 0.0123), (0.448, 0.0145), (0.45, 0.0153), (0.466, 0.0153), (0.468, 0.0145), (0.468, 0.0123)], "P12_Blued", BZ)
lathe("MagTube", [(0.09, 0.0125), (0.452, 0.0125)], "P12_Blued", TZ)
lathe("MagCap", [(0.45, 0.0125), (0.45, 0.0148), (0.453, 0.0155), (0.474, 0.0155), (0.482, 0.013), (0.484, 0.008), (0.484, 0.0001)], "P12_Blued", TZ)
prism("ClampWeb", [(0.45, TZ + 0.01), (0.466, TZ + 0.01), (0.466, BZ - 0.01), (0.45, BZ - 0.01)], 0.008, "P12_Blued", 0.001)
prof = [(0.175, 0.0135), (0.175, 0.0195), (0.179, 0.0215)]
for i in range(11):
    y = 0.19 + i * 0.0135; prof += [(y, 0.0222), (y + 0.002, 0.0192), (y + 0.0062, 0.0192), (y + 0.0082, 0.0222)]
lathe("Pump", prof + [(0.345, 0.0218), (0.35, 0.0195), (0.35, 0.0135)], "P12_Polymer", TZ - 0.001, seg=72)
for s in (-1, 1): prism(f"ActionBar{s}", [(0.05, 0.004), (0.18, 0.004), (0.18, 0.012), (0.05, 0.012)], 0.0022, "P12_Steel", 0.0005, x=s * 0.0145)
loft("Stock", [(-0.095, 0.014, 0.0165, 0.026, 3.2), (-0.12, 0.008, 0.0165, 0.024, 2.8), (-0.15, -0.006, 0.0165, 0.0225, 2.4), (-0.19, -0.018, 0.0172, 0.027, 2.4), (-0.235, -0.024, 0.0185, 0.039, 2.6), (-0.30, -0.033, 0.0195, 0.052, 2.8), (-0.375, -0.043, 0.0198, 0.0625, 3.0), (-0.43, -0.049, 0.0198, 0.068, 3.2), (-0.436, -0.0495, 0.0196, 0.0675, 3.2)], "P12_Paint")
loft("ButtPad", [(-0.434, -0.0495, 0.0198, 0.0682, 3.2), (-0.439, -0.05, 0.0204, 0.069, 3.2), (-0.452, -0.051, 0.0204, 0.0688, 3.2), (-0.459, -0.0518, 0.018, 0.064, 3.0)], "P12_Rubber")
g_out = [(0.02, -0.02), (0.014, -0.05), (-0.002, -0.0585), (-0.046, -0.0585), (-0.062, -0.047), (-0.07, -0.02)]; g_in = [(-0.062, -0.02), (-0.056, -0.044), (-0.044, -0.0535), (-0.003, -0.0535), (0.009, -0.047), (0.014, -0.02)]
prism("TriggerGuard", g_out + g_in, 0.012, "P12_Polymer", 0.0014)
prism("Trigger", [(-0.026, -0.02), (-0.016, -0.02), (-0.0145, -0.033), (-0.0175, -0.045), (-0.0205, -0.0458), (-0.0195, -0.034)], 0.0062, "P12_Steel", 0.0012)
prism("Safety", [(-0.055, -0.014), (-0.047, -0.014), (-0.047, -0.006), (-0.055, -0.006)], 0.041, "P12_Steel", 0.0015)
rail = prism("RailBase", [(-0.075, 0.0535), (0.082, 0.0535), (0.082, 0.058), (-0.075, 0.058)], 0.0165, "P12_Blued", 0.0007)
for i in range(15): prism(f"RailTooth{i:02}", [(-0.0745 + i * 0.0107, 0.0578), (-0.0686 + i * 0.0107, 0.0578), (-0.0690 + i * 0.0107, 0.0635), (-0.0741 + i * 0.0107, 0.0635)], 0.0212, "P12_Blued", 0.0008)
bpy.ops.mesh.primitive_torus_add(major_radius=0.0098, minor_radius=0.0017, major_segments=64, minor_segments=20, location=(0, -0.052, 0.0835), rotation=(math.pi / 2, 0, 0)); bpy.context.object.name = "RingSight"; finish(bpy.context.object, "P12_Blued", 0)
prism("RingBase", [(-0.064, 0.0625), (-0.04, 0.0625), (-0.043, 0.069), (-0.049, 0.0745), (-0.055, 0.0745), (-0.061, 0.069)], 0.013, "P12_Blued", 0.0012)
prism("FrontPost", [(0.53, BZ + 0.009), (0.55, BZ + 0.009), (0.5445, BZ + 0.0375), (0.5405, BZ + 0.0375)], 0.0026, "P12_Blued", 0.0006)
for s in (-1, 1): prism(f"FrontEar{s}", [(0.529, BZ + 0.008), (0.551, BZ + 0.008), (0.548, BZ + 0.031), (0.536, BZ + 0.031)], 0.0018, "P12_Blued", 0.0006, x=s * 0.0068)
for s in (-1, 1):
    for i, (y, z) in enumerate([(-0.086, -0.008), (0.03, -0.006), (0.084, 0.0)]): screw(f"Screw{s}_{i}", y, z, s)
# Small hardware that makes it read as a real tool: sling loops, take-down pins, gas-tight collar, checkered wrist
for y, z, s in ((-0.335, -0.098, 1), (0.462, -0.017, 1)):
    bpy.ops.mesh.primitive_torus_add(major_radius=0.0095, minor_radius=0.0013, major_segments=48, minor_segments=14, location=(0, y, z), rotation=(0, math.pi / 2, 0)); bpy.context.object.name = "SlingLoop"; finish(bpy.context.object, "P12_Blued", 0)
    prism("SlingBase", [(y - 0.005, z + 0.007), (y + 0.005, z + 0.007), (y + 0.0035, z + 0.016), (y - 0.0035, z + 0.016)], 0.007, "P12_Blued", 0.001)
for y, z in ((-0.03, -0.0185), (0.062, -0.0165)):
    o = lathe("Pin", [(-0.0192, 0.0001), (-0.0192, 0.0017), (-0.0188, 0.0021), (0.0188, 0.0021), (0.0192, 0.0017), (0.0192, 0.0001)], "P12_Steel", seg=24); o.rotation_euler = (0, 0, math.pi / 2); o.location = (0, y, z)
lathe("Collar", [(0.099, 0.0148), (0.099, 0.0172), (0.101, 0.0180), (0.104, 0.0180), (0.1055, 0.0168), (0.107, 0.0168), (0.1085, 0.0180), (0.1115, 0.0180), (0.1135, 0.0172), (0.1135, 0.0148)], "P12_Blued", BZ, seg=96)
bpy.ops.wm.save_as_mainfile(filepath=out)

# Preview from a first-person position in low, warm light.
scene.render.engine = "CYCLES"; scene.cycles.samples = 48; scene.cycles.use_denoising = True
try:
    p = bpy.context.preferences.addons["cycles"].preferences; p.compute_device_type = "METAL"; p.get_devices()
    for d in p.devices: d.use = True
    scene.cycles.device = "GPU"
except Exception as e: print("GPU not used:", e)
w = bpy.data.worlds.new("W"); scene.world = w; w.use_nodes = True; bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND"); env = w.node_tree.nodes.new("ShaderNodeTexEnvironment"); env.image = bpy.data.images.load(sys.argv[sys.argv.index("--") + 3]); tc = w.node_tree.nodes.new("ShaderNodeTexCoord"); mp = w.node_tree.nodes.new("ShaderNodeMapping"); mp.inputs["Rotation"].default_value = (0, 0, math.radians(float(sys.argv[sys.argv.index("--") + 4]))); w.node_tree.links.new(tc.outputs["Generated"], mp.inputs["Vector"]); w.node_tree.links.new(mp.outputs[0], env.inputs["Vector"]); w.node_tree.links.new(env.outputs[0], bg.inputs[0]); bg.inputs[1].default_value = 1.0; scene.view_settings.view_transform = "AgX"; scene.view_settings.look = "AgX - Medium High Contrast"
def area(loc, target, size, power, color):
    d = bpy.data.lights.new("A", "AREA"); d.size = size; d.energy = power; d.color = color; o = bpy.data.objects.new("A", d); o.location = loc; o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler(); scene.collection.objects.link(o)
area((-1.1, 1.5, 0.75), (0, 0.1, 0), 0.35, 30, (1, 0.7, 0.42))
def shot(loc, target, lens, path):
    c = bpy.data.cameras.new("C"); c.lens = lens; c.clip_start = 0.01; o = bpy.data.objects.new("C", c); o.location = loc; o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler(); scene.collection.objects.link(o); scene.camera = o; c.dof.use_dof = True; c.dof.focus_distance = 0.45 if "_fp" in path else (Vector(target) - Vector(loc)).length; c.dof.aperture_fstop = 4.0
    scene.render.resolution_x, scene.render.resolution_y = 1600, 900; scene.render.filepath = path; bpy.ops.render.render(write_still=True)
shot((-0.95, 0.06, 0.16), (0, 0.045, 0.0), 32, preview.replace(".png", "_side.png")); shot((-0.17, -0.42, 0.21), (0.0, 0.16, 0.02), 30, preview.replace(".png", "_fp.png"))
dg = bpy.context.evaluated_depsgraph_get(); print("TRIS", sum(len(o.evaluated_get(dg).to_mesh().loop_triangles) for o in col.objects if o.type == "MESH" and not o.hide_render))
