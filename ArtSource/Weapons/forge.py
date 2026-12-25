"""Building blocks for whole guns, on top of kit.py. arsenal.py puts them together. Barrel +Y, up +Z, metres, trigger at y = 0.
Every block keeps to the places where the hands are: the grip under y -0.043, and a handguard that ends 17 mm below the bore line."""
UP, FWD, BACK, RIGHT, LEFT = (0, 0, 1), (0, 1, 0), (0, -1, 0), (1, 0, 0), (-1, 0, 0)
RIG = dict(action="Auto", sight=0.077, eye=0.34, muzzle=0.53, bore=0.016, port=(0.018, 0.026, 0.038), travel=0.055, left=0.27, butt=-0.338, glass=False, arms="CorvaneAR1", brass=0.044)
def wood(colors, rough=(0.30, 0.46), checker=False):
    """Oiled wood: long fibres, darker rings and pores, worn paler on the edges."""
    def build(nt, b):
        co = nt.nodes.new("ShaderNodeTexCoord").outputs["Object"]; fibre = noise(nt, 1.0, 9, stretched(nt, co, (260, 9, 170), (0.05, 0, 0.04))).outputs[0]; rings = noise(nt, 1.0, 4, stretched(nt, co, (60, 5, 46), (0.08, 0.2, 0.05))).outputs[0]
        base = mix(nt, ramp(nt, fibre, [(0.36, (0, 0, 0)), (0.64, (1, 1, 1))]).outputs[0], colors[0], ramp(nt, rings, [(0.36, colors[1]), (0.50, colors[2]), (0.60, colors[1])]).outputs[0]); surface(nt, b, co, base, 0.5, rough, 0.55, [min(1, x * 1.7 + 0.03) for x in colors[2]], 420, 0.00012 if not checker else 0.0006, 1.0, checker)
    return build
WOOD = globals().get("WOOD", [(0.050, 0.018, 0.008), (0.140, 0.056, 0.022), (0.235, 0.105, 0.043)]); nodes_mat("P12_Wood", wood(WOOD)); nodes_mat("P12_Checker", wood([tuple(x * 0.75 for x in c) for c in WOOD], (0.45, 0.6), True))
def both(f): [f(s) for s in (-1, 1)]

# ---- Receivers ----
def port_and_bolt(u, y0, y1, z0, z1, hw, style="round"):
    """The opening on the right with the bolt behind it, extractor and pin."""
    cut(u, prism("cut_port", stadium(y0, y1, z0, z1, 5), 0.0130, "P12_Steel", 0, x=hw - 0.0025)); m = (z0 + z1) / 2; h = (z1 - z0) / 2 + 0.0022
    if style == "round": b = lathe("Bolt", [(y0 - 0.030, 0.0001), (y0 - 0.030, h), (y1 - 0.006, h), (y1 - 0.004, h - 0.0012), (y1 - 0.0005, h - 0.0012), (y1 - 0.0005, 0.0001)], "P12_Steel", m, seg=48)
    else: b = prism("Bolt", box(y0 - 0.030, y1 - 0.001, m - h, m + h), hw * 1.36, "P12_Steel", 0.0022)
    return m, h, b
def bolt_trim(y0, y1, m, x): prism("Bolt", box(y1 - 0.046, y1 - 0.005, m + 0.0002, m + 0.0038), 0.0022, "P12_Blued", 0.0005, x=x); rollpin((x + 0.0006, y1 - 0.0270, m + 0.0020), RIGHT, 0.0011)

def upper_mono(y0=-0.1285, y1=0.136, top=0.0478, hw=0.0171, mat="P12_Paint", BZ=0.016, port=(0.002, 0.074), lights=5, assist=True, cover=True, step=0.0):
    """Machined one-piece upper with port cover, deflector and forward assist."""
    k = hw / 0.0171; u = xsec("Upper", [(0.0080 * k, top), (0.0112 * k, top - 0.001), (0.0138 * k, top - 0.0058 - step), (0.0162 * k, 0.0370 - step), (hw, 0.0310), (hw, 0.0140), (hw - 0.0008, 0.0075), (hw - 0.0021, 0.0024)], 0, 0, mat, 0.0011, [(y0, 0.90, 0.97), (y0 + 0.0045, 1, 1), (y1 - 0.004, 1, 1), (y1, 0.93, 0.98)], 0.024)
    m, h, b = port_and_bolt(u, port[0], port[1], BZ - 0.001, BZ + 0.0195, hw); bore(u, (0, y1 - 0.016, BZ), FWD, 0.0135, 0.03); cut(u, prism("cut_track", box(port[0] - 0.026, port[1] + 0.022, 0.0250, 0.0300), 0.0100, "P12_Steel", 0, x=-hw + 0.0006))
    for i in range(lights): a = y0 + 0.0245 + i * 0.0125; cut(u, prism("cut_light", [(a, 0.0120), (a + 0.005, 0.0120), (a + 0.016, 0.0330), (a + 0.011, 0.0330)], 0.0018, "P12_Steel", 0, x=-hw))
    bake_down(u, 34); bake_down(b, 34); bolt_trim(port[0], port[1], m, hw - 0.0061)
    if cover: p0, p1 = port; prism("PortCover", smooth([(p0 - 0.002, 0.0130), (p0 - 0.002, -0.0040), (p0 + 0.002, -0.0062), (p1 - 0.004, -0.0062), (p1 + 0.001, -0.0040), (p1 + 0.001, 0.0130)], 3), 0.0013, mat, 0.0005, x=hw + 0.0021); prism("PortRib", box(p0 + 0.008, p1 - 0.009, 0.0010, 0.0032), 0.0010, mat, 0.0004, x=hw + 0.0031); rod("PortRod", (hw + 0.0009, p0 - 0.008, 0.0136), (hw + 0.0009, p1 + 0.008, 0.0136), 0.0012, 0.0012, "P12_Steel", 14); coil("PortSpring", (hw + 0.0009, p0 + 0.028, 0.0136), (hw + 0.0009, p0 + 0.044, 0.0136), 0.0018, 0.00035, 9)
    d = prism("Deflector", [(port[0] - 0.025, 0.0150), (port[0] - 0.005, 0.0150), (port[0] - 0.0035, 0.0190), (port[0] - 0.0035, 0.0350), (port[0] - 0.007, 0.0370), (port[0] - 0.021, 0.0290)], 0.0100, mat, 0.0016, x=hw + 0.0009)
    if assist: place(turned("Assist", [(-0.012, 0.0062), (0.010, 0.0062), (0.0105, 0.0050), (0.0140, 0.0050), (0.0145, 0.0066, 1), (0.0205, 0.0066, 1), (0.0215, 0.0056), (0.0215, 0.0001)], "P12_Blued", 24, 0.08), (hw - 0.0036, port[0] - 0.042, 0.0260), (0.45, -0.89, 0))
    return m
def charging_left(x, y, z, r=0.0052, mat="P12_Blued"): place(turned("Charging", [(-0.006, r * 0.7), (0.004, r * 0.7), (0.0045, r, 1), (0.0130, r, 1), (0.0142, r * 0.8), (0.0142, 0.0001)], "P12_Steel", 20, 0.09), (-x, y, z), LEFT); prism("Charging", stadium(y - 0.0075, y + 0.0075, z - 0.0023, z + 0.0023, 6), 0.0040, mat, 0.0006, x=-x + 0.0002)
def charging_right(x, y, z, long=0.026, r=0.0070): place(turned("Charging", [(-0.0080, 0.0042), (0.0030, 0.0042), (0.0036, r * 0.9, 1), (long, r, 1), (long + 0.0025, r * 0.8), (long + 0.0025, 0.0001)], "P12_Steel", 20, 0.08), (x, y, z), RIGHT)
def charging_rear(y, z, mat="P12_Blued"):
    prism("Charging", [(y - 0.014, z - 0.004), (y - 0.014, z + 0.004), (y + 0.005, z + 0.004), (y + 0.005, z - 0.004)], 0.0135, mat, 0.0012); prism("Charging", box(y - 0.0130, y - 0.0020, z - 0.0035, z + 0.0035), 0.0340, mat, 0.0018)
    for k in range(5): prism("Charging", box(y - 0.0122 + k * 0.0021, y - 0.0112 + k * 0.0021, z - 0.0041, z + 0.0041), 0.0345, mat, 0.0003)

