"""Fighters for both factions. Body proportions and skin weights: MakeHuman base mesh (CC0). Uniform, gear, camouflage and all textures are original.
Run: Blender -b --factory-startup --python soldier.py -- <stillwater|ferrymen> <outDir> <textureSize or 0> [preview.png hdri]"""
import bpy, bmesh, gzip, json, math, os, random, sys
import numpy as np
from mathutils import Vector, Matrix, Euler
from mathutils.kdtree import KDTree
from mathutils.bvhtree import BVHTree
HERE = os.path.dirname(os.path.abspath(__file__)); A = sys.argv[sys.argv.index("--") + 1:]; WHO, OUT, SIZE = A[0], A[1], int(A[2]); PREVIEW = A[3:5]
bpy.ops.wm.read_factory_settings(use_empty=True); scene = bpy.context.scene; random.seed(5); STILL = WHO == "stillwater"
exec(open(HERE + "/fp_materials.py").read())
M = os.path.expanduser("~/Library/Application Support/Blender/5.3/extensions/blender_org/mpfb/data")

# ---------------------------------------------------------------- body: base mesh plus shape targets
V, groups, cur = [], {}, None
for l in open(M + "/3dobjs/base.obj"):
    if l.startswith("v "): V.append([float(x) for x in l.split()[1:4]])
    elif l.startswith("g "): cur = groups.setdefault(l.split()[1], [])
    elif l.startswith("f "): cur.append([int(x.split("/")[0]) - 1 for x in l.split()[1:]])
V = np.array(V)
def target(name, k):
    for l in gzip.open(f"{M}/targets/{name}.target.gz", "rt"):
        p = l.split()
        if len(p) == 4 and p[0][0] != "#": V[int(p[0])] += k * np.array([float(x) for x in p[1:]])
for race in ("caucasian", "african", "asian"): target(f"macrodetails/{race}-male-young", 1 / 3)
target("macrodetails/universal-male-young-maxmuscle-averageweight", 0.55); target("macrodetails/universal-male-young-averagemuscle-averageweight", 0.45)
V = np.stack([V[:, 0], -V[:, 2], V[:, 1]], 1) * 0.1; body_ids = sorted({i for f in groups["body"] for i in f}); V[:, 2] -= V[body_ids, 2].min(); V *= 1.80 / V[body_ids, 2].max()   # metres, Z up, facing -Y
def joint(n): return V[sorted({i for f in groups[n] for i in f})].mean(0)
RIG = json.load(open(M + "/rigs/standard/rig.game_engine.json")); RIG = RIG.get("bones", RIG); W = json.load(open(M + "/rigs/standard/weights.game_engine.json"))["weights"]
weights = {}
for b, l in W.items():
    for i, w in l: weights.setdefault(i, {})[b] = w
def place(e): return joint(e["cube_name"]) if e.get("strategy") == "CUBE" else (V[e["vertex_index"]] if "vertex_index" in e else V[e["vertex_indices"]].mean(0) if "vertex_indices" in e else np.array(e["default_position"]))
ad = bpy.data.armatures.new("Rig"); arm = bpy.data.objects.new("Rig", ad); scene.collection.objects.link(arm); bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode="EDIT")
J = {}
for n, b in RIG.items():
    e = ad.edit_bones.new(n); e.head = place(b["head"]) if n != "Root" else (0, 0, 0); e.tail = place(b["tail"]) if n != "Root" else (0, 0, 0.1); e.roll = b.get("roll", 0) if isinstance(b.get("roll", 0), (int, float)) else 0; J[n] = np.array(e.head); J[n + ".t"] = np.array(e.tail)
for n, b in RIG.items():
    if b.get("parent"): ad.edit_bones[n].parent = ad.edit_bones[b["parent"]]
bpy.ops.object.mode_set(mode="OBJECT")

def mesh(name, v, f, mat=None, smooth=True):
    me = bpy.data.meshes.new(name); me.from_pydata([tuple(p) for p in v], [], [tuple(q) for q in f]); me.update(); o = bpy.data.objects.new(name, me); scene.collection.objects.link(o)
    if mat: me.materials.append(mat)
    me.shade_smooth() if smooth else None; return o
def part(name, faces, mat, grow=0.0):
    ids = sorted({i for f in faces for i in f}); m = {k: n for n, k in enumerate(ids)}; o = mesh(name, V[ids], [[m[i] for i in f] for f in faces], mat)
    if grow: push(o, grow)
    return o
def coords(o): a = np.empty(len(o.data.vertices) * 3); o.data.vertices.foreach_get("co", a); return a.reshape(-1, 3)
def setco(o, a): o.data.vertices.foreach_set("co", a.ravel()); o.data.update()
def normals(o): a = np.empty(len(o.data.vertices) * 3); o.data.vertices.foreach_get("normal", a); return a.reshape(-1, 3)
def push(o, d): setco(o, coords(o) + normals(o) * (d[:, None] if isinstance(d, np.ndarray) else d))
def mod(o, kind, **k):
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o; m = o.modifiers.new("m", kind)
    for a, b in k.items(): setattr(m, a, b)
    bpy.ops.object.modifier_apply(modifier=m.name); return o
def lap(o, n, f=0.5, keep=None):
    c = coords(o); e = np.empty(len(o.data.edges) * 2, int); o.data.edges.foreach_get("vertices", e); e = e.reshape(-1, 2); deg = np.bincount(e.ravel(), minlength=len(c))[:, None]
    for _ in range(n):
        s = np.zeros_like(c); np.add.at(s, e[:, 0], c[e[:, 1]]); np.add.at(s, e[:, 1], c[e[:, 0]]); q = c + f * (s / np.maximum(deg, 1) - c); c = q if keep is None else np.where(keep[:, None], c, q)
    setco(o, c)
def near(p, a, b):
    """How far along a-b each point sits (0 to 1) and its distance from that line."""
    d = b - a; t = np.clip(((p - a) @ d) / (d @ d), 0, 1); return t, np.linalg.norm(p - a - t[:, None] * d, axis=1)
