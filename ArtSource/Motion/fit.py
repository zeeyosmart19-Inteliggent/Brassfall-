"""Fits a recorded person onto our soldier's skeleton. Every bone gets a turn away from the soldier's rest pose, in the world."""
import json; from pathlib import Path
import numpy as np; from bvh import *

HERE = Path(__file__).parent; REST = {k: np.array(v) for k, v in json.load(open(HERE / "soldier_rest.json"))["stillwater"].items()}
SOLDIER = ["pelvis", "spine_01", "spine_02", "spine_03", "neck_01", "head", "clavicle_l", "upperarm_l", "lowerarm_l", "hand_l", "clavicle_r", "upperarm_r", "lowerarm_r", "hand_r", "thigh_l", "calf_l", "foot_l", "ball_l", "thigh_r", "calf_r", "foot_r", "ball_r"]
PARENT = [-1, 0, 1, 2, 3, 4, 3, 6, 7, 8, 3, 10, 11, 12, 0, 14, 15, 16, 0, 18, 19, 20]
FROM = ["hips", "spine", "spine2", "chest", "neck", "head", "l_clav", "l_arm", "l_fore", "l_hand", "r_clav", "r_arm", "r_fore", "r_hand", "l_thigh", "l_calf", "l_foot", "l_toe", "r_thigh", "r_calf", "r_foot", "r_toe"]
B = {n: i for i, n in enumerate(SOLDIER)}; AT = np.array([REST[n] for n in SOLDIER]); MIRROR = [B[n[:-2] + ("_r" if n.endswith("_l") else "_l")] if n[-2:] in ("_l", "_r") else B[n] for n in SOLDIER]
LEG = [np.linalg.norm(AT[B["thigh_l"]] - AT[B["calf_l"]]), np.linalg.norm(AT[B["calf_l"]] - AT[B["foot_l"]])]; ANKLE = REST["foot_l"][1]; BALL = REST["ball_l"][1]
FLIP = np.array([1.0, -1, -1, 1])   # mirrors a turn left to right

def quat(m):
    """Turn from a matrix whose columns are the turned axes."""
    m = np.asarray(m); q = np.zeros(m.shape[:-2] + (4,)); t = np.trace(m, axis1=-2, axis2=-1); q[..., 3] = np.sqrt(np.maximum(0, 1 + t)) / 2
    for i, (a, b) in enumerate(((1, 2), (2, 0), (0, 1))): q[..., i] = np.sqrt(np.maximum(0, 1 + 2 * m[..., i, i] - t)) / 2 * np.where(m[..., b, a] - m[..., a, b] < 0, -1, 1)
    return unit(q)
def look(f, up): f = unit(np.asarray(f, float)); x = unit(np.cross(up, f)); return quat(np.stack([x, np.cross(f, x), f], -1))
def between(d0, p0, d1, p1): return qmul(look(d1, p1), qinv(look(d0, p0)))
def slerp(a, b, k): b = np.where((a * b).sum(-1, keepdims=True) < 0, -b, b); return unit(a * (1 - k) + b * k)

def rest_arm(s):
    u, f = unit(REST["lowerarm" + s] - REST["upperarm" + s]), unit(REST["hand" + s] - REST["lowerarm" + s]); pu = unit(f - (f @ u) * u); pf = unit(-u + (u @ f) * f); along = unit(REST["middle_01" + s] - REST["hand" + s]); across = REST["index_01" + s] - REST["pinky_01" + s]; palm = unit(np.cross(along, across)) * (-1 if s == "_l" else 1); return u, pu, f, pf, along, palm

