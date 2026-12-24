"""Shared modelling kit for every gun: worn metal and polymer materials, profiles, lathes, rails, grips, sights.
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

SOOT = globals().get("SOOT", [])   # places blackened by powder: (y, z, radius)
def math_(nt, op, a, b=None, clamp=False):
    n = nt.nodes.new("ShaderNodeMath"); n.operation = op; n.use_clamp = clamp
    for s_, v in zip(n.inputs, (a, b)):
        if v is None: continue
        if hasattr(v, "links"): nt.links.new(v, s_)
        else: s_.default_value = v
    return n.outputs[0]
def stretched(nt, co, scale, rot=(0.25, 0, 0.1)):
    m = nt.nodes.new("ShaderNodeMapping"); m.inputs["Scale"].default_value = scale; m.inputs["Rotation"].default_value = rot; nt.links.new(co, m.inputs["Vector"]); return m.outputs[0]
def surface(nt, b, co, base, metal, rough, wear, bare, grain, depth, dust=1.0, stipple=False):
    """What every material shares: worn edges down to the metal, fine scratches, finger marks, dust in the corners, powder soot, and a small true radius on every edge."""
    L = nt.links; geo = nt.nodes.new("ShaderNodeNewGeometry")
    def edges(radius, lo, hi):
        v = nt.nodes.new("ShaderNodeBevel"); v.samples = 8; v.inputs["Radius"].default_value = radius; d = nt.nodes.new("ShaderNodeVectorMath"); d.operation = "DOT_PRODUCT"; L.new(v.outputs[0], d.inputs[0]); L.new(geo.outputs["Normal"], d.inputs[1])
        return ramp(nt, math_(nt, "MULTIPLY", math_(nt, "SUBTRACT", 1.0, d.outputs["Value"]), noise(nt, 210, 10, co).outputs[0]), [(lo / max(wear, 0.05), (0, 0, 0)), (hi / max(wear, 0.05), (1, 1, 1))]).outputs[0], v
    worn, _ = edges(0.0016, 0.006, 0.024)
    cloud = noise(nt, 26, 5, co).outputs[0]; fine = ramp(nt, noise(nt, 1.0, 2, stretched(nt, co, (1500, 18, 640))).outputs[0], [(0.705, (0, 0, 0)), (0.73, (1, 1, 1))]).outputs[0]; cross = ramp(nt, noise(nt, 1.0, 2, stretched(nt, co, (900, 60, 1300), (0.9, 0.3, 0.5))).outputs[0], [(0.725, (0, 0, 0)), (0.745, (1, 1, 1))]).outputs[0]
    scratch = math_(nt, "MULTIPLY", math_(nt, "MAXIMUM", fine, cross), ramp(nt, cloud, [(0.50, (0, 0, 0)), (0.66, (1, 1, 1))]).outputs[0]); scratch = math_(nt, "MULTIPLY", scratch, 0.55 * wear)
    gone = math_(nt, "MAXIMUM", worn, scratch)
    ao = nt.nodes.new("ShaderNodeAmbientOcclusion"); ao.samples = 12; ao.inputs["Distance"].default_value = 0.007
    dirt = math_(nt, "MULTIPLY", ramp(nt, ao.outputs["AO"], [(0.30, (1, 1, 1)), (0.86, (0, 0, 0))]).outputs[0], ramp(nt, noise(nt, 70, 8, co).outputs[0], [(0.30, (0.25,) * 3), (0.62, (1, 1, 1))]).outputs[0]); dirt = math_(nt, "MULTIPLY", dirt, 0.62 * dust)
    tone = nt.nodes.new("ShaderNodeMix"); tone.data_type = "RGBA"; tone.blend_type = "MULTIPLY"; tone.inputs[0].default_value = 1.0; ta, tb = [x for x in tone.inputs if x.type == "RGBA"][:2]; L.new(ramp(nt, noise(nt, 11, 9, co).outputs[0], [(0.34, (0.74, 0.73, 0.71)), (0.62, (1, 1, 1))]).outputs[0], tb)
    if hasattr(base, "links"): L.new(base, ta)
    else: ta.default_value = (*base, 1)
    color = mix(nt, dirt, mix(nt, gone, [o for o in tone.outputs if o.type == "RGBA"][0], bare), (0.066, 0.056, 0.043))
    shine = ramp(nt, noise(nt, 48, 8, co).outputs[0], [(0.28, (rough[0],) * 3), (0.72, (rough[1],) * 3)]).outputs[0]; marks = ramp(nt, noise(nt, 19, 12, co).outputs[0], [(0.47, (0, 0, 0)), (0.60, (1, 1, 1))]).outputs[0]
    r = math_(nt, "SUBTRACT", shine, math_(nt, "MULTIPLY", marks, 0.07)); r = math_(nt, "ADD", math_(nt, "MULTIPLY", r, math_(nt, "SUBTRACT", 1.0, gone)), math_(nt, "MULTIPLY", gone, 0.30)); r = math_(nt, "ADD", r, math_(nt, "MULTIPLY", dirt, 0.35), True)
    if SOOT:
        sep = nt.nodes.new("ShaderNodeSeparateXYZ"); L.new(co, sep.inputs[0]); total = 0.0
        for y, z, rad in SOOT:
            dy, dz = math_(nt, "SUBTRACT", sep.outputs[1], y), math_(nt, "SUBTRACT", sep.outputs[2], z); d2 = math_(nt, "SQRT", math_(nt, "ADD", math_(nt, "MULTIPLY", dy, dy), math_(nt, "MULTIPLY", dz, dz))); total = math_(nt, "MAXIMUM", total, math_(nt, "SUBTRACT", 1.0, math_(nt, "DIVIDE", d2, rad), True))
        soot = math_(nt, "MULTIPLY", total, ramp(nt, noise(nt, 90, 9, co).outputs[0], [(0.3, (0.3,) * 3), (0.65, (1, 1, 1))]).outputs[0]); color = mix(nt, math_(nt, "MULTIPLY", soot, 0.8), color, (0.010, 0.0095, 0.009)); r = math_(nt, "ADD", r, math_(nt, "MULTIPLY", soot, 0.22), True)
    L.new(color, b.inputs["Base Color"]); L.new(r, b.inputs["Roughness"])
    if metal >= 1: L.new(math_(nt, "SUBTRACT", 1.0, dirt), b.inputs["Metallic"])
    else: L.new(math_(nt, "MULTIPLY", gone if metal == 0 else 0.0, math_(nt, "SUBTRACT", 1.0, dirt)), b.inputs["Metallic"])
    round_ = nt.nodes.new("ShaderNodeBevel"); round_.samples = 8; round_.inputs["Radius"].default_value = 0.00045
    if stipple:   # moulded grip texture: small rounded pips
        v = nt.nodes.new("ShaderNodeTexVoronoi"); v.inputs["Scale"].default_value = 620; v.inputs["Randomness"].default_value = 0.55; L.new(co, v.inputs["Vector"]); height = ramp(nt, v.outputs["Distance"], [(0.10, (1, 1, 1)), (0.52, (0, 0, 0))]).outputs[0]
    else: height = noise(nt, grain, 4, co).outputs[0]
    bp = nt.nodes.new("ShaderNodeBump"); bp.inputs["Distance"].default_value = depth; bp.inputs["Strength"].default_value = 0.6; L.new(height, bp.inputs["Height"]); L.new(round_.outputs[0], bp.inputs["Normal"])
    b2 = nt.nodes.new("ShaderNodeBump"); b2.invert = True; b2.inputs["Distance"].default_value = 0.00006; b2.inputs["Strength"].default_value = 0.7; L.new(gone, b2.inputs["Height"]); L.new(bp.outputs[0], b2.inputs["Normal"]); L.new(b2.outputs[0], b.inputs["Normal"])

def layered(colors, bare, rough, grain=1500, depth=0.00005, camo=False, wear=1.0, dust=1.0, stipple=False, metal=0):
    """Paint, anodising or plastic. metal 0 shows bare metal where it is worn, 0.5 stays plastic."""
    def build(nt, b):
        co = nt.nodes.new("ShaderNodeTexCoord").outputs["Object"]
        if camo:   # original broken-block finish: stretched, stepped cells in cold grey and bone
            mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (300, 165, 300); nt.links.new(co, mp.inputs["Vector"]); sn = nt.nodes.new("ShaderNodeVectorMath"); sn.operation = "FLOOR"; nt.links.new(mp.outputs[0], sn.inputs[0])
            r = ramp(nt, noise(nt, 0.105, 5, sn.outputs[0]).outputs[0], [(0.0, colors[0]), (0.44, colors[1]), (0.53, colors[2]), (0.62, colors[3])]); r.color_ramp.interpolation = "CONSTANT"; paint = r.outputs[0]
        else: paint = ramp(nt, noise(nt, 35, 4, co).outputs[0], [(0.35, colors[0]), (0.65, colors[1])]).outputs[0]
        surface(nt, b, co, paint, metal, rough, wear, bare, grain, depth, dust, stipple)
    return build
def steel(c, r0, r1, bare=(0.46, 0.45, 0.44), wear=0.8, grain=1100, depth=0.00003, dust=0.7):
    def build(nt, b):
        co = nt.nodes.new("ShaderNodeTexCoord").outputs["Object"]; surface(nt, b, co, ramp(nt, noise(nt, 45, 8, co).outputs[0], [(0.3, [x * 0.82 for x in c]), (0.7, c)]).outputs[0], 1, (r0, r1), wear, bare, grain, depth, dust)
    return build
def plain(c, metal, rough):
    def build(nt, b): b.inputs["Base Color"].default_value = (*c, 1); b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    return build

nodes_mat("P12_Paint", layered(PAINT, (0.50, 0.49, 0.475), PAINT_ROUGH, camo=len(PAINT) == 4, wear=PAINT_WEAR))
nodes_mat("P12_Polymer", layered(POLYMER, [min(1, x * 2.1 + 0.02) for x in POLYMER[1]], (0.50, 0.66), grain=1050, depth=0.00016, wear=0.45, metal=0.5))
nodes_mat("P12_Grip", layered(POLYMER, [min(1, x * 1.8 + 0.02) for x in POLYMER[1]], (0.60, 0.76), depth=0.0007, wear=0.35, metal=0.5, stipple=True))
nodes_mat("P12_Steel", steel((0.40, 0.395, 0.385), 0.22, 0.38)); nodes_mat("P12_Blued", steel((0.040, 0.042, 0.047), 0.27, 0.42, wear=1.1)); nodes_mat("P12_Park", steel((0.085, 0.086, 0.084), 0.46, 0.60, wear=1.2, grain=1700, depth=0.00007))
nodes_mat("P12_Brass", steel((0.72, 0.49, 0.20), 0.18, 0.34, (0.80, 0.60, 0.30), 0.3)); nodes_mat("P12_Copper", steel((0.62, 0.30, 0.16), 0.22, 0.36, (0.75, 0.42, 0.25), 0.3))
nodes_mat("P12_Rubber", layered([(0.013, 0.013, 0.013), (0.021, 0.021, 0.021)], (0.04, 0.04, 0.04), (0.74, 0.88), grain=700, depth=0.00012, wear=0.2, dust=1.4, metal=0.5))
nodes_mat("P12_Hull", layered([(0.30, 0.018, 0.014), (0.36, 0.024, 0.018)], (0.42, 0.08, 0.06), (0.30, 0.46), wear=0.3, metal=0.5)); nodes_mat("P12_Mark", plain((0.52, 0.52, 0.50), 0, 0.6)); nodes_mat("P12_RedMark", plain((0.55, 0.03, 0.02), 0, 0.5)); nodes_mat("P12_Glow", plain((0.45, 0.62, 0.36), 0, 0.3)); nodes_mat("P12_Lens", plain((0.030, 0.018, 0.055), 0.9, 0.05)); nodes_mat("P12_Black", plain((0.004, 0.004, 0.004), 0, 0.9))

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

# ---- Fine parts ----
from mathutils import Matrix
def V3(*a): return Vector(a)
def place(o, p, d, spin=0.0): o.matrix_world = Matrix.Translation(Vector(p)) @ Vector(d).normalized().to_track_quat("Y", "Z").to_matrix().to_4x4() @ Matrix.Rotation(spin, 4, "Y"); return o
def smooth(pts, n=8, closed=False):
    """A soft curve through the given points."""
    P = [Vector((*p, 0)) if len(p) == 2 else Vector(p) for p in pts]; out_, m = [], len(P); G = lambda i: P[i % m] if closed else P[max(0, min(m - 1, i))]
    for i in range(m if closed else m - 1):
        a, b, c, d = G(i - 1), G(i), G(i + 1), G(i + 2)
        for k in range(n): t = k / n; out_.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    if not closed: out_.append(P[-1])
    return [tuple(v[:len(pts[0])]) for v in out_]
def half(pts): return pts + [(-x, z) for x, z in reversed(pts) if abs(x) > 1e-6]
def xsec(name, right, y0, y1, mat, bevel=0.0010, stations=None, zc=0.0, seg=3):
    """Extrudes a cross-section, given by its right half from top to bottom, along the barrel. stations = (y, width, height) factors around zc."""
    pts = half(right); st = stations or [(y0, 1, 1), (y1, 1, 1)]; bm = bmesh.new(); rings = [[bm.verts.new((x * sx, y, zc + (z - zc) * sz)) for x, z in pts] for y, sx, sz in st]; n = len(pts)
    for a, b in zip(rings, rings[1:]):
        for i in range(n): bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    bm.faces.new(rings[0]); bm.faces.new(rings[-1]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); return finish(o, mat, bevel, seg)
def stadium(y0, y1, z0, z1, n=8):
    assert y1 - y0 >= z1 - z0, "a stadium lies flat"
    r = (z1 - z0) / 2; c = (z0 + z1) / 2; return [(y1 - r + r * math.sin(a), c - r * math.cos(a)) for a in (i * math.pi / n for i in range(n + 1))] + [(y0 + r - r * math.sin(a), c + r * math.cos(a)) for a in (i * math.pi / n for i in range(n + 1))]
def slot(target, y0, y1, z0, z1, x, depth=0.012): cut(target, prism("cut_slot", stadium(y0, y1, z0, z1), depth, "P12_Steel", 0, x=x))
def bore(target, p, d, r, length, seg=32): cut(target, place(lathe("cut_bore", [(0, 0.00005), (0, r), (length, r), (length, 0.00005)], "P12_Steel", seg=seg), p, d))
def turned(name, prof, mat, n=0, depth=0.0, seg=0, shape="knurl"):
    """Lathe whose edge can be knurled, fluted or six-sided. prof = (y, radius, how much of the pattern)."""
    seg = seg or max(48, n * 4); bm = bmesh.new(); rings = []
    def f(a, k):
        if not k: return 1.0
        if shape == "hex": return (1 - k) + k * math.cos(math.pi / 6) / math.cos((a % (math.pi / 3)) - math.pi / 6)
        w = (a * n / math.tau) % 1; return 1 - depth * k * (abs(2 * w - 1) if shape == "knurl" else (1.0 if w > 0.55 else 0.0))
    for p in prof: k = p[2] if len(p) > 2 else 0; rings.append([bm.verts.new((p[1] * f(a, k) * math.sin(a), p[0], p[1] * f(a, k) * math.cos(a))) for a in (i * math.tau / seg for i in range(seg))])
    for a, b in zip(rings, rings[1:]):
        for i in range(seg): bm.faces.new((a[i], a[(i + 1) % seg], b[(i + 1) % seg], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); finish(o, mat, 0); o.data.set_sharp_from_angle(angle=math.radians(35)); return o
def rod(name, a, b, r0, r1, mat, seg=28, soft=0.0005): a, b = Vector(a), Vector(b); L = (b - a).length; s_ = min(soft, r0 * 0.5, r1 * 0.5); return place(lathe(name, [(0, 0.0001), (0, r0 - s_), (s_, r0), (L - s_, r1), (L, r1 - s_), (L, 0.0001)], mat, seg=seg), a, b - a)
def socket(p, d, r=0.0032, mat="P12_Blued", h=0.0016, name="Screw"):
    """Round-headed screw with a real six-sided hole."""
    return place(turned(name, [(-0.003, r), (h * 0.55, r), (h, r * 0.80), (h, r * 0.56, 1), (h * 0.1, r * 0.54, 1), (h * 0.1, 0.0001)], mat, seg=24, shape="hex"), p, d, 0.4)
def rollpin(p, d, r=0.0014, mat="P12_Steel"): return place(lathe("Pin", [(-0.002, r), (0.0002, r), (0.0004, r * 0.85), (0.0004, r * 0.55), (-0.0014, r * 0.5), (-0.0014, 0.0001)], mat, seg=16), p, d)
def pushpin(y, z, x, r=0.0036, mat="P12_Blued"):
    for s in (-1, 1): place(lathe("Pin", [(-0.004, r), (0.0004, r), (0.0008, r * 0.86), (0.0008, r * 0.5), (0.0001, r * 0.3), (0.0001, 0.0001)], mat, seg=28), (s * x, y, z), (s, 0, 0))
def pipe(name, pts, r, mat, sub=6, sides=5):
    """Bent rod through the given 3D points."""
    cu = bpy.data.curves.new(name, "CURVE"); cu.dimensions = "3D"; cu.bevel_depth = r; cu.bevel_resolution = sides; cu.use_fill_caps = True; q = smooth(pts, sub) if sub > 1 else pts; sp = cu.splines.new("POLY"); sp.points.add(len(q) - 1)
    for a, p in zip(sp.points, q): a.co = (*p, 1)
    o = bpy.data.objects.new(name, cu); scene.collection.objects.link(o); bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.convert(target="MESH"); return finish(bpy.context.view_layer.objects.active, mat, 0)
def coil(name, a, b, R, r, turns, mat="P12_Steel"):
    a, b = Vector(a), Vector(b); d = b - a; M = d.normalized().to_track_quat("Y", "Z").to_matrix(); n = turns * 14; return pipe(name, [tuple(a + d * (i / n) + M @ Vector((R * math.sin(i * math.tau / 14), 0, R * math.cos(i * math.tau / 14)))) for i in range(n + 1)], r, mat, 1, 2)
def strap(name, line, thick, width, mat, bevel=0.0008, x=0.0, n=7):
    """A bent flat strip seen from the side, such as a trigger guard. thick may be one number or one for each end."""
    q = [Vector((*p, 0)) for p in smooth(line, n)]; t = thick if hasattr(thick, "__len__") else (thick, thick); up, lo = [], []
    for i, p in enumerate(q): d = (q[min(i + 1, len(q) - 1)] - q[max(i - 1, 0)]).normalized(); k = i / (len(q) - 1); h = (t[0] + (t[1] - t[0]) * k) / 2; nn = Vector((-d.y, d.x, 0)); up.append(tuple((p + nn * h)[:2])); lo.append(tuple((p - nn * h)[:2]))
    return prism(name, up + lo[::-1], width, mat, bevel, x)
def mark(text, size, y, z, side, x, mat="P12_Mark", name="Stamp"):
    """Laser marking: pale, sharp and almost flat."""
    stamp(name, text, size, y, z, side, x); o = bpy.context.view_layer.objects.active; o.data.materials.clear(); o.data.materials.append(MATS[mat]); o.scale.z = 0.25; o.location.x = side * (x + 0.00003); return o
def disc(name, p, d, r, mat, h=0.0004): return place(lathe(name, [(-0.001, r), (h, r), (h, 0.0001)], mat, seg=24), p, d)
def cartridge(name, p, d, r, case, bullet, mat="P12_Brass"):
    """A round with rim groove, shoulder and pointed bullet."""
    place(lathe(name, [(0, 0.0001), (0, r * 0.92), (0.0006, r), (0.0014, r), (0.0018, r * 0.84), (0.0026, r * 0.84), (0.0032, r), (case * 0.80, r * 0.97), (case * 0.88, r * 0.66), (case, r * 0.65), (case, r * 0.5)], mat, seg=24), p, d); place(lathe(name, [(case - 0.001, r * 0.6), (case + bullet * 0.35, r * 0.6), (case + bullet * 0.7, r * 0.42), (case + bullet, r * 0.12), (case + bullet, 0.0001)], "P12_Copper", seg=24), p, d)
def rail(y0, y1, z, name="Rail", mat="P12_Blued"):
    """Standard accessory rail with its true angled sides, cross slots and slot numbers. Same height as before: 10 mm."""
    xsec(name + "Base", [(0.0078, z + 0.0052), (0.0078, z)], y0, y1, mat, 0.0004, seg=2); n = int((y1 - y0 - 0.0048) / 0.01001)
    for i in range(n): y = y0 + 0.0004 + i * 0.01001; xsec(f"{name}Tooth{i:02}", [(0.0078, z + 0.0100), (0.0106, z + 0.0072), (0.0106, z + 0.0062), (0.0078, z + 0.0034)], y, y + 0.00478, mat, 0.00035, seg=2)
def pistol_grip(y=-0.043, z=-0.020, mat="P12_Grip", length=0.112, cap=True):
    """Swept grip, textured all round, with a smooth collar and a base plug. The same shape on every gun, so one right-hand pose fits all."""
    rows = [(0.0145, 0.0235, 0), (0.0146, 0.0228, 0), (0.0148, 0.0222, 0.0006), (0.0151, 0.0232, 0.0012), (0.0151, 0.0236, 0.0008), (0.0150, 0.0226, 0), (0.0152, 0.0236, 0.0012), (0.0155, 0.0246, 0.0008), (0.0159, 0.0254, 0), (0.0160, 0.0262, 0)]
    def skin(name, a, b, grow, m, sub):
        bm = bmesh.new(); rings = []
        for k in range(a, b + 1):
            hw, hd, off = rows[k]; t = k / 9; cy, cz = y - 0.014 - t * length * 0.36 + off, z - t * length; ring = []
            for i in range(32): c_, s_ = math.cos(i * math.tau / 32), math.sin(i * math.tau / 32); ring.append(bm.verts.new(((hw + grow) * math.copysign(abs(c_) ** 0.74, c_), cy + (hd + grow) * math.copysign(abs(s_) ** 0.8, s_), cz - 0.10 * hd * s_)))
            rings.append(ring)
        for p, q in zip(rings, rings[1:]):
            for i in range(32): bm.faces.new((p[i], p[(i + 1) % 32], q[(i + 1) % 32], q[i]))
        bm.faces.new(rings[0]); bm.faces.new(rings[-1]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); finish(o, m, 0.0010, 2); u = o.modifiers.new("Sub", "SUBSURF"); u.levels = u.render_levels = sub; return o
    skin("Grip", 0, 9, 0, mat, 2); skin("GripCollar", 0, 1, 0.0005, "P12_Polymer", 2)
    if cap: cy, cz = y - 0.014 - length * 0.36, z - length; p = prism("GripPlug", [(cy - 0.0262, cz + 0.0015), (cy + 0.0262, cz - 0.0038), (cy + 0.0258, cz - 0.0082), (cy - 0.0256, cz - 0.0030)], 0.0300, "P12_Polymer", 0.0022); socket((0, cy, cz - 0.0056), (0, -0.1, -1), 0.0034)
def trigger_group(y=0.0, z=-0.020, w=0.0105, mat="P12_Polymer"):
    strap("TriggerGuard", [(0.0285 + y, z + 0.002), (0.0265 + y, z - 0.016), (0.0170 + y, z - 0.0290), (-0.004 + y, z - 0.0325), (-0.026 + y, z - 0.0318), (-0.0360 + y, z - 0.0235), (-0.0385 + y, z - 0.004)], 0.0034, w, mat, 0.0011)
    strap("Trigger", [(-0.0135 + y, z + 0.002), (-0.0110 + y, z - 0.008), (-0.0118 + y, z - 0.016), (-0.0088 + y, z - 0.0245)], (0.0078, 0.0036), 0.0064, "P12_Steel", 0.0011); strap("Trigger", [(-0.0088 + y, z - 0.003), (-0.0076 + y, z - 0.010), (-0.0084 + y, z - 0.017), (-0.0064 + y, z - 0.0235)], 0.0012, 0.0026, "P12_Blued", 0.0004)
def glass_sight(y, z):
    """Small open sight: a machined hood with thin glass, buttons, battery cap and clamp. The aim point is 0.0195 above z."""
    xsec("SightBase", [(0.0105, z + 0.0092), (0.0132, z + 0.0070), (0.0138, z + 0.0030), (0.0120, z - 0.0016), (0.0120, z - 0.0052)], y - 0.024, y + 0.022, "P12_Park", 0.0009, zc=z)
    f = prism("SightFrame", smooth([(y + 0.0010, z + 0.006), (y - 0.0010, z + 0.020), (y - 0.0030, z + 0.0345)], 5) + [(y + 0.0000, z + 0.0362), (y + 0.0150, z + 0.0362), (y + 0.0175, z + 0.0335), (y + 0.0165, z + 0.006)], 0.0315, "P12_Park", 0.0009); cut(f, xsec("cut_glass", [(0.0100, z + 0.0312), (0.0123, z + 0.0290), (0.0123, z + 0.0112), (0.0100, z + 0.0090)], y - 0.02, y + 0.03, "P12_Steel", 0))
    for s in (-1, 1): cut(f, prism("cut_side", box(y + 0.0035, y + 0.0125, z + 0.0130, z + 0.0280), 0.0016, "P12_Steel", 0, x=s * 0.0158))
    bake_down(f, 30)
    for s in (-1, 1): place(turned("SightButton", [(-0.002, 0.0026), (0.0006, 0.0026), (0.0010, 0.0021), (0.0010, 0.0001)], "P12_Rubber"), (-0.0137, y - 0.0125 + s * 0.0048, z + 0.0050), (-1, 0, 0))
    place(turned("SightCap", [(-0.002, 0.0062), (0.0024, 0.0062, 1), (0.0030, 0.0055), (0.0030, 0.0001)], "P12_Blued", 24, 0.06), (0.0136, y - 0.012, z + 0.0048), (1, 0, 0)); prism("SightCoin", box(y - 0.0160, y - 0.0080, z + 0.0043, z + 0.0053), 0.0010, "P12_Black", 0, x=0.0163)
    for k in (-0.016, 0.012): socket((0.0118, y + k, z - 0.0026), (1, 0, 0), 0.0026)
    for s in (-1, 1): socket((s * 0.0070, y - 0.0205, z + 0.0090), (0, 0, 1), 0.0016, h=0.0006)
    mark("KORROW R1", 0.0026, y - 0.002, z + 0.0032, -1, 0.0137); prism("SightEmitter", [(y - 0.018, z + 0.0086), (y - 0.010, z + 0.0086), (y - 0.011, z + 0.0106), (y - 0.017, z + 0.0106)], 0.0080, "P12_Blued", 0.0006)
def curved_mag(y, z, w, depth, length, curve, mat="P12_Polymer", ribs=6, tip=0.0040, case=0.030, bullet=0.012, window=True):
    """Magazine as one moving part: pressed or moulded body with spine, ribs that follow the bend, round-count window, floor plate, feed lips and the top rounds."""
    mid = lambda t: (y + curve * t * t + curve * 0.05 * t, z - length * t); n = 18; F = [mid(i / n) for i in range(n + 1)]; front = [(a + depth / 2, b) for a, b in F]; back = [(a - depth / 2, b) for a, b in F]; prism("Magazine", back[::-1] + front, w, mat, 0.0026)
    metal = mat != "P12_Polymer"
    for s in (-1, 1):
        for off in ((-0.33, 0.33) if not metal else (-0.36,)): line = [(mid(t)[0] + off * depth, mid(t)[1]) for t in (0.34, 0.5, 0.66, 0.82, 0.93)]; strap("Magazine", line, 0.0030, 0.0018, mat, 0.0007, s * (w / 2 + 0.0002))
        for k in range(ribs):
            t = 0.40 + k * 0.50 / max(1, ribs - 1); a, b = mid(t)
            if metal: disc("Magazine", (s * w / 2, a + depth * 0.22, b), (s, 0, 0), 0.0016, "P12_Black", 0.00005)
            else: prism("Magazine", [(a - depth * 0.24, b - 0.0016), (a + depth * 0.24, b - 0.0004), (a + depth * 0.24, b + 0.0020), (a - depth * 0.24, b + 0.0008)], 0.0018, mat, 0.0006, s * (w / 2 + 0.0002))
    a, b = mid(1); prism("Magazine", [(a - depth * 0.55, b + 0.004), (a + depth * 0.56, b + 0.004), (a + depth * 0.60, b - 0.003), (a + depth * 0.52, b - 0.0085), (a - depth * 0.52, b - 0.0085), (a - depth * 0.58, b - 0.002)], w + 0.0048, "P12_Rubber" if not metal else "P12_Park", 0.0018); disc("Magazine", (0, a, b - 0.0085), (0, 0, -1), 0.0030, "P12_Steel", 0.0006)
    for s in (-1, 1): prism("Magazine", [(y - depth * 0.46, z - 0.004), (y + depth * 0.20, z - 0.004), (y + depth * 0.12, z + 0.0065), (y - depth * 0.44, z + 0.0065)], 0.0016, "P12_Park", 0.0004, x=s * (w / 2 - 0.0022))
    cartridge("Magazine", (0.0012, y - depth * 0.44, z + 0.0050), (0, 1, 0.06), tip, case, bullet); cartridge("Magazine", (-0.0014, y - depth * 0.44, z - 0.0010), (0, 1, 0.06), tip, case, bullet)
def tactile(name, y, z, side, x, r=0.0042, mat="P12_Blued"):
    """Round push button with rings."""
    return place(lathe(name, [(-0.004, r), (0.0018, r), (0.0022, r * 0.9), (0.0022, r * 0.72), (0.0017, r * 0.66), (0.0017, r * 0.46), (0.0022, r * 0.40), (0.0022, 0.0001)], mat, seg=32), (side * x, y, z), (side, 0, 0))
def lever(name, y, z, side, x, length, angle, mat="P12_Blued", r=0.0042):
    """Selector: a hub with a hexagon hole and a grooved thumb lever."""
    socket((side * x, y, z), (side, 0, 0), r, mat, 0.0030, name); c, s = math.cos(angle), math.sin(angle); P = lambda a, b: (y + a * c - b * s, z + a * s + b * c); prism(name, [P(-0.001, -0.0026), P(length, -0.0021), P(length + 0.0012, 0), P(length, 0.0021), P(-0.001, 0.0026)], 0.0030, mat, 0.0008, x=side * (x + 0.0012))
    for k in range(4): a = length * (0.52 + 0.12 * k); prism(name, [P(a, -0.0018), P(a + 0.0007, -0.0018), P(a + 0.0007, 0.0018), P(a, 0.0018)], 0.0008, mat, 0.0002, x=side * (x + 0.0029))
def butt_pad(y, zc, hw, hh):
    """Rubber pad with a hard plate in front and grooves across the back."""
    xsec("PadPlate", [(hw * 0.70, zc + hh), (hw * 0.96, zc + hh * 0.95), (hw, zc + hh * 0.85), (hw, zc - hh * 0.85), (hw * 0.96, zc - hh * 0.95), (hw * 0.70, zc - hh)], y - 0.0050, y + 0.001, "P12_Polymer", 0.0010, zc=zc); p = xsec("ButtPad", [(hw * 0.70, zc + hh), (hw * 0.96, zc + hh * 0.95), (hw, zc + hh * 0.85), (hw, zc - hh * 0.85), (hw * 0.96, zc - hh * 0.95), (hw * 0.70, zc - hh)], 0, 0, "P12_Rubber", 0.0016, [(y - 0.0210, 0.93, 0.965), (y - 0.0175, 1, 1), (y - 0.0050, 1, 1)], zc)
    n = int(hh * 2 / 0.0085)
    for i in range(1, n): zz = zc - hh + i * 0.0085; cut(p, prism("cut_groove", box(y - 0.030, y - 0.0185, zz, zz + 0.0030), 0.1, "P12_Steel", 0))
    bake_down(p, 34)
def flash_hider(y0, y1, r, z, slots=5, hole=0.0042, mat="P12_Blued"):
    """Closed at the bottom, slotted at the top and sides, with spanner flats and a crush ring."""
    L = y1 - y0; lathe("CrushRing", [(y0 - 0.0045, r * 0.70), (y0 - 0.0045, r * 0.88), (y0 - 0.0028, r * 0.94), (y0 - 0.0010, r * 0.88), (y0 - 0.0010, r * 0.70)], "P12_Steel", z); b = lathe("Brake", [(y0, hole), (y0, r * 0.93), (y0 + 0.001, r), (y1 - 0.0015, r), (y1, r * 0.92), (y1, r * 0.66), (y1 - 0.003, r * 0.60), (y0 + L * 0.24, r * 0.60), (y0 + L * 0.20, hole), (y0, hole)], mat, z, seg=72)
    for k in range(slots): a = (k - (slots - 1) / 2) * math.radians(248 / slots); d = Vector((math.sin(a), 0, math.cos(a))); c = prism("cut_hider", stadium(y0 + L * 0.34, y1 - L * 0.12, -0.0016, 0.0016, 5), r * 1.2, "P12_Steel", 0, x=r * 0.9); c.matrix_world = Matrix.Translation((0, 0, z)) @ Matrix.Rotation(a - math.pi / 2, 4, "Y"); cut(b, c)
    for s in (-1, 1): cut(b, prism("cut_flat", box(y0 + L * 0.05, y0 + L * 0.24, z - r, z + r), r * 0.5, "P12_Steel", 0, x=s * r * 1.16))
    return bake_down(b, 30)
def front_sight(y, z, top):
    """Folding post sight on the rail: clamp, ears and post."""
    xsec("FoldBase", [(0.0100, z + 0.0050), (0.0122, z + 0.0020), (0.0122, z - 0.0048)], y - 0.012, y + 0.014, "P12_Park", 0.0008, zc=z); socket((0.0121, y + 0.003, z - 0.0022), (1, 0, 0), 0.0026)
    for s in (-1, 1): prism("FrontEar", smooth([(y - 0.0060, z + 0.003), (y - 0.0052, z + 0.012), (y - 0.0058, top - 0.002), (y - 0.0010, top + 0.0032)], 5) + smooth([(y + 0.0020, top + 0.0026), (y + 0.0052, top - 0.006), (y + 0.0072, z + 0.010), (y + 0.0082, z + 0.003)], 5), 0.0020, "P12_Park", 0.0005, x=s * 0.0082)
    rod("FrontPost", (0, y, z + 0.004), (0, y, top), 0.0015, 0.0011, "P12_Blued", 14, 0.0002); rod("FrontPin", (-0.0098, y - 0.001, z + 0.0070), (0.0098, y - 0.001, z + 0.0070), 0.0017, 0.0017, "P12_Steel", 16); lathe("FrontBase", [(-0.0045, 0.0001), (-0.0045, 0.0072), (0.0050, 0.0072), (0.0050, 0.0001)], "P12_Park", 0).matrix_world = Matrix.Translation((0, y - 0.0005, z + 0.0060)) @ Matrix.Rotation(math.pi / 2, 4, "Z") @ Matrix.Scale(1.25, 4)
