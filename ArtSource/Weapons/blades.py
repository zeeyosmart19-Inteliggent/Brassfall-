"""The five other hand weapons. Each is modelled standing on its handle, then set into the same place as every pistol grip, so that the same right hand holds it.
Run like arsenal.py: GUN=<id> Blender -b --factory-startup --python blades.py -- <blend> <preview> <hdri> <turn>"""
import os; H = os.path.dirname(os.path.abspath(__file__)); GUN = os.environ["GUN"]; COLLECTION = "".join(p.capitalize() for p in GUN.split("_")); LENGTH = {"merrow_stiletto": 0.44, "tallis_talon": 0.34, "corvane_hatchet": 0.95, "varrow_spade": 1.10, "varrow_pry": 1.10}[GUN]; MIDDLE = 0.0
PAINT = {"merrow_stiletto": [(0.20, 0.20, 0.205), (0.27, 0.27, 0.275)], "tallis_talon": [(0.030, 0.031, 0.033), (0.045, 0.046, 0.049)], "corvane_hatchet": [(0.030, 0.031, 0.033), (0.050, 0.051, 0.054)], "varrow_spade": [(0.056, 0.061, 0.038), (0.074, 0.080, 0.052)], "varrow_pry": [(0.200, 0.022, 0.014), (0.260, 0.032, 0.020)]}[GUN]
PAINT_ROUGH = (0.26, 0.42); PAINT_WEAR = 1.9; POLYMER = {"tallis_talon": [(0.150, 0.075, 0.022), (0.185, 0.095, 0.030)], "corvane_hatchet": [(0.185, 0.142, 0.092), (0.215, 0.168, 0.112)]}.get(GUN, [(0.020, 0.021, 0.019), (0.030, 0.031, 0.028)]); SOOT = [(0.5, 0.01, 0.01), (0.5, 0.01, 0.01)]
WOOD = [(0.060, 0.022, 0.010), (0.150, 0.062, 0.026), (0.245, 0.115, 0.050)]
exec(open(H + "/kit.py").read()); exec(open(H + "/forge.py").read()); from mathutils import Matrix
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

sharp_curve = curve
def curve(t, pts):
    """The same outline without its corners."""
    r = min(t, 1 - t, 0.09); return sum(sharp_curve(t + r * k / 4, pts) for k in range(-4, 5)) / 9
def knife(L, edge, back, thick=0.0029, double=False, start=0.055, z0=0.004, saw=0):
    """A ground blade of length L. edge and back give its outline from 0 at the guard to 1 at the tip."""
    def ring(t):
        e, b = edge(t), back(t); th = lerp(thick, 0.0011, max(0, (t - 0.5) / 0.5) ** 1.5); mid = lerp(b, e, 0.5)
        if double: v = 0.00006 if t > start else th * 0.9; return [(th, mid), (th * 0.42, lerp(b, e, 0.90)), (v, e), (-v, e), (-th * 0.42, lerp(b, e, 0.90)), (-th, mid), (-th * 0.42, lerp(b, e, 0.10)), (-v, b), (v, b), (th * 0.42, lerp(b, e, 0.10))]
        g = lerp(b, e, 0.40); w = lerp(b, e, 0.89)
        return [(th, lerp(b, e, 0.6)), (th, lerp(b, e, 0.9)), (th * 0.9, e), (-th * 0.9, e), (-th, lerp(b, e, 0.9)), (-th * 0.92, b), (th * 0.92, b)] if t < start else [(th, g), (0.00085, w), (0.00006, e), (-0.00085, w), (-th, g), (-th * 0.92, b), (th * 0.92, b)]
    ts = sorted({0, start - 0.004, start + 0.0001, start + 0.02} | {k / 60 for k in range(5, 60)} | {0.992, 0.999}); o = section("Blade", [(z0 + t * L, ring(t)) for t in ts], "P12_Paint")
    for k in range(saw): cut(o, place(prism("cut_tooth", [(-0.0030, 0), (0.0030, 0), (0.0008, 0.0046), (-0.0002, 0.0046)], 0.03, "P12_Steel", 0), (0, back(0.2) - 0.0007, z0 + 0.03 + k * 0.0068), (0, 0, 1)))
    bake_down(o, 16)
    def shine(t, e, b): v = lerp(b, e, 0.885); return [(0.00100, v), (0.00010, e + (0.00008 if e > b else -0.00008)), (-0.00010, e + (0.00008 if e > b else -0.00008)), (-0.00100, v)]
    section("Edge", [(z0 + t * L, shine(t, edge(t), back(t))) for t in ts if start < t < 0.985], "P12_Steel")
    if double: section("Edge", [(z0 + t * L, shine(t, back(t), edge(t))) for t in ts if start < t < 0.985], "P12_Steel")