def upper_stamped(y0=-0.130, y1=0.128, top=0.0500, hw=0.0180, mat="P12_Paint", BZ=0.018, port=(0.000, 0.078), ribs=7, low=-0.0190, mid=0.0230):
    """Folded sheet steel: a box with pressed lines and rivets, and a rounded, ribbed cover on top."""
    u = xsec("Upper", [(hw, mid), (hw, low + 0.004), (hw - 0.003, low)], y0, y1, mat, 0.0014, zc=0.0); m, h, b = port_and_bolt(u, port[0], port[1], BZ - 0.004, BZ + 0.010, hw, "square")
    both(lambda s: cut(u, prism("cut_press", smooth([(y0 + 0.020, -0.0040), (y0 + 0.060, -0.0100), (y0 + 0.085, -0.0095), (y0 + 0.085, -0.0070), (y0 + 0.060, -0.0072), (y0 + 0.020, -0.0012)], 3, True), 0.0016, "P12_Steel", 0.0004, x=s * hw))); bake_down(u, 34); bake_down(b, 34); bolt_trim(port[0], port[1], m, hw * 0.68)
    c = xsec("Cover", smooth([(0.0010, top), (0.0100, top - 0.0016), (hw - 0.0022, top - 0.0090), (hw - 0.0004, mid + 0.003), (hw - 0.0004, mid - 0.001)], 4), 0, 0, mat, 0.0006, [(y0 + 0.002, 0.93, 0.95), (y0 + 0.008, 1, 1), (y1 - 0.030, 1, 1), (y1 - 0.028, 0.985, 0.99)], mid); cut(c, prism("cut_open", box(port[0] - 0.002, port[1] + 0.002, mid - 0.004, BZ + 0.0135), 0.0200, "P12_Steel", 0, x=hw)); bake_down(c, 30)
    for k in range(ribs): y = y0 + 0.022 + k * (y1 - y0 - 0.075) / max(1, ribs - 1); xsec("CoverRib", smooth([(0.0010, top + 0.0011), (0.0102, top - 0.0005), (hw - 0.0018, top - 0.0084), (hw + 0.0002, mid + 0.010)], 4), 0, 0, mat, 0.0004, [(y, 0.98, 0.985), (y + 0.0016, 1, 1), (y + 0.0044, 1, 1), (y + 0.0060, 0.98, 0.985)], mid)
    for y in (y0 + 0.010, y0 + 0.022, 0.030, y1 - 0.022, y1 - 0.010):
        for z in (low + 0.0075, mid - 0.0060) if y > y1 - 0.03 or y < y0 + 0.015 else (low + 0.0075,): both(lambda s: place(lathe("Rivet", [(-0.001, 0.0030), (0.0002, 0.0030), (0.0010, 0.0025), (0.0015, 0.0013), (0.0016, 0.0001)], "P12_Steel", seg=20), (s * hw, y, z), (s, 0, 0)))
    disc("CoverCatch", (0, y0 + 0.001, mid + 0.010), BACK, 0.0052, "P12_Steel", 0.0016); return m

def upper_tube(y0=-0.132, y1=0.126, r=0.0205, z=0.020, mat="P12_Paint", BZ=0.018, port=(0.006, 0.066), vents=0, track=True, end=True):
    """Round receiver tube with end cap, handle slot and pressed rings."""
    ring = [(r * math.sin(a), z + r * math.cos(a)) for a in ((i + 0.5) * math.pi / 22 for i in range(22))]; t = xsec("Upper", ring, 0, 0, mat, 0, [(y0, 0.93, 0.93), (y0 + 0.003, 1, 1), (y1 - 0.003, 1, 1), (y1, 0.94, 0.94)], z); m, h, b = port_and_bolt(t, port[0], port[1], z - 0.0085, z + 0.0105, r - 0.001); bore(t, (0, y1 - 0.014, BZ), FWD, 0.0105, 0.03)
    if track: cut(t, prism("cut_track", stadium(port[0], port[1] + 0.036, z + 0.0085, z + 0.0135, 4), 0.0140, "P12_Steel", 0, x=-r))
    for y in (y0 + 0.016, y0 + 0.036): both(lambda s: cut(t, prism("cut_ring", box(y, y + 0.0016, z - r * 0.8, z + r * 0.8), r * 0.20, "P12_Steel", 0, x=s * r)))
    bake_down(t, 30); bake_down(b, 34); bolt_trim(port[0], port[1], m, r * 0.62)
    if end: turned("EndCap", [(y0 - 0.0100, 0.0001), (y0 - 0.0100, r * 0.80), (y0 - 0.0080, r * 0.96, 1), (y0 + 0.0040, r * 1.04, 1), (y0 + 0.0060, r * 0.98), (y0 + 0.0060, r * 0.9)], "P12_Blued", 30, 0.05).location.z = z
    return m

def upper_slab(y0=-0.128, y1=0.134, top=0.0470, hw=0.0168, mat="P12_Paint", BZ=0.016, port=(0.002, 0.074), low=0.0024, lines=3, slant=0.012):
    """Flat machined block with bevelled shoulders and long shallow lines."""
    u = xsec("Upper", [(0.0095, top), (hw, top - 0.0080), (hw, low + 0.004), (hw - 0.002, low)], 0, 0, mat, 0.0013, [(y0, 0.86, 0.90), (y0 + slant, 1, 1), (y1 - 0.004, 1, 1), (y1, 0.92, 0.97)], 0.020); m, h, b = port_and_bolt(u, port[0], port[1], BZ - 0.001, BZ + 0.0175, hw, "square"); bore(u, (0, y1 - 0.016, BZ), FWD, 0.0130, 0.03); cut(u, prism("cut_track", box(port[0] - 0.020, port[1] + 0.030, 0.0265, 0.0310), 0.0100, "P12_Steel", 0, x=-hw + 0.0006))
    for k in range(lines): both(lambda s: cut(u, prism("cut_line", [(y0 + 0.018 + k * 0.009, low + 0.004), (y0 + 0.021 + k * 0.009, low + 0.004), (y0 + 0.033 + k * 0.009, top - 0.012), (y0 + 0.030 + k * 0.009, top - 0.012)], 0.0016, "P12_Steel", 0, x=s * hw)))
    bake_down(u, 34); bake_down(b, 34); bolt_trim(port[0], port[1], m, hw * 0.68); prism("Kicker", [(port[0] - 0.018, 0.0170), (port[0] - 0.004, 0.0170), (port[0] - 0.003, 0.0330), (port[0] - 0.010, 0.0330)], 0.0050, "P12_Blued", 0.0012, x=hw + 0.0008); return m

def lower(my=0.0635, md=0.044, mw=0.0215, w=0.0300, deep=0.0490, mat="P12_Paint", y0=-0.1285, flare=True, ribs=7, panel=True, front=0.1200, top=0.0030):
    """Frame below the receiver, with the magazine well around the magazine at my."""
    a, b = my - md / 2 - 0.0075, my + md / 2 + 0.0075; pts = smooth([(y0, top), (y0 - 0.0005, -0.0030), (y0 + 0.0105, -0.0085), (-0.094, -0.0200), (-0.080, -0.0212)], 4)
    if my > 0: pts += smooth([(min(a - 0.010, 0.026), -0.0212), (a - 0.0005, -0.0250), (a - 0.0002, -0.6 * deep - 0.012), (a, -deep)], 4) + smooth([(b, -deep), (b + 0.001, -0.6 * deep - 0.012), (b + 0.005, -0.0200), (max(b + 0.017, front - 0.008), -0.0090), (front, top)], 4)
    else: pts += smooth([(0.030, -0.0212), (0.060, -0.0190), (front - 0.010, -0.0100), (front, top)], 4)
    l = prism("Lower", pts, w, mat, 0.0016)
    if my > 0: cut(l, prism("cut_well", box(my - md / 2 - 0.0012, my + md / 2 + 0.0012, -0.080, -0.010), mw + 0.0012, "P12_Steel", 0))
    if panel and my > 0: both(lambda s: cut(l, prism("cut_panel", [(a + 0.006, -deep + 0.008), (b - 0.005, -deep + 0.008), (b - 0.002, -0.0130), (a + 0.010, -0.0130)], 0.0016, "P12_Steel", 0.0010, x=s * w / 2)))
    bake_down(l, 34)
    if flare and my > 0: p = prism("WellLip", [(a - 0.0008, -deep - 0.0040), (b + 0.0020, -deep - 0.0040), (b + 0.0012, -deep + 0.0025), (a, -deep + 0.0025)], w + 0.0035, mat, 0.0016); cut(p, prism("cut_lip", box(my - md / 2 - 0.0012, my + md / 2 + 0.0012, -0.090, -0.030), mw + 0.0016, "P12_Steel", 0)); bake_down(p, 34)
    if my > 0:
        for k in range(ribs): prism("WellGrip", box(b - 0.0005 + k * 0.0005, b + 0.0024 + k * 0.0005, -deep + 0.0065 + k * 0.0036, -deep + 0.0081 + k * 0.0036), w * 0.66, mat, 0.0005)
    for y, z in ((y0 + 0.0235, -0.0050), (front - 0.014, -0.0030)): pushpin(y, z, w / 2, 0.0042)
    for y, z in ((-0.0460, -0.0060), (-0.0080, -0.0100)): pushpin(y, z, w / 2, 0.0022, "P12_Steel")
