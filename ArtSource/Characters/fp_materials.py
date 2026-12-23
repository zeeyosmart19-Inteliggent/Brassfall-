"""Knit glove, leather palm and ripstop camouflage. Runs inside fp_arms.py."""
class G:
    """Tiny helper so node maths reads like normal maths."""
    def __init__(s, m): s.nt = m.node_tree; s.b = next(n for n in s.nt.nodes if n.type == "BSDF_PRINCIPLED"); s.obj = s.nt.nodes.new("ShaderNodeTexCoord").outputs["Object"]
    def put(s, sock, v): s.nt.links.new(v, sock) if hasattr(v, "links") else setattr(sock, "default_value", v if not isinstance(v, tuple) or len(v) != 3 or sock.type != "RGBA" else (*v, 1))
    def m(s, op, a, b=0.0, c=None, clamp=False):
        n = s.nt.nodes.new("ShaderNodeMath"); n.operation = op; n.use_clamp = clamp; s.put(n.inputs[0], a); s.put(n.inputs[1], b)
        if c is not None: s.put(n.inputs[2], c)
        return n.outputs[0]
    def attr(s, k): n = s.nt.nodes.new("ShaderNodeAttribute"); n.attribute_name = k; return n.outputs["Fac"]
    def step(s, v, lo, hi): n = s.nt.nodes.new("ShaderNodeMapRange"); n.interpolation_type = "SMOOTHSTEP"; s.put(n.inputs[0], v); n.inputs[1].default_value = lo; n.inputs[2].default_value = hi; return n.outputs[0]
    def vec(s, x, y, z=0.0): n = s.nt.nodes.new("ShaderNodeCombineXYZ"); [s.put(n.inputs[i], v) for i, v in enumerate((x, y, z))]; return n.outputs[0]
    def noise(s, vec, scale, detail=4, rough=0.55, warp=0.0): n = s.nt.nodes.new("ShaderNodeTexNoise"); s.nt.links.new(vec, n.inputs["Vector"]); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = detail; n.inputs["Roughness"].default_value = rough; n.inputs["Distortion"].default_value = warp; return n.outputs[0]
    def mix(s, f, a, b, mode="MIX"):
        n = s.nt.nodes.new("ShaderNodeMix"); n.data_type = "RGBA"; n.blend_type = mode; s.put(n.inputs[0], f); ca, cb = [x for x in n.inputs if x.type == "RGBA"][:2]; s.put(ca, a); s.put(cb, b); return [o for o in n.outputs if o.type == "RGBA"][0]
    def blend(s, f, a, b): return s.m("ADD", s.m("MULTIPLY", a, s.m("SUBTRACT", 1.0, f)), s.m("MULTIPLY", b, f))
    def finish(s, color, rough, height, dist, sheen=0.0):
        s.put(s.b.inputs["Base Color"], color); s.put(s.b.inputs["Roughness"], rough); s.b.inputs["Metallic"].default_value = 0; s.b.inputs["Sheen Weight"].default_value = sheen; s.b.inputs["Specular IOR Level"].default_value = 0.35
        n = s.nt.nodes.new("ShaderNodeBump"); n.inputs["Strength"].default_value = 1.0; n.inputs["Distance"].default_value = dist; s.put(n.inputs["Height"], height); s.nt.links.new(n.outputs[0], s.b.inputs["Normal"])

def new_mat(name):
    m = bpy.data.materials.get(name)
    if m: return m, None
    m = bpy.data.materials.new(name); m.use_nodes = True; return m, G(m)

