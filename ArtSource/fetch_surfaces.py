"""Downloads CC0 surface scans from Poly Haven and logs each license. Usage: fetch_surfaces.py <4k|8k> id [id ...]"""
import json, os, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
UA = "GameAssetFetcher/1.0"; res = sys.argv[1]; root = os.path.dirname(os.path.abspath(__file__)); log = os.path.join(root, "../docs/ASSET_LICENSES.md")
WANT = {"Diffuse": "BaseColor", "nor_gl": "Normal", "Rough": "Rough", "AO": "AO", "Metal": "Metal", "Displacement": "Height"}
def get(url): return json.loads(subprocess.run(["curl", "-sf", "-m", "40", "-A", UA, url], capture_output=True, check=True).stdout)
def one(i):
    try: files, info = get(f"https://api.polyhaven.com/files/{i}"), get(f"https://api.polyhaven.com/info/{i}")
    except subprocess.CalledProcessError: return f"{i}: NOT FOUND"
    out = os.path.join(root, "Surfaces", i); os.makedirs(out, exist_ok=True); got = []
    for k, name in WANT.items():
        f = files.get(k, {}).get(res, {}); f = f.get("png") or f.get("jpg")
        if not f: continue
        p = os.path.join(out, f"{i}_{name}." + f["url"].rsplit(".", 1)[1])
        if not os.path.exists(p): subprocess.run(["curl", "-sf", "-m", "150", "-A", UA, "-o", p, f["url"]], check=True)
        got.append(name)
    row = f"| {i} ({res} surface) | Poly Haven | {', '.join(info['authors'])} | CC0 | https://polyhaven.com/a/{i} | 2026-12-23 |\n"
    return i, got, row
with ThreadPoolExecutor(4) as ex: results = list(ex.map(one, sys.argv[2:]))
have = open(log).read()
with open(log, "a") as f:
    for r in results:
        print(r if isinstance(r, str) else (r[0], r[1]))
        if not isinstance(r, str) and r[0] + " (" not in have: f.write(r[2])
