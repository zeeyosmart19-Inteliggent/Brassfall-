"""Cuts every gun sound of the game out of real recordings, see SOURCES.md. Writes 48 kHz WAVs.
own_ID_n   the shot of the player's own gun, stereo      shot_ID_n  the same take in mono, for guns in the world
far_ID_n   recorded from a distance, for shots far away  mag_out_ID, mag_in_ID, rack_ID, bolt_ID, pump_ID, shell_in_ID, dry_ID, swap_ID
Run: <Blender's python> -I ArtSource/Audio/guns.py <outDir>"""
import numpy as np, sys, os, glob, subprocess, wave
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = sys.argv[1]; SR = 48000; FF = '/opt/homebrew/bin/ffmpeg'; os.makedirs(OUT, exist_ok=True); made = {}

def load(pattern):
    p = [f for f in glob.glob(f'{HERE}/raw/**/*', recursive=True, include_hidden=True) if f.endswith(pattern) and '__MACOSX' not in f]
    assert len(p) == 1, (pattern, p); r = subprocess.run([FF, '-v', 'error', '-i', p[0], '-ar', str(SR), '-f', 'f32le', '-ac', '2', '-'], capture_output=True, check=True).stdout
    return np.frombuffer(r, np.float32).reshape(-1, 2).astype(np.float64)
