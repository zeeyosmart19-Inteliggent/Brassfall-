"""12 gauge shell, used for loading and as the ejected case. Run: Blender -b --factory-startup --python shell12.py -- <outDir> <size>"""
import bpy, bmesh, math, os, sys
A = sys.argv[sys.argv.index("--") + 1:]; out, size = A[0], int(A[1]); os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True); sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
from baker import bake_set
def mat(name, metal, c0, c1, r0, r1):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"); b.inputs["Metallic"].default_value = metal
    n = nt.nodes.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = 420; n.inputs["Detail"].default_value = 8; nt.links.new(nt.nodes.new("ShaderNodeTexCoord").outputs["Object"], n.inputs["Vector"])
    for sock, lo, hi in (("Base Color", c0, c1), ("Roughness", (r0,) * 3, (r1,) * 3)):
        r = nt.nodes.new("ShaderNodeValToRGB"); r.color_ramp.elements[0].position = 0.35; r.color_ramp.elements[1].position = 0.68; r.color_ramp.elements[0].color = (*lo, 1); r.color_ramp.elements[1].color = (*hi, 1); nt.links.new(n.outputs[0], r.inputs[0]); nt.links.new(r.outputs[0], b.inputs[sock])
    return m
def lathe(name, prof, m, ribs=0, seg=96):
    bm = bmesh.new(); rings = [[bm.verts.new(((r + (0.00012 * math.cos(a * ribs) if ribs and r > 0.008 else 0)) * math.sin(a), y, r * math.cos(a))) for a in (i * math.tau / seg for i in range(seg))] for y, r in prof]
    for a, b in zip(rings, rings[1:]):
        for i in range(seg): bm.faces.new((a[i], a[(i + 1) % seg], b[(i + 1) % seg], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    return o
brass = mat("Brass", 1, (0.50, 0.33, 0.12), (0.78, 0.57, 0.27), 0.22, 0.42); hull = mat("Hull", 0, (0.012, 0.075, 0.085), (0.02, 0.105, 0.115), 0.34, 0.5); steel = mat("Primer", 1, (0.42, 0.41, 0.39), (0.6, 0.59, 0.57), 0.25, 0.4)
o = [lathe("Base", [(-0.0325, 0.0034), (-0.0325, 0.0106), (-0.0322, 0.0110), (-0.0312, 0.0110), (-0.0308, 0.0104), (-0.0302, 0.0102), (-0.0165, 0.0102), (-0.0160, 0.0100)], brass),
     lathe("Hull", [(-0.0165, 0.0099), (0.0290, 0.0099), (0.0312, 0.0094), (0.0318, 0.0080), (0.0306, 0.0060), (0.0300, 0.0020), (0.0300, 0.0001)], hull, 48),
     lathe("Primer", [(-0.0325, 0.0034), (-0.0322, 0.0031), (-0.0324, 0.0028), (-0.0324, 0.0001)], steel)]
bpy.ops.object.select_all(action="DESELECT"); [x.select_set(True) for x in o]; bpy.context.view_layer.objects.active = o[0]; bpy.ops.object.join(); j = bpy.context.view_layer.objects.active; j.name = j.data.name = "Shell12"
bake_set([j], "A", "Shell12", out, size); bpy.ops.object.select_all(action="DESELECT"); j.select_set(True)
bpy.ops.export_scene.fbx(filepath=f"{out}/Shell12.fbx", use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y", apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True, use_tspace=True, mesh_smooth_type="OFF", bake_anim=False); print("SHELL_OK")
