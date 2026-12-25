"""Turns the downloaded Poly Haven trees, plants and rocks into game models: a near and a far version of each, and packed textures.
Leaves are tens of thousands of loose little pieces; only a share of them is kept and each is enlarged, so a tree keeps its shape.
Usage: Blender -b --factory-startup --python ArtSource/nature.py -- [id ...]"""
import bpy, bmesh, sys, os, subprocess, numpy as np
from mathutils import Matrix, Vector
import tempfile
TMP = tempfile.mkdtemp(prefix='nature_')
HERE = os.path.dirname(os.path.abspath(__file__)); SRC = HERE + '/Models'; OUT = HERE + '/../Brassfall/Assets/Brassfall/Art/Environment/Props'
FFMPEG = '/opt/homebrew/bin/ffmpeg'
LEAFY = ('twig', 'leaves', 'fern', 'grass', 'shrub')
# id: source, members {name in game: object in the file}, triangles near (leaves, wood) and share of that far away
SPEC = {
 'nat_fir':    ('fir_tree_01',   {'': 'fir_tree_01_c_LOD0'}, 34000, 9000, .22),
 'nat_broad':  ('jacaranda_tree',{'': 'jacaranda_tree_LOD0'}, 36000, 12000, .22),
 'nat_bushtree':('island_tree_02',{'': 'island_tree_02_LOD0'}, 24000, 7000, .25),
 'nat_sapling':('fir_sapling',   {'': 'fir_sapling_a'}, 7000, 600, .25),
 'nat_shrub':  ('shrub_02',      {'a': 'shrub_02_a_LOD0', 'b': 'shrub_02_c_LOD0'}, 2600, 600, .3),
 'nat_fern':   ('fern_02',       {'a': 'fern_02_b', 'b': 'fern_02_c'}, 900, 200, .35),
 'nat_grass':  ('grass_medium_01',{'a': 'grass_medium_01_large_a_LOD0', 'b': 'grass_medium_01_mid_a_LOD0', 'c': 'grass_medium_01_tall_a_LOD0', 'd': 'grass_medium_01_large_b_LOD0'}, 420, 100, .3),
 'nat_rocks':  ('rock_moss_set_01', {c: f'rock_moss_set_01_rock0{i}' for i, c in enumerate('abcdef', 1)}, 0, 3600, .2),
 'nat_cliff':  ('rock_face_01',  {'': 'rock_face_01'}, 0, 9000, .25),
 'nat_boulder':('namaqualand_boulder_02', {'': 'namaqualand_boulder_02_LOD0'}, 0, 4200, .2),
 'nat_log':    ('dead_tree_trunk', {'': 'dead_tree_trunk'}, 0, 3000, .25),
 'nat_stump':  ('tree_stump_01', {'': 'tree_stump_01'}, 0, 3000, .25),
}

def texture_set(src, material):
    """The downloads name materials after parts that have no pictures of their own; give each the set it is drawn with."""
    n = material.split('.')[0]; have = lambda s: os.path.exists(f'{SRC}/{src}/textures/{s}_diff_2k.jpg') or os.path.exists(f'{SRC}/{src}/textures/{s}_diff_2k.png')
    if have(n): return n
    for word, sets in (('twig', ('twig', 'twigs')), ('leaves', ('leaves',)), ('branch', ('branches', 'bark')), ('trunk', ('trunk', 'bark')), ('dead', ('bark', 'branches'))):
        if word in n:
            for s in sets:
                if have(f'{src}_{s}'): return f'{src}_{s}'
    for s in (src, src + '_bark', src + '_branches'):
        if have(s): return s
    raise SystemExit(f'no pictures for {src} {material}')

def pick(src, name):
    for ext in ('png', 'jpg', 'exr'):
        p = f'{SRC}/{src}/textures/{name}_2k.{ext}'
        if os.path.exists(p): return p

def ff(*a): subprocess.run([FFMPEG, '-v', 'error', '-y', *a], check=True)

def pack(src, st, folder):
    if os.path.exists(f'{folder}/{st}_Mask.png'): return
    diff, nor, rough, alpha = pick(src, st + '_diff'), pick(src, st + '_nor_gl'), pick(src, st + '_rough'), pick(src, st + '_alpha')
    if alpha: ff('-i', diff, '-i', alpha, '-filter_complex', '[0]format=rgb24[c];[1]format=gray,scale=2048:2048[a];[c]scale=2048:2048[c2];[c2][a]alphamerge', '-frames:v', '1', '-pix_fmt', 'rgba', f'{folder}/{st}_BaseColor.png')
    else: ff('-i', diff, '-pix_fmt', 'rgb24', f'{folder}/{st}_BaseColor.png')
    ff('-i', nor, '-pix_fmt', 'rgb24', f'{folder}/{st}_Normal.png')
    ff('-f', 'lavfi', '-i', 'color=black:s=2048x2048:d=1:r=1', '-f', 'lavfi', '-i', 'color=white:s=2048x2048:d=1:r=1', '-i', rough, '-filter_complex', '[0]format=gray,scale=out_range=full,setsar=1[r];[1]format=gray,scale=out_range=full,setsar=1,split[g][b];[2]scale=2048:2048,format=gray,scale=out_range=full,negate,setsar=1[a];[g][b][r][a]mergeplanes=0x00102030:gbrap[o]', '-map', '[o]', '-frames:v', '1', '-pix_fmt', 'rgba', f'{folder}/{st}_Mask.png')

