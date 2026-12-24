"""Usage: sheet.py <captures folder> <out.png> <name>...   Lays tour pictures side by side, three in a row."""
import subprocess, sys, glob
d, out, names = sys.argv[1], sys.argv[2], sys.argv[3:]
files = [f for n in names for f in sorted(glob.glob(f"{d}/[0-9][0-9]_{n}.png"))[:1]]
print(len(files), "of", len(names), "pictures"); cmd = ["ffmpeg", "-v", "error", "-y"]
for f in files: cmd += ["-i", f]
flt = "".join(f"[{i}]scale=640:360[v{i}];" for i in range(len(files))) + "".join(f"[v{i}]" for i in range(len(files)))
flt += f"xstack=inputs={len(files)}:fill=black:layout=" + "|".join(f"{i % 3 * 640}_{i // 3 * 360}" for i in range(len(files)))
subprocess.run(cmd + ["-filter_complex", flt, out], check=True)
