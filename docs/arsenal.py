"""The numbers of the 42 guns of the wider arsenal, in one table.
arsenal.py          duels inside every class, each gun against each other, with the damage, spread and drag rules of the game (Ballistics.cs, WeaponSim.cs)
arsenal.py tune     first looks for fair numbers and keeps them in arsenal-tuned.json
arsenal.py write    also writes Sim/Arsenal.cs and Characters/Armory.cs"""
import numpy as np, json, glob, os, sys
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); CODE = ROOT + '/Brassfall/Assets/Brassfall/Code/'
P, S, G, R, N, M = 'Pistol', 'Smg', 'Shotgun', 'Rifle', 'Sniper', 'MachineGun'
COL = 'cls price mode dmg head rpm mag res vel drag pen pierce hip aim shot max rp re up side range move swap ads zoom'.split()
A, SE, B, PU, BO = 'Auto', 'Semi', 'Burst', 'Pump', 'Bolt'
# The six guns that were there first. Their numbers stay in WeaponCatalog.cs.
OLD = {
 'tallis_t4':      (P, 0, SE, 29, 3.1, 420, 16, 48, 370, .0022, 7, .50, 1.3, .35, .55, 2.6, 1.6, 2.0, 1.07, .15, 12, 1, .4, .15, 1.25),
 'tallis_hornet':  (S, 1450, A, 23, 2.6, 880, 30, 120, 400, .0021, 7, .52, 1.9, .55, .14, 2.2, 1.9, 2.4, .42, .23, 10, .98, .6, .18, 1.25),
 'varrow_p12':     (G, 1300, PU, 12, 1.5, 70, 7, 28, 400, .004, 5, .35, 2.4, 1.7, 0, 3, .55, .55, 3.3, .45, 6, .96, .6, .22, 1.1),
 'corvane_ar1':    (R, 2900, A, 33, 3.2, 690, 30, 90, 860, .0008, 20, .72, 2.3, .09, .18, 2.6, 2.1, 2.7, .55, .23, 22, .94, .6, .22, 1.35),
 'ostrand_horizon':(N, 4600, BO, 112, 2.5, 42, 5, 25, 920, .0005, 34, .95, 5.5, .02, .4, 3, 3.0, 3.6, 3.6, .3, 38, .86, .9, .34, 4),
 'varrow_anvil':   (M, 4900, A, 31, 2.6, 720, 100, 200, 830, .0008, 22, .74, 3.2, .30, .12, 2.6, 5.2, 6.0, .62, .19, 20, .82, 1.1, .38, 1.3)}