def shaft(z0, z1, r0, r1, mat, name="Shaft", flat=0.78, n=20):
    """A straight handle, oval, thicker front to back."""
    rows = []
    for k in range(n + 1): u = k / n; r = lerp(r0, r1, u); rows.append((lerp(z0, z1, u), [(flat * r * math.cos(a), r * math.sin(a)) for a in [i * math.tau / 40 for i in range(40)]]))
    o = section(name, rows, mat); o.data.set_sharp_from_angle(angle=math.radians(40)); return o
def rings(o, z0, z1, n, r, depth=0.0010, w=0.0016):
    for k in range(n): c = lathe("cut_ring", [(-w / 2, r + 0.01), (-w / 2, r - depth), (w / 2, r - depth), (w / 2, r + 0.01)], "P12_Steel", seg=48); c.rotation_euler.x = math.pi / 2; c.location.z = lerp(z0, z1, k / max(n - 1, 1)); bpy.context.view_layer.update(); cut(o, c)
def upright(name, prof, mat, y=0.0, seg=48): o = lathe(name, prof, mat, seg=seg); o.matrix_world = Matrix.Translation((0, y, 0)) @ Matrix.Rotation(math.pi / 2, 4, "X"); return o
def wrap(z0, z1, r, n, mat="P12_Rubber", flat=0.80, thick=0.0016):
    pts = [(flat * r * math.cos(a), r * math.sin(a), lerp(z0, z1, k / (n * 14))) for k in range(n * 14 + 1) for a in [k * math.tau / 14]]; pipe("Cord", pts, thick, mat, 2, 5)
def stamp_(text, size, y, z, x): mark(text, size, y, z, 1, x, "P12_Mark"); mark(text, size, y, z, -1, x, "P12_Mark")

def merrow_stiletto():
    e = lambda t: curve(t, [(0, 0.0125), (0.08, 0.0128), (0.5, 0.0112), (0.8, 0.0075), (0.95, 0.0024), (1, 0.0002)]); knife(0.190, e, lambda t: -e(t), 0.0033, True)
    prism("Guard", smooth([(-0.0400, 0.0010), (-0.0420, 0.0060), (-0.0360, 0.0074), (0.0000, 0.0060), (0.0360, 0.0074), (0.0420, 0.0060), (0.0400, 0.0010), (0.0300, -0.0010), (-0.0300, -0.0010)], 5, True), 0.0130, "P12_Brass", 0.0016); [upright("GuardEnd", [(-0.0050, 0.0001), (-0.0044, 0.0040), (0, 0.0055), (0.0044, 0.0040), (0.0050, 0.0001)], "P12_Brass", y).__setattr__("location", (0, y, 0.0042)) for y in (-0.0430, 0.0430)]
    s = shaft(-0.0015, -0.1040, 0.0160, 0.0170, "P12_Wood"); rings(s, -0.014, -0.092, 11, 0.0168, 0.0004, 0.0030); bake_down(s, 40); [upright("Collar", [(z - 0.0030, 0.0165), (z - 0.0020, 0.0186), (z + 0.0020, 0.0186), (z + 0.0030, 0.0165)], "P12_Brass").__setattr__("scale", (0.82, 1, 1)) for z in (-0.0040, -0.1020)]
    upright("Pommel", [(-0.1040, 0.0150), (-0.1080, 0.0190), (-0.1150, 0.0200), (-0.1220, 0.0150), (-0.1240, 0.0070), (-0.1290, 0.0060), (-0.1300, 0.0001)], "P12_Brass")
def tallis_talon():
    # A hooked blade: the outline bends forward, so every ring also moves.
    bend = lambda t: 0.052 * t ** 2.0; knife(0.108, lambda t: bend(t) + curve(t, [(0, 0.0150), (0.3, 0.0110), (0.7, 0.0050), (1, 0.0002)]), lambda t: bend(t) - curve(t, [(0, 0.0140), (0.35, 0.0165), (0.7, 0.0120), (0.92, 0.0040), (1, 0.0)]), 0.0030)
    prism("Guard", smooth([(-0.0190, -0.0010), (-0.0200, 0.0050), (0.0000, 0.0062), (0.0230, 0.0050), (0.0270, -0.0040), (0.0190, -0.0030)], 5, True), 0.0150, "P12_Blued", 0.0014)
    s = shaft(-0.0010, -0.1030, 0.0172, 0.0166, "P12_Polymer", flat=0.66); [cut(s, place(prism("cut_groove", [(-0.024, -0.0010), (0.024, -0.0010), (0.024, 0.0010), (-0.024, 0.0010)], 0.0036, "P12_Steel", 0.0003), (q * 0.0113, 0, -0.018 - k * 0.0088), (0, 1, 0))) for q in (-1, 1) for k in range(9)]; bake_down(s, 34); [place(lathe("Bolt_", [(-0.004, 0.0040), (0.0010, 0.0040), (0.0014, 0.0034), (0.0014, 0.0020), (-0.0004, 0.0018), (-0.0004, 0.0001)], "P12_Steel", seg=32), (q * 0.0112, 0, z), (q, 0, 0)) for q in (-1, 1) for z in (-0.0095, -0.0975)]
    ring_ = torus("Ring", 0, -0.1215, 0.0160, 0.0044, "P12_Blued", rot=(0, math.pi / 2, 0)); ring_.scale.z = 0.8
