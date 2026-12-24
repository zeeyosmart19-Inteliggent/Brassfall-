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
    x = x.copy(); a = int(attack * SR); x[:a] *= np.linspace(0, 1, a)[:, None]; k = int(fade * SR); x[-k:] *= (0.5 + 0.5 * np.cos(np.linspace(0, np.pi, k)))[:, None]; return x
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
        write(f'own_{gid}_{i}', x); ch = np.argmax((x ** 2).sum(0)); write(f'shot_{gid}_{i}', x[:, ch:ch + 1])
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

# How different are they really? Loudness in eight bands of the first 0.4 s, compared pair by pair.
def print_(x): x = x[:int(0.4 * SR), 0]; s = np.abs(np.fft.rfft(x, 1 << 15)) ** 2; f = np.fft.rfftfreq(1 << 15, 1 / SR); b = np.array([s[(f >= a) & (f < c)].sum() for a, c in zip([40, 120, 250, 500, 1000, 2000, 4000, 8000], [120, 250, 500, 1000, 2000, 4000, 8000, 16000])]); return 10 * np.log10(b / b.sum() + 1e-9)
ids = ['tallis_t4', 'tallis_hornet', 'varrow_p12', 'corvane_ar1', 'ostrand_horizon', 'varrow_anvil']
for g in ids: x = made[f'shot_{g}_0']; print(f'GUN {g:16} takes', sum(k.startswith('shot_' + g) for k in made), 'length %.2f' % (len(x) / SR), 'rms first 0.1 s %.1f dB' % (20 * np.log10(np.sqrt((x[:4800] ** 2).mean()))), 'bands', ' '.join('%4.0f' % v for v in print_(x)))
print('GUNS_OK', len(made), 'files; closest two guns differ by %.1f dB a band' % min(np.abs(print_(made[f'shot_{a}_0']) - print_(made[f'shot_{b}_0'])).mean() for i, a in enumerate(ids) for b in ids[i + 1:]))
