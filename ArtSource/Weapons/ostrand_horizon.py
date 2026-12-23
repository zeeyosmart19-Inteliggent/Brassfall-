"""Ostrand Horizon: original bolt-action precision rifle. Straight chassis, fluted barrel, big scope."""
import os; H = os.path.dirname(os.path.abspath(__file__)); COLLECTION = "OstrandHorizon"; LENGTH = 1.18
PAINT = [(0.118, 0.128, 0.100), (0.150, 0.160, 0.128)]; PAINT_ROUGH = (0.48, 0.66); PAINT_WEAR = 1.2; POLYMER = [(0.022, 0.023, 0.024), (0.038, 0.039, 0.040)]
exec(open(H + "/kit.py").read()); BZ = 0.026
c = prism("Chassis", [(-0.120, 0.010), (-0.128, -0.004), (-0.090, -0.021), (0.026, -0.021), (0.036, -0.034), (0.106, -0.034), (0.118, -0.019), (0.392, -0.019), (0.404, -0.008), (0.404, 0.014), (0.396, 0.018), (-0.10, 0.018)], 0.042, "P12_Paint", 0.0050); taper(c, lambda y, z: 0.78 if z < -0.016 else 1)
for s in (-1, 1):
    for i in range(5): y = 0.150 + i * 0.048; cut(c, prism(f"cut_slot{s}{i}", [(y, -0.003), (y + 0.005, -0.008), (y + 0.029, -0.008), (y + 0.034, -0.003), (y + 0.029, 0.004), (y + 0.005, 0.004)], 0.014, "P12_Steel", 0, x=s * 0.022))
cut(c, prism("cut_well", box(0.044, 0.098, -0.05, -0.02), 0.025, "P12_Steel", 0)); bake_down(c)
r = lathe("Receiver", [(-0.112, 0.0001), (-0.112, 0.0155), (-0.108, 0.0170), (0.122, 0.0170), (0.128, 0.0155), (0.128, 0.0110)], "P12_Blued", BZ, seg=80); cut(r, prism("cut_port", box(0.006, 0.082, 0.024, 0.052), 0.022, "P12_Steel", 0, x=0.009)); bake_down(r, 30)
lathe("Bolt", [(-0.150, 0.0001), (-0.150, 0.0100), (-0.146, 0.0115), (-0.128, 0.0115), (-0.124, 0.0095), (0.084, 0.0095), (0.084, 0.0001)], "P12_Steel", BZ, seg=48)
import mathutils
def rod(name, a, b, r0, r1, mat):
    a, b = Vector(a), Vector(b); L = (b - a).length; o = lathe(name, [(0, 0.0001), (0, r0), (L, r1), (L, 0.0001)], mat, seg=28); o.matrix_world = mathutils.Matrix.Translation(a) @ (b - a).to_track_quat("Y", "Z").to_matrix().to_4x4(); return o