def corvane_hatchet():
    s = shaft(-0.1220, 0.2050, 0.0172, 0.0135, "P12_Polymer", flat=0.62, n=40); rings(s, -0.108, -0.008, 13, 0.0176, 0.0008, 0.0024); bake_down(s, 40); zc = 0.176
    h = section("Head", [(x, []) for x in ()] or [(zc - 0.021, [(0.0105, -0.016), (0.0110, 0.012), (0.0050, 0.040), (0.0012, 0.074), (-0.0012, 0.074), (-0.0050, 0.040), (-0.0110, 0.012), (-0.0105, -0.016)]), (zc, [(0.0110, -0.018), (0.0115, 0.013), (0.0052, 0.042), (0.0011, 0.079), (-0.0011, 0.079), (-0.0052, 0.042), (-0.0115, 0.013), (-0.0110, -0.018)]), (zc + 0.021, [(0.0105, -0.016), (0.0110, 0.012), (0.0050, 0.040), (0.0012, 0.074), (-0.0012, 0.074), (-0.0050, 0.040), (-0.0110, 0.012), (-0.0105, -0.016)])], "P12_Paint"); finish(h, "P12_Paint", 0.0012)
    b = prism("Bit", smooth([(0.034, zc - 0.0200), (0.058, zc - 0.0330), (0.0800, zc - 0.0480), (0.0880, zc - 0.0250), (0.0905, zc), (0.0880, zc + 0.0230), (0.0820, zc + 0.0390), (0.058, zc + 0.0270), (0.034, zc + 0.0200)], 6, True), 0.0100, "P12_Paint", 0.0006); taper(b, lambda y, z: max(0.05, 1 - (y - 0.034) / 0.056)); e = prism("Edge", smooth([(0.0795, zc - 0.0470), (0.0800, zc - 0.0480), (0.0880, zc - 0.0250), (0.0906, zc), (0.0880, zc + 0.0230), (0.0820, zc + 0.0390), (0.0815, zc + 0.0380), (0.0840, zc + 0.0200), (0.0850, zc), (0.0835, zc - 0.0240)], 4, True), 0.0022, "P12_Steel", 0.0003); taper(e, lambda y, z: 0.12 if y > 0.0860 else 1)
    k = prism("Spike", smooth([(-0.012, zc + 0.0140), (-0.040, zc + 0.0060), (-0.0760, zc - 0.0110), (-0.0400, zc - 0.0080), (-0.012, zc - 0.0140)], 5, True), 0.0150, "P12_Paint", 0.0012); taper(k, lambda y, z: max(0.10, 1 - (-y - 0.012) / 0.066)); [socket((q * 0.0114, y, z), (q, 0, 0), 0.0036) for q in (-1, 1) for y, z in ((-0.004, zc + 0.010), (-0.004, zc - 0.010))]; pipe("Cord", [(0, -0.004, -0.116), (0.006, -0.012, -0.124), (0.004, -0.020, -0.146), (-0.002, -0.020, -0.152), (-0.006, -0.010, -0.130), (0, -0.004, -0.116)], 0.0018, "P12_Rubber")