def controls(x=0.0150, words=("SAFE", "SEMI", "AUTO"), button=True):
    lever("Selector", -0.0560, -0.0085, -1, x, 0.0170, 0.55); socket((x, -0.0560, -0.0085), RIGHT, 0.0036); disc("RedDot", (-x, -0.0425, -0.0125), LEFT, 0.0009, "P12_RedMark", 0.0001)
    for t, p in zip(words, ((-0.0545, -0.0022), (-0.0425, -0.0085), (-0.0560, -0.0150))): mark(t, 0.0024, p[0], p[1], -1, x)
    if button: tactile("MagButton", 0.0230, -0.0125, 1, x, 0.0046); prism("BoltCatch", smooth([(0.0150, -0.0140), (0.0170, 0.0020), (0.0140, 0.0060), (0.0220, 0.0100), (0.0290, 0.0060), (0.0250, 0.0010), (0.0240, -0.0140)], 4), 0.0036, "P12_Blued", 0.0008, x=-x - 0.0018); [prism("CatchRib", box(0.0165 + k * 0.0026, 0.0175 + k * 0.0026, 0.0035, 0.0085), 0.0010, "P12_Blued", 0.0003, x=-x - 0.0038) for k in range(4)]; rollpin((-x, 0.0200, -0.0080), LEFT)
def paddle(y, z=-0.024): prism("MagPaddle", smooth([(y - 0.004, z), (y + 0.002, z - 0.002), (y + 0.004, z - 0.022), (y - 0.001, z - 0.026), (y - 0.003, z - 0.014)], 4, True), 0.0130, "P12_Blued", 0.0010)

# ---- Magazines. All of one is one moving part ----
def box_mag(my, md, mw, length, z=-0.026, mat="P12_Park", case=0.030, bullet=0.012, tip=0.0040): curved_mag(my, z, mw, md, length, 0.0, mat, 5, tip=tip, case=case, bullet=bullet)
def drum_mag(my, z, R, w, mat="P12_Park", neck=0.030, mw=0.022, spokes=8, tip=0.0047, case=0.018, bullet=0.0095, cz=None):
    """Flat round drum with pressed spokes, winding key and a neck that goes into the gun."""
    c = cz if cz is not None else z - neck - R * 0.86; prism("Magazine", box(my - R * 0.42, my + R * 0.42, c + R * 0.5, z), mw, mat, 0.0016)
    d = lathe("Magazine", [(-w / 2, 0.0001), (-w / 2, R - 0.006), (-w / 2 + 0.002, R - 0.0015), (-w / 2 + 0.005, R), (w / 2 - 0.005, R), (w / 2 - 0.002, R - 0.0015), (w / 2, R - 0.006), (w / 2, 0.0001)], mat, seg=96); place(d, (0, my, c), RIGHT)
    for s in (-1, 1):
        place(lathe("Magazine", [(0, R * 0.80), (0.0014, R * 0.79), (0.0014, R * 0.73), (0, R * 0.72)], mat, seg=72), (s * w / 2, my, c), (s, 0, 0)); place(turned("Magazine", [(0, R * 0.24), (0.0030, R * 0.23), (0.0036, R * 0.20), (0.0036, R * 0.10, 1), (0.0080, R * 0.09, 1), (0.0080, 0.0001)], "P12_Steel", 12, 0.12), (s * w / 2, my, c), (s, 0, 0))
        for k in range(spokes): a = k * math.tau / spokes; p = lambda q, o: (my + R * q * math.cos(a) - o * math.sin(a), c + R * q * math.sin(a) + o * math.cos(a)); prism("Magazine", [p(0.30, -0.0022), p(0.68, -0.0032), p(0.68, 0.0032), p(0.30, 0.0022)], 0.0024, mat, 0.0008, x=s * w / 2)
    for k in range(10): a = 0.3 + k * math.tau / 10; place(lathe("Magazine", [(-w / 2 - 0.0006, 0.0001), (-w / 2 - 0.0006, 0.0018), (w / 2 + 0.0006, 0.0018), (w / 2 + 0.0006, 0.0001)], "P12_Steel", seg=14), (0, my + R * 0.90 * math.cos(a), c + R * 0.90 * math.sin(a)), RIGHT)
    cartridge("Magazine", (0, my - R * 0.36, z + 0.0050), (0, 1, 0.06), tip, case, bullet)
def grip_mag(length, mat="P12_Park", y=-0.043, z=-0.020, grip=0.112, w=0.020, d=0.030):
    """Long stick magazine that goes up through the pistol grip."""
    at = lambda t: (y - 0.014 - t * grip * 0.36, z - t * grip); a, b = at(0.2), at(1.0 + length / grip); prism("Magazine", [(a[0] - d / 2, a[1]), (b[0] - d / 2, b[1]), (b[0] + d / 2, b[1] - 0.003), (a[0] + d / 2, a[1])], w, mat, 0.0018); q = at(1.0 + (length + 0.006) / grip); prism("Magazine", [(q[0] - d / 2 - 0.002, q[1] - 0.004), (q[0] + d / 2 + 0.003, q[1] - 0.008), (q[0] + d / 2 + 0.003, q[1] + 0.001), (q[0] - d / 2 - 0.002, q[1] + 0.006)], w + 0.0045, "P12_Rubber", 0.0016)
    for k in range(5): e = at(1.08 + k * (length / grip - 0.14) / 5); both(lambda s: disc("Magazine", (s * w / 2, e[0] + d * 0.18, e[1]), (s, 0, 0), 0.0017, "P12_Black", 0.00006))
    n = at(-0.02); cartridge("Magazine", (0, n[0] - 0.010, n[1] + 0.002), (0, 1, 0.06), 0.0047, 0.018, 0.0095)
def side_mag(my, z, length, x0=-0.020, w=0.022, d=0.030, mat="P12_Park"):
    """Magazine that sticks out to the left."""
    o = prism("Magazine", [(-d / 2, 0), (-d / 2 + 0.004, -length), (d / 2 + 0.004, -length), (d / 2, 0)], w, mat, 0.0018); M = Matrix.Translation((x0, my, z)) @ Matrix.Rotation(math.pi / 2, 4, "Y"); parts = [o, prism("Magazine", [(-d / 2 + 0.002, -length - 0.007), (d / 2 + 0.007, -length - 0.007), (d / 2 + 0.007, -length + 0.002), (-d / 2 + 0.002, -length + 0.002)], w + 0.004, "P12_Park", 0.0014)]
    for k in range(5): parts.append(prism("Magazine", box(-d * 0.28 + 0.002, d * 0.28 + 0.002, -length * (0.30 + 0.13 * k) - 0.002, -length * (0.30 + 0.13 * k)), w + 0.0014, mat, 0.0005))
    for q in parts: q.matrix_world = M
    cartridge("Magazine", (0, my - 0.011, z), FWD, 0.0047, 0.018, 0.0095)