def calibration(c, stand=None):
    """K so that turn(soldier bone) = turn(recorded joint) * K."""
    J = {n: i for i, n in enumerate(JOINTS)}; up, fw = np.array([0.0, 1, 0]), np.array([0.0, 0, 1])
    if stand is None: P, G, face = c.ref, np.tile([0.0, 0, 0, 1], (len(JOINTS), 1)), 0.0
    else: P, G = stand; a = P[J["r_thigh"]] - P[J["l_thigh"]]; a = a + P[J["r_arm"]] - P[J["l_arm"]]; f = np.cross(a, up); face = np.degrees(np.arctan2(f[0], f[2]))
    turn = yaw(face); F = qrot(turn, fw); C = {}
    for n in SOLDIER[:6] + ["clavicle_l", "clavicle_r"]: C[n] = turn
    for s, k, side in (("_l", "l_", -1), ("_r", "r_", 1)):
        out = qrot(turn, np.array([side, 0.0, 0])); u, pu, f, pf, along, palm = rest_arm(s); a, b = unit(P[J[k + "fore"]] - P[J[k + "arm"]]), unit(P[J[k + "hand"]] - P[J[k + "fore"]]); h = unit(P[J[k + "tip"]] - P[J[k + "hand"]]) if np.linalg.norm(P[J[k + "tip"]] - P[J[k + "hand"]]) > 0.01 else b
        bend = b - (b @ a) * a; flex = unit(bend) if np.linalg.norm(bend) > 0.12 and bend @ F > 0 else F; C["upperarm" + s] = between(u, pu, a, flex); C["lowerarm" + s] = between(f, pf, b, unit(flex - (flex @ b) * b) if np.linalg.norm(bend) <= 0.12 else unit(-a + (a @ b) * b)); C["hand" + s] = between(along, palm, h, -up if stand is None else -out)
        t0, c0 = unit(REST["calf" + s] - REST["thigh" + s]), unit(REST["foot" + s] - REST["calf" + s]); t1, c1 = unit(P[J[k + "calf"]] - P[J[k + "thigh"]]), unit(P[J[k + "foot"]] - P[J[k + "calf"]]); C["thigh" + s] = between(t0, fw, t1, F); C["calf" + s] = between(c0, fw, c1, F)
        if stand is None: C["foot" + s] = C["ball" + s] = between(-up, fw, c1, F)
        else: d = P[J[k + "toe"]] - P[J[k + "foot"]]; r = REST["ball" + s] - REST["foot" + s]; C["foot" + s] = C["ball" + s] = yaw(np.degrees(np.arctan2(d[0], d[2]) - np.arctan2(r[0], r[2])))
    return np.stack([qmul(qinv(G[J[FROM[i]]]), C[n]) for i, n in enumerate(SOLDIER)])

def chain(turn, hips):
    """Places of all bones from their turns and the place of the pelvis."""
    p = np.zeros(turn.shape[:-1] + (3,)); p[..., 0, :] = hips
    for i in range(1, len(SOLDIER)): p[..., i, :] = p[..., PARENT[i], :] + qrot(turn[..., PARENT[i], :], AT[i] - AT[PARENT[i]])
    return p

def two_bones(start, goal, pole, l1, l2):
    to = goal - start; d = np.clip(np.linalg.norm(to, axis=-1, keepdims=True), abs(l1 - l2) + 0.01, (l1 + l2) * 0.9995); dir = unit(to); cos = np.clip((l1 * l1 + d * d - l2 * l2) / (2 * l1 * d), -1, 1); side = unit(pole - (pole * dir).sum(-1, keepdims=True) * dir); return start + dir * cos * l1 + side * np.sqrt(1 - cos * cos) * l1, start + dir * d, side