def sm(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

# ---------------------------------------------------------------- materials
def cloth(name, pal, scale=1.0, plain=False, weave=1500):
    m, g = new_mat(name)
    if not g: return m
    P = g.obj; w1 = g.noise(P, 9 * scale, 4); sep = g.nt.nodes.new("ShaderNodeSeparateXYZ"); g.nt.links.new(P, sep.inputs[0]); X, Y, Z = sep.outputs
    if plain: c = g.mix(g.step(g.noise(P, 5, 6, 0.7), 0.35, 0.7), pal[0], pal[1])
    else:   # broken driftwood bands, stretched sideways, with ragged ends
        q = g.vec(g.m("ADD", g.m("MULTIPLY", X, 1.0), g.m("MULTIPLY", w1, 0.10)), Y, g.m("MULTIPLY", g.m("ADD", Z, g.m("MULTIPLY", w1, 0.03)), 2.5)); rag = g.m("MULTIPLY", g.noise(g.vec(g.m("MULTIPLY", X, 40.0), g.m("MULTIPLY", Y, 40.0), g.m("MULTIPLY", Z, 260.0)), 1.0, 3), 0.06); c = pal[0]
        for i, (sc, lo) in enumerate(((7, 0.52), (9.5, 0.565), (12, 0.60))): c = g.mix(g.step(g.m("ADD", g.noise(g.nt_offset(q, i * 3.7), sc * scale, 3, 0.5), rag), lo, lo + 0.012), c, pal[1 + i])
    a, b = [g.m("ABSOLUTE", g.m("SINE", g.m("MULTIPLY", g.m("ADD", g.m("MULTIPLY", X, 0.8), g.m("MULTIPLY", k, 1.0)), weave * 2))) for k in (Z, Y)]; wv = g.m("MAXIMUM", a, g.m("ABSOLUTE", g.m("SINE", g.m("MULTIPLY", Z, weave * 2.4)))); wr = g.noise(P, 26, 6, 0.62); dust = g.step(g.noise(P, 7, 8, 0.7), 0.44, 0.72); low = g.m("SUBTRACT", 1.0, g.step(Z, 0.1, 0.75))
    c = g.mix(g.m("MULTIPLY", dust, 0.28), c, (0.26, 0.235, 0.19)); c = g.mix(g.m("MULTIPLY", low, g.m("MULTIPLY", dust, 0.6)), c, (0.20, 0.165, 0.12)); c = g.mix(g.m("MULTIPLY", g.step(wr, 0.55, 0.75), 0.22), c, (0.4, 0.38, 0.34)); g.finish(c, 0.9, g.m("ADD", g.m("MULTIPLY", wv, 0.25), g.m("MULTIPLY", wr, 1.4)), 0.0016, 0.2); return m
def offset(self, v, k): n = self.nt.nodes.new("ShaderNodeVectorMath"); n.operation = "ADD"; self.nt.links.new(v, n.inputs[0]); n.inputs[1].default_value = (k, k * 1.3, k * 0.7); return n.outputs[0]
G.nt_offset = offset
def solid(name, col, rough, metal=0.0, edge=None, grain=900, bump=0.0004):
    m, g = new_mat(name)
    if not g: return m
    n = g.noise(g.obj, 24, 7, 0.65); f = g.noise(g.obj, grain, 2); ge = g.nt.nodes.new("ShaderNodeNewGeometry"); wear = g.step(g.m("ADD", ge.outputs["Pointiness"], g.m("MULTIPLY", g.m("SUBTRACT", n, 0.5), 0.10)), 0.525, 0.565)
    c = g.mix(g.m("MULTIPLY", g.step(n, 0.4, 0.75), 0.35), col, tuple(min(1, x * 1.7 + 0.02) for x in col)); c = g.mix(g.m("MULTIPLY", wear, 0.75), c, edge or tuple(min(1, x * 2.2 + 0.05) for x in col)); g.finish(c, g.m("ADD", rough, g.m("MULTIPLY", g.m("SUBTRACT", n, 0.5), 0.28)), f, bump); g.b.inputs["Metallic"].default_value = metal; return m
if STILL: PAL = ((0.115, 0.135, 0.150), (0.062, 0.075, 0.086), (0.330, 0.320, 0.285), (0.028, 0.032, 0.036)); GEAR, ACC, SHELL = (0.060, 0.070, 0.078), (0.78, 0.18, 0.02), (0.36, 0.355, 0.33)
else: PAL = ((0.120, 0.036, 0.024), (0.052, 0.020, 0.016), (0.215, 0.165, 0.110), (0.020, 0.018, 0.017)); GEAR, ACC, SHELL = (0.036, 0.032, 0.028), (0.30, 0.055, 0.025), (0.09, 0.075, 0.06)
UNI = cloth("CH_Uniform", PAL) if STILL else cloth("CH_Uniform", (PAL[0], PAL[1]), plain=True, weave=900); PANTS = cloth("CH_Pants", PAL) if STILL else cloth("CH_Pants", ((0.030, 0.029, 0.028), (0.052, 0.048, 0.043)), plain=True, weave=900)
NYL = cloth("CH_Nylon", (GEAR, tuple(x * 1.5 for x in GEAR)), plain=True, weave=700); POUCH = cloth("CH_Pouch", (tuple(x * 1.15 for x in GEAR), tuple(x * 1.8 for x in GEAR)) if STILL else ((0.20, 0.155, 0.10), (0.14, 0.105, 0.07)), plain=True, weave=700)
KNIT = cloth("CH_Knit", ((0.030, 0.034, 0.037), (0.060, 0.066, 0.070)) if STILL else ((0.15, 0.12, 0.085), (0.09, 0.07, 0.05)), plain=True, weave=420); RUB = solid("CH_Rubber", (0.018, 0.018, 0.018), 0.62); PLA = solid("CH_Plastic", (0.026, 0.028, 0.030), 0.45); HEL = solid("CH_Helmet", SHELL, 0.58, 0, (0.10, 0.10, 0.10)); ORG = solid("CH_Accent", ACC, 0.6); MET = solid("CH_Metal", (0.45, 0.45, 0.44), 0.35, 1.0, (0.7, 0.7, 0.7)); LENS = solid("CH_Lens", (0.012, 0.014, 0.018) if STILL else (0.05, 0.022, 0.006), 0.05, 0.0, (0.02, 0.02, 0.025), 60, 0.0); LEA = solid("CH_Leather", (0.050, 0.036, 0.024), 0.55)

# ---------------------------------------------------------------- uniform: tailored loose, then simulated so the folds are real
parts, rigid = [], {}
tights = part("Uniform", groups["helper-tights"], UNI); bm = bmesh.new(); bm.from_mesh(tights.data); zc = J["neck_01"][2] + 0.035; ank = 0.17; wr = J["hand_l"]
def drop(p): return p.z > zc or p.z < ank or (abs(p.x) > 0.3 and (Vector((abs(p.x), p.y, p.z)) - Vector((abs(wr[0]), wr[1], wr[2]))).dot(Vector(J["hand_l.t"] - wr).normalized() if wr[0] > 0 else Vector((0, 0, -1))) > -0.012)
bmesh.ops.delete(bm, geom=[f for f in bm.faces if drop(f.calc_center_median())], context="FACES"); bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=1, use_grid_fill=True, smooth=0.3); bm.to_mesh(tights.data); bm.free()
P = coords(tights); legs = sm(1.0, 0.88, P[:, 2]) * (abs(P[:, 0]) < 0.36); arms = sm(0.20, 0.30, abs(P[:, 0])) * (P[:, 2] > 0.9); crotch = sm(0.80, 0.95, P[:, 2]) * sm(1.05, 0.95, P[:, 2]) * sm(0.09, 0.0, abs(P[:, 0]))
wd = np.linalg.norm(P[:, None] - np.array([J["hand_l"], J["hand_r"]])[None], axis=2).min(1); body_ = (P[:, 2] > 1.02) * (abs(P[:, 0]) < 0.6); lap(tights, 14, 0.5, ~((body_ > 0) & (wd > 0.06) & (P[:, 2] < zc - 0.03))); push(tights, 0.015 + 0.011 * legs * (1 - crotch) + 0.012 * arms * sm(0.02, 0.10, wd) - 0.008 * sm(0.06, 0.02, wd) + 0.007 * sm(1.0, 1.1, P[:, 2]) * (1 - arms)); mod(tights, "SUBSURF", levels=1, render_levels=1)
P = coords(tights); top = P[:, 2].max(); el = np.linalg.norm(P[:, None] - np.array([J["hand_l"], J["hand_r"]])[None], axis=2).min(1); belt = J["pelvis"][2] + 0.075; pin = np.clip(sm(zc - 0.05, zc - 0.015, P[:, 2]) + sm(ank + 0.05, ank + 0.02, P[:, 2]) + sm(0.05, 0.025, el) + np.exp(-((P[:, 2] - belt) / 0.018) ** 2) * (abs(P[:, 0]) < 0.25) + 0.06 * (P[:, 2] > J["upperarm_l"][2] - 0.02) * (abs(P[:, 0]) < 0.20), 0, 1)
vg = tights.vertex_groups.new(name="pin"); [vg.add([i], float(w), "REPLACE") for i, w in enumerate(pin) if w > 0.01]
under = part("Under", groups["helper-tights"], None, 0.002); mod(under, "SUBSURF", levels=1); under.modifiers.new("c", "COLLISION"); under.collision.thickness_outer = 0.004; under.collision.cloth_friction = 18
c = tights.modifiers.new("Cloth", "CLOTH"); s = c.settings; s.quality = 6; s.mass = 0.24; s.tension_stiffness = 30; s.compression_stiffness = 12; s.bending_stiffness = 1.6; s.shear_stiffness = 6; s.vertex_group_mass = "pin"; s.pin_stiffness = 2; s.shrink_min = -0.10; s.shrink_max = -0.10; s.air_damping = 3; c.collision_settings.distance_min = 0.004; c.collision_settings.use_self_collision = False
scene.frame_end = 42; c.point_cache.frame_end = 42
for f in range(1, 43): scene.frame_set(f); bpy.context.view_layer.update()
bpy.ops.object.select_all(action="DESELECT"); tights.select_set(True); bpy.context.view_layer.objects.active = tights; bpy.ops.object.convert(target="MESH"); lap(tights, 1, 0.3); under.modifiers.clear(); print("CLOTH done", len(tights.data.polygons), flush=True)
tights.data.materials.append(PANTS); Z = coords(tights)[:, 2]
for p in tights.data.polygons: p.material_index = 1 if p.center.z < belt and abs(p.center.x) < 0.42 and (p.center.z < 0.75 or abs(p.center.x) < 0.25) else 0
parts.append(tights); bvh = BVHTree.FromPolygons([tuple(p) for p in coords(tights)], [tuple(p.vertices) for p in tights.data.polygons])

