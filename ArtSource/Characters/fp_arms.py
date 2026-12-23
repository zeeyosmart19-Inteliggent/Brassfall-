"""First-person gloved hands and sleeves, gripped around any weapon mesh.
Fingers close joint by joint until they touch the real weapon, so the same code poses hands on every gun.
Run one job per arm: Blender -b weapon.blend --python fp_arms.py -- <WeaponCollection> <pose.json> <out.blend> <L|R> <exportDir> <textureSize>
Weapon space: barrel +Y, up +Z, shooter's right +X, metres."""
import bpy, bmesh, json, math, os, sys, time, functools
import numpy as np, openvdb
from mathutils import Vector, Quaternion
from mathutils.bvhtree import BVHTree
print = functools.partial(print, flush=True)
A = sys.argv[sys.argv.index("--") + 1:]; wname, posefile, out, only, export, size = A[:6]; pose = json.load(open(posefile)); t0 = time.time()
scene = bpy.context.scene; weapon = bpy.data.collections[wname]
col = bpy.data.collections.new("Arms"); scene.collection.children.link(col)

# ---- weapon as one collision surface
dg = bpy.context.evaluated_depsgraph_get(); V, F = [], []
for o in weapon.objects:
    if o.type != "MESH" or o.hide_render: continue
    me = o.evaluated_get(dg).to_mesh(); base = len(V); V += [o.matrix_world @ v.co for v in me.vertices]; F += [[base + i for i in p.vertices] for p in me.polygons]
gun = BVHTree.FromPolygons(V, F)
def gap(p):
    """Distance to the weapon surface, negative when inside it."""
    co, n, _, d = gun.find_nearest(Vector(p)); return d if (Vector(p) - co).dot(n) >= 0 else -d

def unit(v): v = np.asarray(v, float); return v / np.linalg.norm(v)
def turn(v, axis, a): return np.array(Quaternion(Vector(axis), a) @ Vector(v))

# ---- hand skeleton. Local axes: X to the thumb, Y to the fingertips, Z out of the back of the hand
FINGERS = {  # knuckle position, bone lengths, radii (gloved adult hand)
    "index": ((0.031, 0.092, 0.002), (0.045, 0.027, 0.020), (0.0112, 0.0103, 0.0095, 0.0083)),
    "middle": ((0.0105, 0.096, 0.004), (0.050, 0.031, 0.021), (0.0114, 0.0105, 0.0097, 0.0085)),
    "ring": ((-0.0105, 0.091, 0.002), (0.046, 0.029, 0.021), (0.0110, 0.0101, 0.0093, 0.0082)),
    "little": ((-0.0305, 0.082, -0.002), (0.036, 0.022, 0.019), (0.0102, 0.0092, 0.0084, 0.0075)),
}
LIMITS = (math.radians(95), math.radians(112), math.radians(75))

class Hand:
    def __init__(s, side, cfg):
        s.side = side; s.cfg = cfg
        a = unit(cfg["axis"]); b = np.asarray(cfg["back"], float); b = unit(b - a * a.dot(b)); t = np.cross(a, b) * (1 if side == "L" else -1)
        s.M = np.stack([t, a, b], 1); s.origin = np.asarray(cfg["knuckles"], float) - s.M @ np.array([0, 0.09, 0]); s.t, s.a, s.b = t, a, b
        s.chains = {}
        for n, (k, L, r) in FINGERS.items():
            s.chains[n] = (s.fixed(n, k, r) if n in cfg.get("fixed", {}) else s.close(n, k, L, r), r)
        th = cfg["thumb"]; cmc = s.w((0.020, 0.022, -0.010)); pts = [cmc] + [np.asarray(p, float) for p in th]; rad = (0.0160, 0.0130, 0.0112, 0.0095)
        for i in range(1, 4): pts[i] = s.clear(pts[i], rad[i])
        s.chains["thumb"] = (pts, rad)
    def w(s, p): return s.origin + s.M @ np.asarray(p, float)
    def fixed(s, n, k, r): return [s.w(k)] + [np.asarray(p, float) for p in s.cfg["fixed"][n]]
    @staticmethod
    def clear(p, r):
        for _ in range(12):
            co, nn, _, d = gun.find_nearest(Vector(p)); g = gap(p)
            if g >= r: break
            p = p + np.array(nn) * (r - g + 1e-4)
        return p
    def close(s, n, k, L, r):
        """Bends each joint until its bone rests on the weapon."""
        spread = {"index": 0.06, "middle": 0.0, "ring": -0.04, "little": -0.10}[n]
        d = unit(s.a + s.t * spread); hinge = unit(np.cross(d, s.b)); p = s.w(k); pts = [p]
        for j in range(3):
            touch = 0.0; best = d
            for deg in np.arange(0, math.degrees(LIMITS[j]), 1.0):
                q = turn(d, hinge, -math.radians(deg)); q = q if np.dot(turn(d, hinge, -0.3), s.b) < np.dot(d, s.b) or j else q
                m = min(gap(p + q * L[j] * f) - (r[j] * (1 - f) + r[j + 1] * f) for f in ((0.55, 0.8, 1.0) if j == 0 else (0.35, 0.7, 1.0)))
                if m < -0.0010 and deg > 0: break
                best = q
            d = best; p = p + d * L[j]; pts.append(p)
        return pts