class Fit:
    """One recording on our soldier: turn[frame, bone, 4], hips[frame, 3], down[frame, 2] in the world, 60 per second."""
    def __init__(s, c, K, sit=False):
        n = len(c); q = qmul(c.turn[:, [JOINTS.index(j) for j in FROM]], K[None]); q = unit(np.where((q * np.roll(q, 1, 0)).sum(-1, keepdims=True) < 0, -q, q))
        for f in range(1, n): m = (q[f] * q[f - 1]).sum(-1) < 0; q[f, m] *= -1
        q = unit(smooth(q, 0.8)); J = c.j; k = sum(LEG) / (np.linalg.norm(c.ref[JOINTS.index("l_thigh")] - c.ref[JOINTS.index("l_calf")]) + np.linalg.norm(c.ref[JOINTS.index("l_calf")] - c.ref[JOINTS.index("l_foot")])) if c.kind != "ACCAD" else sum(LEG) / np.median(np.linalg.norm(J("l_thigh") - J("l_calf"), axis=1) + np.linalg.norm(J("l_calf") - J("l_foot"), axis=1)); s.scale = k; s.name = c.name; down = c.contacts(0.6, 0.06); g = c.floor()
        P = c.pos.copy(); P[..., 1] -= g; P *= k; at = lambda name: P[:, JOINTS.index(name)]
        # The recorded ankle sits a little higher or lower in the shoe than ours.
        low = []
        for i, side in enumerate("lr"):
            a = at(side + "_foot")[:, 1]; flat = down[:, i] & (a < np.percentile(a, 30)); low.append(np.median(a[flat]) if flat.sum() > 5 else np.percentile(a, 8))
        lift = ANKLE - min(low); mid = 0.5 * (at("l_thigh") + at("r_thigh")); hips = mid + qrot(q[:, 0], AT[0] - 0.5 * (AT[B["thigh_l"]] + AT[B["thigh_r"]])); hips[:, 1] += lift
        for i, side in enumerate("lr"):
            t, cf, ft, bl = (B[x + "_" + side] for x in ("thigh", "calf", "foot", "ball")); up = qrot(q[:, ft], np.array([0.0, 1, 0])); fwd = qrot(q[:, ft], np.array([0.0, 0, 1])); a = at(side + "_foot"); toe = at(side + "_toe"); flat = down[:, i] & (a[:, 1] < low[i] + 0.015) & (toe[:, 1] < np.percentile(toe[:, 1], 40))
            if flat.sum() > 5:  # standing flat means flat
                local = qrot(qinv(yaw(np.degrees(np.arctan2(fwd[flat, 0], fwd[flat, 2])))), up[flat]); m = np.median(local, 0); fix = between(unit(m), np.array([0.0, 0, 1]), np.array([0.0, 1, 0]), np.array([0.0, 0, 1])); heading = yaw(np.degrees(np.arctan2(fwd[:, 0], fwd[:, 2]))); q[:, ft] = qmul(qmul(qmul(heading, fix), qinv(heading)), q[:, ft]); q[:, bl] = qmul(qmul(qmul(heading, fix), qinv(heading)), q[:, bl])
            hip = hips + qrot(q[:, 0], AT[t] - AT[0]); goal = hip + (a - at(side + "_thigh")) ; goal[:, 1] = a[:, 1] + ANKLE - low[i]; knee = at(side + "_calf") - 0.5 * (at(side + "_thigh") + a); face = qrot(q[:, 0], np.array([0.0, 0, 1])); bent = np.linalg.norm(knee, axis=1, keepdims=True); pole = unit(unit(knee) * np.clip(bent / 0.08, 0, 1) + face * (1 - np.clip(bent / 0.08, 0, 1)) + 1e-6); mid_, end, sd = two_bones(hip, goal, pole, *LEG); q[:, t] = between(np.broadcast_to(AT[cf] - AT[t], hip.shape), np.broadcast_to([0.0, 0, 1], hip.shape), mid_ - hip, sd); q[:, cf] = between(np.broadcast_to(AT[ft] - AT[cf], hip.shape), np.broadcast_to([0.0, 0, 1], hip.shape), end - mid_, sd)
            # The toes lie flat while they carry the body and follow the foot otherwise.
            f2 = qrot(q[:, ft], np.array([0.0, 0, 1])); flatq = yaw(np.degrees(np.arctan2(f2[:, 0], f2[:, 2]))); w = smooth(down[:, i].astype(float)[:, None], 1.5); q[:, bl] = slerp(q[:, ft], flatq, w * np.clip((0.45 - np.abs(f2[:, 1:2])) * 0 + 1, 0, 1))
        s.turn, s.hips, s.down, s.hz = unit(q), hips, down, c.hz
    def places(s): return chain(s.turn, s.hips)

def subject(c, raw, cache={}):
    """ACCAD bones have their own axes, so its two people are measured while they simply stand."""
    if c.kind != "ACCAD": return calibration(c)
    k = c.name.split("_")[0]
    if k not in cache: r = Clip(next(Path(raw).glob(f"**/{k}_A1_Stand.bvh"))); h = r.j("hips"); v = np.linalg.norm(np.gradient(h, axis=0), axis=1) + 0.02 * np.linalg.norm(np.gradient(r.j("l_hand"), axis=0), axis=1); v = smooth(v[:, None], 20)[:, 0]; f = int(np.argmin(v[30:-30])) + 30; cache[k] = (r.pos[f], r.turn[f])
    return calibration(c, cache[k])

# Our soldier as a stick figure, in the same drawing as the recorded person.
def as_person(p):
    out = np.zeros(p.shape[:-2] + (len(JOINTS), 3)); T = dict(hips="pelvis", spine="spine_01", spine2="spine_02", chest="spine_03", neck="neck_01", head="head", l_clav="clavicle_l", l_arm="upperarm_l", l_fore="lowerarm_l", l_hand="hand_l", r_clav="clavicle_r", r_arm="upperarm_r", r_fore="lowerarm_r", r_hand="hand_r", l_thigh="thigh_l", l_calf="calf_l", l_foot="foot_l", l_toe="ball_l", r_thigh="thigh_r", r_calf="calf_r", r_foot="foot_r", r_toe="ball_r")
    for a, b in T.items(): out[..., JOINTS.index(a), :] = p[..., B[b], :]
    return out
def draw_ready(f, frames):
    p = f.places()[frames]; q = f.turn[frames]; o = as_person(p); o[..., JOINTS.index("headtop"), :] = p[..., B["head"], :] + qrot(q[..., B["head"], :], np.array([0.0, 0.16, 0.03]))
    for s, k in (("_l", "l_"), ("_r", "r_")): o[..., JOINTS.index(k + "tip"), :] = p[..., B["hand" + s], :] + qrot(q[..., B["hand" + s], :], (REST["middle_01" + s] - REST["hand" + s]) * 1.6); o[..., JOINTS.index(k + "toetip"), :] = p[..., B["ball" + s], :] + qrot(q[..., B["ball" + s], :], np.array([0.0, 0, 0.07]))
    return o