def glove_material():
    m, g = new_mat("ARM_Glove")
    if not g: return m
    u, v, pan, seam = g.attr("ku"), g.attr("kv"), g.attr("panel"), g.attr("seam"); W, H = 0.00165, 0.00125
    # stockinette knit: every column is a chain of V shapes
    cu = g.m("DIVIDE", u, W); fc = g.m("FRACT", cu); arm = g.m("ABSOLUTE", g.m("SUBTRACT", g.m("MULTIPLY", fc, 2.0), 1.0))
    jitter = g.m("MULTIPLY", g.noise(g.obj, 420, 2), 0.22)
    row = g.m("FRACT", g.m("ADD", g.m("ADD", g.m("DIVIDE", v, H), g.m("MULTIPLY", arm, 0.62)), jitter))
    yarn = g.m("SQRT", g.m("MAXIMUM", g.m("SUBTRACT", 1.0, g.m("POWER", g.m("SUBTRACT", g.m("MULTIPLY", row, 2.0), 1.0), 2.0)), 0.0))
    groove = g.m("SQRT", g.m("MAXIMUM", g.m("SUBTRACT", 1.0, g.m("POWER", g.m("SUBTRACT", g.m("MULTIPLY", arm, 2.0), 1.0), 2.0)), 0.0))
    fibre = g.noise(g.vec(g.m("MULTIPLY", u, 9000.0), g.m("MULTIPLY", g.m("ADD", v, g.m("MULTIPLY", arm, 0.0008)), 2600.0), 0.0), 1.0, 2)
    knit = g.m("ADD", g.m("MULTIPLY", g.m("MULTIPLY", yarn, groove), 0.85), g.m("MULTIPLY", fibre, 0.22))
    # leather: fine pebble grain, creases and rub marks
    grain = g.noise(g.obj, 1500, 3, 0.6); crease = g.noise(g.obj, 170, 6, 0.7, 1.2)
    leather = g.m("ADD", g.m("MULTIPLY", grain, 0.18), g.m("MULTIPLY", crease, 0.5))
    mask = g.step(g.m("ADD", pan, g.m("MULTIPLY", g.m("SUBTRACT", g.noise(g.obj, 60, 1), 0.5), 0.05)), -0.015, 0.015)
    # raised hem and thread along the panel edge
    hem = g.m("SUBTRACT", 1.0, g.step(g.m("ABSOLUTE", g.m("SUBTRACT", pan, 0.10)), 0.05, 0.12)); line = g.m("SUBTRACT", 1.0, g.step(g.m("ABSOLUTE", g.m("SUBTRACT", pan, 0.17)), 0.018, 0.034))
    dash = g.step(g.m("FRACT", g.m("DIVIDE", g.m("ADD", v, u), 0.0026)), 0.22, 0.30); thread = g.m("MULTIPLY", line, dash)
    height = g.m("ADD", g.blend(mask, knit, g.m("ADD", leather, 0.35)), g.m("ADD", g.m("MULTIPLY", hem, 0.45), g.m("MULTIPLY", thread, 0.7)))
    dirt = g.step(g.noise(g.obj, 38, 8, 0.65), 0.38, 0.66); worn = g.step(crease, 0.52, 0.70)
    kc = g.mix(g.m("MULTIPLY", g.m("MULTIPLY", yarn, groove), 1.0, clamp=True), (0.016, 0.018, 0.018), (0.088, 0.094, 0.090)); kc = g.mix(g.m("MULTIPLY", dirt, 0.45), kc, (0.15, 0.125, 0.09))
    lc = g.mix(worn, (0.030, 0.027, 0.024), (0.082, 0.070, 0.056)); lc = g.mix(g.m("MULTIPLY", dirt, 0.3), lc, (0.14, 0.115, 0.085))
    color = g.mix(thread, g.mix(mask, kc, lc), (0.30, 0.255, 0.185))
    rough = g.blend(mask, 0.93, g.m("SUBTRACT", 0.74, g.m("MULTIPLY", worn, 0.22)))
    g.finish(color, rough, height, 0.00055, 0.25); return m

