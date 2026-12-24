"""Pictures of the home page: a rifle round lying on its side, and the name as a worn, stencil-cut brass plate with bullet holes.
Usage: blender -b --factory-startup --python home.py -- <out folder> <font file> [share of the full size]"""
import bpy, sys, math, random
from mathutils import Vector
OUT, FONT = sys.argv[sys.argv.index('--') + 1:][:2]; SHARE = float((sys.argv[sys.argv.index('--') + 3:] or [1])[0])

def fresh(w, h, wide):
    bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene; s.render.engine = 'CYCLES'; s.cycles.samples = 96; s.cycles.use_denoising = True; s.render.film_transparent = True; s.render.resolution_x, s.render.resolution_y = int(w * SHARE), int(h * SHARE); s.render.image_settings.color_mode = 'RGBA'; s.view_settings.view_transform = 'Standard'
    c = bpy.data.objects.new('c', bpy.data.cameras.new('c')); c.data.type = 'ORTHO'; c.data.ortho_scale = wide; c.location = (0, 0, 20); s.collection.objects.link(c); s.camera = c
    wo = bpy.data.worlds.new('w'); s.world = wo; wo.use_nodes = True; bg = next(n for n in wo.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (0.10, 0.13, 0.17, 1); bg.inputs[1].default_value = 0.6
    def area(at, size, power, col, target=(0, 0, 0)): l = bpy.data.objects.new('a', bpy.data.lights.new('a', 'AREA')); l.data.shape = 'RECTANGLE'; l.data.size, l.data.size_y = size; l.data.energy = power; l.data.color = col; l.location = at; l.rotation_euler = (Vector(target) - Vector(at)).to_track_quat('-Z', 'Y').to_euler(); s.collection.objects.link(l)
    return s, area

def metal(name, col, rough, dirt, scale, bump=0.05):
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; b = next(n for n in t.nodes if n.type == 'BSDF_PRINCIPLED'); L = t.links.new
    co = t.nodes.new('ShaderNodeTexCoord'); mp = t.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (1, 1, 1); L(co.outputs['Object'], mp.inputs[0])
    n = t.nodes.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = 12; n.inputs['Roughness'].default_value = 0.68; L(mp.outputs[0], n.inputs['Vector'])
    r = t.nodes.new('ShaderNodeValToRGB'); r.color_ramp.elements[0].position = 0.36; r.color_ramp.elements[0].color = (*dirt, 1); r.color_ramp.elements[1].position = 0.52; r.color_ramp.elements[1].color = (*col, 1); L(n.outputs[0], r.inputs[0])
    sm = t.nodes.new('ShaderNodeMapping'); sm.inputs['Scale'].default_value = (0.6, 14, 14); L(co.outputs['Object'], sm.inputs[0]); f = t.nodes.new('ShaderNodeTexNoise'); f.inputs['Scale'].default_value = scale * 2; f.inputs['Detail'].default_value = 6; L(sm.outputs[0], f.inputs['Vector'])
    mr = t.nodes.new('ShaderNodeMapRange'); mr.inputs['To Min'].default_value = rough + 0.28; mr.inputs['To Max'].default_value = rough; L(n.outputs[0], mr.inputs[0]); L(mr.outputs[0], b.inputs['Roughness']); bu = t.nodes.new('ShaderNodeBump'); bu.inputs['Strength'].default_value = bump * 4; bu.inputs['Distance'].default_value = 0.02; L(f.outputs[0], bu.inputs['Height']); L(bu.outputs[0], b.inputs['Normal'])
    L(r.outputs[0], b.inputs['Base Color']); b.inputs['Metallic'].default_value = 1; return m

BRASS = (0.86, 0.56, 0.20); COPPER = (0.80, 0.36, 0.18)
# ---- the round: 5.56 mm proportions, base on the left, tip on the right, 57 units long
s, area = fresh(2400, 440, 60.0)
def lathe(name, prof, mat, n=160):
    v = [(x - 28.7, r * math.cos(a), r * math.sin(a)) for x, r in prof for a in [2 * math.pi * k / n for k in range(n)]]; f = [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(len(prof) - 1) for k in range(n)]
    me = bpy.data.meshes.new(name); me.from_pydata(v, [], f); me.update(); o = bpy.data.objects.new(name, me); s.collection.objects.link(o); me.materials.append(mat); me.shade_smooth(); e = o.modifiers.new('e', 'EDGE_SPLIT'); e.split_angle = math.radians(28); return o
case = [(0, 0), (0, 4.45), (0.25, 4.75), (1.0, 4.79), (1.25, 4.6), (1.3, 4.2), (2.2, 4.15), (3.1, 4.72), (3.3, 4.78), (20, 4.62), (36.3, 4.5), (36.8, 4.42), (39.6, 3.30), (40.1, 3.21), (44.6, 3.21), (44.7, 3.12), (44.7, 2.8)]
tip = [(44.0, 2.85), (45.2, 2.84), (46.0, 2.80)] + [(46 + 11.2 * t, 2.80 * (1 - t ** 2.0) ** 0.72 + 0.28 * t) for t in [k / 24 for k in range(1, 24)]] + [(57.4, 0.3), (57.5, 0)]
lathe('case', case, metal('brass', BRASS, 0.17, (0.42, 0.24, 0.09), 0.22)); lathe('tip', tip, metal('copper', COPPER, 0.20, (0.40, 0.17, 0.08), 0.30))
area((-4, 13, 16), (70, 4), 9000, (1, 0.95, 0.86)); area((0, -16, 9), (70, 6), 2600, (0.55, 0.72, 1.0)); area((30, 6, 12), (10, 10), 1800, (1, 0.8, 0.6), (18, 0, 0)); s.render.filepath = OUT + '/Round.png'; bpy.ops.render.render(write_still=True)

# ---- the name
s, area = fresh(3200, 640, 22.0); random.seed(9); plate = metal('plate', (0.92, 0.62, 0.24), 0.22, (0.34, 0.19, 0.08), 1.6, 0.10)
cu = bpy.data.curves.new('t', 'FONT'); cu.body = 'BRASSFALL'; cu.font = bpy.data.fonts.load(FONT); cu.extrude = 0.20; cu.bevel_depth = 0.035; cu.bevel_resolution = 3; cu.align_x = 'CENTER'; cu.align_y = 'CENTER'; cu.size = 4.1; cu.space_character = 1.10; cu.offset = 0.085; o = bpy.data.objects.new('t', cu); s.collection.objects.link(o); bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.convert(target='MESH'); o = bpy.context.object
xs = [v.co.x for v in o.data.vertices]; ys = [v.co.y for v in o.data.vertices]; k = 20.4 / (max(xs) - min(xs)); ky = 3.7 / (max(ys) - min(ys)); mx, my = (max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2
for v in o.data.vertices: v.co.x = (v.co.x - mx) * k; v.co.y = (v.co.y - my) * ky
def cut(c): m = o.modifiers.new('b', 'BOOLEAN'); m.object = c; m.operation = 'DIFFERENCE'; m.solver = 'EXACT'; c.hide_render = True
bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0.10, 0)); c = bpy.context.object; c.scale = (30, 0.13, 3); cut(c)   # one stencil cut through the whole name
for x, y, r in [(-8.95, 1.05, .15), (-3.35, -1.02, .17), (1.72, 0.92, .15), (4.55, -0.62, .13), (9.35, -1.42, .16)]:
    bpy.ops.mesh.primitive_cone_add(vertices=40, radius1=r * 0.8, radius2=r * 1.9, depth=1.0, location=(x, y, 0.08)); c = bpy.context.object; c.rotation_euler = (random.uniform(-.2, .2), random.uniform(-.2, .2), 0); cut(c)
o.data.materials.clear(); o.data.materials.append(plate)
area((-3, 9, 9), (24, 3), 2600, (1, 0.93, 0.82)); area((4, -9, 6), (24, 3), 900, (0.55, 0.70, 1.0)); area((0, 0, 16), (26, 1.2), 900, (1, 0.9, 0.75)); s.render.filepath = OUT + '/Name.png'; bpy.ops.render.render(write_still=True); print('HOME_OK')