# ---- signed distance field
def cone(P, a, b, ra, rb):
    ab = b - a; h = np.clip(((P - a) @ ab) / (ab @ ab), 0, 1); return np.linalg.norm(P - a - h[..., None] * ab, axis=-1) - (ra + (rb - ra) * h)
def smin(a, b, k): h = np.maximum(k - np.abs(a - b), 0) / k; return np.minimum(a, b) - h * h * k * 0.25

def skin(h, name):
    fingers = [n for n in FINGERS]; w = h.w; prims = []
    wr = [((0.022, 0.012, 0), 0.0165), ((0.008, 0.008, 0.003), 0.0185), ((-0.008, 0.008, 0.003), 0.0185), ((-0.022, 0.012, 0), 0.0160)]
    for n, (p, r) in zip(fingers, wr): prims.append((w(p), h.chains[n][0][0], r, 0.0128))
    th = h.chains["thumb"][0]
    prims += [(w((0.016, 0.018, -0.006)), th[1] * 0.8 + th[0] * 0.2, 0.018, 0.0150), (w((-0.024, 0.02, -0.008)), w((-0.026, 0.06, -0.007)), 0.0150, 0.0125)]
    arm = np.asarray(h.cfg["elbow"], float); fore = unit(arm - w((0, 0, 0))); h.fore = fore
    prims += [(w((x, 0.008, 0)), w((x * 0.9, -0.005, 0)) + fore * 0.085, 0.0195, 0.0235) for x in (-0.012, 0.012)]
    pts = np.array([p for q in prims for p in q[:2]] + [p for c, _ in h.chains.values() for p in c]); lo, hi = pts.min(0) - 0.032, pts.max(0) + 0.032
    vox = 0.0009; dims = np.ceil((hi - lo) / vox).astype(int); field = np.empty(dims, np.float32)
    ys, zs = np.arange(dims[1]) * vox + lo[1], np.arange(dims[2]) * vox + lo[2]
    for x0 in range(0, dims[0], 24):
        xs = np.arange(x0, min(x0 + 24, dims[0])) * vox + lo[0]; P = np.stack(np.meshgrid(xs, ys, zs, indexing="ij"), -1).astype(np.float32)
        palm = None
        for a, b, ra, rb in prims:
            d = cone(P, a, b, ra, rb); palm = d if palm is None else smin(palm, d, 0.012)
        res = palm; tips = []
        for n, (c, r) in h.chains.items():
            f = None
            for i in range(len(c) - 1):
                d = cone(P, c[i], c[i + 1], r[i], r[i + 1]); f = d if f is None else smin(f, d, 0.003)
            tips.append(smin(f, palm, 0.009) if n != "thumb" else smin(f, palm, 0.013))
        for f in tips: res = np.minimum(res, f)
        field[x0:x0 + len(xs)] = res
    g = openvdb.FloatGrid(0.01); g.copyFromArray(np.clip(field, -0.01, 0.01)); g.transform = openvdb.createLinearTransform(vox)
    v, tri, quad = g.convertToPolygons(0.0, 0.0); v = v + lo
    me = bpy.data.meshes.new(name); me.from_pydata(v.tolist(), [], [list(map(int, f)) for f in tri] + [list(map(int, f)) for f in quad]); me.update()
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bm.calc_volume(signed=True) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
    for _ in range(3): bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(name, me); col.objects.link(o)
    for p in me.polygons: p.use_smooth = True
    print(f"SKIN {name} verts={len(me.vertices)} grid={tuple(dims)} {time.time() - t0:.0f}s"); return o

def palm_gap(h, co):
    """Distance to the palm volume, so finger panels stop where the fingers stop."""
    d = [cone(co, h.w((x, 0.004, 0)), h.w((x * 1.1, 0.086, 0)), 0.0180, 0.0135) for x in (-0.024, -0.008, 0.008, 0.022)]
    return np.min(np.stack(d, 1), 1)