def tube_shells(y0, y1, r, z, mat="P12_Blued", x=0.0, cap=True):
    lathe("MagTube", [(y0, r), (y1, r)], mat, z, x, 72)
    if cap: c = turned("MagCap", [(y1 - 0.002, r), (y1 - 0.002, r + 0.0024), (y1, r + 0.0030, 1), (y1 + 0.020, r + 0.0030, 1), (y1 + 0.022, r + 0.0022), (y1 + 0.029, r), (y1 + 0.030, r * 0.6), (y1 + 0.029, 0.0001)], mat, 26, 0.08); c.location = (x, 0, z)

# ---- Barrels and muzzles ----
def barrel(y0, y1, r0, r1, z=0.016, mat="P12_Blued", collar=0.05, x=0.0, hole=0.0040, crown=False):
    lathe("Barrel", [(y0, r0 + 0.002), (y0 + collar, r0 + 0.002), (y0 + collar + 0.005, r0), (y1 - 0.012, r1), (y1 - 0.0115, r1 - (0 if crown else 0.0008)), (y1 - 0.001, r1 - (0 if crown else 0.0008)), (y1, r1 - 0.0016), (y1, hole + 0.0006), (y1 - 0.0010, hole), (y1 - 0.03, hole), (y1 - 0.03, 0.0001)], mat, z, x, 72)
def fluted(y0, y1, r, z, a, b, n=8, mat="P12_Blued", hole=0.0044):
    q = lathe("Barrel", [(y0, r + 0.003), (y0 + 0.045, r + 0.003), (y0 + 0.060, r), (y1 - 0.013, r * 0.88), (y1 - 0.012, r * 0.80), (y1, r * 0.80), (y1, hole), (y1 - 0.02, hole)], mat, z, seg=96)
    for k in range(n): t = k * math.tau / n + 0.2; cut(q, rod("cut_flute", (r * 1.02 * math.sin(t), a, z + r * 1.02 * math.cos(t)), (r * 0.95 * math.sin(t), b, z + r * 0.95 * math.cos(t)), r * 0.24, r * 0.24, "P12_Steel", 16))
    bake_down(q, 30)
def brake(y0, y1, z, hw=0.0135, hh=0.0125, ports=3, hole=0.0050, mat="P12_Park", lean=0.0035):
    m = xsec("Brake", [(hw * 0.42, z + hh), (hw * 0.90, z + hh * 0.68), (hw, z + hh * 0.3), (hw, z - hh * 0.3), (hw * 0.90, z - hh * 0.68), (hw * 0.42, z - hh)], 0, 0, mat, 0.0009, [(y0, 0.74, 0.80), (y0 + 0.008, 1, 1), (y1 - 0.003, 1, 1), (y1, 0.93, 0.93)], z); L = (y1 - y0 - 0.014) / ports
    for k in range(ports): a = y0 + 0.012 + k * L; cut(m, prism("cut_brake", [(a, z - hh * 0.58), (a + L * 0.5, z - hh * 0.58), (a + L * 0.5 - lean, z + hh * 0.58), (a - lean, z + hh * 0.58)], 0.09, "P12_Steel", 0))
    bore(m, (0, y0 - 0.006, z), FWD, hole, y1 - y0 + 0.03); bake_down(m, 32); lathe("BrakeNut", [(y0 - 0.006, hole + 0.002), (y0 - 0.006, hw * 0.76), (y0, hw * 0.76), (y0, hole + 0.002)], "P12_Steel", z)
def slant(y0, y1, r, z, mat="P12_Blued"): b = lathe("Brake", [(y0, r * 0.8), (y0 + 0.001, r), (y1, r), (y1, r * 0.62), (y0 + 0.012, r * 0.56)], mat, z, seg=64); cut(b, prism("cut_slant", [(y1 - 0.016, z + r * 1.3), (y1 + 0.02, z + r * 1.3), (y1 + 0.02, z - r * 1.3), (y1 - 0.001, z - r * 1.3)], 0.08, "P12_Steel", 0)); bake_down(b, 30)
def silencer(y0, y1, r, z, mat="P12_Park", rings=5):
    turned("Silencer", [(y0, 0.0060), (y0, r * 0.88), (y0 + 0.002, r, 1), (y0 + 0.024, r, 1), (y0 + 0.026, r * 0.95), (y0 + 0.030, r), (y1 - 0.012, r), (y1 - 0.010, r * 0.95), (y1 - 0.008, r), (y1 - 0.002, r), (y1, r * 0.90), (y1, 0.0062), (y1 - 0.02, 0.0056), (y1 - 0.02, 0.0001)], mat, 28, 0.05).location.z = z
    for k in range(rings): y = y0 + 0.045 + k * (y1 - y0 - 0.075) / max(1, rings - 1); lathe("SilencerRing", [(y, r), (y + 0.0008, r + 0.0006), (y + 0.0032, r + 0.0006), (y + 0.0040, r)], mat, z, seg=72)
def gas_tube(y0, y1, z, BZ, mat="P12_Wood" , r=0.0095):
    """Gas block, and the tube above the barrel."""
    g = prism("GasBlock", smooth([(y1 - 0.004, BZ - 0.010), (y1 - 0.004, z + 0.006), (y1 + 0.006, z + 0.009), (y1 + 0.020, BZ + 0.012), (y1 + 0.026, BZ - 0.010)], 3), 0.0190, "P12_Park", 0.0020); rod("GasTube", (0, y0, z), (0, y1, z), r * 0.8, r * 0.8, "P12_Blued", 32); rollpin((0.0095, y1 + 0.004, BZ - 0.002), RIGHT, 0.0014)

# ---- Handguards. All of them end 17 mm under the bore, where the left hand lies ----
HG = [(0.0098, 0.0412), (0.0150, 0.0385), (0.0203, 0.0290), (0.0206, 0.0250), (0.0206, 0.0060), (0.0190, 0.0000), (0.0125, -0.0145), (0.0095, -0.0165)]
def guard_slots(y0, y1, BZ=0.016, mat="P12_Polymer", kind="long", sec=None, pitch=0.040, rows=((0.0120, 0.0190),)):
    """Machined free-floating guard. kind: long slots, round holes, slanted cuts or keys."""
    g = xsec("Handguard", sec or HG, 0, 0, mat, 0.0011, [(y0, 0.96, 0.98), (y0 + 0.0025, 1, 1), (y1 - 0.003, 1, 1), (y1, 0.95, 0.97)], 0.012); bore(g, (0, y0 + 0.010, BZ - 0.001), FWD, 0.0148, y1 - y0 + 0.02, 40); w = max(p[0] for p in (sec or HG)); n = int((y1 - y0 - 0.024) / pitch)
    for k in range(n):
        a = y0 + 0.018 + k * pitch
        for z0, z1 in rows:
            for s in (-1, 1):
                if kind == "long": slot(g, a, a + pitch * 0.80, z0, z1, s * (w + 0.0004))
                elif kind == "round": bore(g, (s * 0.008, a + pitch / 2, (z0 + z1) / 2), (s, 0, 0), (z1 - z0) / 2, 0.02, 24)
                elif kind == "slant": cut(g, prism("cut_slant", [(a, z0), (a + pitch * 0.45, z0), (a + pitch * 0.75, z1), (a + pitch * 0.30, z1)], 0.012, "P12_Steel", 0, x=s * (w + 0.0004)))
                else: bore(g, (s * 0.008, a + pitch * 0.3, (z0 + z1) / 2), (s, 0, 0), (z1 - z0) / 2, 0.02, 24); slot(g, a + pitch * 0.35, a + pitch * 0.85, (z0 + z1) / 2 - 0.0018, (z0 + z1) / 2 + 0.0018, s * (w + 0.0004))
    bake_down(g, 34); both(lambda s: [socket((s * (w - 0.0002), y, 0.0050), (s, 0, 0), 0.0027) for y in (y0 + 0.008, y0 + 0.016)])
    turned("BarrelNut", [(y0 - 0.004, 0.0120), (y0 - 0.004, 0.0162, 1), (y0 + 0.001, 0.0162, 1), (y0 + 0.001, 0.0120)], "P12_Blued", 22, 0.10, shape="flute").location.z = BZ
