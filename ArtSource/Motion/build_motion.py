"""Packs the chosen recordings, fitted to our soldier, into one file for the game.

    <blender python> -I ArtSource/Motion/build_motion.py ArtSource/Motion/raw Brassfall/Assets/Brassfall/Resources/Motion.bytes [check.png]
"""
import struct, sys; from pathlib import Path; sys.path.insert(0, str(Path(__file__).parent))
from concurrent.futures import ProcessPoolExecutor
from fit import *

STAND, CROUCH, PRONE, AIR, FALL, HIT, THROW, SLIDE, RELOAD, STRIKE, READY = range(11); LOOP, NOFLIP, ONLYFLIP, FIRST = 1, 2, 4, 8; OUT_HZ = 30
LIST = []
def add(tag, names, a=None, b=None, flags=0, marks=(0, 0), loop=None, pace=1.0, called=None):
    for n in names.split(): LIST.append(dict(name=n, called=called or n, tag=tag, a=a, b=b, flags=flags, marks=marks, loop=loop, pace=pace))

# Moving with a rifle: the heart of it. Seconds into the recording; None = the valid part given by the publisher.
add(STAND, "Swat_TR1", flags=NOFLIP); add(STAND, "Swat_FW Swat_BW Swat_FR Swat_BR Swat_SW Swat_SR", None, 48, NOFLIP); add(STAND, "Swat_ID", None, 12, NOFLIP, loop=(6, 11))
# Steady running at every speed, as endless cycles.
add(STAND, "Male1_C03_Run 127_08 127_07 78_12 16_45 16_46 128_03 Male2_C3_Run 35_22 35_17 09_01 16_36", flags=LOOP, loop=(0.45, 1.0)); add(STAND, "Male1_C07_RunBack Male2_C7_RunBackwards", flags=LOOP, loop=(0.45, 1.6))
# Starting, stopping, turning and dodging without a gun. The gun is added in the game.
add(STAND, "Male1_C01_StandToRun Male1_C02_RunToStand Male1_C05_WalkToRun Male1_C06_StandToRunBack Male1_C08_RunBackToStand Male1_C09_RunBackTurnRunForward Male1_C10_RunBackStopRunForward Male1_C11_RunTurnLeft90 Male1_C12_RunTurnLeft45 Male1_C13_RunTurnLeft135 Male1_C14_RunTurnRight90 Male1_C15_RunTurnRight45 Male1_C16_RunTurnRight135 Male1_C17_RunTurnAround Male1_C18_RunTurnChangeDirection Male1_C24_QuickSideStepLeft Male1_C25_QuickSideStepRight")
add(STAND, "Male2_C1_StandToRun Male2_C2_RunToStand Male2_C5_WalkToRun Male2_C6_StandToRunBackwards Male2_C8_RunBackwardsToStand Male2_C9_RunBackwardsTurnRunForward Male2_C10_RunBackwardsStopRunForward Male2_C11_RunTurnLeft90 Male2_C12_RunTurnLeft45 Male2_C13_RunTurnLeft135 Male2_C14_RunTurnRight90 Male2_C15_RunTurnRight45 Male2_C16_RunTurnRight135 Male2_C16_RunTurnAround Male2_C17_RunChangeDirection Male2_C24_QuickSidestepLeft Male2_C25_QuickSidestepRight")
add(STAND, "127_03 127_04 127_09 127_11 127_13 127_15 127_16 127_17 104_53 104_54 104_56 104_57 78_29 78_30 16_55 16_56 16_57 16_08"); add(STAND, "Rushed_FR Rushed_SR", None, 30); add(STAND, "Rushed_TR1", None, 45)
add(STAND, "Male2_E4_QuickAdvance Male2_E6_QuickRetreat Male2_E1_TurnAroundRight Male2_E2_TurnAroundLeft", flags=ONLYFLIP)
# A clip belongs to the stance it ends in. He kneels on the left knee; mirrored it is the right one, as a right-handed rifleman does.
add(STAND, "Male2_C27_CrouchToRun Male2_B25_CrouchToWalk Male2_D13_CrouchToReady", flags=ONLYFLIP)
add(CROUCH, "136_09 136_10 136_11 136_12"); add(CROUCH, "136_09 136_10 136_11 136_12", loop=(1.0, 2.0)); add(CROUCH, "Male2_B24_WalkToCrouch Male2_C26_RunToCrouch Male2_D14_ReadyToCrouch Male2_A10_LieToCrouch", flags=ONLYFLIP); add(CROUCH, "Male2_B24_WalkToCrouch", 3.4, 1.05, ONLYFLIP, loop=(0.5, 0.9))
add(PRONE, "Male1_A11_CrawlForward Male1_A12_CrawlBackward Male2_A11_Crawl Male2_A12_CrawlBackwards"); add(PRONE, "Male2_A8_CrouchToLie", 1.2, 3.4, ONLYFLIP); add(PRONE, "Male1_A9_LieDown", 0.2, 1.6, loop=(0.8, 1.4))
# One-off moves, started by the game. Marks: take-off and landing, start and end of the fall, moment of release.
add(AIR, "Male2_C19_RunToJumpToWalk", marks=(0.5, 1.13)); add(AIR, "127_21", marks=(0.67, 1.07)); add(AIR, "16_01", marks=(1.07, 1.47)); add(FALL, "90_18", 0.4, 2.9, marks=(0.15, 1.05)); add(THROW, "111_33", 5.9, 1.6, marks=(0.83, 0)); add(THROW, "113_24", 1.9, 1.6, marks=(1.03, 0)); add(SLIDE, "131_05", 5.2, 1.0, marks=(0.12, 0.55))

