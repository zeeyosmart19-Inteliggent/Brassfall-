"""The Crusted: a finished soldier, or a finished pair of first-person arms, overgrown by salt crystals from the mine.
Soaked, dark clothes, glassy cracked skin, plates of salt, and real crystal clusters as separate meshes, one per bone.
  Blender -b --factory-startup --python crust.py -- body <who> <dirOfThatSoldier> <outDir> <size>
  Blender -b --factory-startup --python crust.py -- arm <L|R> <dirOfAGunWithArms>/<Gun> <outDir> <size>"""
import bpy, bmesh, math, os, sys, random; import numpy as np; from mathutils import Vector, Matrix
HERE = os.path.dirname(os.path.abspath(__file__)); MODE, WHO, SRC, OUT, SIZE = sys.argv[sys.argv.index("--") + 1:][:5]; SIZE = int(SIZE); os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True); scene = bpy.context.scene
bpy.ops.import_scene.fbx(filepath=f"{SRC}/{WHO}.fbx" if MODE == "body" else f"{SRC}_Arm{WHO}.fbx"); arm = next(o for o in scene.objects if o.type == "ARMATURE"); meshes = [o for o in scene.objects if o.type == "MESH"]

def crusted(name, files, much, cell):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; L = nt.links.new; N = lambda k, **kw: [n := nt.nodes.new(k), [setattr(n, a, b) for a, b in kw.items()]][0]; b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    def img(kind, srgb): n = N("ShaderNodeTexImage"); n.image = bpy.data.images.load(f"{files}_{kind}.png"); n.image.colorspace_settings.name = "sRGB" if srgb else "Non-Color"; n.image.alpha_mode = "CHANNEL_PACKED"; return n
    base, mask, nrm = img("BaseColor", True), img("Mask", False), img("Normal", False); co = N("ShaderNodeTexCoord").outputs["Object"]
    def math_(op, a, v=None, clamp=False):
        n = N("ShaderNodeMath", operation=op, use_clamp=clamp)
        for i, x in enumerate((a, v)):
            if x is None: continue
            if isinstance(x, (int, float)): n.inputs[i].default_value = x
            else: L(x, n.inputs[i])
        return n.outputs[0]
    def noise(scale, detail=8, rough=0.6): n = N("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = detail; n.inputs["Roughness"].default_value = rough; L(co, n.inputs["Vector"]); return n.outputs[0]
    def cells(scale, feature="F1", out=0): n = N("ShaderNodeTexVoronoi", feature=feature); n.inputs["Scale"].default_value = scale; L(co, n.inputs["Vector"]); return n.outputs[out]
    def step(x, a, b): n = N("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP"); L(x, n.inputs[0]); n.inputs[1].default_value = a; n.inputs[2].default_value = b; return n.outputs[0]
    def mix(f, a, b):
        n = N("ShaderNodeMix", data_type="RGBA"); L(f, n.inputs[0]) if not isinstance(f, (int, float)) else setattr(n.inputs[0], "default_value", f)
        for s, x in ((6, a), (7, b)): L(x, n.inputs[s]) if not isinstance(x, tuple) else setattr(n.inputs[s], "default_value", (*x, 1))
        return n.outputs[2]
    field = math_("ADD", math_("MULTIPLY", noise(5.5, 5, 0.55), 0.75), math_("MULTIPLY", noise(34, 6, 0.7), 0.25)); plate = step(field, 0.60 - much * 0.2, 0.66 - much * 0.2); edge = math_("MULTIPLY", step(field, 0.52 - much * 0.2, 0.61 - much * 0.2), step(noise(210, 4), 0.42, 0.60))   # solid plates, and loose grains around them
    salt = math_("MAXIMUM", plate, math_("MULTIPLY", edge, 0.85)); crack = math_("SUBTRACT", 1, step(cells(cell, "DISTANCE_TO_EDGE"), 0.0, 0.035)); fine = cells(cell * 7); big = cells(cell * 2.2)
    wet = mix(0.62, base.outputs[0], (0.010, 0.012, 0.012)); vein = mix(math_("MULTIPLY", crack, 0.7), wet, (0.42, 0.46, 0.46)); white = mix(step(noise(60), 0.35, 0.7), (0.80, 0.81, 0.78), (0.52, 0.52, 0.47)); white = mix(math_("MULTIPLY", step(big, 0.35, 0.65), 0.55), white, (0.20, 0.19, 0.165)); L(mix(salt, vein, white), b.inputs["Base Color"])
    sep = N("ShaderNodeSeparateColor"); L(mask.outputs[0], sep.inputs[0]); L(math_("MULTIPLY", sep.outputs[0], math_("SUBTRACT", 1, salt)), b.inputs["Metallic"]); rough = math_("SUBTRACT", 1, mask.outputs["Alpha"]); soaked = math_("ADD", math_("MULTIPLY", rough, 0.42), 0.10); grain = math_("ADD", 0.26, math_("MULTIPLY", fine, 0.55))
    mr = N("ShaderNodeMix", data_type="FLOAT"); L(salt, mr.inputs[0]); L(soaked, mr.inputs[2]); L(grain, mr.inputs[3]); L(mr.outputs[0], b.inputs["Roughness"])
    nm = N("ShaderNodeNormalMap"); L(nrm.outputs[0], nm.inputs["Color"]); height = math_("ADD", math_("MULTIPLY", plate, 1.0), math_("ADD", math_("MULTIPLY", math_("SUBTRACT", 1, big), math_("MULTIPLY", salt, 0.9)), math_("ADD", math_("MULTIPLY", math_("SUBTRACT", 1, fine), math_("MULTIPLY", salt, 0.35)), math_("MULTIPLY", crack, -0.25))))
    bp = N("ShaderNodeBump"); bp.inputs["Strength"].default_value = 0.85; bp.inputs["Distance"].default_value = 0.0045; L(height, bp.inputs["Height"]); L(nm.outputs[0], bp.inputs["Normal"]); L(bp.outputs[0], b.inputs["Normal"]); return m

# ---------------------------------------------------------------- crystals
def crystal(bm, uv, at, way, length, width, r):
    """A rock-salt prism: square to six-sided, one end in the body, the other cut slantwise, slightly tapered, with a step."""
    sides = r.choice((4, 4, 4, 5, 6)); way = way.normalized(); side = way.orthogonal().normalized(); side.rotate(Matrix.Rotation(r.uniform(0, 6.28), 3, way)); other = way.cross(side); flat = r.uniform(0.55, 1.0); slant = Vector((r.uniform(-0.6, 0.6), r.uniform(-0.6, 0.6))); rings = []; u0 = r.random(); levels = ((-0.35, 1.0), (0.0, 1.0), (r.uniform(0.45, 0.7), r.uniform(0.84, 0.97)), (0.92, r.uniform(0.66, 0.86)), (1.0, r.uniform(0.35, 0.62)))
    for h, w in levels:
        ring = []
        for k in range(sides): a = (k + 0.5) * math.tau / sides; x, y = math.cos(a) * width * w, math.sin(a) * width * w * flat; z = h * length + ((x * slant.x + y * slant.y) if h > 0.8 else 0); ring.append(bm.verts.new(at + side * x + other * y + way * z))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(sides):
            f = bm.faces.new((rings[i][k], rings[i][(k + 1) % sides], rings[i + 1][(k + 1) % sides], rings[i + 1][k])); v0, v1 = max(levels[i][0], 0), max(levels[i + 1][0], 0); u = u0 + k * 0.17
            for loop, (a, b) in zip(f.loops, ((u, v0), (u + 0.15, v0), (u + 0.15, v1), (u, v1))): loop[uv].uv = (a, b * 0.98 + 0.01)
    f = bm.faces.new(rings[-1])
    for loop in f.loops: loop[uv].uv = (u0 + r.random() * 0.1, 0.97)

def sites(o, want, r):
    """Points on the skin of one mesh whose strongest bone is one of the wanted ones."""
    names = {g.index: g.name for g in o.vertex_groups}; strong = [names[max(v.groups, key=lambda g: g.weight).group] if v.groups else "" for v in o.data.vertices]; M = o.matrix_world; T = M.to_3x3(); out = {}
    for p in o.data.polygons:
        b = strong[p.vertices[0]]
        if b in want: out.setdefault(b, []).append((M @ p.center, (T @ p.normal).normalized(), p.area))
    return out
def grow(tag, objects, plan, seed):
    """Plan: bone -> (clusters, crystals in each, length in metres, which way they like to point)."""
    r = random.Random(seed); done = 0; found = {}
    for o in objects:
        for b, l in sites(o, plan, r).items(): found.setdefault(b, []).extend(l)
    for b, (clusters, count, length, towards) in plan.items():
        length *= 1.3
        if b not in found: print("NO SKIN", b); continue
        bm = bmesh.new(); uv = bm.loops.layers.uv.new("UVMap"); spots = found[b]; weights = [a * max(0.02, 0.35 + n.dot(Vector(towards))) ** 2 for _, n, a in spots]
        for _ in range(clusters):
            c, n, _a = r.choices(spots, weights)[0]; near = [s for s in spots if (s[0] - c).length < length * 0.85] or [(c, n, 0)]; size = r.uniform(0.7, 1.15)
            for k in range(count):
                at, m, _a = r.choice(near); d = (at - c).length / (length * 0.85); tall = length * size * r.uniform(0.35, 1.0) * (1.05 - 0.6 * d); way = (m * 0.7 + n * 0.6 + Vector([r.gauss(0, 0.33) for _ in range(3)])); crystal(bm, uv, at - m * tall * 0.10, way, tall, tall * r.uniform(0.13, 0.30), r); done += 1
        me = bpy.data.meshes.new(f"{tag}__{b}"); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(f"{tag}__{b}", me); scene.collection.objects.link(o); o.data.materials.append(CRYSTAL); bv = o.modifiers.new("b", "BEVEL"); bv.width = 0.0006; bv.segments = 1; bv.limit_method = "ANGLE"; made.append(o)
    print("GREW", tag, done, flush=True)
CRYSTAL = bpy.data.materials.new("Crystal"); made = []

if MODE == "body":
    PARTS = {"Body": 0.28, "Gear": 0.12}; whole = [o for o in meshes if o.name.endswith("LOD0")]; up, left, back = (0, 0, 1), (1, 0, 0.6), (0, 1, 0.5)
    plans = {   # what each kind is known by from afar
        "Runner": {"head": (3, 13, 0.055, (-0.5, 0.4, 1)), "clavicle_l": (2, 11, 0.06, up), "lowerarm_l": (3, 9, 0.05, up), "lowerarm_r": (3, 9, 0.05, up), "hand_l": (2, 9, 0.045, up), "hand_r": (2, 9, 0.045, up), "spine_03": (3, 11, 0.07, back), "calf_r": (1, 9, 0.05, (0, -1, 0))},
        "Brute": {"head": (3, 13, 0.07, (0.3, 0.6, 1)), "clavicle_l": (3, 15, 0.15, up), "clavicle_r": (3, 15, 0.15, up), "upperarm_l": (4, 13, 0.12, left), "upperarm_r": (4, 13, 0.12, (-1, 0, 0.6)), "lowerarm_l": (5, 13, 0.10, up), "lowerarm_r": (5, 13, 0.10, up), "hand_l": (4, 12, 0.08, up), "hand_r": (4, 12, 0.08, up), "spine_03": (6, 15, 0.15, back), "spine_02": (3, 12, 0.09, back), "thigh_l": (2, 10, 0.07, left)},
        "Spitter": {"head": (6, 13, 0.075, (0, -0.7, 0.7)), "neck_01": (4, 12, 0.06, (0, -1, 0.3)), "spine_03": (5, 13, 0.08, (0, -1, 0.4)), "hand_r": (4, 11, 0.06, up), "lowerarm_r": (4, 11, 0.06, up)},
        "Burster": {"spine_01": (6, 14, 0.09, (0, -1, 0.2)), "spine_02": (9, 15, 0.12, (0, -1, 0.2)), "spine_03": (9, 15, 0.13, (0, -1, 0.4)), "pelvis": (4, 12, 0.07, (0, -1, 0)), "head": (3, 11, 0.06, (0.6, 0, 1)), "clavicle_r": (3, 12, 0.09, up), "thigh_r": (2, 10, 0.07, (0, -1, 0))},
        "Howler": {"head": (9, 13, 0.12, (0, 0.8, 1)), "neck_01": (3, 11, 0.05, back), "spine_03": (6, 12, 0.12, back), "clavicle_l": (3, 11, 0.08, up), "clavicle_r": (3, 11, 0.08, up), "lowerarm_l": (3, 10, 0.06, up), "lowerarm_r": (3, 10, 0.06, up)}}
    for i, (tag, plan) in enumerate(plans.items()): grow(tag, whole, plan, 40 + i)
else:
    PARTS = {"Glove": 0.40, "Sleeve": 0.22}; whole = meshes; print("GROUPS", {o.name: [g.name for g in o.vertex_groups][:20] for o in whole}); up = (0, 0, 1)
    grow("Crystal", [o for o in whole if o.name.startswith("Glove")], {"Hand": (4, 12, 0.040, up), "middle_1": (1, 7, 0.022, up), "index_1": (1, 7, 0.022, up), "little_1": (1, 6, 0.020, up)}, 60); grow("Crystal", [o for o in whole if o.name.startswith("Sleeve")], {"Hand": (7, 13, 0.055, up)}, 61)
print("CRYSTAL TRIS", {t: sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in made if o.name.startswith(t)) for t in {o.name.split("__")[0] for o in made}}, "height", max(v.co.z for o in made for v in o.data.vertices), flush=True)
bpy.ops.object.select_all(action="DESELECT"); [o.select_set(True) for o in made]; bpy.context.view_layer.objects.active = made[0]
bpy.ops.export_scene.fbx(filepath=f"{OUT}/crystals.fbx" if MODE == "body" else f"{OUT}/crystals_{WHO}.fbx", use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y", apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", mesh_smooth_type="FACE", use_tspace=True, bake_anim=False)

