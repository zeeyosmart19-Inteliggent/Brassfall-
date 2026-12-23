"""Tallis Hornet: original compact submachine gun. Round receiver tube over a boxy frame, wire stock."""
import os; H = os.path.dirname(os.path.abspath(__file__)); COLLECTION = "TallisHornet"; LENGTH = 0.66
PAINT = [(0.060, 0.082, 0.070), (0.082, 0.108, 0.092)]; PAINT_ROUGH = (0.42, 0.60); PAINT_WEAR = 1.7; POLYMER = [(0.020, 0.021, 0.021), (0.034, 0.035, 0.035)]
exec(open(H + "/kit.py").read()); BZ = 0.018
t = loft("Tube", [(-0.132, 0.020, 0.0170, 0.0200, 2.6), (-0.128, 0.020, 0.0185, 0.0215, 2.6), (0.120, 0.020, 0.0185, 0.0215, 2.6), (0.126, 0.020, 0.0170, 0.0200, 2.6)], "P12_Paint", sub=1); cut(t, prism("cut_port", box(0.010, 0.060, 0.012, 0.030), 0.02, "P12_Steel", 0.002, x=0.017)); bake_down(t, 30); prism("Bolt", box(0.0, 0.058, 0.0125, 0.0295), 0.026, "P12_Steel", 0.003)
f = prism("Lower", [(-0.112, 0.004), (-0.112, -0.012), (-0.088, -0.021), (0.030, -0.021), (0.040, -0.052), (0.082, -0.052), (0.090, -0.018), (0.110, -0.004), (0.110, 0.006)], 0.029, "P12_Paint", 0.0030); cut(f, prism("cut_well", box(0.0455, 0.077, -0.07, -0.03), 0.021, "P12_Steel", 0)); bake_down(f)
curved_mag(0.0612, -0.034, 0.0195, 0.029, 0.165, 0.010, "P12_Steel", 4); pistol_grip(); trigger_group()
h = loft("Handguard", [(0.112, 0.006, 0.0195, 0.0225, 3), (0.120, 0.004, 0.0215, 0.0235, 3), (0.232, 0.003, 0.0215, 0.0225, 3), (0.246, 0.005, 0.0185, 0.0195, 3)], "P12_Polymer", sub=1)
for i in range(7): cut(h, prism(f"cut_rib{i}", box(0.128 + i * 0.0145, 0.1335 + i * 0.0145, -0.03, 0.020), 0.0385 + 0.0, "P12_Steel", 0, x=0.0385)); cut(h, prism(f"cut_ribb{i}", box(0.128 + i * 0.0145, 0.1335 + i * 0.0145, -0.03, 0.020), 0.0385, "P12_Steel", 0, x=-0.0385))
bake_down(h, 30); lathe("Barrel", [(0.10, 0.0078), (0.286, 0.0078)], "P12_Blued", BZ); lathe("Shroud", [(0.244, 0.0090), (0.244, 0.0140), (0.248, 0.0152), (0.300, 0.0152), (0.305, 0.0140), (0.305, 0.0075), (0.29, 0.0060), (0.2, 0.0050)], "P12_Blued", BZ, seg=80)
for i in range(3):
    for k in range(6): a = k * math.tau / 6 + i * 0.5; o = lathe("ShroudHole", [(0, 0.0001), (0, 0.0030), (0.0008, 0.0036), (0.0012, 0.0036), (0.0012, 0.0001)], "P12_Steel", seg=16); o.rotation_euler = (a, 0, 0); o.rotation_euler = (math.pi / 2, 0, 0); o.matrix_world = __import__("mathutils").Matrix.Translation((0.0150 * math.sin(a), 0.256 + i * 0.016, BZ + 0.0150 * math.cos(a))) @ Vector((math.sin(a), 0, math.cos(a))).to_track_quat("Y", "Z").to_matrix().to_4x4()
rail(-0.110, 0.108, 0.0405); glass_sight(-0.020, 0.0505)
for s in (-1, 1):   # wire stock
    o = lathe("Wire", [(-0.300, 0.0001), (-0.300, 0.0034), (-0.10, 0.0034)], "P12_Blued", 0.012, x=s * 0.0195, seg=20)
prism("StockHinge", box(-0.128, -0.104, 0.002, 0.024), 0.046, "P12_Blued", 0.004); loft("Butt", [(-0.296, -0.010, 0.0220, 0.0460, 5), (-0.302, -0.010, 0.0232, 0.0475, 5), (-0.312, -0.010, 0.0232, 0.0470, 5), (-0.317, -0.010, 0.0205, 0.0440, 4)], "P12_Rubber"); prism("Brace", [(-0.300, -0.050), (-0.293, -0.050), (-0.200, 0.008), (-0.210, 0.008)], 0.007, "P12_Blued", 0.002)
prism("Charging", box(0.030, 0.043, 0.036, 0.0425), 0.012, "P12_Steel", 0.0016, x=-0.021); prism("Selector", [(-0.062, -0.010), (-0.042, -0.006), (-0.042, -0.001), (-0.062, -0.004)], 0.0036, "P12_Steel", 0.0012, x=-0.0160); prism("MagCatch", [(0.026, -0.030), (0.034, -0.030), (0.036, -0.054), (0.030, -0.056)], 0.012, "P12_Steel", 0.0016)
for y, z in ((-0.090, -0.006), (0.098, -0.002)): pin(y, z, 0.0146)
stamp("StampL1", "TALLIS", 0.0080, 0.062, -0.0150, -1, 0.0147); stamp("StampR", "HORNET  9 mm  NO 31552", 0.0036, 0.010, -0.0125, 1, 0.0147)
exec(open(H + "/kit_end.py").read())