def guard_wood(y0, y1, BZ=0.016, mat="P12_Wood", upper=True, grooves=2, top=0.0385, fat=1.0):
    """Two pieces of oiled wood with finger grooves, held by a steel band."""
    w = 0.0202 * fat; g = xsec("Handguard", smooth([(0.0150, BZ + 0.0010), (w, BZ - 0.0030), (w * 1.02, -0.0020), (0.0160, -0.0130), (0.0060, -0.0170)], 4), 0, 0, mat, 0.0010, [(y0, 0.90, 0.92), (y0 + 0.006, 0.97, 0.98), (y0 + 0.030, 1, 1), (y1 - 0.030, 1, 1), (y1 - 0.004, 0.92, 0.94), (y1, 0.86, 0.88)], 0.004)
    for k in range(grooves): both(lambda s: cut(g, prism("cut_finger", stadium(y0 + 0.026, y1 - 0.030, -0.0050 + k * 0.0085, -0.0015 + k * 0.0085, 6), 0.0030, "P12_Steel", 0.0006, x=s * w * 1.01)))
    bake_down(g, 40)
    if upper: h = xsec("HandguardTop", smooth([(0.0010, top), (0.0100, top - 0.002), (0.0165, BZ + 0.0120), (0.0168, BZ + 0.0035)], 4), 0, 0, mat, 0.0010, [(y0 + 0.004, 0.94, 0.94), (y0 + 0.012, 1, 1), (y1 - 0.040, 0.98, 0.98), (y1 - 0.012, 0.88, 0.88)], BZ); [cut(h, prism("cut_vent", stadium(y0 + 0.030 + k * 0.030, y0 + 0.050 + k * 0.030, BZ + 0.0110, BZ + 0.0150, 5), 0.08, "P12_Steel", 0)) for k in range(max(1, int((y1 - y0 - 0.075) / 0.030)))]; bake_down(h, 40)
    for y in (y0 + 0.002, y1 - 0.006): xsec("Band", smooth([(0.0010, (top if upper else BZ + 0.012) + 0.0004), (0.0110, (top if upper else BZ + 0.012) - 0.003), (0.0186, BZ + 0.004), (0.0190, -0.002), (0.0145, -0.0138), (0.0050, -0.0174)], 4), y, y + 0.0075, "P12_Blued", 0.0007)
def shroud(y0, y1, r, z, rows=8, step=0.0135, hole=0.0040, mat="P12_Blued"):
    s = lathe("Shroud", [(y0, r - 0.004), (y0, r), (y0 + 0.002, r), (y1 - 0.003, r), (y1, r - 0.002), (y1, r - 0.005), (y1 - 0.003, r - 0.0030), (y0 + 0.003, r - 0.0030), (y0, r - 0.004)], mat, z, seg=80)
    for i in range(int((y1 - y0 - 0.016) / step)):
        for k in range(rows): a = (k + 0.5 * (i % 2)) * math.tau / rows; d = V3(math.sin(a), 0, math.cos(a)); bore(s, V3(0, y0 + 0.014 + i * step, z) + d * (r - 0.005), d, hole, 0.010, 18)
    bake_down(s, 34)
def under_grip(y, z=-0.016, length=0.070, mat="P12_Polymer", wood=False): loft("Foregrip", [(0, 0, 0.0145, 0.0165, 2.6), (0.010, 0, 0.0135, 0.0150, 2.4), (length * 0.45, 0, 0.0148, 0.0162, 2.2), (length * 0.8, 0, 0.0142, 0.0158, 2.2), (length - 0.002, 0, 0.0150, 0.0168, 2.2), (length, 0, 0.0130, 0.0148, 2.2)], mat, 40).matrix_world = Matrix.Translation((0, y, z)) @ Matrix.Rotation(-math.pi / 2, 4, "X"); [torus("ForegripRing", y, z - length * (0.30 + k * 0.12), 0.0146, 0.0011, mat, (0, 0, 0)) for k in range(5)]

# ---- Stocks ----
def buffer(y0=-0.260, z=0.018): lathe("Tube", [(y0, 0.0001), (y0, 0.0128), (y0 + 0.002, 0.0142), (-0.150, 0.0142), (-0.149, 0.0150), (-0.120, 0.0150)], "P12_Blued", z, seg=64); turned("CastleNut", [(-0.1470, 0.0142), (-0.1470, 0.0178, 1), (-0.1415, 0.0178, 1), (-0.1405, 0.0172), (-0.1365, 0.0172), (-0.1365, 0.0142)], "P12_Blued", 8, 0.13, shape="flute").location.z = z; xsec("EndPlate", [(0.0080, 0.0345), (0.0150, 0.0280), (0.0168, 0.0180), (0.0150, 0.0060), (0.0120, -0.0060), (0.0070, -0.0085)], -0.1365, -0.1290, "P12_Blued", 0.0010)
def stock_slide(end=-0.318, mat="P12_Polymer", open_=True, fat=1.0):
    """Sliding stock on a tube."""
    buffer(); e = end + 0.318; xsec("StockBody", [(0.0110 * fat, 0.0385), (0.0165 * fat, 0.0340), (0.0192 * fat, 0.0250), (0.0192 * fat, 0.0110), (0.0165 * fat, 0.0020), (0.0120 * fat, -0.0030)], 0, 0, mat, 0.0014, [(end + 0.002, 1.0, 1.04), (-0.2100, 1, 1), (-0.1720, 0.98, 0.99), (-0.1680, 0.90, 0.93)], 0.018)
    st = prism("Stock", smooth([(-0.186, 0.004), (-0.196, -0.012), (-0.240 + e * 0.5, -0.034), (-0.290 + e, -0.076), (end, -0.0825)], 5) + [(end, 0.010)], 0.0240 * fat, mat, 0.0028)
    if open_: cut(st, prism("cut_stock", smooth([(-0.2200, -0.0060), (end + 0.016, -0.0060), (end + 0.014, -0.0560), (end + 0.022, -0.0600), (-0.2440 + e * 0.6, -0.0240)], 4, True), 0.06, "P12_Steel", 0.0015))
    bake_down(st, 34); prism("StockLever", smooth([(-0.2060, -0.0060), (-0.2360, -0.0055), (-0.2380, -0.0120), (-0.2140, -0.0140), (-0.2040, -0.0100)], 4, True), 0.0130, "P12_Blued", 0.0014); [prism("StockRib", [(end + 0.012 + k * 0.012, 0.0095), (end + 0.016 + k * 0.012, 0.0095), (end + 0.022 + k * 0.012, 0.0285), (end + 0.018 + k * 0.012, 0.0285)], 0.0014, mat, 0.0005, x=s * 0.0194 * fat) for s in (-1, 1) for k in range(4)]; butt_pad(end + 0.001, -0.022, 0.0165 * fat, 0.0610)
def stock_solid(end=-0.338, mat="P12_Polymer", w=0.0340, top=0.036, drop=-0.082, panel=True, neck=-0.130, hole=False):
    """One solid piece behind the receiver. hole: thumbhole and open belly."""
    st = prism("Stock", smooth([(neck, -0.0140), (neck - 0.030, -0.0170), (neck - 0.075, -0.0270), (end + 0.070, drop + 0.020), (end + 0.030, drop + 0.004), (end, drop)], 5) + [(end, top - 0.004), (end + 0.050, top), (neck - 0.030, top), (neck, top - 0.004)], w, mat, 0.0042)
    if hole: cut(st, prism("cut_stock", smooth([(neck - 0.048, 0.0100), (end + 0.034, 0.0080), (end + 0.026, 0.0000), (end + 0.026, drop + 0.036), (end + 0.050, drop + 0.036), (neck - 0.062, -0.0080)], 4, True), 0.08, "P12_Steel", 0.0015))
    elif panel: both(lambda s: cut(st, prism("cut_panel", smooth([(neck - 0.050, 0.0180), (end + 0.024, 0.0180), (end + 0.022, drop + 0.032), (end + 0.050, drop + 0.032), (neck - 0.090, -0.0120), (neck - 0.050, -0.0020)], 3, True), 0.0030, "P12_Steel", 0.0006, x=s * w / 2)))
    bake_down(st, 36); butt_pad(end + 0.001, (top + drop) / 2 - 0.002, w * 0.56, (top - drop) / 2 + 0.002); both(lambda s: place(lathe("QdCup", [(-0.004, 0.0056), (0.0008, 0.0056), (0.0012, 0.0050), (-0.002, 0.0042), (-0.002, 0.0001)], "P12_Steel", seg=28), (s * w / 2, end + 0.022, drop + 0.020), (s, 0, 0)))