def dress(h, o):
    """Stores knit direction and panel layout per vertex, adds joint wrinkles and keeps the glove off the metal."""
    me = o.data; n = len(me.vertices); co = np.empty(n * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3).astype(float); nn = np.empty(n * 3, np.float32); me.vertex_normals.foreach_get("vector", nn); nn = nn.reshape(-1, 3).astype(float)
    best = palm_gap(h, co); ku = np.zeros(n); kv = np.zeros(n); panel = np.full(n, -1.0); wr = np.zeros(n); seam = np.full(n, 1.0)
    loc = (co - h.origin) @ h.M
    # palm and back of hand
    ku[:] = loc[:, 0]; kv[:] = loc[:, 1]; palmside = -(nn @ h.b); panel[:] = (palmside - 0.05) * 1.2
    for name, (c, r) in h.chains.items():
        ref = None; length = 0.0; N = max(18, round(math.tau * r[1] / 0.00165))
        for i in range(len(c) - 1):
            ax = unit(c[i + 1] - c[i]); L = np.linalg.norm(c[i + 1] - c[i]); rel = co - c[i]; tt = rel @ ax; hcl = np.clip(tt / L, 0, 1); radial = rel - hcl[:, None] * L * ax; d = np.linalg.norm(radial, axis=1) - (r[i] + (r[i + 1] - r[i]) * hcl)
            if ref is None: ref = h.b - ax * (h.b @ ax) if name != "thumb" else -h.t * 0 + (h.b - ax * (h.b @ ax))
            ref = unit(ref - ax * (ref @ ax)); side = np.cross(ax, ref)
            m = (d < best) & (tt > (0.010 if i == 0 else -0.02)); best[m] = d[m]
            ang = np.arctan2(radial @ side, radial @ ref)
            ku[m] = ang[m] / math.tau * N * 0.00165; kv[m] = 0.2 + length + np.clip(tt, 0, L + 0.02)[m]
            pad = (np.abs(ang) - 1.95) * 0.9
            if i == len(c) - 2: pad = np.maximum(pad, (tt - (L - 0.004)) / 0.006)
            panel[m] = pad[m]
            if i == 0: seam[m] = np.abs(tt[m] - 0.014)
            for jt, s0 in ((0.0, i > 0), (L, i < len(c) - 2)):
                if s0:
                    q = tt - jt; w = np.exp(-(q / 0.0065) ** 2) * np.sin(q / 0.0021 * 1.6 + np.sin(ang * 3) * 0.7); wr[m] += w[m]
            length += L
    # loose fabric: small irregular wrinkles over the back and wrist
    from mathutils import noise
    big = np.array([noise.fractal(Vector((p[0] * 55, p[1] * 24, p[2] * 55)), 1.0, 2.0, 3) for p in loc])
    cuff = np.exp(-((loc[:, 1] - 0.004) / 0.012) ** 2) * np.sin(loc[:, 1] / 0.0032)
    co += nn * (wr * 0.00042 + big * 0.0007 + cuff * 0.0007)[:, None]
    # seams pull the fabric in, and nothing may enter the weapon
    co -= nn * (np.exp(-(seam / 0.0012) ** 2) * 0.0007)[:, None]
    hits = 0
    for i in np.nonzero(np.min(np.stack([np.abs(co - np.mean(co, 0)).max(1)]), 0) < 1)[0]:
        g = gap(co[i])
        if g < 0.0003:
            p, nrm, _, _ = gun.find_nearest(Vector(co[i])); co[i] = np.array(p + nrm * 0.0003); hits += 1
    me.vertices.foreach_set("co", co.astype(np.float32).ravel())
    for k, v in (("ku", ku), ("kv", kv), ("panel", panel), ("seam", seam), ("along", loc[:, 1])):
        at = me.attributes.new(k, "FLOAT", "POINT"); at.data.foreach_set("value", v.astype(np.float32))
    me.update(); print(f"DRESS {o.name} pressed={hits}/{n} {time.time() - t0:.0f}s")

