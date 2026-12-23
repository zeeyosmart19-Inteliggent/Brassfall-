"""Makes every Brassfall sound from noise and sine waves, so nothing is sampled from anyone else.
Run: Blender -b --factory-startup --python synth.py -- <outDir>   (only numpy is used)"""
import numpy as np, sys, wave, os, math
OUT = sys.argv[sys.argv.index("--") + 1]; SR = 48000; os.makedirs(OUT, exist_ok=True); report = []
def rng(s): return np.random.default_rng(s)
def T(sec): return np.arange(int(sec * SR)) / SR
def band(x, lo, hi, order=4):
    f = np.fft.rfftfreq(len(x), 1 / SR); g = np.ones_like(f)
    if lo: g *= 1 / np.sqrt(1 + (lo / np.maximum(f, 1e-3)) ** (2 * order))
    if hi: g *= 1 / np.sqrt(1 + (f / hi) ** (2 * order))
    return np.fft.irfft(np.fft.rfft(x) * g, len(x))
def env(t, attack, decay): return np.clip(t / attack, 0, 1) * np.exp(-np.maximum(t - attack, 0) / decay)
def sweep(t, f0, f1, k): f = f1 + (f0 - f1) * np.exp(-t / k); return np.sin(2 * np.pi * np.cumsum(f) / SR)
def pad(x, sec): n = int(sec * SR); return np.pad(x, (0, max(0, n - len(x))))[:n]
def at(buf, x, sec, g=1.0):
    i = int(sec * SR); n = min(len(x), len(buf) - i)
    if n > 0: buf[i:i + n] += x[:n] * g
def save(name, x, peak=0.92, loop=False):
    x = np.asarray(x, float); x = x - x.mean(0); m = np.abs(x).max(); x = x / m * peak
    if not loop: n = min(len(x) // 4, 480); x[-n:] = (x[-n:].T * np.linspace(1, 0, n)).T
    ch = 1 if x.ndim == 1 else 2; w = wave.open(f"{OUT}/{name}.wav", "wb"); w.setnchannels(ch); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes()); w.close(); report.append(f"{name}:{len(x)/SR:.2f}s rms={np.sqrt((x**2).mean()):.3f}")
def room(x, r, taps, first, spread, decay, lp):
    """A few distinct echoes from walls, each one duller than the last."""
    y = np.pad(x, (0, int((first + spread * 1.2) * SR)))
    for k in range(taps): d = first + spread * (k + r.random()) / taps; e = band(x, 60, lp * (1 - 0.6 * k / taps)); at(y, e, d, decay * math.exp(-2.6 * k / taps) * (1 if r.random() > 0.5 else -1))
    return y

# ---- guns: crack + body + thump + action + tail
def gun(name, seed, crack, body, body_hz, thump, thump_hz, tail, tail_hz, length, mech):
    for v in range(3):
        r = rng(seed * 10 + v); t = T(length); n = r.standard_normal(len(t)); j = 1 + 0.05 * r.standard_normal()
        x = crack * band(n, 1800, 15000, 2) * env(t, 0.00025, 0.0045 * j) + body * band(r.standard_normal(len(t)), 120, body_hz * j, 2) * env(t, 0.0006, 0.042 * j) + thump * sweep(t, thump_hz * 3.2, thump_hz * j, 0.018) * env(t, 0.001, 0.075)
        tl = np.zeros(len(t))
        for k, (hi, dec) in enumerate(((tail_hz, 0.10), (tail_hz * 0.45, 0.28), (tail_hz * 0.18, 0.62))): tl += band(r.standard_normal(len(t)), 70, hi, 2) * env(t, 0.004 + 0.012 * k, dec) * (0.5, 0.34, 0.30)[k]
        x += tail * tl * (0.75 + 0.25 * np.interp(t, np.linspace(0, length, 30), r.random(30))); c = T(0.03); click = band(r.standard_normal(len(c)), 2500, 9000) * env(c, 0.0004, 0.006); at(x, click, 0.045, mech); at(x, click, 0.075, mech * 0.7)
        save(f"shot_{name}_{v}", np.tanh(1.9 * room(x, r, 6, 0.035, 0.16, 0.16, 5000)[:len(t)]))
