"""Ostrand Fang: original fixed-blade fighting knife. Stonewashed blade with a ground edge, saw teeth on the back, textured handle scales, steel guard and pommel, cord loop.
It is modelled standing on its handle, then set into the same place as every pistol grip, so that the same right hand holds it."""
import os; H = os.path.dirname(os.path.abspath(__file__)); COLLECTION = "OstrandFang"; LENGTH = 0.42; MIDDLE = 0.0
PAINT = [(0.10, 0.10, 0.102), (0.15, 0.15, 0.152)]; PAINT_ROUGH = (0.24, 0.40); PAINT_WEAR = 1.7; POLYMER = [(0.020, 0.021, 0.019), (0.030, 0.031, 0.028)]; SOOT = [(0.5, 0.01, 0.01), (0.5, 0.01, 0.01)]
exec(open(H + "/kit.py").read()); from mathutils import Matrix

def section(name, rows, mat, smooth_=False):
    """Rows of (z, [(x, y), ...]) from bottom to top become a closed skin."""
    bm = bmesh.new(); rings = [[bm.verts.new((x, y, z)) for x, y in pts] for z, pts in rows]; n = len(rings[0])
    for a, b in zip(rings, rings[1:]):
        for i in range(n): bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    bm.faces.new(rings[0]); bm.faces.new(rings[-1]); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); finish(o, mat, 0); o.data.set_sharp_from_angle(angle=math.radians(14)); return o
def lerp(a, b, t): return a + (b - a) * t
def curve(t, pts):
    for (a, x), (b, y) in zip(pts, pts[1:]):
        if t <= b: u = (t - a) / (b - a); return lerp(x, y, u)
    return pts[-1][1]
# The blade: 176 mm. Edge towards +Y, back towards -Y. The clip point comes down from two thirds on.
L = 0.176; edge = lambda t: curve(t, [(0, 0.0165), (0.06, 0.0168), (0.35, 0.0176), (0.62, 0.0180), (0.78, 0.0158), (0.90, 0.0098), (0.97, 0.0032), (1, -0.0010)]); back = lambda t: curve(t, [(0, -0.0150), (0.55, -0.0150), (0.68, -0.0128), (0.82, -0.0086), (0.94, -0.0040), (1, -0.0012)])
def ring(t, inset=0.0):
    e, b = edge(t) - inset, back(t); th = lerp(0.0029, 0.0012, max(0, (t - 0.5) / 0.5) ** 1.5); grind = lerp(b, e, 0.36); bevel = lerp(b, e, 0.895); false_ = 0.0010 if t > 0.60 else th * 0.92; r = [(th, grind), (0.00085, bevel), (0.00006, e), (-0.00085, bevel), (-th, grind), (-false_, b), (false_, b)]
    if t < 0.055: r = [(th, lerp(b, e, 0.6)), (th, lerp(b, e, 0.9)), (th * 0.9, e), (-th * 0.9, e), (-th, lerp(b, e, 0.9)), (-false_, b), (false_, b)]
    return r