# ---- sleeve: a real cloth tube, longer than the arm, pushed up so it folds
def sleeve(h, name):
    s0 = h.w((0, -0.012, 0)); ax = h.fore; full = 0.40; short = full * h.cfg.get("bunch", 0.74); nu, nv = 88, 112
    ref = unit(h.b - ax * (h.b @ ax)); side = np.cross(ax, ref); rng = np.random.default_rng(7 if h.side == "L" else 11)
    def ring(v, L, j=0.0):
        t = v / nv; r = 0.0385 + 0.017 * min(1, t * 2.2) + 0.010 * t; a = np.arange(nu) * math.tau / nu; c = s0 + ax * (L * t)
        return c + (np.cos(a)[:, None] * ref * 0.94 + np.sin(a)[:, None] * side * 1.05) * (r + j * rng.normal(0, 1, nu)[:, None])
    bm = bmesh.new(); u = bm.verts.layers.float.new("su"); vv = bm.verts.layers.float.new("sv"); rows = []
    for v in range(nv + 1):
        row = []
        for i, p in enumerate(ring(v, full, 0.0003)): q = bm.verts.new(p); q[u] = i / nu * 0.33; q[vv] = v / nv * full; row.append(q)
        rows.append(row)
    for a, b in zip(rows, rows[1:]):
        for i in range(nu): bm.faces.new((a[i], a[(i + 1) % nu], b[(i + 1) % nu], b[i]))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(name, me); col.objects.link(o)
    pin = o.vertex_groups.new(name="Pin"); pin.add([i for i in range(nu * 6)] + [i for i in range(nu * (nv - 3), nu * (nv + 1))], 1.0, "REPLACE")
    o.shape_key_add(name="Basis"); k = o.shape_key_add(name="Short")
    pts = np.concatenate([ring(v, short) for v in range(nv + 1)]); k.data.foreach_set("co", pts.astype(np.float32).ravel())
    k.value = 0; k.keyframe_insert("value", frame=1); k.value = 1; k.keyframe_insert("value", frame=45)
    # the arm inside
    core = bpy.data.meshes.new("core"); bm = bmesh.new(); prev = None
    for q in range(25):
        t = q / 24; c = s0 + ax * (full * t - 0.01); r = 0.029 + 0.015 * min(1, t * 1.8); cur = [bm.verts.new(c + (math.cos(i * math.tau / 40) * ref + math.sin(i * math.tau / 40) * side) * r) for i in range(40)]
        if prev: [bm.faces.new((prev[i], prev[(i + 1) % 40], cur[(i + 1) % 40], cur[i])) for i in range(40)]
        prev = cur
    bm.to_mesh(core); bm.free(); co = bpy.data.objects.new("core", core); scene.collection.objects.link(co); c = co.modifiers.new("Collision", "COLLISION"); co.collision.thickness_outer = 0.002; co.collision.cloth_friction = 12
    m = o.modifiers.new("Cloth", "CLOTH"); st = m.settings; st.quality = 6; st.mass = 0.30; st.tension_stiffness = st.compression_stiffness = 32; st.shear_stiffness = 14; st.bending_stiffness = 6.0; st.tension_damping = st.compression_damping = 12; st.vertex_group_mass = "Pin"; st.time_scale = 0.8
    m.collision_settings.use_self_collision = True; m.collision_settings.self_distance_min = 0.0020; m.collision_settings.distance_min = 0.0015; m.collision_settings.collision_quality = 3
    scene.frame_start, scene.frame_end = 1, 62; m.point_cache.frame_start = 1; m.point_cache.frame_end = 62
    for f in range(1, 63): scene.frame_set(f)
    dg = bpy.context.evaluated_depsgraph_get(); done = bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    bpy.data.objects.remove(o); bpy.data.objects.remove(co); o = bpy.data.objects.new(name, done); col.objects.link(o); scene.frame_set(1)
    for p in done.polygons: p.use_smooth = True
    # turn the cuff inward, so it has thickness and a dark inside
    bm = bmesh.new(); bm.from_mesh(done); bm.verts.ensure_lookup_table(); L1, L2 = bm.verts.layers.float["su"], bm.verts.layers.float["sv"]; rim = [bm.verts[i] for i in range(nu)]; last = rim
    for depth, inset in ((-0.0008, 0.0006), (0.0010, 0.0022), (0.006, 0.0030), (0.012, 0.0032)):
        cur = []
        for v in rim:
            rad = np.array(v.co) - s0; rad = unit(rad - ax * (rad @ ax)); q = bm.verts.new(Vector(np.array(v.co) + ax * depth - rad * inset)); q[L1] = v[L1]; q[L2] = -0.004 - max(depth, 0); cur.append(q)
        for i in range(nu): bm.faces.new((cur[i], cur[(i + 1) % nu], last[(i + 1) % nu], last[i]))
        last = cur
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if sum(f.normal.dot(f.calc_center_median() - Vector(s0 + ax * ((f.calc_center_median() - Vector(s0)).dot(Vector(ax))))) for f in bm.faces) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
    uv = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        f.smooth = True; us = [l.vert[L1] for l in f.loops]; wrap = max(us) - min(us) > 0.16
        for l in f.loops: l[uv].uv = (0.015 + (l.vert[L1] + (0.33 if wrap and l.vert[L1] < 0.16 else 0.0)) / 0.33 * 0.97, 0.09 + l.vert[L2] / full * 0.90)
    bm.to_mesh(done); bm.free(); ss = o.modifiers.new("Sub", "SUBSURF"); ss.levels = ss.render_levels = 1
    print(f"SLEEVE {name} {time.time() - t0:.0f}s"); return o