if MODE == "body":   # the skin of a crystal: clear at the tip, milky and dirty at the root, with growth lines and healed cracks. One picture for all.
    n = 1024; g = np.random.default_rng(3); fx = np.fft.fftfreq(n)[None] * n; fy = np.fft.fftfreq(n)[:, None] * n
    def cloud(a, b, s): z = np.fft.fft2(np.random.default_rng(s).standard_normal((n, n))); r = np.sqrt((fx / a) ** 2 + (fy / b) ** 2); x = np.fft.ifft2(z * np.exp(-r ** 2)).real; return (x - x.min()) / (x.max() - x.min())
    v = np.linspace(0, 1, n)[:, None]; milk = np.clip(1.15 - 1.1 * v + 0.9 * (cloud(6, 10, 1) - 0.5), 0, 1); lines = cloud(3, 160, 2); cr = np.exp(-np.abs(cloud(14, 9, 4) - 0.5) * 90) + 0.7 * np.exp(-np.abs(cloud(30, 22, 5) - 0.5) * 90); dirt = np.clip(1.0 - v * 4, 0, 1) * (0.4 + 0.6 * cloud(40, 40, 6))
    clear = np.array([0.70, 0.76, 0.76]); white = np.array([0.93, 0.93, 0.90]); c = clear + (white - clear) * np.clip(milk * 0.85 + cr * 0.6 + (lines - 0.5) * 0.5, 0, 1)[..., None]; c = c * (1 - 0.7 * dirt[..., None] * np.array([0.8, 0.95, 1.1])); h = lines * 0.5 + cr * -0.5 + cloud(60, 60, 7) * 0.25; gy, gx = np.gradient(h * 26); nm = np.stack([-gx, -gy, np.ones_like(h)], 2); nm /= np.linalg.norm(nm, axis=2, keepdims=True)
    def save(kind, a, srgb): i = bpy.data.images.new("o", n, n, alpha=True); i.colorspace_settings.name = "sRGB" if srgb else "Non-Color"; i.alpha_mode = "CHANNEL_PACKED"; i.pixels.foreach_set(a.astype(np.float32).ravel()); i.filepath_raw = f"{OUT}/crystal_{kind}.png"; i.file_format = "PNG"; i.save()
    o = np.ones((n, n, 1)); save("BaseColor", np.concatenate([np.clip(c, 0, 1), o], 2), True); save("Normal", np.concatenate([nm * 0.5 + 0.5, o], 2), False); save("Mask", np.stack([0 * v + 0 * h, 1 - 0.6 * dirt, o[..., 0], np.clip(0.84 - 0.35 * cr - 0.3 * dirt - 0.16 * milk, 0.2, 0.9)], 2), False)

