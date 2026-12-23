"""Reads recorded human motion (BVH) from three publishers into one common skeleton. Metres, Y up, Unity handedness (X right, Z forward)."""
import re, sys
from pathlib import Path
import numpy as np

# One name per body part, whatever the publisher calls it.
JOINTS = ["hips", "spine", "spine2", "chest", "neck", "head", "headtop", "l_clav", "l_arm", "l_fore", "l_hand", "l_tip", "r_clav", "r_arm", "r_fore", "r_hand", "r_tip", "l_thigh", "l_calf", "l_foot", "l_toe", "l_toetip", "r_thigh", "r_calf", "r_foot", "r_toe", "r_toetip"]
STYLE = dict(hips="Hips", spine="Chest", spine2="Chest2", chest="Chest4", neck="Neck", head="Head", headtop="Head/end", l_clav="LeftCollar", l_arm="LeftShoulder", l_fore="LeftElbow", l_hand="LeftWrist", l_tip="LeftWrist/end", r_clav="RightCollar", r_arm="RightShoulder", r_fore="RightElbow", r_hand="RightWrist", r_tip="RightWrist/end", l_thigh="LeftHip", l_calf="LeftKnee", l_foot="LeftAnkle", l_toe="LeftToe", l_toetip="LeftToe/end", r_thigh="RightHip", r_calf="RightKnee", r_foot="RightAnkle", r_toe="RightToe", r_toetip="RightToe/end")
CMU = dict(hips="Hips", spine="LowerBack", spine2="Spine", chest="Spine1", neck="Neck", head="Head", headtop="Head/end", l_clav="LeftShoulder", l_arm="LeftArm", l_fore="LeftForeArm", l_hand="LeftHand", l_tip="LeftHandIndex1", r_clav="RightShoulder", r_arm="RightArm", r_fore="RightForeArm", r_hand="RightHand", r_tip="RightHandIndex1", l_thigh="LeftUpLeg", l_calf="LeftLeg", l_foot="LeftFoot", l_toe="LeftToeBase", l_toetip="LeftToeBase/end", r_thigh="RightUpLeg", r_calf="RightLeg", r_foot="RightFoot", r_toe="RightToeBase", r_toetip="RightToeBase/end")
ACCAD = dict(hips="Hips", spine="ToSpine", spine2="Spine", chest="Spine1", neck="Neck", head="Head", headtop="Head/end", l_clav="LeftShoulder", l_arm="LeftArm", l_fore="LeftForeArm", l_hand="LeftHand", l_tip="LeftHand/end", r_clav="RightShoulder", r_arm="RightArm", r_fore="RightForeArm", r_hand="RightHand", r_tip="RightHand/end", l_thigh="LeftUpLeg", l_calf="LeftLeg", l_foot="LeftFoot", l_toe="LeftToeBase", l_toetip="LeftToeBase/end", r_thigh="RightUpLeg", r_calf="RightLeg", r_foot="RightFoot", r_toe="RightToeBase", r_toetip="RightToeBase/end")

MIXAMO = dict(hips="Hips", spine="Spine", spine2="Spine1", chest="Spine2", neck="Neck", head="Head", headtop="HeadTop_End", l_clav="LeftShoulder", l_arm="LeftArm", l_fore="LeftForeArm", l_hand="LeftHand", l_tip="LeftHandMiddle1", r_clav="RightShoulder", r_arm="RightArm", r_fore="RightForeArm", r_hand="RightHand", r_tip="RightHandMiddle1", l_thigh="LeftUpLeg", l_calf="LeftLeg", l_foot="LeftFoot", l_toe="LeftToeBase", l_toetip="LeftToe_End", r_thigh="RightUpLeg", r_calf="RightLeg", r_foot="RightFoot", r_toe="RightToeBase", r_toetip="RightToe_End")

# These people were filmed at 60 pictures a second, but their files say 120. Gravity gives it away: stored like that, they fall four times too fast.
HALF_SPEED = {"75", "88", "139", "140", "141", "143"}