def tris(o): o.data.calc_loop_triangles(); return len(o.data.loop_triangles)
def only(o):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
def decimate(o, target):
    n = tris(o)
    if n <= target: return
    only(o); m = o.modifiers.new('d', 'DECIMATE'); m.ratio = max(target / n, .001); bpy.ops.object.modifier_apply(modifier=m.name)

def thin(o, target, enlarge=True):
    """Keeps a share of the loose pieces, enlarges them, then simplifies what is left."""
    me = o.data; n = len(me.vertices); e = np.empty(len(me.edges) * 2, dtype=np.int64); me.edges.foreach_get('vertices', e); e = e.reshape(-1, 2); par = np.arange(n)
    while True:
        old = par.copy(); low = np.minimum(par[e[:, 0]], par[e[:, 1]]); np.minimum.at(par, e[:, 0], low); np.minimum.at(par, e[:, 1], low); par = par[par]
        if np.array_equal(par, old): break
    ids, lab = np.unique(par, return_inverse=True); total = tris(o); per = total / len(ids)
    share = min(1.0, target / total * min(3.0, max(1.0, per / 8)))  # pieces with many triangles are simplified as well
    rng = np.random.default_rng(7); keep = rng.random(len(ids)) < share
    co = np.empty(n * 3); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
    cen = np.zeros((len(ids), 3)); np.add.at(cen, lab, co); cen /= np.bincount(lab)[:, None]
    grow = min(3.2, share ** -0.5) if enlarge else 1.0; co = cen[lab] + (co - cen[lab]) * grow; me.vertices.foreach_set('co', co.ravel())
    bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[v for v, k in zip(bm.verts, keep[lab]) if not k], context='VERTS'); bm.to_mesh(me); bm.free(); me.update()
    decimate(o, target)

def shrink(o, target, leaf):
    """Simplifying cannot go below one triangle for every loose piece, so pieces are dropped first where needed."""
    if leaf: thin(o, target)
    else:
        decimate(o, int(target))
        if tris(o) > target * 1.6: thin(o, target, False)

def build(src, obj, name, leaves, wood, share_far):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f'{SRC}/{src}/{src}.fbx')
    o = bpy.data.objects[obj]
    for x in list(bpy.data.objects):
        if x != o: bpy.data.objects.remove(x)
    world = o.matrix_world.copy(); o.parent = None; o.data.transform(world); o.matrix_world = Matrix.Identity(4)
    co = np.array([v.co for v in o.data.vertices]); foot = co[co[:, 2] < co[:, 2].min() + max(.05, (co[:, 2].max() - co[:, 2].min()) * .02)]
    o.data.transform(Matrix.Translation(Vector((-float(foot[:, 0].mean()), -float(foot[:, 1].mean()), -float(co[:, 2].min())))))
    for i, m in enumerate(o.data.materials):
        st = texture_set(src, m.name); new = bpy.data.materials.get(st) or bpy.data.materials.new(st); o.data.materials[i] = new
    only(o); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.separate(type='MATERIAL'); bpy.ops.object.mode_set(mode='OBJECT')
    parts = [x for x in bpy.data.objects if x.type == 'MESH' and len(x.data.polygons)]
    leafy = [p for p in parts if leaves and any(w in p.data.materials[p.data.polygons[0].material_index].name for w in LEAFY)]
    woody = [p for p in parts if p not in leafy]
    lt = sum(tris(p) for p in leafy) or 1; wt = sum(tris(p) for p in woody) or 1
    want = {p.name: int(leaves * tris(p) / lt) for p in leafy} | {p.name: max(120, int(wood * tris(p) / wt)) for p in woody}
    def join(group, label):
        bpy.ops.object.select_all(action='DESELECT')
        for p in group: p.select_set(True)
        bpy.context.view_layer.objects.active = group[0]; bpy.ops.object.join(); o = bpy.context.view_layer.objects.active; o.name = label; return o
    for p in parts: shrink(p, want[p.name], p in leafy)
    others = []
    for p in parts:
        c = p.copy(); c.data = p.data.copy(); bpy.context.scene.collection.objects.link(c); shrink(c, max(20, int(tris(p) * share_far)), p in leafy); others.append(c)
    near = join(parts, name + '_LOD0'); far = join(others, name + '_LOD1')
    size = [round(v, 2) for v in near.dimensions]
    return near, far, {m.name for m in near.data.materials}, size

for gid in (sys.argv[sys.argv.index('--') + 1:] or SPEC):
    src, members, leaves, wood, far_share = SPEC[gid]; folder = f'{OUT}/{gid}'; os.makedirs(folder, exist_ok=True)
    made = []; sets = set()
    for suffix, obj in members.items():
        name = gid + ('_' + suffix if suffix else '')
        near, far, mats, size = build(src, obj, name, leaves, wood, far_share); sets |= mats
        tmp = f'{TMP}/{name}.blend'; bpy.data.libraries.write(tmp, {near, far}); made.append((name, tmp, tris(near), tris(far), size))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name, tmp, *_ in made:
        with bpy.data.libraries.load(tmp) as (have, take): take.objects = have.objects
        for x in take.objects: bpy.context.scene.collection.objects.link(x)
    for m in list(bpy.data.materials):
        base = m.name.split('.')[0]
        if base != m.name:
            for x in bpy.data.objects:
                for i, mm in enumerate(x.data.materials):
                    if mm == m: x.data.materials[i] = bpy.data.materials[base]
    bpy.ops.export_scene.fbx(filepath=f'{folder}/{gid}.fbx', object_types={'MESH'}, mesh_smooth_type='OFF', add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
    for st in sets: pack(src, st.split('.')[0], folder)
    for name, _, n, f, size in made: print('MADE', name, 'near', n, 'far', f, 'size', size, flush=True)
