"""Draws clips from the packed file, exactly what the game gets. strip.py Motion.bytes out.png view cells name[:from:to] ... Feet that carry the body get a mark under them."""
import struct, sys; from pathlib import Path; sys.path.insert(0, str(Path(__file__).parent))
from fit import *
def load(path):
    d = Path(path).read_bytes(); v, bones, clips, n = struct.unpack("<iiii", d[4:20]); o = 20; table = []
    for _ in range(clips): x = struct.unpack("<32siiiifff", d[o:o + 60]); o += 60; table.append(dict(name=x[0].split(b"\0")[0].decode(), start=x[1], count=x[2], tag=x[3], flags=x[4], marks=x[5:7]))
    def take(kind, count):
        nonlocal o; a = np.frombuffer(d, kind, count, o); o += a.nbytes; return a
    F = dict(root=take("<f4", n * 2).reshape(n, 2).astype(float), yaw=take("<f4", n).astype(float), hips=take("<i2", n * 3).reshape(n, 3) / 1e4, balls=take("<i2", n * 6).reshape(n, 2, 3) / 1e4, down=take(np.uint8, n), turn=unit(take("<i2", n * bones * 4).reshape(n, bones, 4) / 32767)); return table, F
class Body:
    def __init__(s, turn, hips): s.turn, s.hips = turn, hips
    def places(s): return chain(s.turn, s.hips)
if __name__ == "__main__":
    T, F = load(sys.argv[1]); view, N = float(sys.argv[3]), int(sys.argv[4]); rows = []
    for a in sys.argv[5:]:
        p = a.split(":"); c = next(x for x in T if x["name"] == p[0]); n = c["count"]; t0 = float(p[1]) * 30 if len(p) > 1 else 0; t1 = float(p[2]) * 30 if len(p) > 2 else n - 1; i = np.linspace(t0, t1, N).astype(int); i = c["start"] + (i % n if c["flags"] & 1 else np.minimum(i, n - 1)); b = Body(F["turn"][i], F["hips"][i]); pose = draw_ready(b, np.arange(N)); turn = yaw(F["yaw"][i] - F["yaw"][i[0]]); rows.append([(qrot(turn[k], pose[k]), view) for k in range(N)])
        print(p[0], "down", "".join("LR"[0] if x == 1 else "R" if x == 2 else "B" if x == 3 else "." for x in F["down"][c["start"]:c["start"] + min(n, 90)]))
    sheet(rows, sys.argv[2])