gun("tallis_t4", 1, 1.0, 0.8, 3800, 0.55, 120, 0.26, 3200, 0.9, 0.10); gun("tallis_hornet", 2, 0.85, 0.75, 3200, 0.5, 105, 0.20, 2600, 0.75, 0.12); gun("varrow_p12", 3, 0.9, 1.3, 2400, 1.15, 62, 0.42, 2600, 1.5, 0.0)
gun("corvane_ar1", 4, 1.35, 1.0, 3400, 0.75, 88, 0.36, 3400, 1.2, 0.09); gun("ostrand_horizon", 5, 1.6, 1.25, 2900, 1.2, 55, 0.62, 3000, 2.2, 0.0); gun("varrow_anvil", 6, 1.2, 1.2, 2500, 1.05, 70, 0.40, 2600, 1.2, 0.12)
for name, seed, hz, l in (("small", 21, 1500, 1.6), ("rifle", 22, 1100, 2.4), ("heavy", 23, 750, 3.0)):
    for v in range(2): r = rng(seed * 10 + v); t = T(l); x = band(r.standard_normal(len(t)), 90, hz, 2) * env(t, 0.006, 0.05) + 0.5 * band(r.standard_normal(len(t)), 60, hz * 0.5, 2) * env(t, 0.05, l * 0.24) + 0.5 * sweep(t, 130, 58, 0.03) * env(t, 0.004, 0.10); save(f"far_{name}_{v}", np.tanh(1.4 * room(x, r, 7, 0.12, 0.7, 0.42, hz)[:len(t)]))

# ---- explosions
for v in range(2):
    r = rng(300 + v); t = T(3.2); x = 1.5 * band(r.standard_normal(len(t)), 25, 5000, 1) * env(t, 0.0008, 0.07) + 1.5 * sweep(t, 150, 28, 0.06) * env(t, 0.002, 0.38) + 0.8 * band(r.standard_normal(len(t)), 30, 700, 2) * env(t, 0.03, 0.75)
    for k in range(40): d = 0.35 + r.random() * 1.7; c = T(0.05); at(x, band(r.standard_normal(len(c)), 900, 6000) * env(c, 0.0006, 0.008), d, 0.10 * math.exp(-d))
    save(f"explosion_{v}", np.tanh(2.2 * room(x, r, 6, 0.06, 0.4, 0.3, 2500)[:len(t)]))
r = rng(310); t = T(3.5); save("explosion_far", np.tanh(1.6 * (band(r.standard_normal(len(t)), 25, 420, 2) * env(t, 0.02, 0.8) + sweep(t, 90, 26, 0.1) * env(t, 0.01, 0.6))))
t = T(1.6); save("flash_pop", np.tanh(2.2 * (band(r.standard_normal(len(t)), 700, 15000, 1) * env(t, 0.0002, 0.022) + 0.5 * band(r.standard_normal(len(t)), 100, 1800, 2) * env(t, 0.001, 0.2)))); t = T(4.0); save("tinnitus", (np.sin(2 * np.pi * 5200 * t) + 0.5 * np.sin(2 * np.pi * 6110 * t)) * env(t, 0.03, 1.2), 0.35)
t = T(5); save("smoke_hiss", band(r.standard_normal(len(t)), 1400, 9000, 2) * env(t, 0.05, 1.7), 0.6)