# The four recordings the player of this game brought along (see from_fbx.py). They come first wherever they fit. Pace: how much faster than recorded they
# are meant to be played, so that a jog also serves for a run. Marks of the death: the bullet meets the body, the body lies.
add(STAND, "Given_Running", flags=LOOP | FIRST, loop=(0, 0)); add(STAND, "Given_Running", flags=LOOP | FIRST, loop=(0, 0), pace=1.35); add(STAND, "Given_Running", flags=LOOP | FIRST, loop=(0, 0), pace=1.7)
# He steps to the left with the right shoulder back, as a right-handed rifleman stands. Played backwards it is a step to the right.
add(STAND, "Given_Strafe Given_Strafe_Back", flags=LOOP | FIRST | NOFLIP, loop=(0, 0)); add(STAND, "Given_Strafe Given_Strafe_Back", flags=LOOP | FIRST | NOFLIP, loop=(0, 0), pace=1.25)
add(FALL, "Given_Dying", marks=(0.12, 2.45)); add(RELOAD, "Given_Reloading", flags=NOFLIP, marks=(0.05, 2.65))
# Strokes with a blade, a claw or both fists. Mark: the moment at which the hand is fastest, a blink before it meets something.
def stroke(called, name, peak, before=0.55, after=0.75): add(STRIKE, name, peak - before, before + after, marks=(before + 0.03, 0), called=called)
stroke("Slash1", "86_04", 43.15); stroke("Slash2", "86_05", 55.70); stroke("Slash3", "86_05", 58.05); stroke("Stab", "86_04", 72.17); stroke("Claw", "86_04", 45.45); stroke("Rip", "56_04", 16.40)
stroke("Slam1", "79_01", 1.03, 0.70, 0.8); stroke("Slam2", "79_01", 2.85, 0.75, 0.9); stroke("Burst", "56_04", 51.22, 0.65, 0.8); stroke("Howl", "86_05", 22.63, 0.6, 0.9)
# How the arms are held between strokes, as endless cycles: a fighter with raised hands, and five ways in which people played the walking dead.
def ready(called, name, a, length, loop): add(READY, name, a, length, LOOP, loop=loop, called=called)
ready("Guard", "143_23", 11.95, 1.6, (0.5, 1.3)); ready("Runner", "Zombie_FR", 6, 20, (0.8, 2.6)); ready("Brute", "120_22", 5.9, 3.0, (0.9, 2.4)); ready("Spitter", "104_41", 6.4, 4.6, (0.9, 2.6)); ready("Burster", "120_22", 2.4, 3.6, (0.9, 2.6)); ready("Howler", "WildArms_FR", 6, 40, (0.6, 2.4))
GIVEN = Path(__file__).parent / "given"