# head, hands, feet from the body itself
fc = [f for f in groups["body"]]; cen = np.array([V[f].mean(0) for f in fc]); hz = J["head"][2]
handL, handR = J["hand_l"], J["hand_r"]
def tip(c, h, e): return ((c - h) @ (e / np.linalg.norm(e))) > -0.03
gl = tip(cen, handL, J["hand_l.t"] - handL) & (np.sign(cen[:, 0]) == np.sign(handL[0])) & (np.linalg.norm(cen - handL, axis=1) < 0.26); gr = tip(cen, handR, J["hand_r.t"] - handR) & (np.sign(cen[:, 0]) == np.sign(handR[0])) & (np.linalg.norm(cen - handR, axis=1) < 0.26)
gloves = part("Gloves", [f for f, k in zip(fc, gl | gr) if k], KNIT, 0.0022); mod(gloves, "SUBSURF", levels=1); gloves.data.materials.append(LEA)
for p in gloves.data.polygons:   # leather over the palm
    h = "l" if np.sign(p.center.x) == np.sign(handL[0]) else "r"; ax = J["hand_" + h + ".t"] - J["hand_" + h]; ac = np.cross(J["index_01_" + h] - J["pinky_01_" + h], ax); ac *= -np.sign(ac @ (J["thumb_03_" + h] - J["index_01_" + h])) ; p.material_index = 1 if np.array(p.normal) @ (-ac / np.linalg.norm(ac)) > 0.25 else 0
parts.append(gloves)
hood = part("Hood", [f for f, c in zip(fc, cen) if c[2] > zc - 0.03 and abs(c[0]) < 0.16], KNIT, 0.0035); mod(hood, "SUBSURF", levels=1); P = coords(hood); face = sm(-0.04, -0.09, P[:, 1] - J["head"][1]) * sm(hz + 0.13, hz + 0.09, P[:, 2]); lap(hood, 30, 0.5, ~((face > 0.3) | (np.abs(P[:, 0]) > 0.062))); lap(hood, 3, 0.4); push(hood, 0.0018); parts.append(hood)
headP = coords(hood); headP = headP[headP[:, 2] > hz + 0.03]; hc = (headP.max(0) + headP.min(0)) / 2; hr = (headP.max(0) - headP.min(0)) / 2; eyeZ = joint("joint-l-eye")[2]; eyeY = joint("joint-l-eye")[1]

# ---------------------------------------------------------------- gear helpers
def bone_only(o, b): rigid[o.name] = b; parts.append(o); return o
def box(name, c, d, mat, bone, rot=(0, 0, 0), bevel=0.004, puff=0.0, seg=2):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1); bmesh.ops.scale(bm, vec=d, verts=bm.verts)
    if puff: bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=7, use_grid_fill=True)
    else: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=min(bevel, min(d) * 0.45), segments=seg, affect="EDGES", profile=0.6)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); me.materials.append(mat)
    if puff:
        p = coords(o); q = p / (np.array(d) / 2); r = np.clip(1 - np.abs(q) ** 4, 0, 1); rnd = np.sign(p) * np.array(d) / 2 * (np.abs(q) ** 1.0); e = np.stack([r[:, 1] * r[:, 2], r[:, 0] * r[:, 2], r[:, 0] * r[:, 1]], 1); p = rnd + np.where(np.abs(q) > 0.99, np.sign(q) * e * puff, 0); k = np.sort(np.abs(q), 1)[:, 1]; p *= (1 - 0.07 * sm(0.75, 1.0, k))[:, None]; p += np.array([[math.sin(x * 160 + z * 70), math.cos(z * 130 + x * 60), math.sin(x * 90 - z * 150)] for x, y, z in p]) * 0.0010; setco(o, p); lap(o, 2, 0.35)
    me.shade_smooth(); me.set_sharp_from_angle(angle=math.radians(50)); o.data.transform(Matrix.Translation(Vector(c)) @ Euler([math.radians(a) for a in rot]).to_matrix().to_4x4()); return bone_only(o, bone)
def hit(o, d): h = bvh.ray_cast(Vector(o), Vector(d).normalized()); return (np.array(h[0]), np.array(h[1])) if h[0] else (None, None)
def panel(name, x0, x1, z0, z1, side, off, thick, mat, bone, n=26, soft=6, corner=0.18):
    """A stiff panel that follows the chest or back. side -1 = front, 1 = back."""
    m = max(8, int(n * (z1 - z0) / (x1 - x0))); ys = np.zeros((m + 1, n + 1)); xs = np.linspace(x0, x1, n + 1); zs = np.linspace(z0, z1, m + 1)
    for j, z in enumerate(zs):
        for i, x in enumerate(xs): h, _ = hit((x, side * 1.0, z), (0, -side, 0)); ys[j, i] = h[1] if h is not None else np.nan
    ys = np.where(np.isnan(ys), np.nanmean(ys), ys)
    for _ in range(soft): e = np.pad(ys, 1, mode="edge"); av = (e[2:, 1:-1] + e[:-2, 1:-1] + e[1:-1, 2:] + e[1:-1, :-2]) / 4; ys = av if side < 0 else av
    hard = np.array([[hit((x, side * 1.0, z), (0, -side, 0))[0][1] if hit((x, side * 1.0, z), (0, -side, 0))[0] is not None else 0 for x in xs[2:-2:4]] for z in zs[2:-2:4]]); lift = max(0.0, (np.max(-hard + np.interp(0, [0], [0]) + ys[2:-2:4, 2:-2:4]) if side < 0 else np.max(hard - ys[2:-2:4, 2:-2:4])))
    v = [(x, ys[j, i] + side * (off + lift * 0.7), z) for j, z in enumerate(zs) for i, x in enumerate(xs)]; f = []
    cx, cz, wx, wz = (x0 + x1) / 2, (z0 + z1) / 2, (x1 - x0) / 2, (z1 - z0) / 2
    for j in range(m):
        for i in range(n):
            u, w = abs((xs[i] + xs[i + 1]) / 2 - cx) / wx, ((zs[j] + zs[j + 1]) / 2 - cz) / wz
            if u + max(w, 0) * 0.999 < 2 - corner * 1.6 : f.append((j * (n + 1) + i, j * (n + 1) + i + 1, (j + 1) * (n + 1) + i + 1, (j + 1) * (n + 1) + i))
    o = mesh(name, v, f, mat); bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.delete(bm, geom=[q for q in bm.verts if not q.link_faces], context="VERTS"); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(o.data); bm.free()
    if (sum(p.normal.y for p in o.data.polygons) > 0) != (side > 0): o.data.flip_normals()
    mod(o, "SOLIDIFY", thickness=thick, offset=-0.2); mod(o, "BEVEL", width=thick * 0.32, segments=2, limit_method="ANGLE", angle_limit=math.radians(50)); o.data.shade_smooth(); o.data.set_sharp_from_angle(angle=math.radians(55)); return bone_only(o, bone)
