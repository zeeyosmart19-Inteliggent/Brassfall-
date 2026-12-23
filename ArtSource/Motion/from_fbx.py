"""Takes the movement out of an FBX recording with Mixamo's skeleton. The dummy that comes with it (its skin) is thrown away.

    Blender -b --factory-startup --python ArtSource/Motion/from_fbx.py -- in.fbx out.npz
"""
import bpy, sys, numpy as np
src, out = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src, use_anim=True, ignore_leaf_bones=False)
for o in [o for o in bpy.data.objects if o.type == "MESH"]: bpy.data.objects.remove(o, do_unlink=True)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE"); scene = bpy.context.scene; a, b = (int(round(v)) for v in bpy.data.actions[0].frame_range); W = arm.matrix_world; turnW = W.to_quaternion()
bones = list(arm.pose.bones); names = [x.name.split(":")[-1] for x in bones]; rest = [(turnW @ x.bone.matrix_local.to_quaternion()).normalized() for x in bones]
# Blender: Z up, facing -Y. Here: Y up, facing Z.
place = lambda v: (v.x, v.z, -v.y); turn = lambda q: (q.x, q.z, -q.y, q.w)
ref = [place(W @ x.bone.head_local) for x in bones]; tail = [place(W @ x.bone.tail_local) for x in bones]; P, Q = [], []
for f in range(a, b + 1):
    scene.frame_set(f); P.append([place(W @ x.head) for x in bones]); Q.append([turn((turnW @ x.matrix.to_quaternion()) @ r.inverted()) for x, r in zip(bones, rest)])
np.savez_compressed(out, names=np.array(names), ref=np.array(ref, np.float32), tail=np.array(tail, np.float32), pos=np.array(P, np.float32), turn=np.array(Q, np.float32), hz=np.array(scene.render.fps / scene.render.fps_base)); print("TAKEN", out, len(P), "frames", len(names), "bones")