# ---- steps, impacts, falls
SURF = {"concrete": (200, 3400, 0.028, 0), "metal": (260, 5200, 0.030, 1), "wood": (110, 2000, 0.040, 2), "dirt": (90, 1500, 0.050, 3)}
for name, (lo, hi, dec, kind) in SURF.items():
    for v in range(4):
        r = rng(500 + kind * 10 + v); t = T(0.42); j = 1 + 0.12 * r.standard_normal(); x = band(r.standard_normal(len(t)), lo, hi * j, 2) * env(t, 0.003, dec) + 0.7 * sweep(t, 150, 62 * j, 0.012) * env(t, 0.002, 0.030); toe = band(r.standard_normal(len(t)), lo * 1.5, hi * 1.4, 2) * env(t, 0.006, dec * 0.8); at(x, toe, 0.085 + 0.02 * r.random(), 0.5)
        if kind == 1:
            for f in (311, 547, 893, 1420): x += 0.16 * np.sin(2 * np.pi * f * j * t) * env(t, 0.001, 0.11 * 400 / f + 0.02)
        if kind == 2: x += 0.5 * np.sin(2 * np.pi * 118 * j * t) * env(t, 0.002, 0.06)
        if kind == 3: g = np.clip(band(r.standard_normal(len(t)), 5, 90), 0, None); x += 0.8 * band(r.standard_normal(len(t)), 800, 6500, 2) * g / g.max() * env(t, 0.01, 0.09)
        save(f"step_{name}_{v}", x, 0.8)
    for v in range(3):
        r = rng(700 + kind * 10 + v); t = T(0.7); j = 1 + 0.2 * r.standard_normal(); x = band(r.standard_normal(len(t)), lo * 2, hi * 2.6, 2) * env(t, 0.0003, 0.016)
        if kind == 0: x += 0.4 * band(r.standard_normal(len(t)), 1500, 8000) * env(t, 0.03, 0.10) * (r.random(len(t)) > 0.7)
        if kind == 1:
            for f in (870, 1390, 2210, 3480, 5230): x += 0.22 * np.sin(2 * np.pi * f * j * t + r.random() * 6) * env(t, 0.0004, 0.20 * 900 / f + 0.02)
        if kind == 2: x += 0.9 * np.sin(2 * np.pi * 235 * j * t) * env(t, 0.0005, 0.035)
        if kind == 3: x = band(r.standard_normal(len(t)), 80, 1700, 2) * env(t, 0.001, 0.055)
        save(f"impact_{name}_{v}", x, 0.8)
for v in range(3): r = rng(760 + v); t = T(0.3); save(f"impact_flesh_{v}", band(r.standard_normal(len(t)), 90, 900, 2) * env(t, 0.001, 0.030) + 0.6 * sweep(t, 210, 70, 0.012) * env(t, 0.001, 0.045) + 0.2 * band(r.standard_normal(len(t)), 1500, 5000) * env(t, 0.004, 0.018), 0.8)
for v in range(3): r = rng(780 + v); t = T(0.35); f = 5200 + 900 * r.random(); save(f"brass_{v}", sum(np.sin(2 * np.pi * f * m * t) * env(t, 0.0004, 0.055 / m) for m in (1, 1.47, 2.09)) + sum(np.roll(np.sin(2 * np.pi * f * 1.02 * t) * env(t, 0.0004, 0.03), int(d * SR)) * 0.4 for d in (0.09, 0.15)), 0.5)
for v in range(3): r = rng(790 + v); t = T(0.26); x = band(r.standard_normal(len(t)), 900, 5200, 2) * np.exp(-((t - 0.085) / 0.028) ** 2); save(f"whizz_{v}", x + 0.8 * np.sin(2 * np.pi * np.cumsum(2600 - 1500 * np.clip((t - 0.03) / 0.12, 0, 1)) / SR) * np.exp(-((t - 0.085) / 0.022) ** 2), 0.7)
r = rng(799); t = T(0.5); save("land", band(r.standard_normal(len(t)), 60, 1400, 2) * env(t, 0.003, 0.07) + sweep(t, 130, 45, 0.02) * env(t, 0.002, 0.08), 0.85); t = T(0.9); save("body_fall", sum(np.roll(band(r.standard_normal(len(t)), 50, 900, 2) * env(t, 0.004, 0.06), int(d * SR)) * g for d, g in ((0, 1), (0.13, 0.7), (0.24, 0.4))), 0.85)

# ---- handling: every part is a chain of small clicks and scrapes
def clicks(name, seed, parts, length, peak=0.7):
    r = rng(seed); x = np.zeros(int(length * SR))
    for (when, hz, dec, g, scrape) in parts:
        t = T(max(0.06, scrape + 0.05)); c = band(r.standard_normal(len(t)), hz * 0.55, hz * 2.4, 2) * env(t, 0.0005, dec) + 0.6 * np.sin(2 * np.pi * hz * t) * env(t, 0.0004, dec * 1.3) + 0.3 * np.sin(2 * np.pi * hz * 1.71 * t) * env(t, 0.0004, dec); at(x, c, when, g)
        if scrape: s = T(scrape); at(x, band(r.standard_normal(len(s)), 1200, 6000, 2) * np.sin(np.pi * s / scrape) ** 1.2, when, g * 0.32)
    save(name, x, peak)
