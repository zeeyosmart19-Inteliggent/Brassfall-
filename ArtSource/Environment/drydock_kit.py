"""Drydock Nine building kit. Original shapes, one FBX per piece. Materials are names that Unity maps to scanned 4K surfaces.
Run: Blender -b --factory-startup --python drydock_kit.py -- <outDir> [preview.png]      Blender: X length, Y width, Z up, metres."""
import bpy, bmesh, math, os, random, sys
from mathutils import Vector, Matrix
A = sys.argv[sys.argv.index("--") + 1:]; out = A[0]; os.makedirs(out, exist_ok=True); bpy.ops.wm.read_factory_settings(use_empty=True); scene = bpy.context.scene; random.seed(9)
COL = {"HullRed": (0.45, 0.12, 0.08), "HullDark": (0.06, 0.09, 0.11), "Rust": (0.35, 0.16, 0.06), "White": (0.6, 0.58, 0.52), "Green": (0.08, 0.17, 0.09), "Grate": (0.3, 0.13, 0.04), "Concrete": (0.4, 0.39, 0.34), "Wood": (0.22, 0.15, 0.1), "Yellow": (0.6, 0.38, 0.04), "Blue": (0.06, 0.16, 0.24), "Red": (0.4, 0.08, 0.04), "Steel": (0.3, 0.3, 0.3)}
MAT = {}
for n, c in COL.items(): m = bpy.data.materials.new(n); m.diffuse_color = (*c, 1); MAT[n] = m; m.use_nodes = True; next(x for x in m.node_tree.nodes if x.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (*c, 1)

class Piece:
    """Collects boxes, beams and skins into one mesh with named materials."""
    def __init__(s, name): s.name = name; s.bm = bmesh.new(); s.mats = []
    def mi(s, m):
        if m not in s.mats: s.mats.append(m)
        return s.mats.index(m)
    def box(s, c, d, m, rot=None, bevel=0.0):
        t = bmesh.new(); bmesh.ops.create_cube(t, size=1.0); bmesh.ops.scale(t, vec=d, verts=t.verts)
        if bevel: bmesh.ops.bevel(t, geom=t.edges[:], offset=bevel, segments=2, affect="EDGES", profile=0.6)
        if rot: bmesh.ops.transform(t, matrix=rot.to_4x4(), verts=t.verts)
        bmesh.ops.translate(t, vec=c, verts=t.verts); s.join(t, m)
    def join(s, t, m):
        i = s.mi(m); me = bpy.data.meshes.new("t"); t.to_mesh(me); t.free(); n = len(s.bm.faces); s.bm.from_mesh(me); s.bm.faces.ensure_lookup_table()
        for f in s.bm.faces[n:]: f.material_index = i
        bpy.data.meshes.remove(me)
    def beam(s, a, b, w, h, m, kind="box"):
        """Box, I-section or tube between two points."""
        a, b = Vector(a), Vector(b); d = b - a; L = d.length; q = d.to_track_quat("X", "Z").to_matrix(); c = (a + b) / 2
        if kind == "tube":
            t = bmesh.new(); bmesh.ops.create_cone(t, cap_ends=True, segments=14, radius1=w / 2, radius2=w / 2, depth=L); bmesh.ops.transform(t, matrix=(q @ Matrix.Rotation(math.pi / 2, 3, "Y")).to_4x4(), verts=t.verts); bmesh.ops.translate(t, vec=c, verts=t.verts); s.join(t, m)
        elif kind == "I":
            for off, dim in (((0, 0, h / 2 - 0.012), (L, w, 0.024)), ((0, 0, -h / 2 + 0.012), (L, w, 0.024)), ((0, 0, 0), (L, 0.016, h - 0.04))): s.box(c + q @ Vector(off), dim, m, q)
        else: s.box(c, (L, w, h), m, q, min(w, h) * 0.08)
    def grid(s, rows, m, close=False):
        i = s.mi(m); v = [[s.bm.verts.new(p) for p in r] for r in rows]
        for a, b in zip(v, v[1:]):
            for k in range(len(a) - (0 if close else 1)): f = s.bm.faces.new((a[k], a[(k + 1) % len(a)], b[(k + 1) % len(a)], b[k])); f.material_index = i
        return v
    def done(s, solid=0.0, smooth=30):
        bmesh.ops.remove_doubles(s.bm, verts=s.bm.verts, dist=0.0002); bmesh.ops.recalc_face_normals(s.bm, faces=s.bm.faces); me = bpy.data.meshes.new(s.name); s.bm.to_mesh(me); s.bm.free(); o = bpy.data.objects.new(s.name, me); scene.collection.objects.link(o)
        for m in s.mats: me.materials.append(MAT[m])
        for p in me.polygons: p.use_smooth = True
        bpy.context.view_layer.objects.active = o
        if solid: x = o.modifiers.new("S", "SOLIDIFY"); x.thickness = solid; x.offset = 1; bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.ops.object.convert(target="MESH"); me = o.data
        me.set_sharp_from_angle(angle=math.radians(smooth)); return o

# ---------------------------------------------------------------- the ship: 25 m of bow, cut open for scrap
L, B, D = 25.0, 5.3, 8.6
def half(x, z):
    """Half width of the hull at length x and height z: full box amidships, sharp stem, flared deck."""
    t = max(0.0, (x - 6.0) / (L - 6.0)); zz = z / D; bow = 1 - t ** (1.5 + 1.5 * zz); bilge = 1 - 0.55 * max(0, 1 - z / 1.7) ** 2.6
    return max(0.03, B * bow * bilge * (1 + 0.10 * t * zz))
def stem(x, z): return x + (z / D) ** 1.4 * 2.6 * max(0, (x - 6) / (L - 6)) ** 2
def cutedge(z, side): return 0.55 * math.sin(z * 1.9 + side) + 0.22 * math.sin(z * 7.3 + side * 2) + (0.9 if z > 5 else 0)
ZS = [0, 0.12, 0.3, 0.55, 0.9, 1.3, 1.7, 2.2, 2.8, 3.4, 4.0, 4.6, 5.2, 5.8, 6.4, 7.0, 7.6, 8.2, D]; XS = [0, 0.5] + [1 + i * 1.0 for i in range(25)]
shell = Piece("HullShell")
for sd in (-1, 1):
    for z0, z1, m in ((0, 3.4, "HullRed"), (3.4, D, "HullDark")):
        zs = [z for z in ZS if z0 <= z <= z1]
        shell.grid([[Vector((stem(x, z) if x > 0.6 else x + cutedge(z, sd), sd * half(x, z), z)) for z in zs] for x in XS], m)
shell.grid([[Vector((x if x > 0.6 else x + cutedge(0, 0), y * half(x, 0), 0)) for y in (-1, 0, 1)] for x in XS], "HullRed"); hull = shell.done(0.045, 28)
def opening(o, c, d):
    bpy.ops.mesh.primitive_cube_add(size=1, location=c); k = bpy.context.object; k.scale = d; m = o.modifiers.new("B", "BOOLEAN"); m.object = k; m.operation = "DIFFERENCE"; m.solver = "EXACT"; bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.convert(target="MESH"); bpy.data.objects.remove(k, do_unlink=True)
for c, d in (((9.5, -5, 3.45), (2.6, 3, 2.5)), ((13.5, 5, 3.45), (2.6, 3, 2.5)), ((4.4, 5, 5.6), (1.6, 3, 1.2)), ((5.0, -5, 6.3), (1.4, 3, 1.0))): opening(hull, c, d)
hull.data.set_sharp_from_angle(angle=math.radians(28))

inner = Piece("HullInner")
for i in range(17):    # ribs
    x = 0.9 + i * 1.3
    for sd in (-1, 1):
        if (sd < 0 and 8.0 < x < 11.0) or (sd > 0 and 12.0 < x < 15.0): zz = [z for z in ZS if z >= 4.6]
        else: zz = [z for z in ZS if z >= 0.3]
        pts = [Vector((stem(x, z), sd * max(0.02, half(x, z) - 0.06), z)) for z in zz]
        for a, b in zip(pts, pts[1:]): inner.beam(a, b, 0.10, 0.16, "Rust")
def deck(z, x0, x1, m, name, holes=()):
    p = Piece(name); n = int((x1 - x0) / 0.5)
    for i in range(n):
        xa, xb = x0 + i * 0.5, x0 + (i + 1) * 0.5; wa, wb = max(0.05, half(xa, z) - 0.05), max(0.05, half(xb, z) - 0.05); cells = 12
        for k in range(cells):
            f = lambda w, q: -w + 2 * w * q / cells; cx, cy = (xa + xb) / 2, (f(wa, k) + f(wa, k + 1)) / 2
            if any(h[0] < cx < h[1] and h[2] < cy < h[3] for h in holes): continue
            vs = [p.bm.verts.new((stem(x, z), f(w, q), z)) for x, w, q in ((xa, wa, k), (xb, wb, k), (xb, wb, k + 1), (xa, wa, k + 1))]; p.bm.faces.new(vs).material_index = p.mi(m)
    o = p.done(0.06); return o
decks = [deck(2.2, 0.4, 23.0, "Grate", "Deck1", [(15.5, 18.5, -1.6, 0.6)]), deck(5.4, 1.6, 24.0, "Steel", "Deck2", [(2.0, 8.0, -3.0, 3.0)]), deck(D - 0.02, 2.4, 25.0, "HullDark", "Deck3", [(4.0, 9.5, -2.6, 2.6)])]
for z in (2.2, 5.4, D - 0.02):
    for i in range(16): x = 1.6 + i * 1.3; w = half(x, z) - 0.1; inner.beam((stem(x, z), -w, z - 0.13), (stem(x, z), w, z - 0.13), 0.10, 0.18, "Rust")
for y in (-2.0, 2.0):
    for x in (3.5, 8.7, 12.6, 17.0):
        if abs(y) < half(x, 2.3) - 0.3: inner.beam((x, y, 2.26), (x, y, 5.3), 0.16, 0.16, "White", "tube")
for x, gap in ((7.2, 0.0), (14.9, -1.2)):   # bulkheads with doorways
    w = half(x, 3.6) - 0.1; g0, g1 = gap - 0.7, gap + 0.7
    inner.box((x, (-w + g0) / 2, 3.8), (0.05, g0 + w, 3.1), "White"); inner.box((x, (w + g1) / 2, 3.8), (0.05, w - g1, 3.1), "White"); inner.box((x, gap, 4.95), (0.05, 1.4, 0.8), "White")
    for y in (g0, g1): inner.box((x, y, 3.4), (0.14, 0.07, 2.35), "Rust")
for y in (-3.4, 3.4): inner.beam((1.2, y, 4.9), (14.0, y, 4.9), 0.14, 0.14, "Blue", "tube"); inner.beam((1.0, y * 0.93, 4.7), (13.0, y * 0.93, 4.7), 0.07, 0.07, "Yellow", "tube")
inner.beam((1.0, 0, 1.1), (22, 0, 1.1), 0.05, 1.9, "Rust"); inn = inner.done()
def rail(p, a, b, m="Yellow", h=1.05):
    a, b = Vector(a), Vector(b); n = max(1, round((b - a).length / 1.5))
    for i in range(n + 1): q = a.lerp(b, i / n); p.beam(q, q + Vector((0, 0, h)), 0.045, 0.045, m, "tube")
    for k in (h, h * 0.55): p.beam(a + Vector((0, 0, k)), b + Vector((0, 0, k)), 0.042, 0.042, m, "tube")
    p.beam(a + Vector((0, 0, 0.06)), b + Vector((0, 0, 0.06)), 0.012, 0.10, m)
topr = Piece("HullRail"); xs = [6 + i * 2.0 for i in range(10)]
for sd in (-1, 1):
    for a, b in zip(xs, xs[1:]): rail(topr, (stem(a, D), sd * (half(a, D) - 0.12), D), (stem(b, D), sd * (half(b, D) - 0.12), D), "White", 1.0)
hr = topr.done(); bpy.ops.object.select_all(action="DESELECT")
for o in [hull, inn, hr] + decks: o.select_set(True)
bpy.context.view_layer.objects.active = hull; bpy.ops.object.join(); hull.name = hull.data.name = "Hull"; bpy.data.objects["Hull"]

# ---------------------------------------------------------------- containers with real corrugation
def container(name, m, open_end=False):
    p = Piece(name); X, Y, Z = 6.06, 2.44, 2.59
    def wave(n, length, depth): 
        pts = []; pitch = length / n
        for i in range(n): x = i * pitch; pts += [(x, 0), (x + pitch * 0.32, 0), (x + pitch * 0.5, depth), (x + pitch * 0.82, depth)]
        return pts + [(length, 0)]
    for sd in (-1, 1): w = wave(21, X - 0.3, 0.036); p.grid([[Vector((-X / 2 + 0.15 + a, sd * (Y / 2 - 0.012 - d), z)) for z in (0.16, Z - 0.1)] for a, d in w], m)
    w = wave(8, Y - 0.24, 0.036); p.grid([[Vector((-X / 2 + 0.02 + d, -Y / 2 + 0.12 + a, z)) for z in (0.16, Z - 0.1)] for a, d in w], m)
    w = wave(16, X - 0.2, 0.02); p.grid([[Vector((-X / 2 + 0.1 + a, y, Z - 0.03 - d)) for y in (-Y / 2 + 0.06, Y / 2 - 0.06)] for a, d in w], m)
    p.box((0, 0, 0.14), (X - 0.1, Y - 0.1, 0.05), "Wood")
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.box((sx * (X / 2 - 0.06), sy * (Y / 2 - 0.06), Z / 2), (0.12, 0.12, Z - 0.2), m, bevel=0.008)
            for z in (0.06, Z - 0.06): p.box((sx * (X / 2 - 0.085), sy * (Y / 2 - 0.08), z), (0.178, 0.162, 0.118), "Steel", bevel=0.008)
    for sy in (-1, 1):
        for z, h in ((0.1, 0.14), (Z - 0.06, 0.08)): p.box((0, sy * (Y / 2 - 0.035), z), (X - 0.3, 0.07, h), m, bevel=0.006)
    for sx in (-1, 1):
        for z, h in ((0.1, 0.14), (Z - 0.07, 0.11)): p.box((sx * (X / 2 - 0.04), 0, z), (0.08, Y - 0.3, h), m, bevel=0.006)
    for sy in (-1, 1):
        hinge = Vector((X / 2 - 0.02, sy * (Y / 2 - 0.13), 0)); q = Matrix.Rotation(sy * math.radians(105 if open_end else 0), 3, "Z"); W = Y / 2 - 0.14; mid = lambda x, y, z: hinge + q @ Vector((x, -sy * y, z))
        p.box(mid(0, W / 2, Z / 2), (0.05, W, Z - 0.36), m, q, 0.006)
        for z in (0.55, 1.1, 1.65, 2.15): p.box(mid(0.03, W / 2, z), (0.02, W - 0.16, 0.20), m, q, 0.008)
        for y in (0.30, 0.82):
            t = mid(0.055, y, 0.12); p.beam(t, t + Vector((0, 0, Z - 0.26)), 0.034, 0.034, "Steel", "tube"); p.box(mid(0.075, y - 0.12, 1.12), (0.02, 0.30, 0.035), "Steel", q, 0.004)
            for z in (0.4, 1.3, 2.2): p.box(mid(0.05, y, z), (0.05, 0.09, 0.06), "Steel", q, 0.006)
    return p.done(0, 25)
container("ContainerRed", "Red"); container("ContainerBlue", "Blue"); container("ContainerGreen", "Green"); container("ContainerOpen", "Yellow", True)

# ---------------------------------------------------------------- yard structures
p = Piece("KeelBlock"); p.box((0, 0, 0.30), (1.0, 1.5, 0.60), "Concrete", bevel=0.03); p.box((0, 0, 0.70), (0.9, 1.2, 0.2), "Wood", bevel=0.012); p.done()
p = Piece("Shore"); p.beam((0, 0, 0.1), (0, 2.6, 3.1), 0.24, 0.24, "Wood"); p.box((0, -0.05, 0.08), (0.7, 0.6, 0.16), "Steel", bevel=0.01); p.box((0, 2.62, 3.16), (0.5, 0.12, 0.5), "Steel", bevel=0.01); p.done()
p = Piece("Railing3"); rail(p, (0, 0, 0), (3, 0, 0)); p.done()
p = Piece("Bollard"); t = bmesh.new(); prof = [(0.30, 0), (0.30, 0.05), (0.19, 0.09), (0.16, 0.34), (0.24, 0.44), (0.27, 0.50), (0.24, 0.55), (0.12, 0.58), (0.001, 0.585)]; rings = [[t.verts.new((r * math.cos(a), r * math.sin(a), z)) for a in [i * math.tau / 28 for i in range(28)]] for r, z in prof]
for a, b in zip(rings, rings[1:]): [t.faces.new((a[i], a[(i + 1) % 28], b[(i + 1) % 28], b[i])) for i in range(28)]
p.join(t, "Yellow"); [p.box((0.36 * math.cos(a), 0.36 * math.sin(a), 0.02), (0.07, 0.07, 0.04), "Steel") for a in [i * math.tau / 6 for i in range(6)]]; p.box((0, 0, 0.01), (0.9, 0.9, 0.025), "Steel", bevel=0.004); p.done()
def stairs(name, h, n, w=1.4, m="Grate"):
    p = Piece(name); run = 0.27
    for i in range(n): p.box((i * run + run / 2, 0, h * (i + 1) / n - 0.02), (run + 0.03, w, 0.04), m, bevel=0.004)
    for sd in (-1, 1): p.beam((0, sd * (w / 2 + 0.03), 0.0), (n * run, sd * (w / 2 + 0.03), h), 0.05, 0.24, "Steel"); [p.beam((x, sd * (w / 2 + 0.05), h * x / (n * run)), (x, sd * (w / 2 + 0.05), h * x / (n * run) + 1.0), 0.045, 0.045, "Yellow", "tube") for x in [k * n * run / 4 for k in range(5)]]; p.beam((0, sd * (w / 2 + 0.05), 1.0), (n * run, sd * (w / 2 + 0.05), h + 1.0), 0.045, 0.045, "Yellow", "tube"); p.beam((0, sd * (w / 2 + 0.05), 0.55), (n * run, sd * (w / 2 + 0.05), h + 0.55), 0.035, 0.035, "Yellow", "tube")
    return p.done()
stairs("Stairs3", 3.0, 17); stairs("Stairs26", 2.6, 15)
p = Piece("Gangway"); p.box((0, 0, -0.03), (4.4, 1.5, 0.05), "Grate", bevel=0.004); [p.beam((-2.2, y, -0.12), (2.2, y, -0.12), 0.08, 0.18, "Steel") for y in (-0.7, 0.7)]; rail(p, (-2.2, -0.74, 0), (2.2, -0.74, 0)); rail(p, (-2.2, 0.74, 0), (2.2, 0.74, 0)); p.done()
p = Piece("ShedFrame"); W, H, R = 14.0, 6.0, 1.7     # one portal frame, 14 m wide
for y in (-W / 2, W / 2): p.beam((0, y, 0), (0, y, H), 0.24, 0.30, "Green", "I"); p.box((0, y, 0.02), (0.5, 0.5, 0.04), "Steel", bevel=0.004)
for sd in (-1, 1):
    p.beam((0, sd * W / 2, H), (0, 0, H + R), 0.18, 0.22, "Green", "I"); p.beam((0, sd * W / 2, H - 0.1), (0, 0, H - 0.1), 0.14, 0.18, "Green", "I")
    for k in range(1, 5): y0, y1 = sd * W / 2 * (1 - k / 5), sd * W / 2 * (1 - (k - 0.5) / 5); p.beam((0, y0, H - 0.1), (0, y0, H + R * k / 5), 0.07, 0.07, "Green"); p.beam((0, sd * W / 2 * (1 - (k - 1) / 5), H - 0.1), (0, y0, H + R * k / 5), 0.06, 0.06, "Green")
p.done()
p = Piece("ShedRoof")                                   # 5 m bay of ribbed roof with purlins, one side has a skylight strip
for sd in (-1, 1):
    n = 40; rows = [[Vector((-2.5 + 5 * i / n, sd * (W / 2 + 0.4) * (1 - q), H + 0.2 + (R) * q + (0.035 if i % 4 < 2 else 0.0))) for q in ((0, 0.42, 1) if sd < 0 else (0, 0.35))] for i in range(n + 1)]; p.grid(rows, "Steel")
    if sd > 0: p.grid([[Vector((-2.5 + 5 * i / n, sd * (W / 2 + 0.4) * (1 - q), H + 0.2 + R * q + (0.035 if i % 4 < 2 else 0.0))) for q in (0.6, 1)] for i in range(n + 1)], "Steel")
    for q in (0.06, 0.34, 0.62, 0.92): p.box((0, sd * (W / 2) * (1 - q), H + 0.10 + R * q), (5.0, 0.07, 0.14), "Green")
p.done(0.004)
def crane():
    p = Piece("GantryCrane"); S, HH = 15.0, 11.5
    for x in (-S / 2, S / 2):
        for y in (-2.6, 2.6): p.beam((x, y, 0.75), (x * 0.985, y * 0.45, HH), 0.42, 0.42, "Yellow"); p.box((x, y, 0.42), (0.6, 1.5, 0.62), "Yellow", bevel=0.03); [p.beam((x - 0.12, y + k, 0.22), (x + 0.12, y + k, 0.22), 0.44, 0.44, "Steel", "tube") for k in (-0.45, 0.45)]
        p.beam((x, -2.6, 1.0), (x, 2.6, 1.0), 0.30, 0.36, "Yellow"); p.beam((x, -2.2, 3.6), (x, 2.2, 3.6), 0.16, 0.16, "Yellow"); p.beam((x, -2.4, 1.1), (x, 1.9, 5.6), 0.12, 0.12, "Yellow"); p.beam((x, 2.4, 1.1), (x, -1.9, 5.6), 0.12, 0.12, "Yellow")
        for i in range(24): p.box((x + (0.42 if x < 0 else -0.42), 0, 1.4 + i * 0.4), (0.03, 0.42, 0.03), "Steel")
        for k in (-0.21, 0.21): p.beam((x + (0.42 if x < 0 else -0.42), k, 1.2), (x + (0.42 if x < 0 else -0.42), k, HH), 0.04, 0.04, "Steel")
    for y in (-1.1, 1.1):
        for z in (HH, HH + 1.5): p.beam((-S / 2 - 4, y, z), (S / 2 + 4, y, z), 0.22, 0.24, "Yellow")
        n = 16; 
        for i in range(n): x0 = -S / 2 - 4 + i * (S + 8) / n; x1 = x0 + (S + 8) / n; p.beam((x0, y, HH if i % 2 else HH + 1.5), (x1, y, HH + 1.5 if i % 2 else HH), 0.12, 0.12, "Yellow"); p.beam((x0, y, HH), (x0, y, HH + 1.5), 0.10, 0.10, "Yellow")
    p.box((2.2, 0, HH + 1.95), (2.4, 2.6, 0.75), "Steel", bevel=0.04); p.box((2.2, 0, HH + 2.6), (1.3, 1.1, 0.7), "Yellow", bevel=0.05); p.box((-S / 2 + 1.3, 1.9, HH - 1.35), (1.9, 1.7, 2.1), "White", bevel=0.05)
    for y in (-0.35, 0.35): p.beam((2.2, y, HH + 1.6), (2.2, y * 0.4, 5.1), 0.028, 0.028, "Steel", "tube")
    p.box((2.2, 0, 4.85), (0.42, 0.5, 0.62), "Yellow", bevel=0.05); return p.done()
crane()
p = Piece("ScrapPlates")                                # cut hull plates lying about
for i in range(9): p.box((random.uniform(-1.1, 1.1), random.uniform(-0.8, 0.8), 0.03 + i * 0.075), (random.uniform(1.4, 2.6), random.uniform(0.9, 1.7), 0.03), random.choice(["HullRed", "Rust", "HullDark"]), Matrix.Rotation(random.uniform(0, 3.1), 3, "Z") @ Matrix.Rotation(random.uniform(-0.045, 0.045), 3, "X"), 0.004)
p.done()
for name, w, h in (("WindowFrame", 1.6, 1.2), ("DoorFrame", 1.2, 2.2)):
    p = Piece(name); [p.box((x, 0, h / 2), (0.08, 0.24, h), "Steel", bevel=0.006) for x in (-w / 2, w / 2)]; [p.box((0, 0, z), (w + 0.08, 0.24, 0.08), "Steel", bevel=0.006) for z in ((0.0, h) if name[0] == "W" else (h,))]
    if name[0] == "W": p.box((0, 0, h / 2), (0.04, 0.05, h), "Steel")
    p.done()
p = Piece("Pallet")                                     # 1.2 x 0.8 m, boards slightly uneven
for y in (-0.35, 0, 0.35): [p.box((x, y, 0.072), (0.145, 0.1, 0.078), "Wood", bevel=0.004) for x in (-0.525, 0, 0.525)]; p.box((0, y, 0.011), (1.2, 0.1, 0.022), "Wood", bevel=0.003); p.box((0, y, 0.122), (1.2, 0.1, 0.022), "Wood", bevel=0.003)
for i in range(7): p.box((-0.53 + i * 0.1767, random.uniform(-0.006, 0.006), 0.144), (0.12 if i % 2 else 0.14, 0.8, 0.022), "Wood", Matrix.Rotation(random.uniform(-0.012, 0.012), 3, "Z"), 0.003)
p.done()
p = Piece("CableReel")                                  # steel cable on a wooden reel, axis along X
for x in (-0.42, 0.42): p.beam((x - 0.035, 0, 0.75), (x + 0.035, 0, 0.75), 1.5, 1.5, "Wood", "tube")
p.beam((-0.4, 0, 0.75), (0.4, 0, 0.75), 0.6, 0.6, "Wood", "tube")
for i in range(18): p.beam((-0.375 + i * 0.0441, 0, 0.75), (-0.375 + i * 0.0441 + 0.038, 0, 0.75), 1.06 + 0.03 * (i % 2), 1, "Steel", "tube")
p.done()
p = Piece("LampPost")
p.beam((0, 0, 0), (0, 0, 8.0), 0.16, 0.16, "Steel", "tube"); p.box((0, 0, 0.02), (0.42, 0.42, 0.04), "Steel", bevel=0.006); p.beam((0, 0, 7.9), (1.5, 0, 8.25), 0.09, 0.09, "Steel", "tube"); p.box((1.7, 0, 8.24), (0.72, 0.32, 0.14), "Steel", bevel=0.03); p.box((0, 0.10, 1.1), (0.16, 0.08, 0.36), "Rust", bevel=0.01); p.done()
p = Piece("Skip")                                       # open waste skip with sloping ends
for y in (-0.88, 0.88):
    for a, b in ((-1.0, -0.4), (-0.4, 0.4), (0.4, 1.0)): p.box(((a + b) / 2, y, 0.72), (b - a, 0.035, 1.1), "Yellow")
    p.box((0, y * 1.03, 1.27), (3.5, 0.09, 0.09), "Yellow", bevel=0.01); [p.box((x, y * 1.03, 0.72), (0.09, 0.07, 1.1), "Yellow", bevel=0.01) for x in (-0.95, -0.3, 0.3, 0.95)]
    for s in (-1, 1):
        i = p.mi("Yellow"); q = [p.bm.verts.new(v) for v in ((s * 1.0, y, 0.17), (s * 1.0, y, 1.27), (s * 1.72, y, 1.27))]; fc = p.bm.faces.new(q); fc.material_index = i; q2 = [p.bm.verts.new((v.co.x, y - math.copysign(0.03, y), v.co.z)) for v in q]; fc = p.bm.faces.new(q2); fc.material_index = i
p.box((0, 0, 0.17), (2.0, 1.76, 0.03), "Rust")
for s in (-1, 1): p.beam((s * 1.0, 0, 0.17), (s * 1.72, 0, 1.27), 1.76, 0.03, "Yellow"); p.box((s * 1.72, 0, 1.27), (0.09, 1.9, 0.09), "Yellow", bevel=0.01); p.box((s * 0.6, 0, 0.08), (0.12, 1.7, 0.16), "Rust")
for i in range(26): p.box((random.uniform(-1.1, 1.1), random.uniform(-0.6, 0.6), 0.55 + random.uniform(-0.2, 0.45)), (random.uniform(0.3, 1.3), random.uniform(0.05, 0.4), 0.04), random.choice(["Rust", "Wood", "HullRed", "Steel", "Concrete"]), Matrix.Rotation(random.uniform(0, 3.1), 3, "Z") @ Matrix.Rotation(random.uniform(-0.6, 0.6), 3, "Y"))
p.done()
p = Piece("PlankPile")
for z in range(5):
    for y in range(4): p.box((random.uniform(-0.12, 0.12), -0.42 + y * 0.28 + random.uniform(-0.015, 0.015), 0.09 + z * 0.062), (random.uniform(2.9, 3.3), 0.235, 0.05), "Wood", Matrix.Rotation(random.uniform(-0.02, 0.02), 3, "Z"), 0.004)
for x in (-1.0, 1.0): p.box((x, 0, 0.032), (0.1, 1.1, 0.064), "Wood", bevel=0.004)
p.done()
tot = 0
for o in list(scene.objects):
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o; n = sum(len(q.vertices) - 2 for q in o.data.polygons); tot += n; print("KIT", o.name, n, tuple(round(v, 2) for v in o.dimensions))
    bpy.ops.export_scene.fbx(filepath=f"{out}/{o.name}.fbx", use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y", apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True, mesh_smooth_type="OFF", bake_anim=False)
print("KIT_OK", tot)
if len(A) > 1:
    x = 0
    for o in scene.objects:
        if o.name != "Hull": o.location = (x % 60 - 10, -14 - 14 * (x // 60), 0); x += o.dimensions.x + 2.5
    scene.render.engine = "BLENDER_WORKBENCH"; s = scene.display.shading; s.light = "STUDIO"; s.color_type = "MATERIAL"; s.show_cavity = True; s.show_shadows = True; scene.render.resolution_x, scene.render.resolution_y = 1900, 1000
    for tag, loc, tgt, lens in (("hull", (-15, -17, 9), (9, 0, 3.6), 32), ("yard", (18, -70, 28), (18, -22, 2), 30)):
        c = bpy.data.cameras.new(tag); c.lens = lens; k = bpy.data.objects.new(tag, c); k.location = loc; k.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat("-Z", "Y").to_euler(); scene.collection.objects.link(k); scene.camera = k; scene.render.filepath = A[1].replace(".png", f"_{tag}.png"); bpy.ops.render.render(write_still=True)