def varrow_spade():
    s = shaft(-0.1230, 0.1500, 0.0165, 0.0160, "P12_Wood", flat=0.92, n=40); bake_down(s, 40); upright("Collar", [(0.128, 0.0165), (0.130, 0.0205), (0.142, 0.0208), (0.144, 0.0190), (0.162, 0.0190), (0.166, 0.0150), (0.166, 0.0001)], "P12_Blued"); upright("Cap", [(-0.1210, 0.0168), (-0.1220, 0.0185), (-0.1290, 0.0185), (-0.1310, 0.0140), (-0.1310, 0.0001)], "P12_Blued"); r = upright("Nut", [(0.143, 0.0212), (0.144, 0.0222, ), (0.152, 0.0222), (0.153, 0.0212)], "P12_Steel")
    L = 0.190; w = lambda t: curve(t, [(0, 0.0420), (0.06, 0.0640), (0.20, 0.0730), (0.55, 0.0720), (0.78, 0.0560), (0.92, 0.0300), (1, 0.0010)]); rows = []
    for k in range(37):
        t = k / 36; half_ = w(t) * 0.98; dish = 0.0125 * (1 - t * 0.7); n = 14; ys = [lerp(-half_, half_, i / n) for i in range(n + 1)]; f = lambda y: dish * (y / max(half_, 1e-4)) ** 2 - dish + 0.0035 * math.cos(min(1, abs(y) / 0.014) * math.pi / 2) * (1 - t); rows.append((0.160 + t * L, [(f(y) + 0.0011, y) for y in ys] + [(f(y) - 0.0011, y) for y in reversed(ys)]))
    b = section("Head", rows, "P12_Paint"); b.data.set_sharp_from_angle(angle=math.radians(50)); [socket((0.0010 - 0.0100, y, 0.176), (1, 0, 0), 0.0038) for y in (-0.014, 0.014)]; box_ = prism("Neck", [(-0.017, 0.146), (0.017, 0.146), (0.013, 0.206), (-0.013, 0.206)], 0.0100, "P12_Blued", 0.0020, x=-0.0040)
def varrow_pry():
    s = shaft(-0.1300, 0.2300, 0.0118, 0.0118, "P12_Paint", flat=0.90, n=24); wrap(-0.112, -0.004, 0.0124, 28, "P12_Rubber", 0.92, 0.0021)
    def claw(path, w0, w1, t0, t1, name):
        rows = []; n = len(path); bm = []
        for k, (y, z) in enumerate(path):
            a, b = path[max(k - 1, 0)], path[min(k + 1, n - 1)]; d = Vector((0, b[0] - a[0], b[1] - a[1])).normalized(); q = Vector((1, 0, 0)).cross(d); u = k / (n - 1); w, t = lerp(w0, w1, u), lerp(t0, t1, u); rows.append([Vector((0, y, z)) + Vector((x * w, 0, 0)) + q * (h * t) for x, h in ((-1, -0.6), (-0.6, -1), (0.6, -1), (1, -0.6), (1, 0.6), (0.6, 1), (-0.6, 1), (-1, 0.6))])
        mesh = bmesh.new(); rr = [[mesh.verts.new(p) for p in r_] for r_ in rows]
        for a, b in zip(rr, rr[1:]):
            for i in range(8): mesh.faces.new((a[i], a[(i + 1) % 8], b[(i + 1) % 8], b[i]))
        mesh.faces.new(rr[0]); mesh.faces.new(rr[-1]); bmesh.ops.recalc_face_normals(mesh, faces=mesh.faces); me = bpy.data.meshes.new(name); mesh.to_mesh(me); mesh.free(); o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); finish(o, "P12_Paint", 0); o.data.set_sharp_from_angle(angle=math.radians(38)); return o
    hook = claw([(0, 0.226)] + [(0.030 - 0.030 * math.cos(a), 0.232 + 0.036 * math.sin(a)) for a in [k * math.radians(205) / 18 for k in range(19)]], 0.0106, 0.0165, 0.0116, 0.0026, "Hook"); cut(hook, place(prism("cut_nail", [(-0.0045, -0.03), (0.0045, -0.03), (0.0012, 0.024), (-0.0012, 0.024)], 0.05, "P12_Steel", 0), (0, 0.062, 0.212), (0, 0.25, 1))); bake_down(hook, 38); claw([(0, -0.128), (0.001, -0.140), (0.005, -0.152), (0.012, -0.164)], 0.0106, 0.0150, 0.0106, 0.0018, "Tail")

globals()[GUN]()
for o in [o for o in col.objects if o.name.startswith("cut_")]: bpy.data.objects.remove(o, do_unlink=True)
top, low = Vector((0, -0.0570, -0.0200)), Vector((0, -0.0973, -0.1320)); up = (top - low).normalized(); fwd = Vector((1, 0, 0)).cross(up) * -1; M = Matrix((( 1, 0, 0), (0, fwd.y, up.y), (0, fwd.z, up.z))).to_4x4(); M.translation = top + up * 0.008
bpy.context.view_layer.update()
for o in col.objects: o.matrix_world = M @ o.matrix_world
bpy.context.view_layer.update()
exec(open(H + "/kit_end.py").read())