def qmul(a, b):
    x1, y1, z1, w1 = np.moveaxis(a, -1, 0); x2, y2, z2, w2 = np.moveaxis(b, -1, 0)
    return np.stack([w1 * x2 + x1 * w2 + y1 * z2 - z1 * y2, w1 * y2 - x1 * z2 + y1 * w2 + z1 * x2, w1 * z2 + x1 * y2 - y1 * x2 + z1 * w2, w1 * w2 - x1 * x2 - y1 * y2 - z1 * z2], -1)
def qinv(q): return q * np.array([-1.0, -1, -1, 1])
def qrot(q, v): t = 2 * np.cross(q[..., :3], v); return v + q[..., 3:] * t + np.cross(q[..., :3], t)
def unit(v): return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
def axis(deg, k): h = np.radians(deg) * 0.5; q = np.zeros(h.shape + (4,)); q[..., k] = np.sin(h); q[..., 3] = np.cos(h); return q
def yaw(deg): return axis(np.asarray(deg, float), 1)
def smooth(x, sigma):
    """Gaussian smoothing along time, edges held."""
    if sigma <= 0: return x
    r = int(sigma * 3 + 0.5); k = np.exp(-0.5 * (np.arange(-r, r + 1) / sigma) ** 2); k /= k.sum(); p = np.concatenate([np.repeat(x[:1], r, 0), x, np.repeat(x[-1:], r, 0)], 0); f = p.reshape(len(p), -1); return np.stack([np.convolve(f[:, i], k, "valid") for i in range(f.shape[1])], 1).reshape(x.shape)