stations = sorted({0, 0.05, 0.0551, 0.075} | {k / 60 for k in range(5, 60)} | {0.992, 0.999}); blade = section("Blade", [(0.004 + t * L, ring(t)) for t in stations], "P12_Paint")
for q in (-1, 1): cut(blade, place(loft("cut_fuller", [(-0.052, 0, 0.0006, 0.0006, 2), (-0.046, 0, 0.0022, 0.0022, 2), (0.040, 0, 0.0022, 0.0022, 2), (0.050, 0, 0.0005, 0.0005, 2)], "P12_Blued", 24, 0), (q * 0.0041, -0.0088, 0.070), (0, 0, 1)))
for k in range(9): cut(blade, place(prism("cut_tooth", [(-0.0030, 0), (0.0030, 0), (0.0008, 0.0046), (-0.0002, 0.0046)], 0.03, "P12_Steel", 0), (0, -0.0157, 0.032 + k * 0.0068), (0, 0, 1)))
bake_down(blade, 16)
# The ground edge is bright metal of its own.
def bright(t): e, b = edge(t), back(t); v = lerp(b, e, 0.885); return [(0.00100, v), (0.00010, e + 0.00008), (-0.00010, e + 0.00008), (-0.00100, v)]
section("Edge", [(0.004 + t * L, bright(t)) for t in stations if 0.06 < t < 0.985], "P12_Steel")
# Guard, tang, scales, pommel
prism("Guard", smooth([(-0.0235, 0.0015), (-0.0250, 0.0050), (-0.0215, 0.0068), (0.0200, 0.0068), (0.0270, 0.0060), (0.0330, 0.0010), (0.0318, -0.0032), (0.0250, 0.0000), (0.0180, -0.0004), (-0.0190, -0.0004)], 5, True), 0.0150, "P12_Blued", 0.0014)
for k in range(5): prism("Jimping", box(-0.0205 + k * 0.0026, -0.0193 + k * 0.0026, 0.0066, 0.0074), 0.0100, "P12_Blued", 0.0002)
prism("Tang", smooth([(-0.0165, 0.001), (-0.0185, -0.020), (-0.0170, -0.055), (-0.0190, -0.095), (-0.0215, -0.112), (0.0180, -0.112), (0.0170, -0.095), (0.0195, -0.060), (0.0165, -0.030), (0.0165, 0.001)], 6, True), 0.0052, "P12_Blued", 0.0004)
wide = lambda u: curve(u, [(0, 0.0118), (0.12, 0.0122), (0.3, 0.0132), (0.5, 0.0142), (0.72, 0.0134), (0.88, 0.0130), (1, 0.0136)])
for q in (-1, 1):
    rows = []
    for k in range(29):
        u = k / 28; z = -0.0010 - u * 0.1030; f = curve(u, [(0, 0.0170), (0.12, 0.0150), (0.28, 0.0178), (0.42, 0.0190), (0.56, 0.0178), (0.72, 0.0190), (0.86, 0.0172), (1, 0.0186)]); b = curve(u, [(0, -0.0172), (0.3, -0.0186), (0.55, -0.0176), (0.8, -0.0190), (1, -0.0212)]); w = wide(u); pts = [(q * 0.0026, f), (q * w * 0.62, f - 0.0014), (q * w * 0.93, lerp(f, b, 0.22)), (q * w, lerp(f, b, 0.5)), (q * w * 0.93, lerp(f, b, 0.78)), (q * w * 0.62, b + 0.0014), (q * 0.0026, b)]; rows.append((z, pts))
    s = section("Scale", rows, "P12_Grip"); m = s.modifiers.new("Sub", "SUBSURF"); m.levels = m.render_levels = 1; m.subdivision_type = "SIMPLE"
    for k in range(9): z = -0.016 - k * 0.0098; c = place(prism("cut_groove", [(-0.024, -0.0009), (0.024, -0.0009), (0.024, 0.0009), (-0.024, 0.0009)], 0.0030, "P12_Steel", 0.0003), (0, 0, 0), (0, 1, 0)); c.matrix_world = Matrix.Translation((q * (wide((-z - 0.001) / 0.103) + 0.0002), 0, z)) @ Matrix.Rotation(q * 0.22, 4, "X"); cut(s, c)
    bake_down(s, 30)
    for y, z in ((-0.0005, -0.0125), (-0.0005, -0.0905)): place(lathe("Bolt_", [(-0.004, 0.0040), (0.0007, 0.0040), (0.0010, 0.0036), (0.0010, 0.0022), (-0.0006, 0.0020), (-0.0006, 0.0001)], "P12_Steel", seg=32), (q * (wide((-z - 0.001) / 0.103) - 0.0002), y, z), (q, 0, 0))
prism("Pommel", smooth([(-0.0216, -0.1035), (-0.0240, -0.1090), (-0.0225, -0.1160), (-0.0120, -0.1205), (0.0110, -0.1190), (0.0195, -0.1140), (0.0205, -0.1080), (0.0188, -0.1035)], 6, True), 0.0225, "P12_Blued", 0.0022); place(lathe("cut_hole", [(0, 0.0026), (0.04, 0.0026)], "P12_Steel", seg=24), (-0.02, -0.0145, -0.1120), (1, 0, 0)).hide_render = True
for o in [o for o in col.objects if o.name.startswith("cut_")]: bpy.data.objects.remove(o, do_unlink=True)
pipe("Cord", [(0.0110, -0.0140, -0.1120), (0.0130, -0.0180, -0.1170), (0.0080, -0.0230, -0.1290), (-0.0010, -0.0250, -0.1420), (-0.0060, -0.0240, -0.1330), (-0.0122, -0.0190, -0.1190), (-0.0112, -0.0140, -0.1120)], 0.0017, "P12_Rubber")
lathe("Bead", [(-0.0040, 0.0020), (-0.0036, 0.0046), (0.0036, 0.0046), (0.0040, 0.0020)], "P12_Brass", seg=24).location = (-0.0002, -0.0250, -0.1420)
mark("OSTRAND", 0.0042, 0.0045, 0.0265, 1, 0.0024, "P12_Mark"); mark("FANG 7", 0.0032, 0.0045, 0.0215, 1, 0.0024, "P12_Mark")
# Into the fist: along the middle line of the grip all guns share.
top, low = Vector((0, -0.0570, -0.0200)), Vector((0, -0.0973, -0.1320)); up = (top - low).normalized(); fwd = Vector((1, 0, 0)).cross(up) * -1; M = Matrix((( 1, 0, 0), (0, fwd.y, up.y), (0, fwd.z, up.z))).to_4x4(); M.translation = top + up * 0.008
for o in col.objects: o.matrix_world = M @ o.matrix_world
bpy.context.view_layer.update()
exec(open(H + "/kit_end.py").read())
