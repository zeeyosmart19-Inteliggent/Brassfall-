"""Original decals: puddles, stains, cracks, wear, painted signs, bullet holes, plus smoke and flash sprites. All computed, no photos.
Run: Blender -b --factory-startup --python decals.py -- <outDir>"""
import bpy, numpy as np, os, sys
out = sys.argv[sys.argv.index("--") + 1]; os.makedirs(out, exist_ok=True)
def save(name, rgba):
    h, w = rgba.shape[:2]; im = bpy.data.images.new(name, w, h, alpha=True); im.colorspace_settings.name = "Non-Color"; im.alpha_mode = "STRAIGHT" if name.endswith("BaseColor") else "CHANNEL_PACKED"
    im.pixels.foreach_set(np.clip(rgba, 0, 1).astype(np.float32).ravel()); im.filepath_raw = f"{out}/{name}.png"; im.file_format = "PNG"; im.save(); bpy.data.images.remove(im)
def noise(n, beta, seed, lo=0, stretch=(1, 1)):
    """Fractal noise, 0 to 1, repeats at the edges."""
    r = np.random.default_rng(seed); fy = np.fft.fftfreq(n)[:, None] * n * stretch[1]; fx = np.fft.rfftfreq(n)[None] * n * stretch[0]; f = np.hypot(fx, fy); a = np.where(f > lo, np.maximum(f, 1e-6) ** -beta, 0); a[0, 0] = 0
    x = np.fft.irfft2(np.fft.rfft2(r.standard_normal((n, n))) * a, s=(n, n)); s = np.sort(x.ravel()); return np.clip((x - s[len(s) // 200]) / (s[-len(s) // 200] - s[len(s) // 200]), 0, 1)
def step(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def grid(n): y, x = np.mgrid[0:n, 0:n]; return (x + 0.5) / n * 2 - 1, (y + 0.5) / n * 2 - 1
def normal(h, strength):
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength; gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength; l = np.sqrt(gx * gx + gy * gy + 1); return np.dstack([-gx / l * .5 + .5, -gy / l * .5 + .5, 1 / l * .5 + .5, np.ones_like(l)])
def decal(name, colour, alpha, height=None, strength=30, smooth=0.3, metal=0.0, ao=1.0, mask=None):
    n = alpha.shape[0]; one = np.ones((n, n)); c = colour if isinstance(colour, np.ndarray) else np.dstack([one * v for v in colour]); save(name + "_BaseColor", np.dstack([c, alpha]))
    if height is not None: save(name + "_Normal", normal(height, strength))
    save(name + "_Mask", np.dstack([one * metal, one * ao, alpha if mask is None else mask, one * smooth]))
def mix(a, b, t): return np.dstack([a[i] * (1 - t) + b[i] * t for i in range(3)])
N = 2048; X, Y = grid(N); R = np.hypot(X, Y); edge = 1 - step(0.72, 0.98, np.maximum(abs(X), abs(Y)))
for k in range(2):      # standing water: mirror-smooth centre, damp darker rim
    f = 0.75 * noise(N, 1.9, 10 + k) + 0.95 * (0.62 - R); damp = step(0.18, 0.34, f) * edge; water = step(0.30, 0.36, f) * edge
    decal(f"puddle_{k}", (0.045, 0.043, 0.04), damp * 0.62 + water * 0.16, np.zeros((N, N)), 1, 0.45 + 0.52 * water, 0, 1, np.maximum(damp * 0.8, water)); 
f = noise(N, 1.8, 21); drops = step(0.80, 0.86, noise(N, 1.1, 22, 14)); a = np.clip(step(0.42, 0.70, 0.75 * f + 0.85 * (0.72 - R)) * 0.75 + drops * step(0.3, 0.6, 1 - R) * 0.6, 0, 1) * edge; decal("oil", (0.018, 0.016, 0.014), a * 0.9, None, 0, 0.62)
f = noise(N, 1.6, 31, 0, (0.35, 1)); track = np.exp(-((X - 0.1 * np.sin(Y * 2)) / 0.13) ** 2 / 2) + np.exp(-((X - 0.62 - 0.1 * np.sin(Y * 2)) / 0.13) ** 2 / 2) * 0.8; tread = 0.65 + 0.35 * (np.sin(Y * 190 + np.sin(X * 60) * 2) > -0.2); decal("tyres", (0.03, 0.028, 0.026), np.clip(track * tread * step(0.25, 0.7, f), 0, 1) * 0.6 * edge, None, 0, 0.35)
v = abs(noise(N, 1.75, 41) - 0.5); crack = 1 - step(0.0015, 0.008, v + 0.012 * step(0.55, 0.8, noise(N, 1.7, 42))); crumble = (1 - step(0.01, 0.05, v)) * step(0.5, 0.8, noise(N, 1.0, 43, 20)); decal("cracks", (0.03, 0.028, 0.025), np.clip(crack + crumble * 0.45, 0, 1) * edge, -crack - crumble * 0.4, 6, 0.12, 0, 1)
s = noise(N, 1.2, 51, 0, (0.035, 1)); fall = step(-1.0, 0.9, Y); a = step(0.55, 0.85, s) * step(0.25, 0.75, noise(N, 1.7, 52)) * (1 - step(0.85, 0.98, abs(X))) * np.where(Y > 0.9, 1 - step(0.9, 0.99, Y), 1) * fall; decal("streaks", mix((0.20, 0.085, 0.03), (0.07, 0.035, 0.018), noise(N, 1.5, 53)), a * 0.85, None, 0, 0.25)
g = noise(N, 1.5, 61); a = step(0.0, 1.0, -Y * 0.9 + (g - 0.5) * 1.1) * (1 - step(0.86, 0.99, abs(X))); decal("grime", (0.06, 0.052, 0.042), a * 0.8, None, 0, 0.15)
g = noise(N, 1.4, 71); a = step(0.12, 0.55, g) * (1 - step(0.80, 0.98, R + (g - 0.5) * 0.3)); decal("sand", mix((0.32, 0.27, 0.20), (0.18, 0.15, 0.115), noise(N, 0.9, 72, 30)), a * 0.7, noise(N, 1.0, 73, 20), 3, 0.08)
wear = step(0.22, 0.42, noise(N, 1.15, 81)) * (1 - 0.85 * (1 - step(0.004, 0.02, abs(noise(N, 1.7, 82) - 0.5))))
decal("line_yellow", (0.62, 0.36, 0.035), (abs(X) < 0.8) * wear * 0.92, None, 0, 0.3)
stripes = (np.mod((X + Y) * 4, 1) < 0.5).astype(float); decal("hazard", mix((0.62, 0.36, 0.035), (0.02, 0.02, 0.02), stripes), (abs(X) < 0.97) * (abs(Y) < 0.97) * wear * 0.95, None, 0, 0.35)
sc = bpy.context.scene
def text(words, size, w=2048):
    """Lettering as an array, stencilled: narrow bridges cut through every letter."""
    bpy.ops.object.select_all(action="SELECT"); bpy.ops.object.delete(); cu = bpy.data.curves.new("t", "FONT"); cu.body = words; cu.align_x = "CENTER"; cu.align_y = "CENTER"; cu.offset = 0.018; cu.space_line = 0.9; o = bpy.data.objects.new("t", cu); sc.collection.objects.link(o)
    m = bpy.data.materials.new("e"); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); e = nt.nodes.new("ShaderNodeEmission"); q = nt.nodes.new("ShaderNodeOutputMaterial"); nt.links.new(e.outputs[0], q.inputs[0]); cu.materials.append(m)
    bpy.context.view_layer.update(); sz = max(o.dimensions.x, o.dimensions.y) * size; c = bpy.data.cameras.new("c"); c.type = "ORTHO"; c.ortho_scale = sz; k = bpy.data.objects.new("c", c); k.location = (0, 0, 5); sc.collection.objects.link(k); sc.camera = k
    sc.render.resolution_x = sc.render.resolution_y = w; sc.render.film_transparent = True; sc.view_settings.view_transform = "Raw"; sc.render.filepath = out + "/_t.png"; sc.render.image_settings.file_format = "PNG"; sc.render.image_settings.color_mode = "RGBA"; bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(out + "/_t.png"); a = np.empty(w * w * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); os.remove(out + "/_t.png"); return a.reshape(w, w, 4)[..., 3]
sc.render.engine = next(e for e in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT", "CYCLES") if e in [i.identifier for i in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] or e != "CYCLES")
for name, words, size, col in (("sign_dock9", "DOCK\n9", 1.15, (0.75, 0.73, 0.68)), ("sign_a", "A", 1.5, (0.75, 0.73, 0.68)), ("sign_b", "B", 1.5, (0.75, 0.73, 0.68)), ("sign_c", "C", 1.5, (0.75, 0.73, 0.68)), ("sign_keepclear", "KEEP\nCLEAR", 1.15, (0.62, 0.36, 0.035)), ("sign_load", "MAX LOAD\n8 T", 1.15, (0.75, 0.73, 0.68)), ("sign_ship", "MARISKA VOLL", 1.1, (0.72, 0.71, 0.66)), ("sign_hardhat", "HARD HATS\nBEYOND THIS POINT", 1.1, (0.55, 0.05, 0.03))):
    a = text(words, size); decal(name, col, a * wear * 0.93, None, 0, 0.35)
# bullet holes, 1024
N = 1024; X, Y = grid(N); T = np.arctan2(Y, X); R = np.hypot(X, Y)
for k in range(3):
    j = noise(N, 1.4, 100 + k); r = R + (j - 0.5) * 0.28; hole = 1 - step(0.10, 0.15, r); chip = 1 - step(0.34, 0.42, r); dust = (1 - step(0.4, 0.95, r)) * 0.6; h = -chip * (0.7 - r) * 1.2 - hole * 0.8 + chip * noise(N, 0.9, 110 + k, 12) * 0.12
    decal(f"hole_concrete_{k}", mix((0.42, 0.41, 0.385), (0.03, 0.028, 0.026), np.clip(hole + chip * 0.15, 0, 1)), np.clip(chip * 0.95 + dust * 0.5, 0, 1), h, 14, 0.08)
    spokes = step(0.55, 0.9, noise(N, 1.2, 120 + k)); r = R + (j - 0.5) * 0.05; hole = 1 - step(0.115, 0.14, r); lip = np.exp(-((r - 0.18) / 0.045) ** 2); bare = 1 - step(0.20, 0.30, r + spokes * 0.08); ring = (1 - step(0.25, 0.62, r)) * 0.45
    decal(f"hole_metal_{k}", mix(mix((0.05, 0.048, 0.045), (0.56, 0.55, 0.53), bare).transpose(2, 0, 1), (0.008, 0.008, 0.008), hole), np.clip(bare + hole + ring, 0, 1), lip * 0.8 - hole * 1.2 - (1 - step(0.1, 0.5, r)) * 0.5, 16, np.where(hole > 0.5, 0.1, 0.62), bare * (1 - hole))
    g = noise(N, 1.1, 130 + k, 0, (1, 0.08)); r = np.hypot(X * (1.6 - 0.9 * g), Y); hole = 1 - step(0.10, 0.15, R + (j - .5) * .06); split = 1 - step(0.16, 0.36, np.hypot(X * 0.45, Y * 1.9) + (g - 0.5) * 0.35)
    decal(f"hole_wood_{k}", mix((0.42, 0.28, 0.15), (0.03, 0.02, 0.013), np.clip(hole + (g < 0.3) * split * 0.5, 0, 1)), np.clip(split + hole, 0, 1), -split * (0.5 + 0.5 * g) - hole, 12, 0.12)
    r = R + (noise(N, 1.3, 140 + k) - 0.5) * 0.7; pool = 1 - step(0.30, 0.36, r); sp = step(0.83, 0.86, noise(N, 1.0, 150 + k, 9)) * (1 - step(0.55, 0.95, R)); decal(f"blood_{k}", (0.13, 0.006, 0.005), np.clip(pool + sp, 0, 1) * 0.94, pool * 0.3 + sp * 0.2, 4, 0.72)
r = R + (noise(N, 1.4, 160) - 0.5) * 0.5; decal("scorch", (0.012, 0.011, 0.010), (1 - step(0.1, 0.85, r)) * 0.92, None, 0, 0.06)
# smoke: 4x4 different puffs. RG = surface direction, B = self shadow, A = density
n = 512; sheet = np.zeros((2048, 2048, 4)); x, y = grid(n); z2 = np.clip(1 - (x * x + y * y) / 0.62, 0, 1)
for i in range(16):
    d = noise(n, 1.55, 200 + i); fine = noise(n, 1.0, 230 + i, 5); body = np.sqrt(z2) * 0.95 + (d - 0.5) * 1.05 + (fine - 0.5) * 0.22; a = step(0.18, 0.95, body) * step(0, 0.25, z2); h = body; nn = normal(h, 24 / 1.0); s = np.clip(0.45 + 0.55 * (0.6 * d + 0.4 * fine) + 0.15 * y, 0, 1); sheet[(3 - i // 4) * n:(4 - i // 4) * n, (i % 4) * n:(i % 4 + 1) * n] = np.dstack([nn[..., 0] * 0.6 + 0.4 * (x * 0.5 + 0.5), nn[..., 1] * 0.6 + 0.4 * (y * 0.5 + 0.5), s, a])
save("fx_smoke", sheet)
sheet = np.zeros((1024, 1024, 4)); x, y = grid(512)
for i in range(4):      # muzzle flash seen from behind and the side
    rg = np.random.default_rng(300 + i); t = np.arctan2(y, x); r = np.hypot(x, y); arms = sum(np.exp(-((np.angle(np.exp(1j * (t - a))) / w) ** 2)) * l for a, w, l in zip(rg.uniform(-3.1, 3.1, 7), rg.uniform(0.10, 0.24, 7), rg.uniform(0.45, 1.0, 7))); nn = noise(512, 1.4, 310 + i); b = np.exp(-(r / 0.16) ** 2) * 1.6 + np.exp(-r * 4.6 / (0.25 + arms)) * (0.55 + 0.9 * nn); b = b * (1 - step(0.75, 0.98, r)); sheet[(1 - i // 2) * 512:(2 - i // 2) * 512, (i % 2) * 512:(i % 2 + 1) * 512] = np.dstack([np.clip(b * 1.3, 0, 1), np.clip(b ** 1.5 * 0.95, 0, 1), np.clip(b ** 2.6 * 0.7, 0, 1), np.clip(b, 0, 1)])
save("fx_flash", sheet); x, y = grid(128); b = np.exp(-(x / 0.22) ** 2) * (1 - step(0.5, 1, abs(y))); save("fx_streak", np.dstack([b, b, b, b])); print("DECALS_OK", len(os.listdir(out)))