def front(x, z, side=-1): h, n = hit((x, side * 1.0, z), (0, -side, 0)); return h
def loft(name, rings, mat, bone, thick=0.0, closed=True):
    n = len(rings[0]); v = [p for r in rings for p in r]; f = [(a * n + i, a * n + (i + 1) % n, (a + 1) * n + (i + 1) % n, (a + 1) * n + i) for a in range(len(rings) - 1) for i in range(n if closed else n - 1)]; o = mesh(name, v, f, mat); bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(o.data); bm.free()
    if thick: mod(o, "SOLIDIFY", thickness=thick, offset=1); mod(o, "BEVEL", width=thick * 0.3, segments=2, limit_method="ANGLE", angle_limit=math.radians(50))
    o.data.shade_smooth(); o.data.set_sharp_from_angle(angle=math.radians(50)); return bone_only(o, bone)
def ringband(name, z, h, mat, bone, off, thick, cx=0.0, cy=None, n=56, tilt=0.0, rmax=0.4):
    """A strap or belt pulled around the body at one height."""
    cy = J["pelvis"][1] if cy is None else cy; rows = []
    for dz in np.linspace(-h / 2, h / 2, 4):
        r = np.zeros(n)
        for i in range(n):
            a = 2 * math.pi * i / n; d = Vector((math.cos(a), math.sin(a), 0)); hh = bvh.ray_cast(Vector((cx, cy, z + dz)) + d * rmax, -d); r[i] = np.linalg.norm(np.array(hh[0])[:2] - (cx, cy)) if hh[0] else np.nan
        r = np.where(np.isnan(r), np.nanmedian(r), r); r = np.minimum(r, np.median(np.stack([np.roll(r, k) for k in range(-5, 6)]), 0) * 1.04)   # ignore rays that caught an arm or the other leg
        for _ in range(5): r = np.maximum(r, (np.roll(r, 1) + np.roll(r, -1)) / 2)
        rows.append([(cx + math.cos(2 * math.pi * i / n) * (r[i] + off), cy + math.sin(2 * math.pi * i / n) * (r[i] + off), z + dz) for i in range(n)])
    k = np.array(rows); k[:, :, :2] = k[:, :, :2].mean(0) if h < 0.07 else k[:, :, :2]; return loft(name, k, mat, bone, thick)
def tube(name, pts, r, mat, bone, n=10):
    c = bpy.data.curves.new(name, "CURVE"); c.dimensions = "3D"; c.bevel_depth = r; c.bevel_resolution = 3; s = c.splines.new("NURBS"); s.points.add(len(pts) - 1); s.use_endpoint_u = True; s.order_u = min(4, len(pts)); s.resolution_u = 6
    for q, p in zip(s.points, pts): q.co = (*p, 1)
    c.use_fill_caps = True; o = bpy.data.objects.new(name, c); scene.collection.objects.link(o); bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.convert(target="MESH"); o = bpy.context.object; o.data.materials.clear(); o.data.materials.append(mat); o.data.shade_smooth(); return bone_only(o, bone)

