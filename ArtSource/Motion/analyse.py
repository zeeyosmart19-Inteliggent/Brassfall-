"""Measures every recording: speed, direction of travel against where the hips face, turning, height of the hips, steps."""
import sys; from pathlib import Path; sys.path.insert(0, str(Path(__file__).parent))
import numpy as np; from bvh import *
root = Path(sys.argv[1]); pat = sys.argv[2:] or ["**/*.bvh"]
for f in sorted({p for a in pat for p in root.glob(a)}):
    try: c = Clip(f)
    except Exception as e: print(f.stem, "BROKEN", repr(e)[:80]); continue
    h = smooth(c.j("hips"), 12); v = np.gradient(h, axis=0) * c.hz; fw = c.forward(12); rt = np.cross([0, 1, 0], fw); a = (v * fw).sum(1); s = (v * rt).sum(1); sp = np.hypot(v[:, 0], v[:, 2]); ang = np.unwrap(np.arctan2(fw[:, 0], fw[:, 2])); tr = np.degrees(np.gradient(ang)) * c.hz; g = c.floor(); hh = c.j("hips")[:, 1] - g; leg = np.linalg.norm(c.ref[JOINTS.index("l_thigh")] - c.ref[JOINTS.index("l_calf")]) + np.linalg.norm(c.ref[JOINTS.index("l_calf")] - c.ref[JOINTS.index("l_foot")]); k = c.contacts(); air = (~k[:, 0] & ~k[:, 1]).mean(); steps = (np.diff(k.astype(int), axis=0) > 0).sum(); head = c.j("headtop")[:, 1] - g
    print(f"{c.name:26s} {len(c)/c.hz:6.1f}s leg{leg:.2f} speed p10 {np.percentile(sp,10):.2f} p50 {np.percentile(sp,50):.2f} p95 {np.percentile(sp,95):.2f} fwd {np.percentile(a,5):+.2f}/{np.percentile(a,50):+.2f}/{np.percentile(a,95):+.2f} right {np.percentile(s,5):+.2f}/{np.percentile(s,50):+.2f}/{np.percentile(s,95):+.2f} turn p95 {np.percentile(abs(tr),95):4.0f} hip {np.percentile(hh,5):.2f}-{np.percentile(hh,95):.2f} head {np.percentile(head,5):.2f}-{np.percentile(head,95):.2f} air {air:.2f} steps {steps} yaw {np.degrees(ang[-1]-ang[0]):+.0f}")