def stock_wood(end=-0.350, mat="P12_Wood", neck=-0.126, w=0.0185, drop=1.0):
    """Turned and oiled butt behind a pistol grip, with a steel plate."""
    loft("Stock", [(neck, 0.010, 0.0150, 0.0215, 3), (neck - 0.030, 0.006, 0.0160, 0.0215, 2.8), (neck - 0.080, -0.003 * drop, 0.0172, 0.0270, 2.6), (end + 0.080, -0.018 * drop, w, 0.0400, 2.8), (end + 0.020, -0.027 * drop, w * 1.02, 0.0530, 3.2), (end + 0.002, -0.028 * drop, w * 1.01, 0.0535, 3.4)], mat, 56); q = xsec("ButtPlate", [(w * 0.62, -0.028 * drop + 0.054), (w * 0.95, -0.028 * drop + 0.046), (w * 1.02, -0.028 * drop + 0.030), (w * 1.02, -0.028 * drop - 0.036), (w * 0.9, -0.028 * drop - 0.049), (w * 0.62, -0.028 * drop - 0.054)], end - 0.004, end + 0.003, "P12_Blued", 0.0014); [socket((0, end - 0.004, -0.028 * drop + z), BACK, 0.0036, h=0.0008) for z in (-0.036, 0.036)]
    both(lambda s: pipe("SlingLoop", [(s * w, end + 0.050, -0.030), (s * (w + 0.008), end + 0.050, -0.032), (s * (w + 0.008), end + 0.050, -0.048), (s * w, end + 0.050, -0.050)], 0.0014, "P12_Steel") if s < 0 else None)
def stock_wire(end=-0.306, spread=0.0192, z=0.012, y0=-0.130):
    prism("StockHinge", [(y0 - 0.010, z - 0.012), (y0 - 0.010, z + 0.014), (y0 - 0.004, z + 0.021), (y0 + 0.006, z + 0.021), (y0 + 0.006, z - 0.012)], spread * 2.3, "P12_Park", 0.0022)
    for q in (-1, 1): pipe("Wire", [(q * spread, y0, z), (q * spread * 1.02, y0 - 0.070, z), (q * spread * 1.02, end + 0.016, z + 0.001), (q * spread * 0.95, end + 0.003, z - 0.002), (q * spread * 0.85, end, z - 0.017), (q * spread * 0.75, end, z - 0.060)], 0.0036, "P12_Blued", 6, 5); lathe("WireCollar", [(y0 - 0.020, 0.0036), (y0 - 0.020, 0.0054), (y0 - 0.009, 0.0054), (y0 - 0.009, 0.0036)], "P12_Steel", z, q * spread, 28); socket((q * spread * 1.15, y0 - 0.002, z), (q, 0, 0), 0.0036)
    pipe("Brace", [(-spread * 0.75, end, z - 0.056), (0, end - 0.001, z - 0.064), (spread * 0.75, end, z - 0.056)], 0.0036, "P12_Blued"); [rod("PadRib", (-spread * 0.84, end - 0.001, z - 0.022 - k * 0.012), (spread * 0.84, end - 0.001, z - 0.022 - k * 0.012), 0.0030, 0.0030, "P12_Rubber", 16) for k in range(3)]
def stock_arm(end=-0.318, z=0.016, mat="P12_Park", rubber="P12_Polymer", y0=-0.130):
    """Side-folding stock: hinge, flat arm with cut-outs, cheek piece and pad."""
    prism("StockHinge", box(y0 - 0.014, y0 + 0.004, z - 0.022, z + 0.020), 0.0350, mat, 0.0022); rod("HingePin", (-0.0190, y0 - 0.006, z - 0.026), (-0.0190, y0 - 0.006, z + 0.024), 0.0048, 0.0048, "P12_Steel"); tactile("HingeButton", y0 - 0.006, z + 0.004, 1, 0.0175, 0.0060)
    a = prism("Stock", [(y0 - 0.012, z - 0.018), (y0 - 0.050, z - 0.018), (end + 0.022, z - 0.074), (end, z - 0.078), (end, z + 0.018), (y0 - 0.012, z + 0.016)], 0.0150, mat, 0.0020)
    cut(a, prism("cut_stock", smooth([(y0 - 0.042, z + 0.004), (end + 0.018, z + 0.004), (end + 0.016, z - 0.052), (end + 0.028, z - 0.054), (y0 - 0.056, z - 0.007)], 3, True), 0.06, "P12_Steel", 0.0012)); [bore(a, (0.02, y0 - 0.030 - k * 0.030, z + 0.0105), LEFT, 0.0034, 0.05, 20) for k in range(4)]; bake_down(a, 34); loft("Cheek", [(end + 0.030, z + 0.018, 0.0120, 0.0060, 3), (end + 0.034, z + 0.019, 0.0145, 0.0085, 3), (y0 - 0.048, z + 0.019, 0.0145, 0.0085, 3), (y0 - 0.040, z + 0.017, 0.0115, 0.0055, 3)], rubber, 40); butt_pad(end + 0.001, z - 0.030, 0.0165, 0.0500)
def stock_skeleton(end=-0.352, mat="P12_Paint", cheek=0.040, top=0.026, neck=-0.098, w=0.0330, posts=True):
    st = prism("Stock", smooth([(neck, 0.0160), (neck - 0.010, 0.0060), (neck - 0.022, -0.0060), (neck - 0.082, -0.0130), (end + 0.102, -0.0350), (end + 0.052, -0.0530), (end, -0.0610)], 4) + [(end, top), (neck - 0.062, top)] + smooth([(neck - 0.022, top - 0.002), (neck - 0.002, 0.0170)], 3), w, mat, 0.0022); cut(st, prism("cut_stock", smooth([(neck - 0.082, 0.0060), (end + 0.034, 0.0060), (end + 0.029, 0.0000), (end + 0.029, -0.0420), (end + 0.039, -0.0460), (end + 0.102, -0.0240), (neck - 0.084, -0.0020)], 3, True), 0.06, "P12_Steel", 0.0010)); bake_down(st, 34)
    loft("Cheek", [(end + 0.022, cheek, 0.0150, 0.0080, 3), (end + 0.026, cheek + 0.001, 0.0180, 0.0120, 3), (neck - 0.108, cheek + 0.001, 0.0180, 0.0120, 3), (neck - 0.090, cheek - 0.003, 0.0150, 0.0070, 3)], "P12_Rubber", 48)
    for y in (end + 0.057, neck - 0.122): rod("CheekPost", (0, y, 0.0060), (0, y, cheek - 0.006), 0.0046, 0.0046, "P12_Steel"); place(turned("CheekWheel", [(-0.002, 0.0080), (0.0040, 0.0080, 1), (0.0050, 0.0068), (0.0050, 0.0001)], "P12_Blued", 24, 0.07), (w / 2, y, 0.0150), RIGHT)
    for z in (-0.0360, 0.0060): rod("PadRod", (0, end + 0.012, z), (0, end - 0.012, z), 0.0040, 0.0040, "P12_Steel")
    butt_pad(end - 0.007, -0.016, 0.0200, 0.0480)