def cuts(raw):
    rows = [l.strip().split(",") for l in open(raw / "100STYLE/Frame_Cuts.csv")]; return {r[0] + "_" + rows[0][i][:-6]: (int(r[i]) / 60, int(r[i + 1]) / 60) for r in rows[1:] for i in range(1, len(rows[0]), 2) if r[i] != "N/A"}
def path_smooth(x, sigma):
    """Like smooth, but a body in motion keeps its speed at both ends."""
    r = min(int(sigma * 3 + 0.5), len(x) - 1); a, b = 2 * x[:1] - x[r:0:-1], 2 * x[-1:] - x[-2:-r - 2:-1]; k = np.exp(-0.5 * (np.arange(-r, r + 1) / sigma) ** 2); k /= k.sum(); p = np.concatenate([a, x, b]); f = p.reshape(len(p), -1); return np.stack([np.convolve(f[:, i], k, "valid") for i in range(f.shape[1])], 1).reshape(x.shape)

def tidy(d, least):
    """Closes gaps and drops blips shorter than this many frames."""
    d = d.copy()
    for want in (False, True):
        i = 0
        while i < len(d):
            j = i
            while j < len(d) and d[j] == d[i]: j += 1
            if d[i] == want and j - i < least and i > 0 and j < len(d): d[i:j] = not want
            i = j
    return d
def planted(p, hz, speed):
    """A foot carries the body while its ball hardly moves and is low. The faster the run, the shorter and rougher the contact."""
    out = []
    for k in ("ball_l", "ball_r"):
        b = p[:, B[k]]; v = np.linalg.norm(np.gradient(path_smooth(b, 0.7), axis=0), axis=1) * hz; low = np.percentile(b[:, 1], 4); out.append(tidy((v < np.maximum(0.45, 0.24 * speed)) & (b[:, 1] < low + 0.055 + 0.006 * speed), 3))
    return np.stack(out, 1)

def facing(c):
    f = c.forward(); y = np.unwrap(np.arctan2(f[:, 0], f[:, 2])); return y
def find_loop(p, v, lo, hi, hz):
    n = len(p); best = (9e9, 0, 0); lo, hi = int(lo * hz), int(hi * hz)
    for L in range(lo, min(hi, n - 6) + 1):
        d = ((p[L:] - p[:-L]) ** 2).sum(-1).mean(1) + 0.012 * ((v[L:] - v[:-L]) ** 2).sum(-1).mean(1); i = int(np.argmin(d)); e = np.sqrt(d[i]) - 0.004 * L / hz
        if e < best[0]: best = (e, i, i + L)
    return best

