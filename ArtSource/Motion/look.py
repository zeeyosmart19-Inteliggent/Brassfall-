"""Contact sheets of stick figures, to choose recordings by eye. look.py out.png raw view name[:from:to] ... ; one row per recording, 14 moments."""
import sys; from pathlib import Path; sys.path.insert(0, str(Path(__file__).parent))
import numpy as np; from bvh import *
out, raw, view = sys.argv[1], Path(sys.argv[2]), float(sys.argv[3]); rows = []; N = 14
for a in sys.argv[4:]:
    p = a.split(":"); f = next(raw.glob("**/" + p[0] + ".bvh")); c = Clip(f); t0 = float(p[1]) if len(p) > 1 else 0; t1 = float(p[2]) if len(p) > 2 else len(c) / c.hz; i = np.linspace(t0 * c.hz, min(t1 * c.hz, len(c) - 1), N).astype(int); g = c.floor(); fw = c.forward(8)[i[0]]; face = np.degrees(np.arctan2(fw[0], fw[2])); pos = c.pos[i].copy(); pos[..., 1] -= g; rows.append([(q, view - face) for q in pos]); print(p[0], f"{len(c)/c.hz:.1f}s")
sheet(rows, out)
