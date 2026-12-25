"""Sounds of the firebomb, the stun grenade and the sensor. Run with Blender's python: devices.py <outDir>"""
import numpy as np, sys, wave
OUT = sys.argv[1]; SR = 48000; r = np.random.default_rng(77)
def T(s): return np.arange(int(s * SR)) / SR
def band(x, lo, hi, o=3):
    f = np.fft.rfftfreq(len(x), 1 / SR); g = 1 / np.sqrt(1 + (lo / np.maximum(f, 1e-3)) ** (2 * o)) / np.sqrt(1 + (f / hi) ** (2 * o)); return np.fft.irfft(np.fft.rfft(x) * g, len(x))
def save(n, x, peak):
    x = x - x.mean(); x = x / np.abs(x).max() * peak; k = 960; x[-k:] *= np.linspace(1, 0, k); w = wave.open(f"{OUT}/{n}.wav", "wb"); w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype("<i2").tobytes()); print(n, round(len(x) / SR, 2))
def crackle(t, rate, seed):
    q = np.random.default_rng(seed); x = np.zeros(len(t))
    for at in np.flatnonzero(q.random(len(t)) < rate / SR): n = min(int(q.uniform(0.001, 0.009) * SR), len(t) - at); x[at:at + n] += q.standard_normal(n) * np.exp(-np.arange(n) / (n / 4 + 1)) * q.uniform(0.2, 1) ** 2
    return x
def noise(t): return r.standard_normal(len(t))
def slow(t, hz): return np.interp(t, np.arange(0, t[-1] + 1 / hz, 1 / hz), r.uniform(0.55, 1, int(t[-1] * hz) + 2)[:len(np.arange(0, t[-1] + 1 / hz, 1 / hz))])
t = T(1.6); glass = sum(np.sin(2 * np.pi * h * t + p) * np.exp(-np.maximum(t - d, 0) / 0.04) * (t > d) * a for h, p, d, a in zip(r.uniform(2600, 9000, 26), r.uniform(0, 6, 26), r.uniform(0, 0.12, 26), r.uniform(0.1, 0.5, 26)))
save("fire_start", 0.35 * glass / 3 + band(noise(t), 90, 900) * np.clip(t / 0.09, 0, 1) * np.exp(-np.maximum(t - 0.12, 0) / 0.38) * 3 + 0.5 * crackle(t, 60, 1), 0.9)
t = T(7.4); save("fire_burn", (band(noise(t), 60, 420) * 2.2 * slow(t, 7) + band(noise(t), 500, 3200) * 0.35 * slow(t, 11) + 0.9 * crackle(t, 34, 2)) * np.clip(t / 0.4, 0, 1) * np.clip((7.4 - t) / 1.4, 0, 1), 0.7)
t = T(1.3); save("stun_pop", np.tanh(2.4 * (band(noise(t), 60, 700) * np.exp(-t / 0.09) * 3 + band(noise(t), 1500, 9000) * np.exp(-t / 0.012) + np.sin(2 * np.pi * (48 * t + 3.2 * (1 - np.exp(-t / 0.05)))) * np.exp(-t / 0.22))), 0.92)
t = T(0.34); save("sensor_ping", np.sin(2 * np.pi * 2350 * t) * np.exp(-t / 0.05) + 0.6 * np.sin(2 * np.pi * 3130 * np.maximum(t - 0.09, 0)) * np.exp(-np.maximum(t - 0.09, 0) / 0.06) * (t > 0.09), 0.5)
t = T(0.12); save("fire_click", band(noise(t), 1200, 6000) * np.exp(-t / 0.008), 0.5)