NEW = {
 'tallis_wren':    (P, 200, SE, 26, 3.0, 450, 13, 52, 340, .0024, 6, .46, 1.0, .40, .42, 2.2, 1.4, 1.8, .82, .12, 10, 1.03, .3, .12, 1.2),
 'varrow_v9':      (P, 300, SE, 28, 3.1, 430, 17, 51, 380, .0021, 7, .52, 1.3, .32, .50, 2.5, 1.6, 2.0, 1.0, .20, 13, 1, .4, .15, 1.25),
 'varrow_mule':    (P, 550, SE, 33, 3.0, 380, 20, 60, 390, .0021, 8, .54, 1.6, .38, .62, 2.9, 1.9, 2.4, 1.35, .25, 13, .98, .5, .18, 1.25),
 'ostrand_lark':   (P, 250, SE, 27, 3.6, 440, 10, 50, 420, .0019, 6, .48, 1.2, .14, .38, 2.0, 1.7, 2.1, .60, .08, 18, 1.01, .4, .17, 1.45),
 'ostrand_45':     (P, 400, SE, 38, 2.7, 340, 8, 40, 270, .0026, 8, .46, 1.4, .34, .65, 2.8, 1.5, 1.9, 1.55, .22, 11, 1, .4, .16, 1.25),
 'corvane_c2':     (P, 500, SE, 30, 3.1, 400, 15, 45, 375, .0021, 8, .56, 1.2, .24, .52, 2.4, 1.7, 2.1, 1.05, .12, 15, 1, .4, .17, 1.3),
 'corvane_burst':  (P, 600, B, 26, 2.7, 450, 18, 54, 370, .0022, 7, .50, 1.7, .45, .42, 2.6, 1.8, 2.3, .80, .30, 9, .99, .45, .16, 1.2),
 'merrow_six':     (P, 700, SE, 48, 2.8, 300, 7, 35, 430, .0018, 12, .70, 1.8, .20, .95, 3.2, 2.6, 2.9, 2.9, .35, 17, .97, .5, .2, 1.35),
 'merrow_bulldog': (P, 350, SE, 42, 2.4, 320, 7, 35, 300, .0026, 9, .52, 1.5, .50, .80, 3.2, 2.2, 2.5, 2.3, .50, 8, 1.03, .3, .13, 1.15),
 'tallis_needle':  (S, 1250, A, 21, 2.6, 1000, 25, 125, 410, .0021, 6, .54, 1.7, .60, .13, 2.2, 1.7, 2.1, .34, .20, 8, 1.01, .5, .15, 1.2),
 'corvane_shrike': (S, 1700, A, 24, 2.7, 850, 32, 128, 420, .0020, 8, .56, 1.8, .40, .13, 2.1, 2.0, 2.5, .40, .15, 13, .98, .6, .18, 1.3),
 'corvane_c7':     (S, 1800, A, 25, 2.6, 780, 30, 120, 310, .0020, 8, .54, 1.8, .34, .11, 1.9, 2.1, 2.6, .32, .10, 13, .97, .6, .2, 1.3),
 'varrow_rattle':  (S, 1100, A, 23, 2.4, 900, 40, 160, 380, .0022, 7, .46, 2.3, .75, .16, 2.8, 2.3, 2.9, .50, .34, 8, .97, .6, .19, 1.2),
 'varrow_docker':  (S, 1000, A, 27, 2.4, 750, 32, 128, 340, .0023, 8, .46, 2.0, .60, .15, 2.4, 2.1, 2.7, .46, .16, 9, .98, .6, .19, 1.2),
 'ostrand_swift':  (S, 1900, A, 22, 2.8, 920, 40, 120, 450, .0019, 9, .62, 1.7, .42, .12, 2.0, 2.4, 3.0, .36, .16, 13, .97, .6, .19, 1.3),
 'merrow_typist':  (S, 1500, A, 26, 2.4, 800, 40, 120, 290, .0024, 9, .48, 2.2, .58, .12, 2.3, 2.6, 3.2, .48, .20, 10, .94, .7, .22, 1.2),
 'varrow_twin':    (G, 1500, PU, 14, 1.5, 65, 10, 30, 400, .004, 5, .36, 2.8, 2.0, 0, 3, .60, .60, 3.9, .7, 5, .93, .7, .24, 1.1),
 'corvane_gate':   (G, 2000, SE, 9.5, 1.5, 160, 7, 28, 410, .004, 5, .36, 2.7, 1.9, .10, 3, .60, .60, 2.5, .6, 6, .94, .7, .22, 1.15),
 'corvane_drum':   (G, 2600, A, 9, 1.4, 240, 10, 40, 390, .0042, 4, .32, 3.2, 2.4, .12, 3, 2.9, 3.5, 2.1, .8, 5, .90, .8, .26, 1.1),
 'merrow_lever':   (G, 1200, PU, 13, 1.6, 75, 6, 24, 420, .0038, 6, .38, 2.2, 1.5, 0, 3, .60, .60, 3.6, .4, 8, .97, .6, .21, 1.15),
 'tallis_stub':    (G, 1000, PU, 12, 1.4, 85, 5, 25, 370, .0044, 4, .32, 3.0, 2.3, 0, 3, .50, .50, 3.8, .7, 4, 1.02, .4, .16, 1.1),
 'corvane_ar3':    (R, 3300, A, 37, 3.0, 580, 20, 80, 830, .0008, 26, .78, 2.5, .10, .24, 2.8, 2.3, 2.9, .78, .24, 25, .92, .7, .25, 1.4),
 'corvane_compact':(R, 2500, A, 29, 3.0, 780, 30, 90, 760, .0011, 16, .66, 2.0, .16, .17, 2.6, 2.0, 2.5, .52, .26, 15, .97, .5, .18, 1.25),
 'varrow_r7':      (R, 2700, A, 35, 3.1, 610, 30, 90, 720, .0010, 22, .74, 2.6, .17, .23, 3.0, 2.3, 2.9, .72, .32, 20, .94, .6, .23, 1.3),
 'varrow_bastion': (R, 2800, A, 30, 3.1, 720, 30, 90, 850, .0009, 18, .70, 2.0, .12, .17, 2.5, 2.5, 3.1, .50, .22, 20, .95, .6, .22, 1.5),
 'varrow_hauler':  (R, 3100, A, 38, 2.9, 555, 20, 80, 800, .0008, 28, .80, 2.9, .14, .28, 3.2, 2.5, 3.1, .95, .30, 25, .90, .8, .27, 1.35),
 'ostrand_meridian':(R, 3200, A, 32, 3.3, 650, 30, 90, 900, .0007, 21, .75, 2.4, .06, .17, 2.4, 2.3, 2.9, .52, .14, 28, .92, .7, .25, 2.0),
 'ostrand_bull':   (R, 3000, A, 31, 3.1, 750, 30, 90, 870, .0008, 19, .71, 1.9, .13, .18, 2.6, 2.6, 3.2, .60, .24, 18, .95, .6, .21, 1.35),
 'ostrand_quarter':(R, 2300, A, 27, 2.9, 850, 30, 120, 690, .0013, 14, .62, 1.8, .22, .16, 2.6, 1.9, 2.4, .50, .28, 13, .99, .5, .17, 1.25),
 'tallis_scout':   (R, 2600, SE, 36, 3.4, 550, 20, 80, 880, .0007, 21, .75, 2.4, .05, .26, 2.4, 2.1, 2.6, .62, .10, 30, .95, .6, .23, 2.0),
 'tallis_fold':    (R, 2400, A, 30, 3.0, 700, 30, 90, 800, .0010, 17, .68, 2.2, .15, .17, 2.6, 2.0, 2.6, .50, .20, 18, .97, .5, .2, 1.3),
 'merrow_field':   (R, 2200, SE, 37, 3.0, 550, 20, 80, 740, .0011, 20, .70, 2.3, .11, .27, 2.6, 2.2, 2.7, .80, .16, 22, .95, .6, .22, 1.4),
 'merrow_longarm': (R, 2700, SE, 38, 3.2, 550, 20, 80, 850, .0007, 27, .80, 2.8, .06, .32, 3.0, 2.5, 3.0, 1.0, .18, 30, .91, .8, .27, 1.6),
 'ostrand_cold_bore':(N, 5400, BO, 120, 2.6, 40, 5, 20, 900, .0004, 42, .97, 6.5, .015, .4, 3, 3.6, 4.3, 4.6, .4, 44, .80, 1.1, .40, 5),
 'varrow_pike':    (N, 4200, SE, 62, 2.4, 200, 10, 40, 830, .0006, 28, .88, 4.8, .05, .60, 3.0, 2.8, 3.4, 2.1, .35, 32, .88, .9, .30, 3.2),
 'corvane_dm4':    (N, 3900, SE, 56, 2.5, 260, 15, 45, 860, .0006, 26, .92, 4.2, .05, .50, 3.0, 2.5, 3.1, 1.6, .22, 30, .90, .8, .28, 3),
 'merrow_bolt':    (N, 2800, BO, 110, 2.4, 50, 5, 30, 850, .0006, 30, .94, 4.6, .035, .4, 3, 2.9, 3.4, 3.4, .3, 34, .91, .8, .29, 3),
 'tallis_reach':   (N, 3600, BO, 110, 2.4, 46, 10, 30, 760, .0006, 26, .93, 4.8, .03, .4, 3, 2.8, 3.4, 2.7, .2, 33, .90, .8, .30, 3.4),
 'merrow_belt':    (M, 4300, A, 34, 2.5, 600, 100, 200, 820, .0008, 24, .76, 3.6, .34, .13, 2.8, 5.8, 6.6, .74, .20, 20, .80, 1.2, .40, 1.25),
 'corvane_surge':  (M, 5200, A, 28, 2.6, 800, 120, 240, 850, .0008, 20, .70, 3.0, .28, .10, 2.5, 5.0, 5.8, .54, .20, 20, .84, 1.1, .36, 1.35),
 'ostrand_weight': (M, 5500, A, 33, 2.7, 640, 100, 200, 860, .0007, 25, .80, 3.6, .22, .12, 2.5, 6.0, 6.8, .62, .14, 25, .78, 1.3, .42, 1.6),
 'tallis_perch':   (M, 3900, A, 29, 2.6, 700, 75, 225, 840, .0008, 19, .70, 2.7, .26, .13, 2.5, 3.9, 4.6, .56, .18, 19, .88, .9, .31, 1.35)}