def one(job):
    raw, e, cut = job; c = Clip(GIVEN / (e["name"] + ".npz") if e["name"].startswith("Given_") else next(Path(raw).glob("**/" + e["name"] + ".bvh"))); f = Fit(c, subject(c, raw)); hz = c.hz; a, b = cut.get(e["name"], (0, len(c) / hz))
    if e["a"] is not None: a = a + e["a"]
    if e["b"] is not None: b = min(b, a + e["b"])
    y = facing(c); hips = f.hips; p = f.places(); note = ""
    if e["loop"]:
        i0, i1 = int(a * hz), min(int(b * hz), len(c)); yy = np.degrees(np.median(y[i0:i1])); rel = qrot(yaw(-yy), p[i0:i1] - np.stack([hips[i0:i1, 0], 0 * hips[i0:i1, 0], hips[i0:i1, 2]], 1)[:, None]); vel = np.gradient(rel, axis=0) * hz; err, i, j = (0, c.round, 2 * c.round) if c.kind == "MIXAMO" else find_loop(rel, vel, *e["loop"], hz); i, j = i + i0, j + i0; n = j - i; note = f"loop {n/hz:.2f}s seam {err + 0.004 * n / hz:.3f} m"
        t = np.arange(n + 1) / n; turnby = np.degrees(y[j] - y[i]); q = f.turn[i:j + 1].copy(); h = hips[i:j + 1].copy(); fix = yaw(-turnby * t); h0 = h[0].copy(); q = qmul(fix[:, None], q); step = np.gradient(h, axis=0); h = h0 + np.concatenate([np.zeros((1, 3)), np.cumsum(qrot(fix[:-1], np.diff(h, axis=0)), 0)])
        # Share the small difference between the first and the last frame over the whole cycle.
        gap = qmul(q[0], qinv(q[-1])); gap = np.where(gap[..., 3:] < 0, -gap, gap); w = t[:, None, None]; q = unit(qmul(unit(np.concatenate([gap[None, :, :3] * w, 1 - w + gap[None, :, 3:] * w], -1)), q)); move = h[-1] - h[0]; h[:, 1] -= move[1] * t; move[1] = 0
        face = np.degrees(np.median(y[i:j + 1] - np.radians(turnby) * t)); m = max(2, round(n / hz * OUT_HZ)); at = np.arange(m) * n / m; k = np.minimum(np.floor(at).astype(int), n - 1); u = (at - k)[:, None]; Q = slerp(q[k], q[k + 1], u[..., None]); Hp = h[k] * (1 - u) + h[k + 1] * u; mean = (h[:-1] - move * t[:-1, None]).mean(0); root = mean + move * (at / n)[:, None]; root[:, 1] = 0; Y = np.full(m, face); speed = np.full(m, np.linalg.norm(move) / (n / hz)); pw = chain(np.concatenate([q[:-1]] * 3), np.concatenate([h[:-1] - move, h[:-1], h[:-1] + move])); down = planted(pw, hz, speed[0])[n:2 * n][np.minimum(np.round(at).astype(int), n - 1)]; seconds = m / OUT_HZ
    else:
        root = path_smooth(hips, 0.2 * hz); Yr = np.degrees(path_smooth(y[:, None], 0.2 * hz)[:, 0]); speed = np.linalg.norm(np.gradient(root[:, [0, 2]], axis=0), axis=1) * hz; d = planted(p, hz, speed); at = np.arange(a * hz, min(b * hz, len(c) - 1.001), hz / OUT_HZ); k = np.floor(at).astype(int); u = (at - k)[:, None]; mix = lambda x: x[k] * (1 - u) + x[k + 1] * u
        Q = slerp(f.turn[k], f.turn[k + 1], u[..., None]); Hp, root, Y = mix(hips), mix(root), mix(Yr[:, None])[:, 0]; root[:, 1] = 0; down = d[np.round(at).astype(int)]; speed = speed[k]; m = len(at); seconds = m / OUT_HZ
    inv = yaw(-Y); rq = unit(qmul(inv[:, None], Q)); rq = np.where(rq[..., 3:] < 0, -rq, rq); rh = qrot(inv, Hp - root); pl = chain(rq, rh); balls = np.stack([pl[:, B["ball_l"]], pl[:, B["ball_r"]]], 1)
    world = root[:, None] + qrot(yaw(Y)[:, None], balls); v = np.linalg.norm(np.gradient(world, axis=0), axis=-1) * OUT_HZ if m > 2 else np.zeros((m, 2)); slide = np.median(v[down]) if down.any() else 0
    info = f"{e['name']:36s} {seconds:5.1f}s speed {np.percentile(speed, 10):4.1f}/{np.median(speed):4.1f}/{np.percentile(speed, 95):4.1f} hip {np.percentile(rh[:, 1], 5):4.2f}/{np.percentile(rh[:, 1], 95):4.2f} down {down[:, 0].mean():.2f} {down[:, 1].mean():.2f} slide {slide:4.2f} low {balls[..., 1].min():5.2f} {note}"
    return dict(e, root=root, yaw=Y, turn=rq, hips=rh, balls=balls, down=down, info=info)

def short(x): return np.clip(np.round(x), -32767, 32767).astype("<i2").tobytes()
def pack(clips, path):
    n = sum(len(c["yaw"]) for c in clips); o = [b"BFMO", struct.pack("<iiii", 4, len(SOLDIER), len(clips), n)]; s = 0
    for c in clips: k = len(c["yaw"]); fl = (c["flags"] & 14) | (1 if c["flags"] & LOOP or c["loop"] else 0); o.append(struct.pack("<32siiiifff", c["called"].encode()[:31], s, k, c["tag"], fl, *map(float, c["marks"]), float(c["pace"]))); s += k
    J = lambda k: np.concatenate([c[k] for c in clips]); r = np.concatenate([c["root"][:, [0, 2]] - c["root"][:1, [0, 2]] for c in clips]); o += [r.astype("<f4").tobytes(), J("yaw").astype("<f4").tobytes(), short(J("hips") * 10000), short(J("balls") * 10000), (J("down")[:, 0] + 2 * J("down")[:, 1]).astype(np.uint8).tobytes(), short(J("turn") * 32767)]; data = b"".join(o); Path(path).write_bytes(data); return n, len(data)

