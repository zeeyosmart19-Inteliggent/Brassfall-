"""Saves the gun and renders two previews."""
bpy.ops.wm.save_as_mainfile(filepath=out)

# Preview from a first-person position in low, warm light.
scene.render.engine = "CYCLES"; scene.cycles.samples = 48; scene.cycles.use_denoising = True
try:
    p = bpy.context.preferences.addons["cycles"].preferences; p.compute_device_type = "METAL"; p.get_devices()
    for d in p.devices: d.use = True
    scene.cycles.device = "GPU"
except Exception as e: print("GPU not used:", e)
w = bpy.data.worlds.new("W"); scene.world = w; w.use_nodes = True; bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND"); env = w.node_tree.nodes.new("ShaderNodeTexEnvironment"); env.image = bpy.data.images.load(sys.argv[sys.argv.index("--") + 3]); tc = w.node_tree.nodes.new("ShaderNodeTexCoord"); mp = w.node_tree.nodes.new("ShaderNodeMapping"); mp.inputs["Rotation"].default_value = (0, 0, math.radians(float(sys.argv[sys.argv.index("--") + 4]))); w.node_tree.links.new(tc.outputs["Generated"], mp.inputs["Vector"]); w.node_tree.links.new(mp.outputs[0], env.inputs["Vector"]); w.node_tree.links.new(env.outputs[0], bg.inputs[0]); bg.inputs[1].default_value = 1.0; scene.view_settings.view_transform = "AgX"; scene.view_settings.look = "AgX - Medium High Contrast"
def area(loc, target, size, power, color):
    d = bpy.data.lights.new("A", "AREA"); d.size = size; d.energy = power; d.color = color; o = bpy.data.objects.new("A", d); o.location = loc; o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler(); scene.collection.objects.link(o)
area((-1.1, 1.5, 0.75), (0, 0.1, 0), 0.35, 30, (1, 0.7, 0.42))
def shot(loc, target, lens, path):
    c = bpy.data.cameras.new("C"); c.lens = lens; c.clip_start = 0.01; o = bpy.data.objects.new("C", c); o.location = loc; o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler(); scene.collection.objects.link(o); scene.camera = o; c.dof.use_dof = True; c.dof.focus_distance = 0.45 if "_fp" in path else (Vector(target) - Vector(loc)).length; c.dof.aperture_fstop = 4.0
    scene.render.resolution_x, scene.render.resolution_y = 1120, 630; scene.render.filepath = path; bpy.ops.render.render(write_still=True)
scene.cycles.samples = 14; area((-0.5, -0.8, 1.2), (0, 0, 0), 0.8, 14, (0.85, 0.92, 1)); area((1.2, 0.9, 0.9), (0, 0.1, 0), 0.5, 22, (1, 0.86, 0.7))
shot((-LENGTH * 1.18, 0.02, 0.12), (0, MIDDLE, -0.012), 34, preview.replace(".png", "_side.png")); shot((-0.17, -0.42, 0.21), (0.0, 0.16, 0.02), 30, preview.replace(".png", "_fp.png")); shot((-0.27, -0.20, 0.13), (0, 0.015, 0.012), 38, preview.replace(".png", "_close.png")); shot((0.27, 0.24, 0.13), (0, 0.02, 0.012), 38, preview.replace(".png", "_right.png"))
dg = bpy.context.evaluated_depsgraph_get(); print("TRIS", sum(len(o.evaluated_get(dg).to_mesh().loop_triangles) for o in col.objects if o.type == "MESH" and not o.hide_render))