exec(open(__file__.rsplit("/", 1)[0] + "/fp_materials.py").read())
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
from baker import bake_set

def rig(h, glove, sleeve_o):
    """One hand bone plus three per finger. The rest pose is the grip, so the default pose is always perfect contact."""
    arm = bpy.data.armatures.new("ArmRig"); r = bpy.data.objects.new(f"Arm_{h.side}", arm); col.objects.link(r); bpy.context.view_layer.objects.active = r; bpy.ops.object.mode_set(mode="EDIT")
    wrist = h.w((0, 0, 0)); hb = arm.edit_bones.new("Hand"); hb.head = Vector(wrist); hb.tail = Vector(h.w((0, 0.05, 0))); names = {}
    for n, (c, _) in h.chains.items():
        parent = hb
        for i in range(3): b = arm.edit_bones.new(f"{n}_{i + 1}"); b.head, b.tail, b.parent = Vector(c[i]), Vector(c[i + 1]), parent; parent = b
    bpy.ops.object.mode_set(mode="OBJECT")
    me = glove.data; co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3).astype(float); seg = {}
    for n, (c, rad) in h.chains.items(): seg[n] = np.stack([cone(co, c[i], c[i + 1], rad[i], rad[i + 1]) for i in range(3)], 1)
    order = list(seg); near = np.argmin(np.stack([seg[n].min(1) for n in order], 1), 1); y = (co - h.origin) @ h.M[:, 1]
    palm = palm_gap(h, co); W = {"Hand": np.zeros(len(co))}
    for k, n in enumerate(order):
        m = near == k; d = np.concatenate([palm[:, None], seg[n]], 1); w = np.exp(-np.maximum(d - d.min(1, keepdims=True), 0) / 0.0032); w[w < 0.02] = 0; w /= w.sum(1, keepdims=True); W["Hand"][m] = w[m, 0]
        for i in range(3): W[f"{n}_{i + 1}"] = np.where(m, w[:, i + 1], 0)
    for k, w in W.items():
        g = glove.vertex_groups.new(name=k)
        for i in np.nonzero(w > 0.01)[0]: g.add([int(i)], float(w[i]), "REPLACE")
    sleeve_o.vertex_groups.new(name="Hand").add(range(len(sleeve_o.data.vertices)), 1.0, "REPLACE")
    for o in (glove, sleeve_o): o.parent = r; m = o.modifiers.new("Armature", "ARMATURE"); m.object = r
    return r

def apply(o):
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.convert(target="MESH")

h = Hand(only, pose[only]); g = skin(h, f"Glove_{only}"); dress(h, g); g.data.materials.append(glove_material()); s = sleeve(h, f"Sleeve_{only}"); s.data.materials.clear(); s.data.materials.append(sleeve_material())
print("JOINTS", only, {k: [tuple(round(float(x), 3) for x in p) for p in c] for k, (c, r) in h.chains.items()})
d = g.modifiers.new("Reduce", "DECIMATE"); d.ratio = 42000 / (2 * len(g.data.vertices)); apply(g); apply(s)
bpy.ops.wm.save_as_mainfile(filepath=out)
name = f"{wname}_Arm{only}"; os.makedirs(export, exist_ok=True)
bake_set([g], "Glove", name, export, int(size)); bake_set([s], "Sleeve", name, export, int(size), keep_uv=True)
r = rig(h, g, s); bpy.ops.object.select_all(action="DESELECT"); [o.select_set(True) for o in (r, g, s)]
bpy.ops.export_scene.fbx(filepath=f"{export}/{name}.fbx", use_selection=True, object_types={"MESH", "ARMATURE"}, axis_forward="-Z", axis_up="Y", apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", use_tspace=True, mesh_smooth_type="OFF", add_leaf_bones=False, bake_anim=False)
print("ARMS_OK", only, "TRIS", [sum(len(p.vertices) - 2 for p in o.data.polygons) for o in (g, s)], f"{time.time() - t0:.0f}s")
