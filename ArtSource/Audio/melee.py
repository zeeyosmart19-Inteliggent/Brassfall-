"""Blades and the Crusted, cut out of two free packs of recordings, see SOURCES.md. Writes 48 kHz mono WAVs.
Run: <Blender's python> -I ArtSource/Audio/melee.py <the game's Audio folder>"""
import numpy as np, sys, os, glob, subprocess, wave
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = sys.argv[1]; SR = 48000; r = np.random.default_rng(11)
def load(p):
    x = subprocess.run(['/opt/homebrew/bin/ffmpeg', '-v', 'error', '-i', p, '-ar', str(SR), '-f', 'f32le', '-ac', '1', '-'], capture_output=True, check=True).stdout; x = np.frombuffer(x, np.float32).astype(np.float64); return x / np.abs(x).max()
swish = lambda n: load(f'{HERE}/raw/Swishes/swishes/swish-{n}.wav'); voice = lambda n: load(f'{HERE}/raw/Zombies/zombies/zombie-{n}.wav'); game = lambda n: load(f'{OUT}/{n}.wav')
def pitch(x, k): return np.interp(np.arange(0, len(x) - 1, k), np.arange(len(x)), x)
def filt(x, lo=0, hi=0):
    n = 1 << int(np.ceil(np.log2(len(x) + SR // 4))); f = np.fft.rfftfreq(n, 1 / SR); g = np.ones_like(f)
    if lo: g /= np.sqrt(1 + (lo / np.maximum(f, 1e-3)) ** 4)
    if hi: g /= np.sqrt(1 + (f / hi) ** 4)
    return np.fft.irfft(np.fft.rfft(x, n) * g, n)[:len(x)]
def mix(*parts):
    """(sound, loudness, start in seconds) ..."""
    n = max(int(s * SR) + len(x) for x, _, s in parts); o = np.zeros(n)
    for x, v, s in parts: a = int(s * SR); o[a:a + len(x)] += x * v
    return o
def room(x, seconds, wet):
    n = int(seconds * SR); ir = filt(r.standard_normal(n) * np.exp(-np.arange(n) / SR * 6.9 / seconds), 150, 3200); m = len(x) + n; k = 1 << int(np.ceil(np.log2(m))); y = np.fft.irfft(np.fft.rfft(x, k) * np.fft.rfft(ir, k), k)[:m]; return mix((x, 1, 0), (y / np.abs(y).max(), wet, 0))
def grains(seconds, count, late=1.0):
    """Salt crystals that creak and break: many tiny glassy ticks."""
    o = np.zeros(int(seconds * SR) + 4800)
    for _ in range(count):
        t = r.random() ** late * seconds; f = r.uniform(2200, 9000); n = int(r.uniform(0.004, 0.05) * SR); k = np.arange(n) / SR; g = np.sin(2 * np.pi * f * k + r.random() * 6) + 0.6 * np.sin(2 * np.pi * f * 1.63 * k); a = int(t * SR); o[a:a + n] += g * np.exp(-np.arange(n) / n * 6) * r.uniform(0.1, 1) ** 2
    return o / np.abs(o).max()
def write(name, x, peak=0.9):
    x = filt(x, 45); a = 48; x[:a] *= np.linspace(0, 1, a); k = min(len(x) // 3, 2400); x[-k:] *= np.linspace(1, 0, k) ** 2; x = np.tanh(x / np.abs(x).max() * 1.4); x = x / np.abs(x).max() * peak
    with wave.open(f'{OUT}/{name}.wav', 'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype('<i2').tobytes())
    print(name, f'{len(x) / SR:.2f}s')
for i, n in enumerate((1, 7, 9, 8)): write(f'swing_{i}', mix((pitch(swish(n), 0.72), 1, 0), (filt(pitch(swish(n), 1.1), 2500), 0.35, 0.01)), 0.75)
for i in range(3): write(f'stab_{i}', mix((game(f'impact_flesh_{i}'), 1, 0.015), (pitch(swish((3, 4, 6)[i]), 0.8), 0.35, 0), (filt(pitch(game(f'impact_flesh_{i}'), 0.6), 0, 500), 0.7, 0.02)))
for i in range(3): m = game(f'impact_metal_{i}'); write(f'clang_{i}', mix((pitch(m, 1.35), 1, 0), (filt(pitch(m, 2.1), 1800), 0.5, 0.004)), 0.8)
for i, n in enumerate((1, 2, 4, 22, 7)): write(f'crust_{i}', mix((pitch(voice(n), 0.84), 1, 0.02), (pitch(swish((9, 7, 8, 1, 3)[i]), 0.55), 0.5, 0), (grains(0.5, 26), 0.16, 0.02)))
for i, n in enumerate((16, 17, 18, 21, 20)): write(f'growl_{i}', mix((pitch(voice(n), 0.78), 1, 0), (filt(pitch(voice(n), 0.42), 0, 700), 0.35, 0), (grains(1.6, 34), 0.13, 0.05)), 0.8)
write('howl', room(mix((pitch(voice(17), 0.55), 1, 0), (pitch(voice(16), 0.62), 0.8, 0.12), (pitch(voice(21), 0.95), 0.4, 0.05)), 2.6, 0.5))
write('spit', mix((pitch(voice(24), 0.8), 1, 0), (pitch(swish(9), 0.5), 0.7, 0.18), (filt(pitch(voice(11), 0.7), 700), 0.5, 0.12)))
write('burst', room(mix((filt(pitch(game('explosion_0'), 1.5), 90)[:int(1.2 * SR)], 1, 0), (grains(1.5, 420, 2.2), 0.75, 0.01), (pitch(voice(8), 0.8), 0.25, 0)), 1.0, 0.18))