exec(open(os.path.dirname(HERE) + "/baker.py").read())
for o in made: o.hide_render = True
for o in meshes: o.hide_render = True
for part, much in PARTS.items():
    if os.environ.get("ONLY", part) != part: continue
    o = next(o for o in meshes if o.name.startswith(part) and (MODE == "arm" or o.name.endswith("LOD0"))); files = f"{SRC}/{WHO}_{part}" if MODE == "body" else f"{SRC}_Arm{WHO}_{part}"
    for m in list(o.modifiers): o.modifiers.remove(m)
    o.data.materials.clear(); o.data.materials.append(crusted(part, files, much, 26 if MODE == "body" else 40)); o.hide_render = False
    for p in o.data.polygons: p.material_index = 0
    bake_set([o], part, "crusted" if MODE == "body" else f"CrustHands_Arm{WHO}", OUT, SIZE, keep_uv=True); o.hide_render = True
print("CRUST_OK", MODE, WHO, flush=True)

if os.environ.get("PICTURE"):   # a look at the result, one picture for each kind
    def tex(m, kind, path, srgb): nt = m.node_tree; i = nt.nodes.new("ShaderNodeTexImage"); i.image = bpy.data.images.load(path); i.image.colorspace_settings.name = "sRGB" if srgb else "Non-Color"; i.image.alpha_mode = "CHANNEL_PACKED"; return i
    def final(m, files): m.use_nodes = True; nt = m.node_tree; b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"); L = nt.links.new; L(tex(m, "b", files + "_BaseColor.png", True).outputs[0], b.inputs["Base Color"]); q = tex(m, "m", files + "_Mask.png", False); iv = nt.nodes.new("ShaderNodeInvert"); L(q.outputs["Alpha"], iv.inputs["Color"]); L(iv.outputs[0], b.inputs["Roughness"]); nm = nt.nodes.new("ShaderNodeNormalMap"); L(tex(m, "n", files + "_Normal.png", False).outputs[0], nm.inputs["Color"]); L(nm.outputs[0], b.inputs["Normal"])
    for o in meshes:
        if o.hide_render and (MODE == "arm" or o.name.endswith("LOD0")): part = o.name.split("_")[0]; final(o.data.materials[0], f"{OUT}/crusted_{part}" if MODE == "body" else f"{OUT}/CrustHands_Arm{WHO}_{part}"); o.hide_render = False
    if MODE == "body": final(CRYSTAL, f"{OUT}/crystal")
    w = bpy.data.worlds.new("W"); scene.world = w; w.use_nodes = True; nt = w.node_tree; bg = next(n for n in nt.nodes if n.type == "BACKGROUND"); e = nt.nodes.new("ShaderNodeTexEnvironment"); e.image = bpy.data.images.load(os.path.dirname(HERE) + "/HDRI/belfast_sunset.hdr"); nt.links.new(e.outputs[0], bg.inputs[0]); bg.inputs[1].default_value = 1.2
    scene.cycles.samples = 24; scene.cycles.use_denoising = True; scene.view_settings.view_transform = "AgX"; scene.render.resolution_x, scene.render.resolution_y = 520, 760; lo = [min(v[i] for o in meshes if not o.hide_render for v in [o.matrix_world @ Vector(c) for c in o.bound_box]) for i in range(3)]; hi = [max(v[i] for o in meshes if not o.hide_render for v in [o.matrix_world @ Vector(c) for c in o.bound_box]) for i in range(3)]; mid = (Vector(lo) + Vector(hi)) / 2; size = (Vector(hi) - Vector(lo)).length
    for tag in sorted({o.name.split("__")[0] for o in made}):
        for o in made: o.hide_render = o.name.split("__")[0] != tag
        c = bpy.data.cameras.new(tag); c.lens = 55; c.clip_start = 0.01; o = bpy.data.objects.new(tag, c); o.location = mid + Vector((-0.55, -1.25, 0.25)) * size * (1.15 if MODE == "body" else 1.5); o.rotation_euler = (mid - o.location).to_track_quat("-Z", "Y").to_euler(); scene.collection.objects.link(o); scene.camera = o; scene.render.filepath = f"{os.environ['PICTURE']}_{tag}.png"; bpy.ops.render.render(write_still=True)
