"""Draws the recorded person above our soldier doing the same. compare.py out.png raw view name[:from:to] ..."""
import sys; from pathlib import Path; sys.path.insert(0, str(Path(__file__).parent))
from fit import *
out, raw, view = sys.argv[1], Path(sys.argv[2]), float(sys.argv[3]); rows = []; N = 14
for a in sys.argv[4:]:
    p = a.split(":"); c = Clip(next(raw.glob("**/" + p[0] + ".bvh"))); f = Fit(c, subject(c, raw)); t0 = float(p[1]) if len(p) > 1 else 0; t1 = float(p[2]) if len(p) > 2 else len(c) / c.hz; i = np.linspace(t0 * c.hz, min(t1 * c.hz, len(c) - 1), N).astype(int); fw = c.forward(8)[i[0]]; face = np.degrees(np.arctan2(fw[0], fw[2])); q = c.pos[i].copy(); q[..., 1] -= c.floor(); rows.append([(x, view - face) for x in q]); rows.append([(x, view - face) for x in draw_ready(f, i)])
    b = f.places()[:, [B["ball_l"], B["ball_r"]]]; v = np.linalg.norm(np.gradient(b, axis=0), axis=-1) * f.hz; print(f"{p[0]:28s} scale {f.scale:.2f} ball height while down {np.median(b[f.down][:, 1]) if f.down.any() else 0:.3f} (rest {BALL:.3f}) moving {np.median(v[f.down]) if f.down.any() else 0:.2f} m/s down {f.down.mean():.2f}")
sheet(rows, out)