def reload_hands(path):
    """What both hands do around the gun during the recorded reload, 60 times a second, for a gun held in the right hand. All of it as numbers per moment:
    turn of the gun (4) and its place from the head (3), seen by somebody who aims straight ahead; left wrist (3) and left hand (4) seen from the gun;
    way from the left wrist to the elbow (3), seen from the gun; right elbow (3), seen from the middle of the arm by somebody who aims straight ahead; bend of the left fingers in degrees, three joints each for thumb to little finger (15)."""
    c = Clip(GIVEN / "Given_Reloading.npz"); f = Fit(c, calibration(c)); q, p = f.turn, f.places(); hold_r, hold_l = np.array([0.016, -0.062, -0.128]), np.array([-0.045, -0.060, 0.195]); up = np.array([0.0, 1, 0]); fw = np.array([0.0, 0, 1])
    def hand(s): along, palm = rest_arm(s)[4:]; return qmul(q[:, B["hand" + s]], look(along, palm)), p[:, B["hand" + s]]
    lr, wr = hand("_r"); ll, wl = hand("_l"); start = between(hold_l - hold_r, up, unit(wl[0] - wr[0]), up); g = qmul(lr, qmul(qinv(lr[0]), start)); at = wr - qrot(g, hold_r); d = qrot(g[0], fw); face = yaw(-np.degrees(np.arctan2(d[0], d[2]))); gi = qinv(g)
    bend = lambda s: qrot(face, p[:, B["lowerarm" + s]] - 0.5 * (p[:, B["upperarm" + s]] + p[:, B["hand" + s]])); N = c.names; fingers = []; H = N.index("LeftHand"); palm = np.array([0.0, -1, 0])
    for name in ("Thumb", "Index", "Middle", "Ring", "Pinky"):
        for k in (1, 2, 3):
            j = N.index(f"LeftHand{name}{k}"); before = H if k == 1 else j - 1; r = qmul(qinv(c.allturn[:, before]), c.allturn[:, j]); r = np.where(r[:, 3:] < 0, -r, r); hinge = unit(np.cross(unit(c.allref[N.index(f"LeftHand{name}{k + 1}")] - c.allref[j]), palm)); fingers.append(np.degrees(2 * np.arctan2(r[:, :3] @ hinge, r[:, 3])))
    when = np.minimum(np.arange(len(q)) * float(np.load(GIVEN / "Given_Reloading.npz")["hz"]) / c.hz, len(fingers[0]) - 1); fingers = np.stack([np.interp(when, np.arange(len(x)), x) for x in fingers], 1)
    out = np.concatenate([qmul(face, g), qrot(face, at - p[:, B["head"]]), qrot(gi, wl - at), qmul(gi, ll), qrot(gi, unit(p[:, B["lowerarm_l"]] - wl)), bend("_r"), fingers], 1).astype("<f4"); Path(path).write_bytes(b"BFRL" + struct.pack("<iiff", len(out), out.shape[1], c.hz, np.degrees(2 * np.arctan2(face[1], face[3]))) + out.tobytes()); return out

if __name__ == "__main__":
    raw = Path(sys.argv[1]).resolve(); cut = cuts(raw); only = sys.argv[4].split(",") if len(sys.argv) > 4 else None; jobs = [(str(raw), e, cut) for e in LIST if not only or e["name"] in only]
    with ProcessPoolExecutor(8) as ex: clips = list(ex.map(one, jobs))
    for c in clips: print(c["info"])
    if not only: h = reload_hands(Path(sys.argv[2]).with_name("Reload.bytes")); print("reload hands", h.shape, "fingers at start", h[0, -15:].round(), "at the hip", h[72, -15:].round())
    print("clips", len(clips), "frames, bytes", pack(clips, sys.argv[2]), "standing seconds", sum(len(c["yaw"]) for c in clips if c["tag"] == STAND) / OUT_HZ)