def wrist_stock(mat="P12_Wood", end=-0.430, plate="pad", checker=True, trigger=True):
    """Classic one-piece butt with a straight wrist instead of a pistol grip. Same places as on the P12, so the same right hand fits."""
    e = end + 0.430; loft("Stock", [(-0.0950, 0.014, 0.0165, 0.0255, 3.2), (-0.1200, 0.008, 0.0165, 0.0240, 2.8), (-0.1500, -0.006, 0.0165, 0.0225, 2.4), (-0.1900, -0.018, 0.0172, 0.0270, 2.4), (-0.2350, -0.024, 0.0185, 0.0390, 2.6), (-0.3000 + e * 0.5, -0.033, 0.0195, 0.0520, 2.8), (-0.3750 + e, -0.043, 0.0198, 0.0625, 3.0), (end, -0.049, 0.0198, 0.0680, 3.2), (end - 0.006, -0.0495, 0.0196, 0.0675, 3.2)], mat, 64)
    if checker: loft("WristGrip", [(-0.1330, 0.0020, 0.0168, 0.0228, 2.6), (-0.1360, 0.0010, 0.0172, 0.0233, 2.6), (-0.1500, -0.006, 0.0170, 0.0230, 2.4), (-0.1700, -0.0125, 0.0172, 0.0247, 2.4), (-0.1880, -0.0174, 0.0176, 0.0271, 2.4), (-0.1910, -0.0182, 0.0168, 0.0262, 2.4)], "P12_Grip" if mat != "P12_Wood" else "P12_Checker", 64)
    if plate == "pad": butt_pad(end - 0.005, -0.0500, 0.0202, 0.0685)
    else: xsec("ButtPlate", [(0.0120, 0.0195), (0.0195, 0.0120), (0.0206, -0.0020), (0.0206, -0.0980), (0.0185, -0.1110), (0.0120, -0.1185)], end - 0.012, end - 0.005, "P12_Blued" if plate == "steel" else "P12_Brass", 0.0016); [socket((0, end - 0.012, z), BACK, 0.0038, h=0.0008) for z in (-0.0980, -0.0020)]
    if trigger: strap("TriggerGuard", [(0.0175, -0.0200), (0.0160, -0.0380), (0.0080, -0.0520), (-0.0080, -0.0570), (-0.0420, -0.0562), (-0.0580, -0.0460), (-0.0665, -0.0220)], 0.0042, 0.0120, "P12_Park", 0.0012); strap("Trigger", [(-0.0210, -0.0190), (-0.0185, -0.0290), (-0.0195, -0.0380), (-0.0160, -0.0465)], (0.0080, 0.0038), 0.0066, "P12_Steel", 0.0012)

# ---- Sights. Each says how high the line of sight is ----
def red_dot(y=-0.020, z=0.0575): glass_sight(y, z); RIG.update(sight=z + 0.0195, glass=True)
def iron_ring(y, z, h, r=0.0098): torus("RingSight", y, h, r, 0.0017); prism("RingFoot", smooth([(y - 0.012, z), (y - 0.0115, z + 0.4 * (h - r - z)), (y - 0.004, h - r + 0.0010), (y + 0.004, h - r + 0.0010), (y + 0.0115, z + 0.4 * (h - r - z)), (y + 0.012, z)], 4), 0.0140, "P12_Park", 0.0012); both(lambda s: place(turned("RingDrum", [(-0.002, 0.0050), (0.0042, 0.0050, 1), (0.0052, 0.0042), (0.0052, 0.0001)], "P12_Blued", 18, 0.08), (s * 0.0062, y, z + 0.0060), (s, 0, 0))); RIG["sight"] = h
def iron_leaf(y, z, h, long=0.040):
    """Rear notch on a sloping leaf with range marks."""
    prism("LeafBase", [(y - 0.006, z - 0.001), (y + long, z - 0.001), (y + long, z + 0.004), (y - 0.006, z + 0.006)], 0.0165, "P12_Park", 0.0010); l = prism("RearSight", [(y - 0.003, h - 0.008), (y + long * 0.94, z + 0.0035), (y + long * 0.94, z + 0.0055), (y + 0.002, h - 0.005), (y + 0.001, h + 0.0016), (y - 0.003, h + 0.0016)], 0.0145, "P12_Blued", 0.0005); cut(l, prism("cut_notch", box(y - 0.02, y + 0.004, h - 0.0024, h + 0.01), 0.0032, "P12_Steel", 0)); bake_down(l, 30); prism("LeafSlide", [(y + long * 0.45, (z + h) / 2 - 0.004), (y + long * 0.68, (z + h) / 2 - 0.006), (y + long * 0.68, (z + h) / 2 + 0.001), (y + long * 0.45, (z + h) / 2 + 0.003)], 0.0195, "P12_Blued", 0.0010); [prism("LeafTick", box(y + long * (0.12 + 0.07 * k), y + long * (0.12 + 0.07 * k) + 0.0005, z, z + 0.001), 0.0120, "P12_Mark", 0) for k in range(0)]; RIG["sight"] = h
def iron_front(y, z, h, ears=True, hood=False):
    prism("FrontBase", [(y - 0.012, z - 0.003), (y + 0.013, z - 0.003), (y + 0.009, z + 0.006), (y - 0.008, z + 0.006)], 0.0130, "P12_Park", 0.0012); prism("FrontPost", [(y - 0.004, z + 0.004), (y + 0.005, z + 0.004), (y + 0.0018, h), (y - 0.0016, h)], 0.0024, "P12_Blued", 0.0003)
    if hood: lathe("FrontHood", [(y - 0.009, 0.0082), (y - 0.009, 0.0096), (y + 0.010, 0.0096), (y + 0.010, 0.0082), (y - 0.009, 0.0082)], "P12_Blued", h - 0.001, seg=48)
    elif ears: both(lambda s: prism("FrontEar", smooth([(y - 0.0090, z + 0.004), (y - 0.0060, z + 0.6 * (h - z)), (y - 0.0030, h + 0.002), (y + 0.0030, h + 0.004), (y + 0.0070, z + 0.7 * (h - z)), (y + 0.0100, z + 0.004)], 4), 0.0018, "P12_Park", 0.0005, x=s * 0.0070))
def flip_sights(y0, y1, z, h=None):
    """A pair that stands on the rail."""
    h = h or z + 0.0270; front_sight(y1, z, h - 0.0005); iron_ring(y0, z - 0.001, h, 0.0052)
def scope(y0, y1, z, obj=0.0285, tube=0.0155, eye=0.0226, rings=(-0.046, 0.082), saddle=0.019, foot=0.0500, name="KORROW OPTICS  5-25 x 56", turrets=True):
    """Telescopic sight: eyepiece, zoom ring, tube, bell, turrets with marks, clamps."""
    lathe("Scope", [(y0 + 0.002, eye * 0.78), (y0, eye * 0.91), (y0 + 0.001, eye * 0.975), (y0 + 0.004, eye), (y0 + 0.014, eye), (y0 + 0.0145, eye * 0.97), (y0 + 0.016, eye * 0.97)], "P12_Rubber", z, seg=96); turned("ScopeZoom", [(y0 + 0.016, eye * 0.88), (y0 + 0.016, eye * 1.02, 1), (y0 + 0.034, eye * 1.02, 1), (y0 + 0.035, eye * 0.96), (y0 + 0.042, eye * 0.96), (y0 + 0.060, tube)], "P12_Polymer", 36, 0.06, shape="flute").location.z = z; rod("ZoomFin", (eye * 0.95, y0 + 0.025, z + 0.0060), (eye * 1.32, y0 + 0.025, z + 0.0085), 0.0026, 0.0020, "P12_Blued")
    b = y1 - (0.099 if obj > 0.022 else 0.062); lathe("Scope", [(y0 + 0.058, tube), (b, tube), (b + 0.004, tube * 1.06), (b + 0.034, obj * 0.94), (b + 0.038, obj), (y1 - 0.0165, obj), (y1 - 0.0160, obj * 0.975), (y1 - 0.0150, obj * 0.975), (y1 - 0.0145, obj * 1.005), (y1 - 0.0015, obj * 1.005), (y1, obj * 0.975), (y1, obj * 0.88), (y1 - 0.030, obj * 0.85)], "P12_Polymer", z, seg=96); lathe("ScopeGlassB", [(y0 + 0.008, 0.0001), (y0 + 0.0078, eye * 0.45), (y0 + 0.0072, eye * 0.80)], "P12_Lens", z, seg=64); lathe("ScopeGlassF", [(y1 - 0.0125, 0.0001), (y1 - 0.0135, obj * 0.5), (y1 - 0.0175, obj * 0.86)], "P12_Lens", z, seg=64)
    if turrets:
        s0 = saddle; prism("Saddle", smooth([(s0 - 0.025, z - tube), (s0 - 0.025, z + tube), (s0 - 0.013, z + tube * 1.13), (s0 + 0.013, z + tube * 1.13), (s0 + 0.025, z + tube), (s0 + 0.025, z - tube)], 3), tube * 2.23, "P12_Polymer", 0.0045)
        for d, up in ((V3(0, 0, 1), 1), (V3(1, 0, 0), 0), (V3(-1, 0, 0), 0)):
            p = V3(0, s0, z) + d * tube; tall = 0.0170 if up else 0.0130; q = tube / 0.0155; place(lathe("TurretFoot", [(0, 0.0115 * q), (0.0060, 0.0115 * q), (0.0066, 0.0108 * q), (0.0066, 0.0001)], "P12_Polymer", seg=48), p, d); place(turned("Turret", [(0.0066, 0.0120 * q), (0.0074, 0.0128 * q), (0.0096, 0.0128 * q), (0.0100, 0.0126 * q, 1), (0.0066 + tall, 0.0126 * q, 1), (0.0076 + tall, 0.0114 * q), (0.0076 + tall, 0.0001)], "P12_Blued", 30, 0.07, shape="flute"), p, d); socket(p + d * (0.0074 + tall), d, 0.0034, h=0.0006)
            for k in range(20): a = k * math.tau / 20; o = prism("TurretTick", box(0.0076, 0.0076 + (0.0018 if k % 5 else 0.0024) * 0.8, -0.0002, 0.0002), 0.0002, "P12_Mark", 0); o.matrix_world = Matrix.Translation(p) @ d.to_track_quat("Y", "Z").to_matrix().to_4x4() @ Matrix.Rotation(a, 4, "Y") @ Matrix.Translation((0.01282 * q, 0, 0))
    for y in rings:
        prism("RingFoot", [(y - 0.0110, foot - 0.0045), (y + 0.0110, foot - 0.0045), (y + 0.0100, foot + 0.0060), (y + 0.0080, z - tube * 0.64), (y - 0.0080, z - tube * 0.64), (y - 0.0100, foot + 0.0060)], 0.0230, "P12_Park", 0.0016); lathe("Ring", [(y - 0.0090, tube - 0.0001), (y - 0.0090, tube + 0.0033), (y - 0.0080, tube + 0.0043), (y + 0.0080, tube + 0.0043), (y + 0.0090, tube + 0.0033), (y + 0.0090, tube - 0.0001)], "P12_Park", z, seg=80); place(turned("RingNut", [(0, 0.0056), (0.0058, 0.0056, 1), (0.0066, 0.0048), (0.0066, 0.0001)], "P12_Blued", 6, 0, 24, "hex"), (0.0115, y, foot), RIGHT)
        both(lambda s: (prism("RingLug", box(y - 0.0088, y + 0.0088, z - 0.0038, z + 0.0038), 0.0060, "P12_Park", 0.0010, x=s * (tube + 0.0050)), [socket((s * (tube + 0.0057), y + q, z + 0.0036), UP, 0.0018, h=0.0010) for q in (-0.0050, 0.0050)]))
    mark(name, 0.0030, y1 - 0.0390 if obj > 0.022 else (y0 + y1) / 2 + 0.03, z, -1, obj + 0.0001 if obj > 0.022 else tube + 0.0001); RIG.update(sight=z, glass=False)