RANGE = {P: (26, 48, 300, 450, 7, 20), S: (21, 27, 750, 1000, 25, 40), G: (9, 14, 65, 240, 5, 10), R: (27, 38, 550, 850, 20, 35), N: (55, 120, 40, 280, 5, 15), M: (28, 34, 600, 800, 75, 120)}
FAR = {P: (5, 10, 16, 24), S: (5, 9, 14, 22), G: (3, 5, 8, 12), R: (10, 18, 28, 42), N: (20, 30, 42, 60), M: (10, 18, 28, 40)}
SHELLS = {'varrow_p12', 'varrow_twin', 'corvane_gate', 'merrow_lever', 'tallis_stub'}
REST = 0.26   # seconds between two bursts
ALL = {k: dict(zip(COL, v)) for k, v in {**OLD, **NEW}.items()}

def pattern(id, g):
    if id in OLD: g = {**g}
    rng = np.random.default_rng(sum(map(ord, id)) * 7919); n = 3 if g['mode'] in (SE, B) else 2 if g['mode'] in (PU, BO) else 12; out = []; drift = rng.choice([-1, 1]); turn = rng.integers(4, 7)
    for i in range(n):
        if n < 12: out.append((g['side'] * drift * (1 if i % 2 == 0 else -1) * rng.uniform(.6, 1.1), g['up'] * rng.uniform(.93, 1.08)))
        else: rise = 1.55 if 1 <= i <= 4 else 1.25 if i == 0 else .75; w = 0.25 if i < 2 else 1.5 if (i // turn) % 2 == 0 else -1.7; out.append((g['side'] * drift * w * rng.uniform(.7, 1.2), g['up'] * rise * rng.uniform(.9, 1.1)))
    return [(round(float(a), 2), round(float(b), 2)) for a, b in out]

def kill_times(id, dist, n, rng):
    """Seconds until a man with full armour is down. The shooter aims at the chest, holds most of the recoil and wavers like a trained player."""
    g = ALL[id]; cls = g['cls']; semi = g['mode'] == SE; pel = 9 if cls == G else 1; pat = np.array(pattern(id, g)); T = 9.0; ch = np.full(n, 100.); ar = np.full(n, 100.); out = np.full(n, T); react = rng.normal(0, .13, n)
    ready = 0.24 + g['ads'] * (0.35 if cls == G else 0.8); scoped = g['zoom'] >= 2.9; waver = np.radians(0.62 if not scoped else 0.38) / max(1, (g['zoom'] / 1.25) ** .45); walk = rng.normal(0, waver, (n, 2)); lag = np.zeros((n, 2)); heat = 0.; t = ready; ammo = g['mag']; k = 0; prev = 0.
    v = g['vel'] / (1 + g['drag'] * g['vel'] * dist / g['vel']) ; keep = np.interp(np.exp(-g['drag'] * dist), [.25, .85], [.35, 1]); flight = dist / g['vel']; gap = 60 / g['rpm']
    if semi: gap = max(gap, 0.155 if cls == P else gap)
    while t < T:
        heat = max(0, heat - 6 * prev); heat_ = heat; f = max(prev, 1e-3); walk = walk * np.exp(-f / .30) + rng.normal(0, waver * np.sqrt(1 - np.exp(-2 * f / .30)), (n, 2)); lag *= np.exp(-f / 0.16)
        cone = np.tan(np.radians(g['aim'] + .35 * heat_)); alive = ch > 0
        th = rng.random((n, pel)) * 2 * np.pi; r = np.sqrt(rng.random((n, pel))) * cone; at = (walk + lag)[:, None, :] * dist + np.stack([np.cos(th) * r, np.sin(th) * r], -1) * dist
        x, y = at[..., 0], at[..., 1]; head = (x / .10) ** 2 + ((y - .42) / .13) ** 2 < 1; chest = (np.abs(x) < .19) & (np.abs(y) < .27); limb = ~head & ~chest & (((np.abs(x) < .30) & (np.abs(y) < .27)) | ((np.abs(x) < .17) & (y < -.27) & (y > -1.05)))
        for p in range(pel):
            d = g['dmg'] * keep * np.where(head[:, p], g['head'], np.where(chest[:, p], 1., np.where(limb[:, p], .75 if id == 'ostrand_horizon' else .8, 0.))); block = np.where(limb[:, p], 0., np.minimum(d * (1 - g['pierce']), ar)); ar -= block; ch = ch - (d - block)
        now = alive & (ch <= 0); out[now] = t + flight + react[now]
        if not (ch > 0).any(): break
        heat = min(g['max'], heat + g['shot']); kick = np.radians(pat[min(k, len(pat) - 1)]); lag += kick * (0.42 if gap < .25 else .20); k += 1; ammo -= 1; prev = gap
        if g['mode'] == B and k % 3 == 0: prev += REST
        if ammo == 0: prev = (g['re'] if id not in SHELLS else g['rp'] * 2) + .15; ammo = g['mag'] if id not in SHELLS else 2; k = 0
        t += prev
    return out

def duels(n=6000, quiet=False):
    worst = 0; result = {}; print = (lambda *a: None) if quiet else __builtins__.print
    for cls in (P, S, G, R, N, M):
        ids = [i for i in ALL if ALL[i]['cls'] == cls]; near = {}
        for d in FAR[cls]:
            for j, i in enumerate(ids): near[i, d] = kill_times(i, d, n, np.random.default_rng(31 * j + int(d)))
        w = {i: [np.mean([(near[i, d] < near[o, d]).mean() + .5 * (near[i, d] == near[o, d]).mean() for o in ids if o != i]) for d in FAR[cls]] for i in ids}; result[cls] = w
        print(f'\n{cls}  distances {FAR[cls]} m')
        for i in sorted(ids, key=lambda i: -np.mean(w[i])): m = np.mean(w[i]); worst = max(worst, m); print(f"  {i:18} {m * 100:5.1f} %   " + ' '.join(f'{x * 100:4.0f}' for x in w[i]) + f"   {np.mean([np.median(near[i, d]) for d in FAR[cls]]):.2f} s  ${ALL[i]['price']}" + ('  <-- over 55' if m > .55 else ''))
    print(f'\nhighest {worst * 100:.1f} %'); return {i: float(np.mean(v)) for w in result.values() for i, v in w.items()}

def tune(rounds=36):
    """Moves damage, then fire rate, piercing and spread of the new guns until the dearer ones are a little better and none is a must-have."""
    free = list(NEW) + ['ostrand_horizon']; first = {i: dict(ALL[i]) for i in free}   # the Horizon only changes how fast it comes up: that number is copied to WeaponCatalog.cs
    for k in range(rounds):
        w = duels(1300, True); step = .5 * (1 - k / rounds) + .08
        for i in free:
            g, o = ALL[i], first[i]; a = RANGE[g['cls']]; same = [x['price'] for x in ALL.values() if x['cls'] == g['cls']]; want = .475 + .055 * (g['price'] - min(same)) / (max(same) - min(same)); e = np.clip((want - w[i]) * step, -.06, .06); lo, hi = max(a[0], o['dmg'] * .88), min(a[1], o['dmg'] * 1.12); sniper = g['cls'] == N
            g['ads'] = float(np.clip(g['ads'] * (1 - e * (2 if sniper else 1)), .28 if sniper else o['ads'] * .8, .52 if sniper else o['ads'] * 1.6))
            if sniper: continue
            g['dmg'] = float(np.clip(g['dmg'] * (1 + e * .5), lo, hi)); g['rpm'] = float(np.clip(g['rpm'] * (1 + e * .7), max(a[2], o['rpm'] * .8), min(a[3], o['rpm'] * 1.2))); g['pierce'] = float(np.clip(g['pierce'] * (1 + e * .5), o['pierce'] * .8, min(.98, o['pierce'] * 1.2))); g['aim'] = float(np.clip(g['aim'] * (1 - e), o['aim'] * .6, o['aim'] * 2))
    for i in free: g = ALL[i]; g['dmg'] = round(g['dmg'] * 2) / 2; g['rpm'] = round(g['rpm'] / 5) * 5 if g['cls'] not in (N, G) else round(g['rpm']); g['pierce'] = round(g['pierce'], 2); g['aim'] = round(g['aim'], 3); g['ads'] = round(g['ads'], 3)
    json.dump({i: {k: ALL[i][k] for k in ('dmg', 'rpm', 'pierce', 'aim', 'ads')} for i in free}, open(ROOT + '/docs/arsenal-tuned.json', 'w'), indent=1)

def check():
    for i, g in ALL.items():
        a = RANGE[g['cls']]; ok = a[0] <= g['dmg'] <= a[1] and a[2] <= g['rpm'] <= a[3] and a[4] <= g['mag'] <= a[5]
        if not ok: print('outside the guide:', i, g['dmg'], g['rpm'], g['mag'])
    n = {c: sum(g['cls'] == c for g in ALL.values()) for c in RANGE}; print(n, sum(n.values()))
    assert set(NEW) == {json.load(open(f))['id'] for f in glob.glob(ROOT + '/ArtSource/Weapons/*.rig.json')}, 'table and models differ'

f_ = lambda x: (f'{x:.4f}'.rstrip('0').rstrip('.') or '0') + 'f'
def write():
    name = lambda i: ' '.join(w.upper() if w in ('ar1', 'ar3', 'c2', 'c7', 'v9', 'r7', 'dm4') else w.capitalize() for w in i.split('_')); o = []
    for i, _ in NEW.items():
        g = ALL[i]; s = f'Id = "{i}", Mode = FireMode.{g["mode"]}, Damage = {f_(g["dmg"])}, HeadMultiplier = {f_(g["head"])}, RoundsPerMinute = {f_(g["rpm"])}, Magazine = {g["mag"]}, MuzzleVelocity = {f_(g["vel"])}, Drag = {f_(g["drag"])}, Penetration = {f_(g["pen"])}, ArmorPierce = {f_(g["pierce"])}, SpreadHip = {f_(g["hip"])}, SpreadAim = {f_(g["aim"])}, SpreadPerShot = {f_(g["shot"])}, SpreadMax = {f_(g["max"])}, '
        s += (f'ShellByShell = true, ShellTime = {f_(g["rp"])}, ' if i in SHELLS else f'ReloadPartial = {f_(g["rp"])}, ReloadEmpty = {f_(g["re"])}, ') + ('Pellets = 9, ' if g['cls'] == G else '') + (f'BurstRest = {f_(REST)}, ' if g['mode'] == B else '') + 'RecoilPattern = new[] { ' + ', '.join(f'V({f_(a)}, {f_(b)})' for a, b in pattern(i, g)) + ' }'
        o.append(f'            new() {{ Name = "{name(i)}", Class = WeaponClass.{g["cls"]}, Price = {g["price"]}, Reserve = {g["res"]}, IdealRange = {f_(g["range"])}, MoveScale = {f_(g["move"])}, SwapTime = {f_(g["swap"])}, AimTime = {f_(g["ads"])}, Zoom = {f_(g["zoom"])}, ' + ('Quiet = true, ' if i in ('corvane_c7', 'tallis_reach') else '') + f'Stats = new WeaponStats {{ {s} }} }},')
    open(CODE + 'Sim/Arsenal.cs', 'w').write('using UnityEngine;\n\nnamespace Brassfall.Sim\n{\n    /// <summary>The wider arsenal. Written by docs/arsenal.py, which also lets the guns fight each other: change the numbers there.</summary>\n    static class Arsenal\n    {\n        static Vector2 V(float x, float y) => new(x, y);\n        public static WeaponInfo[] Guns() => new WeaponInfo[]\n        {\n' + '\n'.join(o) + '\n        };\n    }\n}\n')
    o = []; feel = {P: (1.5, 170), S: (.55, 38), G: (2.6, 260), R: (.85, 52), N: (3.0, 300), M: (.95, 46)}; base = {c: ALL[i]['up'] for c, i in ((P, 'tallis_t4'), (S, 'tallis_hornet'), (G, 'varrow_p12'), (R, 'corvane_ar1'), (N, 'ostrand_horizon'), (M, 'varrow_anvil'))}
    for i in NEW:
        g, r = ALL[i], json.load(open(f'{ROOT}/ArtSource/Weapons/{i}.rig.json')); k = (g['up'] / base[g['cls']]) ** .6; kick, rise = (x * k for x in feel[g['cls']]); hip = {P: (.09, -.125, .44), S: (.11, -.15, .30), G: (.12, -.15, .30), R: (.11, -.155, .30), N: (.12, -.17, .31), M: (.13, -.18, .32)}[g['cls']]
        if r['eye'] > .39 and g['cls'] != P: hip = (hip[0], hip[1] + .005, hip[2] + .02)
        v = lambda *a: 'V(' + ', '.join(f_(x) for x in a) + ')'
        o.append(f'            Make("{i}", "{r["model"]}", GunAction.{r["action"]}, {f_(r["sight"])}, {f_(r["eye"])}, {v(*hip)}, {v(0, r["bore"], r["muzzle"])}, {v(*r["port"])}, {f_(r["travel"])}, {f_(kick)}, {f_(rise)}, {f_(r["brass"])}, {f_(r["left"])}, {f_(r["butt"])}, {str(r["glass"]).lower()}, "{r["arms"]}"),')
    open(CODE + 'Characters/Armory.cs', 'w').write('using UnityEngine;\n\nnamespace Brassfall.Characters\n{\n    /// <summary>Where things sit on the guns of the wider arsenal. Written by docs/arsenal.py from the models in ArtSource/Weapons.</summary>\n    public sealed partial class GunRig\n    {\n        static GunRig[] Armory() => new[]\n        {\n' + '\n'.join(o) + '\n        };\n    }\n}\n'); print('written')

if __name__ == '__main__':
    t = ROOT + '/docs/arsenal-tuned.json'
    if 'tune' in sys.argv: tune()
    elif os.path.exists(t): [ALL[i].update(v) for i, v in json.load(open(t)).items()]
    check(); duels(); 'write' in sys.argv and write()