def sleeve_material():
    m, g = new_mat("ARM_Sleeve")
    if not g: return m
    u, v = g.attr("su"), g.attr("sv"); P = g.vec(u, v)
    # original "tide wrack" camouflage: long torn streaks in slate, kelp, sand and near-black
    X = g.m("ADD", u, g.m("MULTIPLY", g.noise(P, 45, 4), 0.05)); Y = g.m("MULTIPLY", g.m("ADD", v, g.m("MULTIPLY", g.noise(P, 30, 4), 0.02)), 2.6)
    torn = g.m("MULTIPLY", g.noise(g.vec(g.m("MULTIPLY", u, 900.0), g.m("MULTIPLY", v, 120.0)), 1.0, 3), 0.055)
    def patch(scale, lo, seed): return g.step(g.m("ADD", g.noise(g.vec(g.m("ADD", X, seed), Y), scale, 3, 0.5), torn), lo, lo + 0.012)
    base = (0.150, 0.160, 0.150); c = g.mix(patch(13, 0.53, 0.0), base, (0.070, 0.082, 0.070)); c = g.mix(patch(17, 0.575, 3.1), c, (0.330, 0.300, 0.235)); c = g.mix(patch(21, 0.60, 7.7), c, (0.022, 0.025, 0.026))
    # ripstop weave
    T = 0.00062; wu, wv = g.m("DIVIDE", u, T), g.m("DIVIDE", v, T); chk = g.step(g.m("FRACT", g.m("MULTIPLY", g.m("ADD", g.m("FLOOR", wu), g.m("FLOOR", wv)), 0.5)), 0.24, 0.26)
    su, sv = [g.m("ABSOLUTE", g.m("SINE", g.m("MULTIPLY", x, math.pi))) for x in (wu, wv)]; weave = g.blend(chk, su, sv)
    rip = g.m("MAXIMUM", *[g.m("SUBTRACT", 1.0, g.step(g.m("ABSOLUTE", g.m("SUBTRACT", g.m("FRACT", g.m("DIVIDE", x, 0.0055)), 0.5)), 0.05, 0.10)) for x in (u, v)])
    # hem at the cuff and a double-stitched seam along the arm
    ds = g.m("ABSOLUTE", g.m("SUBTRACT", u, 0.155)); flat = g.m("SUBTRACT", 1.0, g.step(ds, 0.0045, 0.0055)); hem = g.m("SUBTRACT", 1.0, g.step(v, 0.021, 0.022))
    def stitch(d, at, along): return g.m("MULTIPLY", g.m("SUBTRACT", 1.0, g.step(g.m("ABSOLUTE", g.m("SUBTRACT", d, at)), 0.00032, 0.0006)), g.step(g.m("FRACT", g.m("DIVIDE", along, 0.0029)), 0.20, 0.28))
    th = g.m("MAXIMUM", g.m("MAXIMUM", stitch(ds, 0.0031, v), stitch(v, 0.0185, u)), stitch(v, 0.0035, u))
    pucker = g.m("MULTIPLY", g.m("MAXIMUM", flat, hem), g.noise(g.vec(g.m("MULTIPLY", u, 320.0), g.m("MULTIPLY", v, 320.0)), 1.0, 2))
    height = g.m("ADD", g.m("ADD", g.m("MULTIPLY", weave, 0.30), g.m("MULTIPLY", rip, 0.22)), g.m("ADD", g.m("MULTIPLY", g.m("MAXIMUM", flat, hem), 1.1), g.m("ADD", g.m("MULTIPLY", th, 0.6), g.m("MULTIPLY", pucker, 0.8))))
    c = g.mix(g.m("MULTIPLY", g.m("SUBTRACT", 1.0, weave), 0.5), c, (0.02, 0.02, 0.02)); fade = g.step(g.noise(P, 26, 8, 0.7), 0.42, 0.68); c = g.mix(g.m("MULTIPLY", fade, 0.28), c, (0.27, 0.245, 0.20))
    c = g.mix(th, c, (0.24, 0.225, 0.18)); g.finish(c, g.m("SUBTRACT", 0.90, g.m("MULTIPLY", rip, 0.06)), height, 0.0005, 0.15); return m

def preview_shots(path, hdri, rot, only=None):
    scene.render.engine = "CYCLES"; scene.cycles.samples = 24; scene.cycles.use_denoising = True
    p = bpy.context.preferences.addons["cycles"].preferences; p.compute_device_type = "METAL"; p.get_devices()
    for d in p.devices: d.use = True
    scene.cycles.device = "GPU"; w = bpy.data.worlds.new("AW"); scene.world = w; w.use_nodes = True; nt = w.node_tree; bg = next(n for n in nt.nodes if n.type == "BACKGROUND")
    e = nt.nodes.new("ShaderNodeTexEnvironment"); e.image = bpy.data.images.load(hdri); mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Rotation"].default_value = (0, 0, math.radians(float(rot))); nt.links.new(nt.nodes.new("ShaderNodeTexCoord").outputs["Generated"], mp.inputs["Vector"]); nt.links.new(mp.outputs[0], e.inputs["Vector"]); nt.links.new(e.outputs[0], bg.inputs[0])
    scene.view_settings.view_transform = "AgX"; scene.view_settings.look = "AgX - Medium High Contrast"; scene.render.resolution_x, scene.render.resolution_y = 1600, 900
    views = {"fp": ((-0.12, -0.34, 0.17), (-0.02, 0.18, 0.0), 26), "left": ((-0.62, 0.18, 0.12), (-0.03, 0.22, -0.02), 38), "right": ((0.55, 0.02, 0.12), (0, 0.06, -0.01), 30), "under": ((0.18, 0.42, -0.42), (0, 0.2, -0.01), 34), "close": ((-0.20, 0.10, 0.12), (-0.03, 0.25, -0.01), 40)}
    for tag in only.split(",") if only else views:
        loc, tgt, lens = views[tag]
        c = bpy.data.cameras.new(tag); c.lens = lens; c.clip_start = 0.01; o = bpy.data.objects.new(tag, c); o.location = loc; o.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat("-Z", "Y").to_euler(); scene.collection.objects.link(o); scene.camera = o
        scene.render.filepath = path.replace(".png", f"_{tag}.png"); bpy.ops.render.render(write_still=True)