# ---- Extras ----
def bipod(y=0.375, z=-0.0170, leg=0.185, spread=1.0, thick=1.0):
    xsec("BipodHead", [(0.0150, z), (0.0200, z - 0.0040), (0.0200, z - 0.0150), (0.0130, z - 0.0180)], y - 0.019, y + 0.019, "P12_Park", 0.0014); place(turned("BipodKnob", [(0, 0.0074), (0.0070, 0.0074, 1), (0.0082, 0.0060), (0.0082, 0.0001)], "P12_Blued", 20, 0.08), (0, y + 0.010, z - 0.0170), (0, 0, -1))
    for s in (-1, 1):
        A, B = V3(s * 0.0185, y - 0.007, z - 0.0090), V3(s * 0.0260 * spread, y - 0.007 - leg, z - 0.0190); D = (B - A).normalized(); rod("BipodLeg", A, A + D * leg * 0.56, 0.0066 * thick, 0.0066 * thick, "P12_Park"); rod("BipodLeg", A + D * leg * 0.52, B, 0.0046 * thick, 0.0046 * thick, "P12_Blued"); place(turned("BipodCollar", [(0, 0.0070 * thick), (0.001, 0.0078 * thick, 1), (0.0110, 0.0078 * thick, 1), (0.0120, 0.0068 * thick)], "P12_Blued", 18, 0.08), A + D * leg * 0.53, D); place(lathe("BipodFoot", [(0, 0.0040), (0.0020, 0.0072 * thick), (0.0160, 0.0078 * thick), (0.0200, 0.0060), (0.0205, 0.0001)], "P12_Rubber", seg=28), B, D)
        for k in range(5): place(lathe("BipodNotch", [(0, 0.0046 * thick), (0, 0.0052 * thick), (0.0016, 0.0052 * thick), (0.0016, 0.0046 * thick)], "P12_Steel", seg=24), A + D * (leg * 0.65 + k * 0.0085), D)
def carry(y0=0.184, z=0.068, mat="P12_Rubber", wood=False): prism("CarryPost", smooth([(y0 - 0.010, z - 0.024), (y0 - 0.008, z - 0.008), (y0 - 0.010, z + 0.004), (y0, z + 0.008), (y0 + 0.009, z + 0.002), (y0 + 0.010, z - 0.024)], 4), 0.0120, "P12_Park", 0.0018, x=-0.0100); pipe("CarryRod", [(-0.0120, y0, z), (-0.0180, y0 - 0.004, z + 0.011), (-0.0230, y0 + 0.016, z + 0.014), (-0.0330, y0 + 0.076, z + 0.020)], 0.0036, "P12_Steel"); place(turned("CarryBar", [(0, 0.0070), (0.0020, 0.0098), (0.0060, 0.0100, 1), (0.0780, 0.0104, 1), (0.0830, 0.0096), (0.0850, 0.0060), (0.0850, 0.0001)], mat, 14, 0.09), (-0.0225, y0 + 0.006, z + 0.013), (-0.16, 1.0, 0.10))
def sling(y, z, w=0.0110): pipe("SlingLoop", [(-w, y, z), (-w, y, z - 0.0080), (0, y, z - 0.0110), (w, y, z - 0.0080), (w, y, z), (0, y, z + 0.0020), (-w, y, z)], 0.0014, "P12_Steel"); rod("SlingPost", (0, y, z - 0.0005), (0, y, z + 0.0100), 0.0034, 0.0044, "P12_Blued")
def belt_box(my=0.066, z=-0.026, w=0.070, d=0.085, h=0.088, x=-0.012, feed=0.030, rounds=7, mat="P12_Polymer", soft=False):
    """Belt box under the gun with the last rounds of the belt going up into the feed tray on the left."""
    b = prism("Magazine", smooth([(my - d / 2, z - 0.004), (my - d / 2 - 0.002, z - h * 0.8), (my - d / 2 + 0.008, z - h), (my + d / 2 - 0.008, z - h), (my + d / 2 + 0.002, z - h * 0.8), (my + d / 2, z - 0.004)], 4), w, mat, 0.0040 if not soft else 0.0090, x=x); both(lambda s: [prism("Magazine", box(my - d * 0.36 + k * d * 0.18, my - d * 0.36 + k * d * 0.18 + 0.005, z - h * 0.86, z - h * 0.16), 0.0020, mat, 0.0008, x=x + s * w / 2) for k in range(5)]); prism("Magazine", box(my - d / 2 - 0.001, my + d / 2 + 0.001, z - 0.008, z - 0.001), w + 0.003, "P12_Park", 0.0012, x=x); prism("Magazine", box(my - 0.012, my + 0.012, z - 0.003, z + 0.006), 0.022, "P12_Park", 0.0010)
    for k in range(rounds): t = k / max(1, rounds - 1); px, pz = -0.0225 - 0.0130 * math.sin(t * math.pi) - 0.004 * t, z - 0.002 + (feed - z) * (1 - t) if False else z + 0.002 + (feed - z) * t; cartridge("Magazine", (px, my - 0.030, pz), FWD, 0.0056, 0.0440, 0.0140); place(lathe("Magazine", [(0.006, 0.0058), (0.006, 0.0066), (0.024, 0.0066), (0.024, 0.0058)], "P12_Blued", seg=20), (px, my - 0.030, pz), FWD)
def names(maker, model, cal, no, x, y=0.0665, z=-0.0225, size=1.0, place_="KORROW ISLES"): x += 0.0002; mark(maker, 0.0070 * size, y, z, -1, x); mark(model, 0.0050 * size, y, z - 0.0098 * size, -1, x); mark(f"NO {no}   CAL {cal}", 0.0027 * size, y - 0.001, z + 0.004, 1, x); mark(place_, 0.0028 * size, -0.0120, -0.0160, -1, 0.0150)
