"""Converts every .exr given after -- into an 8-bit .png next to it, using Blender's own reader (ffmpeg cannot read these)."""
import bpy, sys, numpy as np
for f in sys.argv[sys.argv.index("--") + 1:]:
    i = bpy.data.images.load(f); i.colorspace_settings.name = "Non-Color"; w, h = i.size; a = np.empty(w * h * 4, np.float32); i.pixels.foreach_get(a)
    if not np.isfinite(a).all() or a.reshape(-1, 4)[:, :3].std() < 1e-5: print("BAD", f); continue
    o = bpy.data.images.new("o", w, h, alpha=False); o.colorspace_settings.name = "Non-Color"; o.pixels.foreach_set(np.clip(a, 0, 1)); o.filepath_raw = f[:-4] + ".png"; o.file_format = "PNG"; o.save(); m = a.reshape(-1, 4)[:, :3].astype(np.float64).mean(0); print("EXR", f.rsplit("/", 1)[1], w, h, m.round(3)); bpy.data.images.remove(i); bpy.data.images.remove(o)