# ---------------------------------------------------------------- boots
for sd in "lr":
    ak = J["foot_" + sd]; sx = np.sign(ak[0]); ids = sorted({i for f, c in zip(fc, cen) if np.sign(c[0]) == sx and c[2] < 0.30 and abs(c[0]) < 0.4 for i in f}); Q = V[ids]; low_ = Q[Q[:, 2] < 0.10]; fy0, fy1 = low_[:, 1].min() - 0.012, low_[:, 1].max() + 0.008; ys_ = np.linspace(fy0, fy1, 30); dat = []
    for y in ys_: s = low_[np.abs(low_[:, 1] - y) < 0.016]; dat.append((s[:, 0].min(), s[:, 0].max(), min(0.112, s[:, 2].max())) if len(s) > 3 else (np.nan,) * 3)
    dat = np.array(dat); k_ = np.arange(30); dat = np.stack([np.interp(k_, k_[~np.isnan(c_)], c_[~np.isnan(c_)]) for c_ in dat.T], 1)
    for _ in range(6): dat[1:-1] = (dat[:-2] + 2 * dat[1:-1] + dat[2:]) / 4
    rings_ = []
    for k in range(30):
        u = k / 29; x0, x1, h_ = dat[k]; rnd_ = (sm(-0.10, 0.20, np.array(u)) * 0.72 + 0.28) * (sm(1.06, 0.86, np.array(u)) * 0.5 + 0.5); h_ = max(h_, 0.050 + 0.012 * sm(0.0, 0.12, np.array(u))) + 0.009; w_ = ((x1 - x0) / 2 + 0.009) * rnd_; h_ *= 0.55 + 0.45 * sm(-0.08, 0.10, np.array(u)); mx = (x0 + x1) / 2; rings_.append([(mx + w_ * np.sign(math.cos(a)) * abs(math.cos(a)) ** 0.72, ys_[k], 0.014 + max(0.0, (math.sin(a) * 0.5 + 0.5)) ** 0.8 * (h_ - 0.014)) for a in np.linspace(0, 2 * math.pi, 28, endpoint=False)])
    bs = mesh("Boot_" + sd, [p for r_ in rings_ for p in r_], [[a * 28 + i, a * 28 + (i + 1) % 28, (a + 1) * 28 + (i + 1) % 28, (a + 1) * 28 + i] for a in range(29) for i in range(28)] + [list(range(28))[::-1], list(range(29 * 28, 30 * 28))], LEA); sr, dims = [], []
    for z in np.linspace(0.055, 0.275, 14):
        q_ = Q[Q[:, 1] > ak[1] - 0.075] if z < 0.12 else Q; s = q_[np.argsort(np.abs(q_[:, 2] - z))[:26]]; c_ = (s.min(0) + s.max(0)) / 2; hw = (s.max(0) - s.min(0)) / 2; dims.append([c_[0], c_[1], hw[0], hw[1]])
    dims = np.array(dims)
    for _ in range(4): dims[1:-1] = (dims[:-2] + 2 * dims[1:-1] + dims[2:]) / 4
    for z, (cx_, cy_, h0, h1) in zip(np.linspace(0.055, 0.275, 14), dims): c_, hw = (cx_, cy_), (h0, h1); pad = 0.012 + 0.004 * math.sin((z - 0.055) * 60) ** 2; sr.append([(c_[0] + (hw[0] + pad) * math.cos(a), c_[1] + (hw[1] + pad) * math.sin(a), z) for a in np.linspace(0, 2 * math.pi, 32, endpoint=False)])
    sh = mesh("Sh", [p for r_ in sr for p in r_], [[a * 32 + i, a * 32 + (i + 1) % 32, (a + 1) * 32 + (i + 1) % 32, (a + 1) * 32 + i] for a in range(13) for i in range(32)] + [list(range(32))[::-1], list(range(13 * 32, 14 * 32))], LEA)
    bpy.ops.object.select_all(action="DESELECT"); bs.select_set(True); sh.select_set(True); bpy.context.view_layer.objects.active = bs; bpy.ops.object.join(); b = bpy.context.object; b.name = "Boot_" + sd; bm = bmesh.new(); bm.from_mesh(b.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(b.data); bm.free(); mod(b, "REMESH", mode="VOXEL", voxel_size=0.0042); lap(b, 7, 0.5); b.data.shade_smooth()
    P = coords(b); push(b, 0.0022 * np.maximum(sm(fy0 + 0.085, fy0 + 0.078, P[:, 1]) * (P[:, 2] < 0.12), sm(fy1 - 0.055, fy1 - 0.062, P[:, 1]) * 0 + sm(fy1 - 0.062, fy1 - 0.055, P[:, 1]) * (P[:, 2] < 0.10))); parts.append(b)   # stitched-on toe and heel caps
    P = coords(b); lowz = P[P[:, 2] < 0.05]; hull = []; y0, y1 = lowz[:, 1].min() - 0.006, lowz[:, 1].max() + 0.006; prof = []
    for y in np.linspace(y0, y1, 22): s = lowz[np.abs(lowz[:, 1] - y) < 0.014]; prof.append((s[:, 0].min() - 0.005, s[:, 0].max() + 0.005) if len(s) > 3 else None)
    prof = [p or next(q for q in prof if q) for p in prof]; ends = lambda i: 0.55 + 0.45 * math.sin(math.pi * min(1, max(0, (i + 0.6) / 5) if i < 5 else (22 - i - 0.4) / 5 if i > 16 else 1) / 2); left = []; right = []
    for i, y in enumerate(np.linspace(y0, y1, 22)): m_, h_ = sum(prof[i]) / 2, (prof[i][1] - prof[i][0]) / 2 * ends(i); left.append((m_ - h_, y)); right.append((m_ + h_, y))
    out = left + right[::-1]; loft("Sole_" + sd, [[(x + (0.003 if z > 0.02 else 0) * 0, y, z + (0.010 * sm(0.0, 0.05, np.array(y0 + 0.05 - y)) if z < 0.02 else 0)) for x, y in out] for z in (0.0, 0.004, 0.022, 0.030)], RUB, "foot_" + sd); q = parts[-1]; bm = bmesh.new(); bm.from_mesh(q.data); bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(q.data); bm.free(); q.data.shade_smooth(); q.data.set_sharp_from_angle(angle=math.radians(45))
    for k in range(9): y = y0 + 0.03 + k * (y1 - y0 - 0.06) / 8; i = int(k * 21 / 8.4) + 1; m_, h_ = sum(prof[min(i, 21)]) / 2, (prof[min(i, 21)][1] - prof[min(i, 21)][0]) / 2; [box(f"Lug{sd}{k}{e}", (m_ + e * h_ * 0.55, y, 0.002), (h_ * 0.75, 0.014, 0.012), RUB, "foot_" + sd, bevel=0.002, seg=1) for e in (-1, 1)]
    bb = BVHTree.FromPolygons([tuple(p) for p in coords(b)], [tuple(p.vertices) for p in b.data.polygons]); ax = J["foot_" + sd][0]
    for k in range(7):   # laces
        z = 0.095 + k * 0.018; h = bb.ray_cast(Vector((ax, -1, z)), Vector((0, 1, 0)))[0]
        if h: tube(f"Lace{sd}{k}", [(h.x + e * 0.022, (bb.ray_cast(Vector((h.x + e * 0.022, -1, z + e * 0.004)), Vector((0, 1, 0)))[0] or h).y - 0.002, z + e * 0.004) for e in (-1, -0.4, 0.4, 1)], 0.0021, POUCH, "foot_" + sd if z < 0.13 else "calf_" + sd)

# ---------------------------------------------------------------- vest, belt, pouches
ch = J["spine_03"][2]; vz0, vz1 = ch - 0.075, ch + 0.225
panel("PlateFront", -0.150, 0.150, vz0, vz1, -1, 0.016, 0.024, NYL, "spine_03"); panel("PlateBack", -0.155, 0.155, vz0 - 0.01, vz1 + 0.03, 1, 0.016, 0.026, NYL, "spine_03")
ringband("Cummerbund", vz0 + 0.075, 0.13, NYL, "spine_02", 0.007, 0.010, cy=J["spine_02"][1], rmax=0.215)
for sx in (-1, 1):                                     # shoulder straps, laid over the shoulder
    x = sx * 0.088; path = []
    for t in np.linspace(-0.20 * math.pi, 1.20 * math.pi, 26): o_ = np.array([x, J["spine_03"][1], ch + 0.15]); d = np.array([0, -math.cos(t), math.sin(t)]); h = bvh.ray_cast(Vector(o_ + d * 0.5), Vector(-d)); path.append(np.array(h[0]) + d * 0.010 if h[0] else o_ + d * 0.12)
    path = np.array(path)
    for _ in range(4): path[1:-1] = (path[:-2] + 2 * path[1:-1] + path[2:]) / 4
    rows = [[(p[0] + w, p[1], p[2] + abs(w) * 0.10 * (1 if sx * w < 0 else -1)) for p in path] for w in np.linspace(-0.029, 0.029, 5)]; loft(f"Strap{sx}", rows, NYL, "spine_03", 0.010, closed=False)
def rows(side, xs, zs, w=0.026, h=0.023, off=0.034):   # webbing loops
    for z in zs:
        pts = [front(x, z, side) for x in np.linspace(xs[0], xs[1], 12)]; ref = [p for p in parts if p.name == ("PlateFront" if side < 0 else "PlateBack")][0]
        bb = BVHTree.FromPolygons([tuple(p) for p in coords(ref)], [tuple(p.vertices) for p in ref.data.polygons]); top_, bot = [], []
        for x in np.linspace(xs[0], xs[1], 25):
            r = bb.ray_cast(Vector((x, side, z)), Vector((0, -side, 0)))[0]; y = r.y if r else 0; b_ = 0.0022 if int((x - xs[0]) / 0.038) % 1 == 0 and abs(((x - xs[0]) % 0.038) - 0.019) < 0.012 else 0.0006; top_.append((x, y + side * b_, z + h / 2)); bot.append((x, y + side * b_, z - h / 2))
        loft(f"Web{side}{z:.3f}", [bot, top_], NYL, "spine_03", 0.0016, closed=False)
def surf(name, x, z, side): ref = next(p for p in parts if p.name == name); return BVHTree.FromPolygons([tuple(p) for p in coords(ref)], [tuple(p.vertices) for p in ref.data.polygons]).ray_cast(Vector((x, side, z)), Vector((0, -side, 0)))[0].y
rows(-1, (-0.125, 0.125), [vz0 + 0.17 + k * 0.036 for k in range(3)]); rows(1, (-0.13, 0.13), [vz0 + 0.02 + k * 0.038 for k in range(7)])
def pouch(name, x, z, d, side, on, bone, mat=POUCH, lid=True, rz=0):
    y = surf(on, x, z, side) + side * (d[1] / 2 - 0.004); box(name, (x, y, z), d, mat, bone, (0, 0, rz), puff=min(d) * 0.09)
    if lid: box(name + "Lid", (x, y + side * d[1] * 0.06, z + d[2] / 2 - 0.018), (d[0] * 1.05, d[1] * 1.08, 0.042), mat, bone, (0, 0, rz), puff=0.003); box(name + "Tab", (x, y + side * (d[1] * 0.60 + 0.002), z + d[2] / 2 - 0.040), (d[0] * 0.34, 0.004, 0.042), NYL if STILL else LEA, bone, bevel=0.0015); box(name + "Clip", (x, y + side * (d[1] * 0.60 + 0.006), z + d[2] / 2 - 0.05), (d[0] * 0.26, 0.007, 0.016), PLA, bone, bevel=0.002)
if STILL:
    for i, x in enumerate((-0.088, 0.0, 0.088)): pouch(f"Mag{i}", x, vz0 + 0.068, (0.078, 0.040, 0.140), -1, "PlateFront", "spine_03", lid=False); [box(f"MagTop{i}{k}", (x, surf("PlateFront", x, vz0 + 0.08, -1) - 0.018 - k * 0, vz0 + 0.146), (0.062, 0.024, 0.030), PLA, "spine_03", bevel=0.004) for k in range(1)]; box(f"Pull{i}", (x, surf("PlateFront", x, vz0 + 0.08, -1) - 0.018, vz0 + 0.166), (0.018, 0.028, 0.014), ORG, "spine_03", bevel=0.003)
    pouch("Admin", 0.055, vz1 - 0.075, (0.115, 0.022, 0.080), -1, "PlateFront", "spine_03", lid=False); box("Badge", (0.055, surf("PlateFront", 0.055, vz1 - 0.07, -1) - 0.024, vz1 - 0.062), (0.085, 0.003, 0.030), ORG, "spine_03", bevel=0.001)
    pouch("Hydration", 0, vz0 + 0.165, (0.215, 0.058, 0.300), 1, "PlateBack", "spine_03", NYL, lid=False); box("BackBand", (0, surf("Hydration", 0, vz0 + 0.24, 1) + 0.001, vz0 + 0.245), (0.205, 0.004, 0.045), ORG, "spine_03", bevel=0.0015)
else:
    for i, x in enumerate((-0.095, -0.03, 0.035, 0.10)): pouch(f"Shell{i}", x, vz0 + 0.062, (0.060, 0.042, 0.118), -1, "PlateFront", "spine_03")
    for i in range(6): tube(f"Loop{i}", [(-0.075 + i * 0.030, surf("PlateFront", -0.075 + i * 0.03, vz0 + 0.19, -1) - 0.012, vz0 + 0.165 + z) for z in (0, 0.02, 0.045, 0.062)], 0.0101, ORG if i % 3 else MET, "spine_03"); box("LoopBand", (0.0, surf("PlateFront", 0, vz0 + 0.19, -1) - 0.013, vz0 + 0.190), (0.215, 0.027, 0.026), LEA, "spine_03", bevel=0.004)
    pouch("Pack", 0, vz0 + 0.15, (0.275, 0.115, 0.330), 1, "PlateBack", "spine_03", POUCH, lid=True); tube("Roll", [(-0.17, surf("Pack", 0, vz0 + 0.18, 1) - 0.05, vz0 + 0.375), (-0.06, surf("Pack", 0, vz0 + 0.18, 1) - 0.045, vz0 + 0.38), (0.06, surf("Pack", 0, vz0 + 0.18, 1) - 0.047, vz0 + 0.378), (0.17, surf("Pack", 0, vz0 + 0.18, 1) - 0.05, vz0 + 0.375)], 0.055, UNI, "spine_03")
    tube("Rope", [(0.155 + 0.018 * math.cos(a), surf("PlateBack", 0.1, vz0 + 0.1, 1) + 0.03 + 0.05 * math.sin(a), vz0 + 0.12 + 0.085 * math.cos(a * 1.0)) for a in np.linspace(0, 6.2 * 2, 40)], 0.0055, KNIT, "spine_03")
rx = -0.118; ry = surf("PlateFront", rx, vz1 - 0.08, -1) - 0.018; box("Radio", (rx, ry, vz1 - 0.085), (0.056, 0.034, 0.120), PLA, "spine_03", bevel=0.006); tube("Antenna", [(rx + 0.018, ry, vz1 - 0.03), (rx + 0.018, ry + 0.004, vz1 + 0.04), (rx + 0.012, ry + 0.03, vz1 + 0.12), (rx + 0.0, ry + 0.06, vz1 + 0.17)], 0.0035, RUB, "spine_03"); box("RadioKnob", (rx - 0.012, ry, vz1 - 0.02), (0.014, 0.014, 0.014), PLA, "spine_03", bevel=0.003)
ringband("Belt", belt, 0.048, NYL if STILL else LEA, "pelvis", 0.006, 0.007); by = front(0, belt)[1]; box("Buckle", (0, by - 0.014, belt), (0.058, 0.012, 0.044), PLA if STILL else MET, "pelvis", bevel=0.004)
def side_pouch(name, ang, d, mat=POUCH, bone="pelvis", z=None):
    a = math.radians(ang); dr = Vector((math.cos(a), math.sin(a), 0)); z = z or belt - 0.02; h = bvh.ray_cast(Vector((0, J["pelvis"][1], z)) + dr * 0.5, -dr)[0]; c = h + dr * (d[1] / 2 + 0.010); rz = math.degrees(math.atan2(dr.y, dr.x)) + 90; box(name, c, d, mat, bone, (0, 0, rz), puff=min(d) * 0.10); box(name + "F", c + dr * d[1] * 0.06 + Vector((0, 0, d[2] / 2 - 0.02)), (d[0] * 1.04, d[1] * 1.06, 0.044), mat, bone, (0, 0, rz), puff=0.003)
for n, ang, d in (("MedKit", 128, (0.130, 0.060, 0.120)), ("Dump", 52, (0.120, 0.050, 0.150)), ("SideL", 192, (0.085, 0.045, 0.110)), ("SideR", -38, (0.075, 0.042, 0.095))): side_pouch(n, ang, d, ORG if STILL and n == "MedKit" else POUCH)
# holster on the right thigh, knee pads
for sd in "lr":
    kn = J["calf_" + sd]; hp = J["thigh_" + sd]; sx = np.sign(kn[0]); h = bvh.ray_cast(Vector((kn[0], -1, kn[2] + 0.005)), Vector((0, 1, 0)))[0]
    if STILL or sd == "l":
        cap = []
        for k, r in enumerate(np.linspace(0.02, 1, 7)): cap.append([(kn[0] + 0.066 * r * math.cos(a) * (1 - 0.10 * max(0, math.sin(a))), h.y - 0.047 + 0.046 * r ** 2.4 + 0.012 * (r * math.cos(a)) ** 2, kn[2] + 0.004 + 0.086 * r * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 28, endpoint=False)])
        loft("Knee_" + sd, cap, PLA if STILL else LEA, "calf_" + sd, 0.007); [ringband(f"KneeStrap{sd}{e}", kn[2] + e * 0.052, 0.024, NYL, "calf_" + sd if e < 0 else "thigh_" + sd, 0.003, 0.003, cx=kn[0], cy=kn[1], n=36, rmax=0.12) for e in (-1, 1)]
    if sx < 0:
        z = hp[2] - 0.185; hh = bvh.ray_cast(Vector((-0.6, hp[1], z)), Vector((1, 0, 0)))[0]; box("Holster", (hh.x - 0.026, hp[1] - 0.005, z), (0.042, 0.082, 0.160), PLA if STILL else LEA, "thigh_" + sd, (6, 0, 0), bevel=0.012, seg=3); box("PistolGrip", (hh.x - 0.026, hp[1] + 0.030, z + 0.100), (0.026, 0.044, 0.078), PLA, "thigh_" + sd, (-24, 0, 0), bevel=0.008, seg=3); box("PistolSlide", (hh.x - 0.026, hp[1] - 0.006, z + 0.092), (0.024, 0.066, 0.026), MET, "thigh_" + sd, (6, 0, 0), bevel=0.004); [ringband(f"HolsterStrap{e}", z + e, 0.026, NYL, "thigh_" + sd, 0.003, 0.003, cx=hp[0], cy=hp[1], n=40, rmax=0.118) for e in (-0.045, 0.03)]
ringband("ArmBand", 0, 0, ORG, "upperarm_l", 0, 0) if False else None
for sd in "lr":                                         # bright team band on both upper arms: readable at a distance
    a, b = J["upperarm_" + sd], J["lowerarm_" + sd]; d = (b - a) / np.linalg.norm(b - a); c = a + d * 0.135; u_ = np.cross(d, (0, 1, 0)); u_ /= np.linalg.norm(u_); w_ = np.cross(d, u_); rr = []
    for t in (-0.024, -0.008, 0.008, 0.024):
        r = np.array([(lambda h: np.linalg.norm(np.array(h) - c - d * t) if h else np.nan)(bvh.ray_cast(Vector(c + d * t + (u_ * math.cos(q) + w_ * math.sin(q)) * 0.13), Vector(-(u_ * math.cos(q) + w_ * math.sin(q))))[0]) for q in np.linspace(0, 2 * math.pi, 40, endpoint=False)]); r = np.where(np.isnan(r), np.nanmedian(r), r); r = np.minimum(r, np.nanmedian(r) * 1.10)
        for _ in range(3): r = np.maximum(r, (np.roll(r, 1) + np.roll(r, -1)) / 2)
        rr.append([tuple(c + d * t + (u_ * math.cos(q) + w_ * math.sin(q)) * (r[i] + 0.003)) for i, q in enumerate(np.linspace(0, 2 * math.pi, 40, endpoint=False))])
    loft("Band_" + sd, rr, ORG, "upperarm_" + sd, 0.003)

# ---------------------------------------------------------------- head gear
def dome(name, grow, low, mat, thick, cut=None, seg=48, rows_=18, squash=1.0):
    rs = []
    for j in range(rows_):
        ph = (j + 0.02) / (rows_ - 1); row = []
        for i in range(seg):
            a = 2 * math.pi * i / seg; lz = low(a); top_ = hc[2] + (hr[2] + grow[2]) * squash; z = top_ - (top_ - lz) * (1 - math.cos(ph * math.pi / 2)) / 1.0; k = math.sqrt(max(0.0, 1 - min(1, max(0, (z - hc[2]) / (top_ - hc[2]))) ** 2.35)); row.append((hc[0] + (hr[0] + grow[0]) * k * math.cos(a), hc[1] + (hr[1] + grow[1]) * k * math.sin(a), z))
        rs.append(row)
    return loft(name, rs, mat, "head", thick)
if STILL:
    low = lambda a: eyeZ + 0.045 - 0.075 * sm(-0.3, 0.55, np.array(math.sin(a))) - 0.0 * math.cos(a)        # high in front, low behind
    dome("Helmet", (0.020, 0.018, 0.024), low, HEL, 0.009); dome("HelmetPad", (0.010, 0.010, 0.014), lambda a: low(a) - 0.004, NYL, 0.008)
    hb = BVHTree.FromPolygons([tuple(p) for p in coords(next(p for p in parts if p.name == "Helmet"))], [tuple(p.vertices) for p in next(p for p in parts if p.name == "Helmet").data.polygons])
    for sx in (-1, 1):
        for k in range(6): y = hc[1] - 0.055 + k * 0.022; h = hb.ray_cast(Vector((sx * 0.5, y, eyeZ + 0.052 - k * 0.004)), Vector((-sx, 0, 0)))[0]; box(f"Rail{sx}{k}", (h.x + sx * 0.003, y, eyeZ + 0.052 - k * 0.004), (0.010, 0.017, 0.026), PLA, "head", bevel=0.002)
        h = hb.ray_cast(Vector((sx * 0.5, hc[1] + 0.045, eyeZ + 0.10)), Vector((-sx, 0, 0)))[0]; box(f"Patch{sx}", (h.x + sx * 0.001, hc[1] + 0.03, eyeZ + 0.100), (0.005, 0.060, 0.040), ORG, "head", (0, -sx * 24, 0), bevel=0.001)
        box(f"Ear{sx}", (sx * (hr[0] + 0.020), hc[1] + 0.012, eyeZ - 0.012), (0.034, 0.066, 0.082), PLA, "head", bevel=0.014, seg=4); tube(f"Mic{sx}", [(-(hr[0] + 0.03), hc[1] - 0.01, eyeZ - 0.045), (-(hr[0] + 0.026), hc[1] - 0.05, eyeZ - 0.075), (-0.052, hc[1] - hr[1] * 0.86, eyeZ - 0.088), (-0.026, hc[1] - hr[1] - 0.014, eyeZ - 0.090)], 0.0026, RUB, "head") if sx < 0 else None
    h = hb.ray_cast(Vector((0, -1, eyeZ + 0.085)), Vector((0, 1, 0)))[0]; box("Mount", (0, h.y - 0.004, eyeZ + 0.086), (0.040, 0.012, 0.050), PLA, "head", (-14, 0, 0), bevel=0.003); box("MountB", (0, h.y - 0.014, eyeZ + 0.076), (0.024, 0.014, 0.020), MET, "head", (-14, 0, 0), bevel=0.002)
    tube("ChinL", [(sx_ * w_, hc[1] + y_, z_) for sx_, w_, y_, z_ in ((1, hr[0] + 0.006, 0.0, eyeZ), (1, hr[0] - 0.004, -0.02, eyeZ - 0.07), (1, 0.035, -0.055, eyeZ - 0.128), (-1, 0.035, -0.055, eyeZ - 0.128), (-1, hr[0] - 0.004, -0.02, eyeZ - 0.07), (-1, hr[0] + 0.006, 0.0, eyeZ))], 0.0045, NYL, "head")
else:
    low = lambda a: eyeZ + 0.030 - 0.045 * sm(-0.2, 0.5, np.array(math.sin(a))); dome("Beanie", (0.009, 0.010, 0.016), low, KNIT, 0.005); cuff = [[(hc[0] + (hr[0] + 0.013 + g_) * math.cos(a), hc[1] + (hr[1] + 0.014 + g_) * math.sin(a), low(a) + z_) for a in np.linspace(0, 2 * math.pi, 48, endpoint=False)] for z_, g_ in ((-0.002, 0.0), (0.006, 0.004), (0.020, 0.0045), (0.034, 0.003), (0.040, -0.002))]; loft("BeanieCuff", cuff, KNIT, "head", 0.004)
    sc = [[(0 + (0.088 + 0.014 * math.sin(j * 1.9 + a * 3) * 0.5 + 0.012 * math.sin(j)) * math.cos(a), J["neck_01"][1] - 0.012 + (0.096 + 0.012 * math.cos(j * 2.3 + a * 2) * 0.5) * math.sin(a), zc - 0.045 + j * 0.0125 + 0.008 * math.sin(a * 2 + j)) for a in np.linspace(0, 2 * math.pi, 56, endpoint=False)] for j in range(12)]; loft("Scarf", sc, POUCH, "neck_01", 0.006)
# goggles: curved lens in a soft frame with a strap; half-mask respirator below
def visor(name, w, h, off, mat, n=24, thick=0.003, inset=0.0):
    rs = []
    for v_ in np.linspace(-1, 1, 9):
        row = []
        for u_ in np.linspace(-1, 1, n): ww = w * (1 - 0.10 * abs(v_) ** 3); a = u_ * ww; zz = v_ * h * (1 - 0.32 * abs(u_) ** 4) + (0.010 * math.exp(-(u_ * 4.2) ** 2) if v_ < 0 else 0) * -v_ * 1.0; row.append((math.sin(a) * (hr[0] + 0.020 + off), hc[1] - math.cos(a) * (abs(eyeY - hc[1]) + 0.026 + off), eyeZ + zz))
        rs.append(row)
    return loft(name, rs, mat, "head", thick, closed=False)
visor("GoggleFrame", 0.96, 0.041, -0.007, RUB, thick=0.013); visor("GoggleLens", 0.86, 0.032, 0.0072, LENS, thick=0.002)
st = [[(hc[0] + (hr[0] + 0.007 + (0.020 if STILL else 0.012)) * math.cos(a), hc[1] + (hr[1] + 0.006 + (0.018 if STILL else 0.012)) * math.sin(a), eyeZ + z_ + 0.012 * sm(-0.4, 0.8, np.array(math.sin(a)))) for a in np.linspace(math.radians(-38), math.radians(218), 44)] for z_ in (-0.013, 0.013)]; loft("GoggleStrap", st, NYL if STILL else LEA, "head", 0.0025, closed=False)
mz = eyeZ - 0.066; fy = min(p[1] for p in coords(hood) if abs(p[2] - mz) < 0.012 and abs(p[0]) < 0.02); cone_ = [[(rx_ * math.cos(a), fy + y_, mz + rz_ * math.sin(a) - (0.004 if math.sin(a) < 0 else 0)) for a in np.linspace(0, 2 * math.pi, 32, endpoint=False)] for rx_, rz_, y_ in ((0.055, 0.042, 0.040), (0.052, 0.041, 0.018), (0.043, 0.036, -0.004), (0.031, 0.028, -0.018), (0.018, 0.018, -0.024), (0.004, 0.004, -0.025))]; loft("Mask", cone_, RUB if STILL else LEA, "head", 0.003)
for sx in (-1, 1): d_ = Vector((sx * 0.78, -0.60, -0.16)).normalized(); c_ = Vector((sx * 0.042, fy + 0.002, mz - 0.010)); q_ = d_.to_track_quat("Z", "Y").to_matrix(); loft(f"Filter{sx}", [[tuple(c_ + q_ @ Vector((r_ * math.cos(a), r_ * math.sin(a), z_))) for a in np.linspace(0, 2 * math.pi, 28, endpoint=False)] for r_, z_ in ((0.020, 0.0), (0.026, 0.003), (0.0265, 0.020), (0.0245, 0.023), (0.0235, 0.022), (0.002, 0.021))], PLA if STILL else ORG, "head", 0.0015)
box("Valve", (0, fy - 0.027, mz - 0.004), (0.026, 0.010, 0.026), PLA, "head", bevel=0.004)

# ---------------------------------------------------------------- skin weights
print("PARTS", len(parts), sum(len(p.data.polygons) for p in parts), flush=True); kd = KDTree(len(V)); [kd.insert(tuple(V[i]), i) for i in weights]; kd.balance()
for o in parts:
    for b in RIG: o.vertex_groups.new(name=b) if b not in o.vertex_groups else None
    if "pin" in o.vertex_groups: o.vertex_groups.remove(o.vertex_groups["pin"])
    if o.name in rigid and not o.name.startswith(("KneeStrap", "HolsterStrap", "Band_", "Cummerbund", "Knee_", "Belt")): o.vertex_groups[rigid[o.name]].add(range(len(o.data.vertices)), 1.0, "REPLACE"); continue
    acc = {}
    for i, v in enumerate(o.data.vertices):
        tot = {}; ns = kd.find_n(v.co, 6)
        for _, j, d in ns:
            k = 1 / (d + 0.003) ** 2
            for b, w in weights[j].items(): tot[b] = tot.get(b, 0) + w * k
        best = sorted(tot.items(), key=lambda x: -x[1])[:4]; s_ = sum(w for _, w in best)
        for b, w in best: o.vertex_groups[b].add([i], w / s_, "REPLACE")
def join(name, objs):
    bpy.ops.object.select_all(action="DESELECT"); [o.select_set(True) for o in objs]; bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join(); o = bpy.context.object; o.name = o.data.name = name; return o
soft = {"Uniform", "Gloves", "Hood", "Boot_l", "Boot_r"}; body_parts = [p for p in parts if p.name in soft]; gear_parts = [p for p in parts if p.name not in soft]; bo = join("Body", body_parts); ge = join("Gear", gear_parts); bpy.data.objects.remove(under)
for o in (bo, ge): mod(o, "TRIANGULATE"); print("TRIS", o.name, len(o.data.polygons), flush=True)
if PREVIEW:
    preview = PREVIEW[0]; globals()["scene"] = scene
    scene.render.engine = "CYCLES"; pr = bpy.context.preferences.addons["cycles"].preferences; pr.compute_device_type = "METAL"; pr.get_devices(); [setattr(d, "use", True) for d in pr.devices]; scene.cycles.device = "GPU"; scene.cycles.samples = 40; scene.cycles.use_denoising = True
    w = bpy.data.worlds.new("W"); scene.world = w; w.use_nodes = True; nt = w.node_tree; bg = next(n for n in nt.nodes if n.type == "BACKGROUND"); e = nt.nodes.new("ShaderNodeTexEnvironment"); e.image = bpy.data.images.load(PREVIEW[1]); mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Rotation"].default_value = (0, 0, 2.2); nt.links.new(nt.nodes.new("ShaderNodeTexCoord").outputs["Generated"], mp.inputs["Vector"]); nt.links.new(mp.outputs[0], e.inputs["Vector"]); nt.links.new(e.outputs[0], bg.inputs[0]); bg.inputs[1].default_value = 1.4
    scene.view_settings.view_transform = "AgX"; scene.view_settings.look = "AgX - Medium High Contrast"; scene.render.resolution_x, scene.render.resolution_y = 900, 1200
    for tag, loc, tgt, lens in (("front", (-0.9, -3.3, 1.35), (0, 0, 0.92), 52), ("back", (1.4, 3.1, 1.5), (0, 0, 0.92), 52), ("bust", (-0.42, -1.25, 1.62), (0, 0, 1.46), 60)):
        c = bpy.data.cameras.new(tag); c.lens = lens; o = bpy.data.objects.new(tag, c); o.location = loc; o.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat("-Z", "Y").to_euler(); scene.collection.objects.link(o); scene.camera = o; scene.render.filepath = preview.replace(".png", f"_{tag}.png"); bpy.ops.render.render(write_still=True)
    print("PREVIEW_OK", flush=True)
if SIZE:
    exec(open(os.path.dirname(HERE) + "/baker.py").read()); os.makedirs(OUT, exist_ok=True); ge.hide_render = True; bake_set([bo], "Body", WHO, OUT, SIZE); ge.hide_render = False; bake_set([ge], "Gear", WHO, OUT, SIZE)   # cloth moves under the gear, so gear shadows must not be baked into it
    objs = []
    for o in (bo, ge):
        full = o.data.copy()
        for lod, ratio in ((0, 0.36 if o is bo else 0.5), (1, 0.12), (2, 0.035)):
            q = o if lod == 0 else o.copy()
            q.data = full.copy()
            if lod: scene.collection.objects.link(q)
            mod(q, "DECIMATE", ratio=ratio, use_collapse_triangulate=True)
            q.name = f"{o.name.split('_')[0]}_LOD{lod}"; objs.append(q)
    for q in objs: q.parent = arm; m_ = q.modifiers.new("Armature", "ARMATURE"); m_.object = arm
    bpy.ops.object.select_all(action="DESELECT"); [q.select_set(True) for q in objs + [arm]]; bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=f"{OUT}/{WHO}.fbx", use_selection=True, object_types={"MESH", "ARMATURE"}, add_leaf_bones=False, bake_anim=False, axis_forward="-Z", axis_up="Y", apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", mesh_smooth_type="OFF", use_tspace=True); print("SOLDIER_OK", WHO, [len(q.data.polygons) for q in objs], flush=True)
