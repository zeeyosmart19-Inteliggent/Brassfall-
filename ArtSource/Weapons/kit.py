"""Shared modelling kit for every gun after the P12: worn metal and polymer materials, profiles, lathes, rails, grips, sights.
A gun file sets COLLECTION, then execs this. Barrel points along +Y, up is +Z, metres."""
import bpy, bmesh, math, sys
from mathutils import Vector
out, preview = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
col = bpy.data.collections.new(COLLECTION); scene.collection.children.link(col)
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

nodes_mat("P12_Paint", layered(PAINT, (0.42, 0.41, 0.4), PAINT_ROUGH, camo=len(PAINT) == 4, wear=PAINT_WEAR))
nodes_mat("P12_Polymer", layered(POLYMER, (0.09, 0.09, 0.09), (0.5, 0.72), bump=0.0012, wear=0.5))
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

def stamp(name, text, size, y, z, side, x=0.0186):
    """Maker's marks, raised a fraction of a millimetre like a real roll stamp."""
    cu = bpy.data.curves.new(name, "FONT"); cu.body = text; cu.size = size; cu.extrude = 0.00022; cu.align_x = "CENTER"; cu.align_y = "CENTER"; cu.space_character = 1.12; cu.resolution_u = 4
    o = bpy.data.objects.new(name, cu); scene.collection.objects.link(o); o.rotation_euler = (math.pi / 2, 0, math.pi / 2 * side); o.location = (side * (x - 0.00002), y, z)
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.convert(target="MESH"); finish(o, "P12_Blued", 0)
    for p in o.data.polygons: p.use_smooth = False

def bake_down(o, angle=38):
    """Applies bevels and cuts, then gives flat sides clean normals."""
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.convert(target="MESH")
    o.data.set_sharp_from_angle(angle=math.radians(angle)); tr = o.modifiers.new("Tri", "TRIANGULATE"); tr.ngon_method = "BEAUTY"; tr.min_vertices = 5; wn = o.modifiers.new("Normals", "WEIGHTED_NORMAL"); wn.keep_sharp = True; wn.weight = 80
    for c in [q for q in col.objects if q.name.startswith("cut_")]: bpy.data.objects.remove(c, do_unlink=True)
    return o
def box(y0, y1, z0, z1): return [(y0, z0), (y1, z0), (y1, z1), (y0, z1)]
def taper(o, rule):
    bm = bmesh.new(); bm.from_mesh(o.data)
    for v in bm.verts: v.co.x *= rule(v.co.y, v.co.z)
    bm.to_mesh(o.data); bm.free(); return o
def rail(y0, y1, z, name="Rail"):
    prism(name + "Base", [(y0, z), (y1, z), (y1, z + 0.0045), (y0, z + 0.0045)], 0.0165, "P12_Blued", 0.0007); n = int((y1 - y0) / 0.0107)
    for i in range(n): y = y0 + 0.0005 + i * 0.0107; prism(f"{name}Tooth{i:02}", [(y, z + 0.0043), (y + 0.0059, z + 0.0043), (y + 0.0055, z + 0.0100), (y + 0.0004, z + 0.0100)], 0.0212, "P12_Blued", 0.0008)
def torus(name, y, z, R, r, mat="P12_Blued", rot=(math.pi / 2, 0, 0), x=0.0): bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=64, minor_segments=18, location=(x, y, z), rotation=rot); bpy.context.object.name = name; return finish(bpy.context.object, mat, 0)
def pin(y, z, w, r=0.0021):
    o = lathe("Pin", [(-w - 0.0006, 0.0001), (-w - 0.0006, r * 0.8), (-w - 0.0002, r), (w + 0.0002, r), (w + 0.0006, r * 0.8), (w + 0.0006, 0.0001)], "P12_Steel", seg=24); o.rotation_euler = (0, 0, math.pi / 2); o.location = (0, y, z)
