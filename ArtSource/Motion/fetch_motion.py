"""Fetches the recorded human motion used for the soldiers. Only plain text motion files (BVH), only from the publishers.

    python3 -I ArtSource/Motion/fetch_motion.py ArtSource/Motion/raw

100STYLE   CC BY 4.0   Ian Mason, Sebastian Starke, Taku Komura   https://zenodo.org/records/8127870
CMU        free for research and commercial projects               http://mocap.cs.cmu.edu  (BVH conversion by Bruce Hahne)
ACCAD      CC BY 3.0   ACCAD, The Ohio State University            https://accad.osu.edu/research/motion-lab/mocap-system-and-data
"""
import os, struct, subprocess, sys, zipfile, zlib, concurrent.futures as cf

OUT = os.path.abspath(sys.argv[1]); AGENT = "GameAssetFetcher/1.0"
ZENODO, ZENODO_SIZE = "https://zenodo.org/api/records/8127870/files/100STYLE.zip/content", 1468515354
STYLES = ["Neutral", "Crouched", "OnToesCrouched", "BentKnees", "Rushed", "StartStop", "WideLegs", "Swat", "Lunge", "ShieldedLeft", "ShieldedRight", "HighKnees", "WildArms", "Zombie"]
CMU = """09_01 09_03 09_06 09_12 16_01 16_03 16_05 16_06 16_08 16_15 16_31 16_35 16_36 16_37 16_45 16_46 16_48 16_55 16_56 16_57 35_01 35_17 35_22 69_16 69_17 69_18 69_19 69_42 69_50
75_01 75_02 75_03 77_14 77_15 77_16 77_17 77_18 77_29 79_96 80_03 81_12 82_02 85_15 88_04 90_16 90_18 104_53 104_54 104_56 104_57 111_03 111_12 111_33 113_08 113_24 114_02 118_01 118_03 118_06 118_10 118_16 118_22 124_12
127_03 127_04 127_05 127_06 127_07 127_08 127_09 127_11 127_13 127_14 127_15 127_16 127_17 127_19 127_21 127_23 127_24 127_25 127_26 127_27 127_29 128_02 128_03 128_05 128_06 128_09 128_10 133_01 133_02
136_09 136_10 136_11 136_12 139_01 139_03 139_04 139_05 139_09 139_10 139_11 139_14 139_15 139_16 139_17 139_18 139_26 139_29 139_31 140_01 140_02 140_03 140_04 140_06 140_07 140_08 140_09
141_01 141_02 141_03 141_31 141_32 141_33 143_01 143_02 143_03 143_05 143_06 143_20 143_39 143_40 143_41 143_42
22_12 23_12 76_04 77_09 78_06 78_12 78_24 78_25 78_26 78_27 78_28 78_29 78_30 90_17 91_19 91_59 104_13 105_59 131_05
02_05 02_07 02_08 02_09 76_01 76_05 79_01 86_04 86_05 104_41 104_42 104_43 111_19 113_13 120_22 124_07 141_14 143_23 144_13 144_14 144_20 144_21 56_03 56_04 20_08 62_07""".split()
ACCAD = ["Male1_bvh", "Male2_bvh"]

def curl(url, *more):
    r = subprocess.run(["curl", "-sL", "--fail", "--retry", "3", "-m", "300", "-A", AGENT, *more, url], capture_output=True)
    if r.returncode: raise RuntimeError(f"{url}: {r.stderr.decode()[:200]}")
    return r.stdout
def part(a, b):
    d = curl(ZENODO, "-r", f"{a}-{b}"); assert len(d) == b - a + 1; return d
def save(path, data):
    path = os.path.join(OUT, path); assert os.path.realpath(path).startswith(os.path.realpath(OUT) + os.sep); os.makedirs(os.path.dirname(path), exist_ok=True)
    if b"HIERARCHY" not in data[:64]: raise RuntimeError(path + " is not a BVH file")
    open(path, "wb").write(data); return len(data)

def style_list():
    tail = part(ZENODO_SIZE - 70000, ZENODO_SIZE - 1); i = tail.rfind(b"PK\5\6"); n, cs, co = struct.unpack("<HII", tail[i + 10:i + 20]); cd = part(co, co + cs - 1); p = 0
    for _ in range(n):
        method, = struct.unpack("<H", cd[p + 10:p + 12]); packed, full = struct.unpack("<II", cd[p + 20:p + 28]); nl, el, cl = struct.unpack("<HHH", cd[p + 28:p + 34]); off, = struct.unpack("<I", cd[p + 42:p + 46]); name = cd[p + 46:p + 46 + nl].decode(); p += 46 + nl + el + cl
        if name.startswith("100STYLE/") and name.endswith((".bvh", ".csv")) and (name.count("/") == 1 or name.split("/")[1] in STYLES): yield name, method, packed, full, off
def style(entry):
    name, method, packed, full, off = entry; at = os.path.join(OUT, name)
    if os.path.exists(at) and os.path.getsize(at) == full: return 0
    d = part(off, off + 30 + len(name) + 400 + packed); nl, el = struct.unpack("<HH", d[26:30]); body = d[30 + nl + el:30 + nl + el + packed]; data = zlib.decompress(body, -15) if method == 8 else body; assert len(data) == full
    if name.endswith(".csv"): os.makedirs(os.path.dirname(at), exist_ok=True); open(at, "wb").write(data); return full
    return save(name, data)
def cmu(k):
    at = f"CMU/{k}.bvh"
    if os.path.exists(os.path.join(OUT, at)): return 0
    return save(at, curl(f"https://raw.githubusercontent.com/una-dinosauria/cmu-mocap/master/data/{int(k.split('_')[0]):03d}/{k}.bvh"))
def accad(k):
    z = os.path.join(OUT, k + ".zip")
    if os.path.exists(z): return 0
    os.makedirs(OUT, exist_ok=True); open(z, "wb").write(curl(f"https://accad.osu.edu/sites/accad.osu.edu/files/{k}.zip")); n = 0
    with zipfile.ZipFile(z) as f:
        for i in f.infolist():
            if i.filename.lower().endswith(".bvh") and "__MACOSX" not in i.filename: n += save(f"ACCAD/{k[:5]}/" + os.path.basename(i.filename), f.read(i))
    return n

jobs = [(style, e) for e in style_list()] + [(cmu, k) for k in CMU] + [(accad, k) for k in ACCAD]; total = 0; bad = []
with cf.ThreadPoolExecutor(6) as pool:
    for (fn, a), r in [((fn, a), pool.submit(fn, a)) for fn, a in jobs]:
        try: total += r.result()
        except Exception as e: bad.append(f"{a if isinstance(a, str) else a[0]}: {e}")
print("files wanted", len(jobs), "new bytes", total, "failed", len(bad)); print("\n".join(bad[:20])); sys.exit(1 if bad else 0)
