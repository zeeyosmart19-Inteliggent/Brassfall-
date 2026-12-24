"""Compiles all game code with Unity's own compiler, without starting Unity. Finds typing mistakes in seconds. Nothing is written into the project.
Usage: python3 docs/check-code.py [a folder for the results]"""
import glob, json, os, re, subprocess, sys, tempfile, concurrent.futures as cf
os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Brassfall')); out = sys.argv[1] if len(sys.argv) > 1 else tempfile.mkdtemp()
sdk = '/Applications/Unity/Hub/Editor/6000.6.0f1/Unity.app/Contents/Resources/Scripting/DotNetSdk/'; csc = glob.glob(sdk + 'sdk/*/Roslyn/bincore/csc.dll')[0]
dag = max((os.path.dirname(p) for p in glob.glob('Library/Bee/artifacts/*.dag/Brassfall.Sim.rsp')), key=os.path.getmtime)
defs = {}
for p in glob.glob('Assets/Brassfall/**/*.asmdef', recursive=True): defs[json.load(open(p))['name']] = os.path.dirname(p)
names = [n for n in defs if os.path.exists(f'{dag}/{n}.rsp')]; print('not checked:', [n for n in defs if n not in names])
def sources(n):
    own = defs[n]; inner = [d for m, d in defs.items() if m != n and d.startswith(own + '/')]
    return [f for f in glob.glob(own + '/**/*.cs', recursive=True) if not any(f.startswith(d + '/') for d in inner)]
needs = {}; lines = {}
for n in names:
    keep = []; needs[n] = set()
    for l in open(f'{dag}/{n}.rsp').read().splitlines():
        s = l.strip().strip('"')
        if s.startswith('Assets/Brassfall/') and s.endswith('.cs') or re.match(r'-(out|refout|analyzer|additionalfile|generatedfilesout)', s): continue
        m = re.search(r'-r(?:eference)?:"?.*/(Brassfall[\w.]*?)\.(?:ref\.)?dll"?$', l)
        if m and m[1] in names: needs[n].add(m[1]); l = f'-r:"{out}/{m[1]}.dll"'
        keep.append(l)
    lines[n] = keep
def build(n):
    rsp = f'{out}/{n}.rsp'; open(rsp, 'w').write('\n'.join(lines[n] + [f'-out:"{out}/{n}.dll"', '-nowarn:0169,0649,0414,0067'] + [f'"{f}"' for f in sources(n)])); r = subprocess.run([sdk + 'dotnet', csc, '-noconfig', '-nologo', '@' + rsp], capture_output=True, text=True); return n, r.returncode, [l for l in (r.stdout + r.stderr).splitlines() if 'error' in l]
done, bad = set(), {}
while len(done) + len(bad) < len(names):
    ready = [n for n in names if n not in done and n not in bad and needs[n] <= done]
    if not ready: print('skipped:', [n for n in names if n not in done and n not in bad]); break
    with cf.ThreadPoolExecutor(4) as pool:
        for n, code, errors in pool.map(build, ready):
            if code: bad[n] = errors; print('\n'.join(sorted(set(errors))[:25]) or f'{n} failed')
            else: done.add(n)
print('CODE_OK' if len(done) == len(names) else f'{len(done)} of {len(names)} are fine'); sys.exit(len(done) != len(names))
