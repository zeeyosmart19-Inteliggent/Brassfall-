"""Downloads CC0 prop scans (FBX plus textures) from Poly Haven and logs each license. Usage: fetch_models.py <2k|4k> id [id ...]"""
import json, os, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
UA = "GameAssetFetcher/1.0"; res = sys.argv[1]; root = os.path.dirname(os.path.abspath(__file__)); log = os.path.join(root, "../docs/ASSET_LICENSES.md")
OK = (".fbx", ".png", ".jpg", ".jpeg", ".exr")
def get(url): return json.loads(subprocess.run(["curl", "-sf", "-m", "40", "-A", UA, url], capture_output=True, check=True).stdout)
def one(i):
    try: files, info = get(f"https://api.polyhaven.com/files/{i}"), get(f"https://api.polyhaven.com/info/{i}")
    except subprocess.CalledProcessError: return f"{i}: NOT FOUND"
    f = files.get("fbx", {}).get(res, {}).get("fbx")
    if not f: return f"{i}: no fbx at {res}"
    out = os.path.realpath(os.path.join(root, "Models", i)); n = 0
    for rel, url in [(i + ".fbx", f["url"])] + [(k, v["url"]) for k, v in f.get("include", {}).items()]:
        p = os.path.realpath(os.path.join(out, rel))
        if not p.startswith(out + os.sep) or not p.lower().endswith(OK) or not url.startswith("https://dl.polyhaven.org/"): print("skipped", i, rel); continue
        os.makedirs(os.path.dirname(p), exist_ok=True); n += 1
        if not os.path.exists(p): subprocess.run(["curl", "-sf", "-m", "240", "-A", UA, "-o", p, url], check=True)
    return i, n, f"| {i} ({res} prop) | Poly Haven | {', '.join(info['authors'])} | CC0 | https://polyhaven.com/a/{i} | {__import__("datetime").date.today()} |\n"
def safe(i):
    try: return one(i)
    except Exception as e: return f"{i}: FAILED {e}"
with ThreadPoolExecutor(5) as ex: results = list(ex.map(safe, sys.argv[2:]))
have = open(log).read()
with open(log, "a") as f:
    for r in results:
        print(r if isinstance(r, str) else r[:2])
        if not isinstance(r, str) and r[0] + " (" not in have: f.write(r[2])