class Clip:
    """pos[frame, joint, 3] and turn[frame, joint, 4] in the world; ref = joint places in the publisher's own zero pose."""
    def __init__(s, path, hz=60):
        path = Path(path); s.name = path.stem
        if path.suffix == ".npz": s.taken(path, hz); return
        text = path.read_text(errors="replace"); head, tail = text.split("MOTION", 1); names, parent, offset, order = [], [], [], []; stack = []; cur = -1
        for l in head.splitlines():
            t = l.split()
            if not t: continue
            if t[0] in ("ROOT", "JOINT"): names.append(t[1]); parent.append(stack[-1] if stack else -1); offset.append((0, 0, 0)); order.append(None); cur = len(names) - 1
            elif t[0] == "End": names.append(names[stack[-1]] + "/end"); parent.append(stack[-1]); offset.append((0, 0, 0)); order.append(None); cur = len(names) - 1
            elif t[0] == "OFFSET": offset[cur] = tuple(map(float, t[1:4]))
            elif t[0] == "CHANNELS": order[cur] = t[2:]
            elif t[0] == "{": stack.append(cur)
            elif t[0] == "}": stack.pop()
        lines = tail.strip().splitlines(); n = int(lines[0].split(":")[1]); dt = float(lines[1].split(":")[1]); data = np.array(" ".join(lines[2:]).split(), dtype=np.float64).reshape(n, -1); s.hz = 1 / dt
        kind = "STYLE" if "Chest4" in names else "CMU" if "LowerBack" in names else "ACCAD"; s.kind = kind; table = dict(STYLE=STYLE, CMU=CMU, ACCAD=ACCAD)[kind]; scale = dict(STYLE=0.01, CMU=0.0564444, ACCAD=0.01)[kind]; table = dict(table); table["spine"] = table["spine"] if table["spine"] in names else "Spine"; offset = np.array(offset) * scale
        if kind == "CMU" and s.name.split("_")[0] in HALF_SPEED: s.hz = 60.0
        skip = max(1, round(s.hz / hz)) if s.hz > hz * 1.2 else 1
        if kind == "CMU": data = data[1:]            # the first frame is the T pose
        data = data[::skip]; s.hz /= skip; n = len(data); G = np.zeros((n, len(names), 4)); P = np.zeros((n, len(names), 3)); c = 0
        for j, nm in enumerate(names):
            q = np.tile([0.0, 0, 0, 1], (n, 1)); at = np.tile(offset[j], (n, 1))
            for ch in order[j] or []:
                v = data[:, c]; c += 1
                if ch.endswith("position"): at[:, "XYZ".index(ch[0])] = v * scale if ch else 0
                else: q = qmul(q, axis(v, "XYZ".index(ch[0])))
            if parent[j] < 0: G[:, j], P[:, j] = q, at
            else: p = parent[j]; G[:, j] = qmul(G[:, p], q); P[:, j] = P[:, p] + qrot(G[:, p], at)
        # The other-handed copy: x is flipped, so left stays left on screen.
        P[..., 0] *= -1; G[..., 1] *= -1; G[..., 2] *= -1; idx = [names.index(table[k]) for k in JOINTS]; s.pos, s.turn = P[:, idx], G[:, idx]
        zero = np.zeros((len(names), 3))
        for j in range(len(names)): zero[j] = (0 if parent[j] < 0 else zero[parent[j]]) + (offset[j] if parent[j] >= 0 else 0)
        zero[:, 0] *= -1; s.ref = zero[idx]
        if s.hz < hz * 0.8: s.resample(hz)
    def taken(s, path, hz):
        """A recording that came as FBX, see from_fbx.py. A movement that repeats is laid three times in a row, so the middle one has a past and a future."""
        back = path.stem.endswith("_Back"); d = np.load(path.with_name(path.name.replace("_Back", ""))); names = [str(n) for n in d["names"]]; s.kind = "MIXAMO"; s.hz = float(d["hz"]); s.pos, s.turn, ref = d["pos"].astype(float), d["turn"].astype(float), d["ref"].astype(float)
        if back: s.pos, s.turn = s.pos[::-1].copy(), s.turn[::-1].copy()   # a step to the left played backwards is a step to the right
        move = s.pos[-1, 0] - s.pos[0, 0]; same = np.abs(s.pos[-1] - s.pos[0] - move).max() < 0.01; s.round = 0
        if same and abs(move[1]) < 0.01 and np.linalg.norm(move) > 0.3: n = len(s.pos) - 1; s.round = round(n * hz / s.hz); s.pos = np.concatenate([s.pos[:-1] + move * k for k in range(3)] + [s.pos[-1:] + move * 2]); s.turn = np.concatenate([s.turn[:-1]] * 3 + [s.turn[-1:]])
        s.pos[..., 0] *= -1; s.turn[..., 1:3] *= -1; ref[:, 0] *= -1; s.names, s.all, s.allref, s.allturn = names, s.pos, ref, s.turn; idx = [names.index(MIXAMO[k]) for k in JOINTS]; s.pos, s.turn, s.ref = s.pos[:, idx], s.turn[:, idx], ref[idx]
        if s.hz < hz * 0.8: s.resample(hz)
    def resample(s, hz):
        n = len(s.pos); t = np.arange(0, n - 1, s.hz / hz); i = np.floor(t).astype(int); f = (t - i)[:, None, None]; s.pos = s.pos[i] * (1 - f) + s.pos[i + 1] * f; a, b = s.turn[i], s.turn[i + 1]; b = np.where((a * b).sum(-1, keepdims=True) < 0, -b, b); s.turn = unit(a * (1 - f) + b * f); s.hz = hz
    def __len__(s): return len(s.pos)
    def j(s, n): return s.pos[:, JOINTS.index(n)]
    def q(s, n): return s.turn[:, JOINTS.index(n)]
    def forward(s, sigma=0):
        """Where the hips face, flat on the ground, from the line between the hip joints and the shoulders."""
        across = unit(s.j("r_thigh") - s.j("l_thigh")) + 0.5 * unit(s.j("r_arm") - s.j("l_arm")); f = np.cross(across, [0, 1, 0]); f[:, 1] = 0; f = unit(f); return unit(smooth(f, sigma)) if sigma else f
    def floor(s): return np.percentile(np.minimum(s.j("l_toe")[:, 1], s.j("r_toe")[:, 1]), 5)
    def contacts(s, speed=0.45, high=0.07):
        """A foot is down while its toe or heel hardly moves and is near the ground."""
        g = s.floor(); out = []
        for side in "lr":
            toe, heel = s.j(side + "_toe"), s.j(side + "_foot"); vt = np.linalg.norm(np.gradient(smooth(toe, 1), axis=0), axis=1) * s.hz; vh = np.linalg.norm(np.gradient(smooth(heel, 1), axis=0), axis=1) * s.hz; hh = np.percentile(heel[:, 1], 8)
            d = ((vt < speed) & (toe[:, 1] < g + high)) | ((vh < speed) & (heel[:, 1] < hh + high)); d = smooth(d.astype(float)[:, None], 1.5)[:, 0] > 0.5; out.append(d)
        return np.stack(out, 1)