def pistol_grip(y=-0.043, z=-0.020, mat="P12_Polymer", length=0.112):
    """Swept grip with finger relief. The same shape on every gun, so one right-hand pose fits all."""
    s = []
    for k, (hw, hd, off) in enumerate([(0.0145, 0.0235, 0), (0.0148, 0.0225, 0), (0.0152, 0.0232, 0.001), (0.0150, 0.0225, 0), (0.0153, 0.0238, 0.001), (0.0158, 0.0252, 0), (0.0160, 0.0262, 0)]): s.append((k / 6, hw, hd, off))
    bm = bmesh.new(); rings = []
    for t, hw, hd, off in s:
        cy, cz = y - 0.014 - t * length * 0.36 + off, z - t * length; ring = []
        for i in range(32): a = i * math.tau / 32; c_, s_ = math.cos(a), math.sin(a); ring.append(bm.verts.new((hw * math.copysign(abs(c_) ** 0.74, c_), cy + hd * math.copysign(abs(s_) ** 0.8, s_), cz - 0.10 * hd * s_)))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for i in range(32): bm.faces.new((a[i], a[(i + 1) % 32], b[(i + 1) % 32], b[i]))
    bm.faces.new(rings[0]); bm.faces.new(rings[-1]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new("Grip"); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new("Grip", me); scene.collection.objects.link(o); finish(o, mat, 0.0012); m = o.modifiers.new("Sub", "SUBSURF"); m.levels = m.render_levels = 2
    for sd in (-1, 1):
        for i in range(5):   # raised grip ribs
            t = 0.24 + i * 0.13; cy, cz = y - 0.014 - t * length * 0.36, z - t * length; prism(f"GripRib{sd}{i}", [(cy - 0.013, cz - 0.0022), (cy + 0.010, cz - 0.0006), (cy + 0.010, cz + 0.0022), (cy - 0.013, cz + 0.0006)], 0.0016, "P12_Rubber", 0.0006, x=sd * 0.0151)
    return o
def trigger_group(y=0.0, z=-0.020, w=0.012):
    out_ = [(0.030 + y, z), (0.026 + y, z - 0.026), (0.012 + y, z - 0.034), (-0.030 + y, z - 0.034), (-0.040 + y, z - 0.020), (-0.040 + y, z)]; in_ = [(-0.036 + y, z), (-0.036 + y, z - 0.018), (-0.028 + y, z - 0.030), (0.010 + y, z - 0.030), (0.022 + y, z - 0.024), (0.026 + y, z)]
    prism("TriggerGuard", out_ + in_, w, "P12_Polymer", 0.0014); prism("Trigger", [(-0.018 + y, z), (-0.008 + y, z), (-0.006 + y, z - 0.012), (-0.009 + y, z - 0.024), (-0.012 + y, z - 0.0248), (-0.011 + y, z - 0.013)], 0.0062, "P12_Steel", 0.0012)
def glass_sight(y, z):
    """Small open sight: a hooded frame with thin glass. The aim point is 0.0195 above z."""
    b = prism("SightBase", [(y - 0.022, z), (y + 0.022, z), (y + 0.020, z + 0.008), (y + 0.004, z + 0.0095), (y - 0.020, z + 0.0085)], 0.026, "P12_Blued", 0.0015)
    f = prism("SightFrame", [(y + 0.004, z + 0.006), (y + 0.014, z + 0.006), (y + 0.0105, z + 0.034), (y + 0.0035, z + 0.036), (y + 0.0005, z + 0.030)], 0.031, "P12_Blued", 0.0022); cut(f, prism("cut_glass", [(y - 0.02, z + 0.0092), (y + 0.03, z + 0.0092), (y + 0.03, z + 0.0308), (y - 0.02, z + 0.0308)], 0.0245, "P12_Steel", 0.004)); bake_down(f)
    for s in (-1, 1): o = lathe("SightKnob", [(0, 0.0001), (0, 0.0042), (0.0032, 0.0042), (0.0036, 0.0036), (0.0036, 0.0001)], "P12_Steel", seg=20); o.rotation_euler = (0, 0, -math.pi / 2 * s); o.location = (s * 0.013, y - 0.010, z + 0.0045)
def curved_mag(y, z, w, depth, length, curve, mat="P12_Polymer", ribs=5):
    """Magazine as one moving part. It leaves the well straight and bends forward."""
    n = 14; front, back = [], []
    for i in range(n + 1): t = i / n; dy = curve * t * t; dz = -length * t; front.append((y + depth / 2 + dy, z + dz)); back.append((y - depth / 2 + dy + curve * 0.10 * t, z + dz))
    prism("Magazine", back[::-1] + front, w, mat, 0.0022)
    for k in range(ribs): t = 0.42 + k * 0.105; dy = curve * t * t; c_ = y + dy; prism("Magazine", [(c_ - depth * 0.40, z - length * t - 0.0016), (c_ + depth * 0.40, z - length * t - 0.0016), (c_ + depth * 0.40, z - length * t + 0.0016), (c_ - depth * 0.40, z - length * t + 0.0016)], w + 0.0022, mat, 0.0007)
    c_ = y + curve; prism("Magazine", [(c_ - depth * 0.56, z - length - 0.008), (c_ + depth * 0.56, z - length - 0.006), (c_ + depth * 0.56, z - length + 0.004), (c_ - depth * 0.56, z - length + 0.004)], w + 0.005, "P12_Rubber", 0.002)