clicks("mag_out", 801, [(0, 2100, 0.008, 0.8, 0), (0.03, 900, 0.014, 0.6, 0.12), (0.15, 1500, 0.01, 0.5, 0)], 0.32); clicks("mag_in", 802, [(0, 1100, 0.012, 0.6, 0.09), (0.09, 700, 0.022, 1.0, 0), (0.105, 1900, 0.009, 0.7, 0)], 0.3); clicks("rack", 803, [(0, 1500, 0.010, 0.7, 0.10), (0.12, 1000, 0.018, 0.9, 0.05), (0.19, 760, 0.024, 1.0, 0)], 0.4)
clicks("pump", 804, [(0, 1250, 0.012, 0.8, 0.10), (0.11, 620, 0.026, 1.0, 0), (0.20, 1300, 0.012, 0.7, 0.09), (0.30, 560, 0.030, 1.1, 0)], 0.5); clicks("bolt", 805, [(0, 1900, 0.009, 0.7, 0), (0.12, 1200, 0.012, 0.7, 0.15), (0.29, 800, 0.022, 0.9, 0), (0.42, 1200, 0.012, 0.7, 0.14), (0.60, 950, 0.018, 1.0, 0)], 0.8); clicks("shell_in", 806, [(0, 1300, 0.010, 0.5, 0.08), (0.10, 1750, 0.010, 1.0, 0)], 0.25)
clicks("swap", 807, [(0, 480, 0.03, 0.5, 0.16), (0.17, 1300, 0.012, 0.8, 0)], 0.35, 0.5); clicks("dry", 808, [(0, 2300, 0.007, 1, 0)], 0.1, 0.5); clicks("bounce", 809, [(0, 1450, 0.022, 1.0, 0), (0.012, 2600, 0.012, 0.5, 0)], 0.2); clicks("throw", 810, [(0, 2500, 0.012, 0.8, 0), (0.05, 600, 0.03, 0.3, 0.2)], 0.4, 0.5); clicks("click", 811, [(0, 1700, 0.006, 1, 0), (0.018, 1100, 0.007, 0.5, 0)], 0.09, 0.45)

# ---- signals
def tone(parts, length, dec, name, peak=0.55): t = T(length); save(name, sum(np.where(t >= s, np.sin(2 * np.pi * f * (t - s)) + 0.25 * np.sin(4 * np.pi * f * (t - s)), 0) * env(np.maximum(t - s, 0), 0.002, dec) for s, f in parts), peak)
tone([(0, 1850)], 0.09, 0.014, "hit"); tone([(0, 1400), (0.05, 2100)], 0.28, 0.045, "kill"); tone([(0, 1480)], 0.13, 0.05, "beep"); tone([(0, 740), (0.14, 740), (0.28, 1108)], 0.8, 0.09, "planted"); tone([(0, 1108), (0.12, 880), (0.24, 1318)], 0.8, 0.10, "defused"); tone([(0, 660), (0.09, 990)], 0.3, 0.05, "radio")

# ---- harbour ambience and music, stereo, seamless loops
def loop(x, fade): n = int(fade * SR); a = x[:-n].copy(); k = np.linspace(0, 1, n)[:, None]; a[:n] = a[:n] * np.sqrt(k) + x[-n:] * np.sqrt(1 - k); return a
L = 26; t = T(L); r = rng(900); s = []
for c in range(2):
    slow = np.interp(t, np.linspace(0, L, 24), 0.35 + 0.65 * r.random(24)); w = band(r.standard_normal(len(t)), 80, 700, 1) * slow + 0.25 * band(r.standard_normal(len(t)), 900, 3000, 2) * slow ** 2; wash = np.clip(np.sin(2 * np.pi * t / 5.3 + c), 0, 1) ** 2 * band(r.standard_normal(len(t)), 300, 2200, 1) * 0.45; hum = 0.10 * sum(np.sin(2 * np.pi * f * t + c) / k for k, f in enumerate((49.7, 99.5, 149.3), 1)) * (0.8 + 0.2 * np.sin(2 * np.pi * t / 7.1)); s.append(w / np.abs(w).max() + wash / 4 + hum)