def png(path, a):
    import struct, zlib
    a = np.asarray(np.clip(a, 0, 255), np.uint8); h, w = a.shape[:2]; raw = np.concatenate([np.zeros((h, 1), np.uint8), a.reshape(h, -1)], 1).tobytes(); chunk = lambda t, d: struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d))
    open(path, "wb").write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw, 6)) + chunk(b"IEND", b""))

BONES = [("hips", "spine"), ("spine", "spine2"), ("spine2", "chest"), ("chest", "neck"), ("neck", "head"), ("head", "headtop"), ("neck", "l_arm"), ("l_arm", "l_fore"), ("l_fore", "l_hand"), ("l_hand", "l_tip"), ("neck", "r_arm"), ("r_arm", "r_fore"), ("r_fore", "r_hand"), ("r_hand", "r_tip"), ("hips", "l_thigh"), ("l_thigh", "l_calf"), ("l_calf", "l_foot"), ("l_foot", "l_toe"), ("l_toe", "l_toetip"), ("hips", "r_thigh"), ("r_thigh", "r_calf"), ("r_calf", "r_foot"), ("r_foot", "r_toe"), ("r_toe", "r_toetip")]
def line(img, a, b, col, wide=2.0):
    h, w = img.shape[:2]; x0, y0 = np.floor(np.minimum(a, b) - wide - 1).astype(int); x1, y1 = np.ceil(np.maximum(a, b) + wide + 1).astype(int); x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, w - 1), min(y1, h - 1)
    if x1 <= x0 or y1 <= y0: return
    yy, xx = np.mgrid[y0:y1 + 1, x0:x1 + 1]; d = b - a; L = max((d * d).sum(), 1e-6); t = np.clip(((xx - a[0]) * d[0] + (yy - a[1]) * d[1]) / L, 0, 1); dist = np.hypot(xx - a[0] - t * d[0], yy - a[1] - t * d[1]); k = np.clip(wide - dist + 0.5, 0, 1)[..., None]; img[y0:y1 + 1, x0:x1 + 1] = img[y0:y1 + 1, x0:x1 + 1] * (1 - k) + np.array(col) * k
def sheet(rows, path, cell=(150, 200), span=2.1, wide=2.2):
    """rows = [(label is not drawn, joint places [n, joints, 3] seen from +X or as given)]; draws one stick figure per cell, right side red, left side blue."""
    W = max(len(r) for r in rows); img = np.full((len(rows) * cell[1], W * cell[0], 3), 24.0); k = cell[1] / span; I = {n: i for i, n in enumerate(JOINTS)}
    for ry, r in enumerate(rows):
        for rx, (p, view) in enumerate(r):
            v = yaw(view); q = qrot(v, p - np.array([p[I["hips"], 0], 0, p[I["hips"], 2]])); o = np.array([rx * cell[0] + cell[0] / 2, (ry + 1) * cell[1] - 0.12 * k]); at = np.stack([o[0] + q[:, 0] * k, o[1] - q[:, 1] * k], 1); line(img, np.array([rx * cell[0] + 6, o[1]]), np.array([(rx + 1) * cell[0] - 6, o[1]]), (70, 70, 70), 0.6)
            for a, b in BONES: col = (255, 110, 90) if b[0:2] == "r_" else (100, 170, 255) if b[0:2] == "l_" else (230, 230, 230); line(img, at[I[a]], at[I[b]], col, wide)
    png(path, img)