rod("Bolt", (0.010, -0.112, BZ), (0.050, -0.124, BZ - 0.016), 0.0052, 0.0044, "P12_Steel"); bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=20, radius=0.0115, location=(0.054, -0.1255, BZ - 0.018)); bpy.context.object.name = "Bolt"; finish(bpy.context.object, "P12_Rubber", 0)
fl = [(0.12, 0.0145), (0.16, 0.0145), (0.19, 0.0125), (0.648, 0.0106)]; b = lathe("Barrel", fl, "P12_Blued", BZ, seg=96)
for k in range(6): a = k * math.tau / 6 + 0.26; cut(b, rod(f"cut_flute{k}", (0.0152 * math.sin(a), 0.24, BZ + 0.0152 * math.cos(a)), (0.0138 * math.sin(a), 0.56, BZ + 0.0138 * math.cos(a)), 0.0045, 0.0045, "P12_Steel"))
bake_down(b, 30); mb = prism("Brake", [(0.640, BZ - 0.0140), (0.704, BZ - 0.0125), (0.708, BZ - 0.009), (0.708, BZ + 0.009), (0.704, BZ + 0.0125), (0.640, BZ + 0.0140)], 0.034, "P12_Steel", 0.0030); [cut(mb, prism(f"cut_brake{i}", box(0.652 + i * 0.018, 0.662 + i * 0.018, BZ - 0.0085, BZ + 0.0085), 0.08, "P12_Steel", 0.001)) for i in range(3)]; bake_down(mb)
pistol_grip(); trigger_group(); curved_mag(0.0710, -0.026, 0.0235, 0.051, 0.066, 0.0, "P12_Polymer", 2)
st = prism("Stock", [(-0.100, 0.016), (-0.104, -0.008), (-0.180, -0.012), (-0.300, -0.052), (-0.352, -0.060), (-0.352, 0.026), (-0.180, 0.026)], 0.034, "P12_Paint", 0.0050); cut(st, prism("cut_stock", [(-0.176, 0.004), (-0.318, 0.004), (-0.318, -0.044), (-0.300, -0.040), (-0.186, -0.002)], 0.06, "P12_Steel", 0.005)); bake_down(st)
prism("Cheek", [(-0.330, 0.030), (-0.186, 0.030), (-0.194, 0.050), (-0.206, 0.054), (-0.316, 0.054), (-0.326, 0.048)], 0.038, "P12_Rubber", 0.009); loft("ButtPad", [(-0.351, -0.016, 0.0185, 0.0460, 4), (-0.357, -0.016, 0.0200, 0.0480, 4), (-0.374, -0.016, 0.0200, 0.0475, 4), (-0.381, -0.016, 0.0170, 0.0440, 3.4)], "P12_Rubber")
rail(-0.100, 0.118, 0.0405); SZ = 0.086
sc = lathe("Scope", [(-0.128, 0.0175), (-0.130, 0.0205), (-0.126, 0.0225), (-0.094, 0.0225), (-0.088, 0.0215), (-0.070, 0.0155), (0.108, 0.0155), (0.142, 0.0265), (0.146, 0.0285), (0.204, 0.0285), (0.207, 0.0275), (0.207, 0.0245), (0.170, 0.0240)], "P12_Polymer", SZ, seg=96); lathe("ScopeGlassB", [(-0.122, 0.0001), (-0.1225, 0.0178)], "P12_Blued", SZ, seg=64); lathe("ScopeGlassF", [(0.1905, 0.0001), (0.190, 0.0245)], "P12_Blued", SZ, seg=64)
for i in range(18): a = i * math.tau / 18; prism(f"ZoomRib{i}", box(-0.112, -0.098, -0.0011, 0.0011), 0.0024, "P12_Rubber", 0.0004).matrix_world = mathutils.Matrix.Translation((0.0227 * math.sin(a), 0, SZ + 0.0227 * math.cos(a))) @ mathutils.Matrix.Rotation(a, 4, "Y")
prism("Saddle", box(-0.002, 0.040, SZ - 0.017, SZ + 0.017), 0.034, "P12_Polymer", 0.006)
for d, n in ((Vector((0, 0, 1)), "T"), (Vector((1, 0, 0)), "R")): p0 = Vector((0, 0.019, SZ)) + d * 0.016; rod("Turret" + n, p0, p0 + d * 0.008, 0.0105, 0.0105, "P12_Polymer"); rod("TurretCap" + n, p0 + d * 0.008, p0 + d * 0.022, 0.0125, 0.0120, "P12_Blued")
for y in (-0.046, 0.082): prism("RingFoot", box(y - 0.009, y + 0.009, 0.0495, SZ - 0.010), 0.024, "P12_Blued", 0.0030); lathe("Ring", [(y - 0.009, 0.0154), (y - 0.009, 0.0185), (y - 0.0075, 0.0196), (y + 0.0075, 0.0196), (y + 0.009, 0.0185), (y + 0.009, 0.0154)], "P12_Blued", SZ, seg=80)
for s in (-1, 1): rod("BipodLeg", (s * 0.017, 0.372, -0.022), (s * 0.024, 0.200, -0.034), 0.0058, 0.0050, "P12_Blued"); rod("BipodFoot", (s * 0.024, 0.200, -0.034), (s * 0.0246, 0.184, -0.035), 0.0075, 0.0070, "P12_Rubber")
prism("BipodHead", box(0.364, 0.394, -0.032, -0.017), 0.040, "P12_Blued", 0.004)
for y, z in ((-0.080, -0.006), (0.110, -0.010)): pin(y, z, 0.0212)
stamp("StampL1", "OSTRAND", 0.0105, 0.062, 0.0030, -1, 0.0212); stamp("StampL2", "HORIZON  8.6", 0.0048, 0.062, -0.0068, -1, 0.0212); stamp("StampR", "NO 00962", 0.0044, 0.030, -0.004, 1, 0.0212)
exec(open(H + "/kit_end.py").read())