def filt(x, lo=None, hi=None, order=2):
    n = 1 << int(np.ceil(np.log2(len(x) + SR // 2))); f = np.fft.rfftfreq(n, 1 / SR); g = np.ones_like(f)
    if lo: g *= 1 / np.sqrt(1 + (lo / np.maximum(f, 1e-3)) ** (2 * order))
    if hi: g *= 1 / np.sqrt(1 + (f / hi) ** (2 * order))
    return np.fft.irfft(np.fft.rfft(x, n, axis=0) * g[:, None], n, axis=0)[:len(x)]
def shape(x, fade, attack=0.0008):
    x = x.copy(); a = int(attack * SR); x[:a] *= np.linspace(0, 1, a)[:, None]; k = min(int(fade * SR), len(x) - a); x[-k:] *= (0.5 + 0.5 * np.cos(np.linspace(0, np.pi, k)))[:, None]; return x
def write(name, x, peak=0.94):
    x = x / np.abs(x).max() * peak; made[name] = x; d = (np.clip(x, -1, 1) * 32767).astype('<i2')
    with wave.open(f'{OUT}/{name}.wav', 'wb') as w: w.setnchannels(x.shape[1]); w.setsampwidth(2); w.setframerate(SR); w.writeframes(d.tobytes())

def starts(x, gap):
    """Where each shot begins. Echoes and the action closing are quieter or come too soon, so they do not count."""
    m = np.abs(x).max(1); n = len(m) // 48; e = m[:n * 48].reshape(n, 48).max(1); on = []; last = -10 ** 9
    for i in range(n):
        if i - last < gap * 1000: continue
        if e[i] > 0.45 * e.max() and e[i] > 2.5 * (e[max(0, i - 25):max(1, i - 3)].max() + 1e-5):
            j = i
            while j > 0 and e[j - 1] > 0.02 * e.max() and i - j < 6: j -= 1
            on.append(j * 48); last = i
    return on
def takes(pattern, gap, length, n):
    x = load(pattern); s = [i for i in starts(x, gap) if i + int(0.3 * SR) < len(x)]; assert s, pattern
    return [x[max(0, i - 40):min(len(x), i + int(length * SR), *[k - 200 for k in s if k > i])] for i in s][:n]

def lift(x, k, most):
    """Brings up what follows the bang: the body of the shot and the echo from the surroundings. k = how much of the drop in loudness is taken away."""
    m = np.abs(x).max(1); n = len(m) // 24; e = m[:n * 24].reshape(n, 24).max(1); out = np.empty(n); v = 0.0
    for i in range(n): v = max(e[i], v * 0.988); out[i] = v          # falls to a third in about 45 ms
    g = np.minimum((np.maximum(out, 1e-5) / out.max()) ** -k, 10 ** (most / 20)); g = np.convolve(np.pad(g, 6, 'edge'), np.ones(13) / 13, 'valid')
    return x * np.interp(np.arange(len(x)), np.arange(n) * 24 + 12, g)[:, None]
def pitch(xs, k): return [np.stack([np.interp(np.arange(0, len(x) - 1, k), np.arange(len(x)), x[:, c]) for c in (0, 1)], 1) for x in xs]
def shot(gid, near, length, loud, low=0.0, dark=20000, k=0.58):
    """Same treatment for all: rumble below hearing off, the peak rounded so the body of the shot is heard on small speakers."""
    for i, x in enumerate(near):
        x = filt(x, 32, dark); x /= np.abs(x).max()
        if low: x += low * filt(x, None, 160)
        x = lift(x, k, 30); x = np.tanh(x * loud) / np.tanh(loud); t = np.arange(len(x)) / SR; x *= np.exp(-np.maximum(t - length * 0.55, 0) / (length * 0.22))[:, None]; x = shape(x[:int(length * SR)], min(0.25, length * 0.3))
        x /= np.abs(x).max(); peak = 0.94 * min(1, 0.36 / np.sqrt((x[:4800] ** 2).mean()))   # packed recordings must not drown the others
        write(f'own_{gid}_{i}', x, peak); ch = np.argmax((x ** 2).sum(0)); write(f'shot_{gid}_{i}', x[:, ch:ch + 1], peak)
def far(gid, away, length, hi):
    for i, x in enumerate(away): x = lift(filt(x, 60, hi, 1), 0.45, 20); x = np.tanh(x / np.abs(x).max() * 2.2); write(f'far_{gid}_{i}', shape(x[:int(length * SR)], 0.6, 0.004)[:, :1], 0.85)
def part(name, pattern, a=0.0, b=None, peak=0.7, pitch=1.0):
    """A piece of a handling take, from the first click on, so it lands exactly when the hand does."""
    x = load(pattern)[int(a * SR):None if b is None else int(b * SR)]; m = np.abs(x).max(1); on = np.argmax(m > 0.10 * m.max()); x = x[max(0, on - 240):]; end = len(x) - np.argmax(np.abs(x[::-1]).max(1) > 0.008 * m.max()); x = x[:min(len(x), end + 1200)]
    if pitch != 1: k = np.arange(0, len(x) - 1, pitch); x = np.stack([np.interp(k, np.arange(len(x)), x[:, c]) for c in (0, 1)], 1)
    x = filt(x, 70); write(name, shape(x, min(0.06, len(x) / SR * 0.3)).mean(1, keepdims=True), peak)

# Shots
shot('tallis_t4', takes('X_39P.wav', 2, 1.3, 3), 1.3, 2.4); far('tallis_t4', takes('X_31P.wav', 2, 2.2, 2), 2.2, 5200)
shot('tallis_hornet', takes('G_31P.wav', 2, 0.9, 3), 0.9, 2.2); far('tallis_hornet', takes('G_20P.wav', 1.4, 2.0, 2), 1.9, 4800)
shot('varrow_p12', takes('O_21P.wav', 2, 2.0, 2) + takes('K_22P.wav', 2, 2.0, 2), 2.0, 3.4, 0.5); far('varrow_p12', takes('O_17P.wav', 2, 2.8, 2), 2.8, 4000)
shot('corvane_ar1', takes('D_32P.wav', 2, 1.1, 2), 1.1, 2.8); far('corvane_ar1', takes('D_24P.wav', 2, 2.4, 2), 2.4, 5600)
shot('ostrand_horizon', takes('W_29P.wav', 2, 2.8, 2), 2.8, 4.0, 0.6); far('ostrand_horizon', takes('W_24P.wav', 2, 3.4, 2), 3.4, 4200)
shot('varrow_anvil', pitch(takes('C_28P.wav', 2, 1.2, 4), 0.90), 1.2, 3.6, 0.9, 9000); far('varrow_anvil', pitch(takes('C_31P.wav', 2, 2.6, 2), 0.90), 2.6, 3600)
# Handling
part('mag_out_tallis_t4', '9mm Pistol Reload 1.wav'); part('mag_in_tallis_t4', '9mm Pistol Reload 2.wav'); part('rack_tallis_t4', '9mm Pistol Slide Release.wav', peak=0.75); part('dry_tallis_t4', '9mm Pistol Dry Fire.wav', peak=0.6); part('swap_tallis_t4', '9mm Pistol Chamber Check Part 1.wav', peak=0.5)
part('mag_out_tallis_hornet', 'Semi 22LR Reload Part 1 WAV.wav'); part('mag_in_tallis_hornet', 'Semi 22LR Reload Part 2 WAV.wav', 0.25, 1.25); part('rack_tallis_hornet', 'Semi 22LR Rack WAV.wav', pitch=0.94); part('swap_tallis_hornet', '9mm Magazine Unpack.wav', peak=0.5)
part('mag_out_corvane_ar1', 'AR Reload Part 1 WAV.wav'); part('mag_in_corvane_ar1', 'AR Reload Part 2 WAV.wav', 0, 0.62); part('rack_corvane_ar1', 'AR Charging Handle WAV.wav', peak=0.75); part('swap_corvane_ar1', 'AR PolyMag Unpack.wav', peak=0.5)
part('mag_out_ostrand_horizon', '308 Magazine Part 1 WAV.wav'); part('mag_in_ostrand_horizon', '308 Magazine Part 2 WAV.wav', 0.15); part('bolt_ostrand_horizon', '308 Bolt Cycle WAV.wav', peak=0.8); part('rack_ostrand_horizon', '308 Bolt Cycle WAV.wav', peak=0.8); part('swap_ostrand_horizon', 'Bolt Mag Unpack.wav', peak=0.5)
part('mag_out_varrow_anvil', 'AK Reload Part 1 WAV.wav', pitch=0.88); part('mag_in_varrow_anvil', 'AK Reload Part 2 WAV.wav', pitch=0.88); part('rack_varrow_anvil', 'AK Rack WAV.wav', peak=0.8, pitch=0.9); part('swap_varrow_anvil', 'Bipod Impact One Leg.wav', 0, 0.8, peak=0.5)
part('pump_varrow_p12', 'Pump Reload Full Fast WAV.wav', peak=0.85); part('rack_varrow_p12', 'Pump Reload Full WAV.wav', peak=0.85); part('shell_in_varrow_p12', 'Pump Shell Load WAV.wav', peak=0.6); part('swap_varrow_p12', 'Pump Reload Part 1 WAV.wav', peak=0.45)
part('dry', '9mm Pistol Dry Fire.wav', peak=0.6, pitch=0.85)

# The other 42 guns: every one has a recorded gun or a microphone place of its own, tuned to its size. Q = through a silencer: only the dull part is left.
F = lambda *names: list(names)
MORE = {  # near recordings, pitch, seconds, drive, extra low, highest, | far recording, far pitch | handling family, its pitch
 'tallis_wren': (F('F_47P.wav'), 1.04, 1.1, 2.2, 0, 20000, 'F_41P.wav', 1.04, 'pistol', 1.12), 'varrow_v9': (F('9mm Single.wav', '9mm Double Tap.wav'), 1.0, 1.3, 2.4, 0.2, 17000, 'X_31P.wav', 0.94, 'pistol', 0.96),
 'varrow_mule': (F('A_42P.wav'), 0.86, 1.4, 3.6, 0.7, 15000, 'A_34P.wav', 0.86, 'pistol', 0.84), 'ostrand_lark': (F('R_35P.wav'), 1.0, 0.8, 1.7, 0, 20000, 'R_30P.wav', 1.0, 'semi', 1.12), 'ostrand_45': (F('A_42P.wav'), 1.03, 1.2, 2.6, 0.3, 19000, 'A_34P.wav', 1.03, 'pistol', 0.90),
 'corvane_c2': (F('X_39P.wav'), 1.13, 1.1, 3.0, 0, 20000, 'X_31P.wav', 1.13, 'pistol', 1.05), 'corvane_burst': (F('H_21P.wav'), 1.05, 0.9, 2.8, 0.2, 18000, 'H_16P.wav', 1.05, 'pistol', 1.0), 'merrow_six': (F('B_24P.wav'), 0.96, 1.6, 3.6, 0.5, 17000, 'B_16P.wav', 0.96, 'wheel44', 1.0), 'merrow_bulldog': (F('V_27P.wav'), 1.0, 1.2, 2.8, 0.2, 20000, 'V_22P.wav', 1.0, 'wheel32', 1.0),
 'tallis_needle': (F('P_34P.wav'), 1.16, 0.8, 2.2, 0, 20000, 'P_16P.wav', 1.16, 'semi', 1.05), 'corvane_shrike': (F('G_35P.wav'), 1.10, 0.9, 2.8, 0, 20000, 'G_22P.wav', 1.10, 'ar', 1.12), 'corvane_c7': (F('9mm Single Isolated.wav', '9mm Double Tap Isolated.wav'), 0.92, 0.5, 1.3, 0.3, 1500, '9mm Single.wav', 0.92, 'ar', 1.05),
 'varrow_rattle': (F('P_32P.wav'), 1.0, 0.9, 2.8, 0.2, 14000, 'P_18P.wav', 1.0, 'ak', 1.10), 'varrow_docker': (F('G_33P.wav'), 0.84, 1.0, 3.0, 0.5, 11000, 'G_24P.wav', 0.84, 'semi', 0.84), 'ostrand_swift': (F('22LR Single WAV.wav', '22LR Double Tap WAV.wav'), 0.86, 0.8, 3.2, 0.3, 20000, 'R_30P.wav', 0.86, '308', 1.18), 'merrow_typist': (F('H_21P.wav'), 0.80, 0.9, 3.2, 0.6, 9500, 'G_22P.wav', 0.82, 'ak', 0.96),
 'varrow_thumper': (F('20 Gauge Single Isolated.wav'), 0.52, 1.6, 6.5, -0.6, 2700, 'K_17P.wav', 0.55, 'gate', 0.72), 'varrow_twin': (F('N_30P.wav'), 0.92, 2.2, 3.8, 0.8, 16000, 'N_26P.wav', 0.92, 'pump', 0.92), 'corvane_gate': (F('K_22P.wav'), 1.06, 1.7, 3.2, 0.4, 20000, 'K_17P.wav', 1.06, 'gate', 1.0), 'corvane_drum': (F('20 Gauge Single Isolated.wav', '20 Gauge Double Tap Isolated.wav'), 1.08, 1.4, 3.0, 0.4, 14000, 'O_17P.wav', 1.10, 'ar', 0.84), 'merrow_lever': (F('20 Gauge Single.wav', '20 Gauge Double Tap.wav'), 0.90, 2.0, 3.0, 0.6, 18000, 'I_17P.wav', 0.86, 'lever', 1.0), 'tallis_stub': (F('N_30P.wav'), 1.10, 1.8, 4.6, 0.3, 20000, 'N_26P.wav', 1.10, 'pump', 1.10),
 'corvane_ar3': (F('308 Single.wav', '308 Double Tap.wav'), 1.0, 1.4, 3.2, 0.4, 20000, 'W_24P.wav', 1.10, 'ar', 0.90), 'corvane_compact': (F('556 Single WAV.wav', '556 Double Tap WAV.wav'), 1.08, 1.0, 3.8, 0.3, 20000, 'D_24P.wav', 1.10, 'ar', 1.08), 'varrow_r7': (F('C_36P.wav'), 1.0, 1.2, 3.0, 0.4, 17000, 'C_27P.wav', 1.0, 'ak', 1.0), 'varrow_bastion': (F('C_34P.wav'), 1.08, 1.1, 3.0, 0.2, 14000, 'C_29P.wav', 1.08, 'ak', 1.08),
 'varrow_hauler': (F('U_19P.wav'), 0.88, 1.5, 3.4, 0.7, 14000, 'U_14P.wav', 0.88, '308', 0.92), 'ostrand_meridian': (F('T_27P.wav'), 1.12, 1.1, 2.6, 0.1, 20000, 'T_17P.wav', 1.12, 'ar', 0.97), 'ostrand_bull': (F('556 Burst WAV.wav', '556 Spray WAV.wav'), 0.90, 1.0, 2.4, 0.3, 9000, 'D_24P.wav', 1.12, 'angel', 1.0), 'ostrand_quarter': (F('T_27P.wav'), 0.90, 1.2, 3.2, 0.6, 15000, 'T_17P.wav', 0.90, 'angel', 1.10),
 'tallis_scout': (F('556 Single Isolated WAV.wav', '556 Double Tap Isolated WAV.wav'), 0.96, 1.0, 2.4, 0, 20000, 'D_24P.wav', 0.95, 'angel', 0.94), 'tallis_fold': (F('762x39 Single WAV.wav', '762x39 Double Tap WAV.wav'), 1.10, 1.1, 2.8, 0.2, 20000, 'C_27P.wav', 1.12, 'ak', 1.16), 'merrow_field': (F('L_23P.wav'), 1.0, 1.6, 3.0, 0.4, 18000, 'L_17P.wav', 1.0, 'mosin', 1.08), 'merrow_longarm': (F('E_25P.wav'), 1.0, 1.8, 2.8, 0.3, 19000, 'E_18P.wav', 1.0, 'mosin', 1.0),
 'ostrand_cold_bore': (F('M_26P.wav'), 0.70, 3.2, 5.0, 1.0, 12000, 'M_21P.wav', 0.70, 'bolt308', 0.80), 'varrow_pike': (F('762x54r Single WAV.wav', '762x54r Double Tap WAV.wav'), 1.0, 1.8, 3.2, 0.5, 18000, 'M_21P.wav', 1.06, 'ak', 0.94), 'corvane_dm4': (F('I_22P.wav'), 1.06, 1.6, 3.4, 0.3, 20000, 'I_17P.wav', 1.06, 'ar', 0.87), 'merrow_bolt': (F('M_26P.wav'), 0.98, 2.4, 3.4, 0.4, 19000, 'M_21P.wav', 0.98, 'boltmosin', 1.0), 'tallis_reach': (F('W_29P.wav'), 0.95, 0.9, 1.4, 0.4, 1900, 'W_24P.wav', 0.95, 'bolt22', 0.92),
 'merrow_belt': (F('762x54r Single Isolated WAV.wav', '762x54r Double Tap Isolated WAV.wav'), 0.90, 1.2, 3.8, 0.7, 13000, 'E_18P.wav', 0.88, 'belt', 1.0), 'corvane_surge': (F('556 Spray Slow WAV.wav'), 0.93, 0.9, 3.4, 0.4, 16000, 'D_24P.wav', 0.88, 'belt', 1.14), 'ostrand_weight': (F('308 Single Isolated.wav', '308 Double Tap Isolated.wav'), 0.80, 1.4, 4.6, 0.9, 11000, 'W_24P.wav', 0.80, 'belt', 0.86), 'tallis_perch': (F('G_35P.wav'), 0.78, 1.1, 3.6, 0.8, 14000, 'D_24P.wav', 0.80, 'angel', 0.84)}
HAND = {  # out, in, rack, swap, more
 'pistol': dict(mag_out=('9mm Pistol Reload 1.wav',), mag_in=('9mm Pistol Reload 2.wav',), rack=('9mm Pistol Slide Release.wav',), dry=('9mm Pistol Dry Fire.wav',), swap=('9mm Pistol Chamber Check Part 2.wav',)), 'semi': dict(mag_out=('Semi 22LR Reload Part 1 WAV.wav',), mag_in=('Semi 22LR Reload Part 2 WAV.wav', 0.25, 1.25), rack=('Semi 22LR Rack WAV.wav',), swap=('22LR Magazine Unpack.wav',)),
 'wheel44': dict(mag_out=('44 Magnum Open Cylinder.wav',), mag_in=('44 Magnum Close Cylinder.wav',), rack=('44 Magnum Cock Hammer.wav',), dry=('44 Magnum Decock Hammer.wav',), swap=('44 Magnum Cock Hammer.wav',)), 'wheel32': dict(mag_out=('32 SW Open Cylinder Full.wav',), mag_in=('32 SW Close Cylinder.wav',), rack=('32 SW Hammer Cock.wav',), dry=('32 SW Hammer Decock.wav',), swap=('32 SW Rotate Cylinder.wav',)),
 'ar': dict(mag_out=('AR Reload Part 1 WAV.wav',), mag_in=('AR Reload Part 2 WAV.wav', 0, 0.62), rack=('AR Charging Handle WAV.wav',), swap=('AR PolyMag Unpack.wav',)), 'ak': dict(mag_out=('AK Reload Part 1 WAV.wav',), mag_in=('AK Reload Part 2 WAV.wav',), rack=('AK Rack WAV.wav',), swap=('AK PolyMag Unpack.wav',)), '308': dict(mag_out=('308 Magazine Part 1 WAV.wav',), mag_in=('308 Magazine Part 2 WAV.wav', 0.15), rack=('AR Bolt Release WAV.wav',), swap=('AK PolyMag Pack.wav',)), 'angel': dict(mag_out=('Angel Mag Reload Part 1 WAV.wav',), mag_in=('Angel Mag Reload Part 2 WAV.wav',), rack=('AR Charging Handle WAV.wav',), swap=('AR PolyMag Pack.wav',)),
 'mosin': dict(mag_out=('308 Magazine Part 1 WAV.wav',), mag_in=('Mosin Top Load.wav', 0, 1.0), rack=('AK Rack WAV.wav',), swap=('Modded Mosin PolyMag Pack.wav',)), 'belt': dict(mag_out=('AK Reload Part 1 WAV.wav',), mag_in=('AK Reload Part 2 WAV.wav',), rack=('AK Rack WAV.wav',), swap=('Bipod Impact Both Legs.wav', 0, 0.8)),
 'bolt308': dict(mag_out=('308 Magazine Part 1 WAV.wav',), mag_in=('308 Magazine Part 2 WAV.wav', 0.15), rack=('308 Bolt Cycle WAV.wav',), bolt=('308 Bolt Cycle WAV.wav',), swap=('Bipod Deploy One Leg.wav',)), 'boltmosin': dict(mag_out=('308 Magazine Part 1 WAV.wav',), mag_in=('Mosin Top Load.wav', 0, 1.0), rack=('Mosin Bolt Cycle WAV.wav',), bolt=('Mosin Bolt Cycle WAV.wav',), swap=('Bolt Mag Pack.wav',)), 'bolt22': dict(mag_out=('22LR Bolt Mag Reload Part 1 WAV.wav',), mag_in=('22LR Bolt Mag Reload Part 2 WAV.wav',), rack=('22LR Bolt Cycle WAV.wav',), bolt=('22LR Bolt Cycle WAV.wav',), swap=('Bolt Mag Unpack.wav',)),
 'pump': dict(pump=('Pump Reload Full Fast WAV.wav',), rack=('Pump Reload Full WAV.wav',), shell_in=('Pump Shell Load WAV.wav',), swap=('Pump Reload Part 2 WAV.wav',)), 'gate': dict(rack=('AK Rack WAV.wav',), shell_in=('Single Shotgun Load.wav',), swap=('Pump Reload Part 1 WAV.wav',)), 'lever': dict(pump=('Lever Cycle Fast WAV.wav',), rack=('Lever Cycle WAV.wav',), shell_in=('Lever Reload WAV.wav', 0, 0.55), swap=('Lever Cycle Fast 2 WAV.wav',))}
def cut_far(pat, k, sec):
    try: return pitch(takes(pat, 1.4, sec * k, 2), k)
    except AssertionError as e: raise SystemExit(f'no shots found in {pat}')
def one(gid):
    names, k, sec, loud, low, hi, away, fk, fam, hk = MORE[gid]; near = []
    for n in names: near += takes(n, 0.10 if 'Tap' in n or 'Spray' in n else 1.4, sec * k, 12)
    near = ([x for x in near if len(x) > 0.40 * SR] or sorted(near, key=len)[-1:])[:3]; quiet = hi < 2500; shot(gid, pitch(near, k), sec, loud, low, hi, 0.40 if quiet else 0.58)
    f = cut_far(away, fk, 2.6)[:2]; far(gid, f, 2.4, 900 if quiet else 4600)
    for what, (pat, *ab) in HAND[fam].items(): part(f'{what}_{gid}', pat, *(ab or (0.0, None)), peak={'swap': 0.5, 'dry': 0.6, 'rack': 0.78, 'bolt': 0.8, 'pump': 0.85, 'shell_in': 0.6}.get(what, 0.7), pitch=hk)
for g in MORE: one(g)

# How different are they really? Loudness in eight bands of the first 0.4 s, compared pair by pair.
def print_(x): x = x[:int(0.4 * SR), 0]; s = np.abs(np.fft.rfft(x, 1 << 15)) ** 2; f = np.fft.rfftfreq(1 << 15, 1 / SR); b = np.array([s[(f >= a) & (f < c)].sum() for a, c in zip([40, 120, 250, 500, 1000, 2000, 4000, 8000], [120, 250, 500, 1000, 2000, 4000, 8000, 16000])]); return 10 * np.log10(b / b.sum() + 1e-9)
ids = ['tallis_t4', 'tallis_hornet', 'varrow_p12', 'corvane_ar1', 'ostrand_horizon', 'varrow_anvil', *MORE]
for g in ids: x = made[f'shot_{g}_0']; print(f'GUN {g:16} takes', sum(k.startswith('shot_' + g) for k in made), 'length %.2f' % (len(x) / SR), 'rms first 0.1 s %.1f dB' % (20 * np.log10(np.sqrt((x[:4800] ** 2).mean()))), 'bands', ' '.join('%4.0f' % v for v in print_(x)))
gaps = sorted((np.abs(print_(made[f'shot_{a}_0']) - print_(made[f'shot_{b}_0'])).mean(), a, b) for i, a in enumerate(ids) for b in ids[i + 1:])
for d, a, b in gaps[:8]: print('CLOSE %.1f dB' % d, a, b)
print('GUNS_OK', len(made), 'files; closest two guns differ by %.1f dB a band' % gaps[0][0])