x = np.stack(s, 1)
for k in range(7):
    d = 1.5 + r.random() * (L - 6); p = r.random(); tt = T(1.6)
    if k < 3: g = sum(np.where(tt >= q, np.sin(2 * np.pi * np.cumsum(np.where(tt >= q, 1500 - 620 * np.clip((tt - q) / 0.22, 0, 1), 0)) / SR) * np.exp(-((tt - q - 0.1) / 0.075) ** 2), 0) for q in (0, 0.33, 0.66)) * 0.05   # gulls
    else: g = sum(np.sin(2 * np.pi * f * tt) * env(tt, 0.002, 0.45 * 200 / f) for f in (187, 331, 522)) * 0.055   # distant steel
    for c in range(2): at(x[:, c], g, d, p if c else 1 - p)
save("ambience", loop(x, 3.0), 0.5, True)

def pad_note(f, sec, bright, seed):
    t = T(sec); r = rng(seed); e = np.clip(t / 1.4, 0, 1) * np.clip((sec - t) / 1.8, 0, 1); y = np.zeros((len(t), 2))
    for c in range(2):
        for d in (-0.004, 0.0, 0.0046): ph = 2 * np.pi * f * (1 + d * (1 if c else -1)) * t + r.random() * 6; y[:, c] += sum(np.sin(ph * h) * bright ** (h - 1) / h for h in range(1, 7))
    return y * e[:, None]
def drum(f0, f1, dec, noise, seed): t = T(0.9); r = rng(seed); return sweep(t, f0, f1, 0.03) * env(t, 0.002, dec) + noise * band(r.standard_normal(len(t)), 200, 2600, 2) * env(t, 0.001, 0.04)
N = lambda m: 440 * 2 ** ((m - 69) / 12)
def music(name, bpm, bars, chords, drums, bright, pulse, seed):
    beat = 60 / bpm; bar = beat * 4; length = bars * bar; x = np.zeros((int((length + 3) * SR), 2)); r = rng(seed)
    for b in range(0, bars, 2):
        ch = chords[(b // 2) % len(chords)]
        for i, m in enumerate(ch): y = pad_note(N(m), bar * 2 + 1.6, bright, seed + b * 10 + i); at(x[:, 0], y[:, 0], b * bar, 0.16); at(x[:, 1], y[:, 1], b * bar, 0.16)
        bass = pad_note(N(ch[0] - 12), bar * 2 + 0.8, 0.35, seed + b); [at(x[:, c], bass[:, c], b * bar, 0.24) for c in (0, 1)]
    for b in range(bars):
        for q in range(16):
            when = b * bar + q * beat / 4
            if pulse and q % 2 == 0: ch = chords[(b // 2) % len(chords)]; tt = T(0.5); n = N(ch[(q // 2) % len(ch)] + 12); p = (np.sin(2 * np.pi * n * tt) + 0.4 * np.sin(4 * np.pi * n * tt)) * env(tt, 0.004, 0.11); pan = 0.5 + 0.32 * math.sin(q); at(x[:, 0], p, when, pulse * (1 - pan)); at(x[:, 1], p, when, pulse * pan)
            if drums and q in drums[b % len(drums)]: d = drum(140, 46, 0.22, 0.5, seed + q) if q % 8 == 0 else drum(210, 84, 0.12, 0.8, seed + q); [at(x[:, c], d, when, 0.55 if q % 8 == 0 else 0.34) for c in (0, 1)]
    n = int(length * SR); x[:len(x) - n] += x[n:] ; x = x[:n]; save(name, np.tanh(1.15 * x), 0.7, True)
music("music_menu", 76, 16, [(45, 52, 57, 60), (41, 48, 57, 60), (48, 55, 60, 64), (43, 50, 55, 59)], [(0, 6, 8), (0, 8, 11)], 0.42, 0.10, 11); music("music_tension", 116, 8, [(40, 47, 52, 55), (41, 48, 53, 56)], [(0, 3, 6, 8, 11, 14)], 0.30, 0.13, 12)
def sting(name, notes, seed): x = np.zeros((int(3.4 * SR), 2)); [[at(x[:, c], pad_note(N(m), 2.6, 0.5, seed + i)[:, c], i * 0.11, 0.3) for c in (0, 1)] for i, m in enumerate(notes)]; d = drum(150, 42, 0.4, 0.7, seed); [at(x[:, c], d, 0, 0.8) for c in (0, 1)]; save(name, np.tanh(x), 0.7)
sting("sting_win", (57, 64, 69, 73, 76), 31); sting("sting_lose", (57, 60, 63, 56), 32); sting("sting_round", (52, 59), 33)
print("AUDIO_OK", len(report)); print("  ".join(report))
