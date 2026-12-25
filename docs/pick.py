"""Usage: pick.py <out.png> <folder/name-part>...  Lays the pictures whose names hold the parts side by side, three in a row."""
import sys,glob,subprocess
fs=[]
for a in sys.argv[2:]:
    d,n=a.rsplit('/',1); f=sorted(glob.glob(f'{d}/*{n}*.png'))
    if f: fs.append(f[0])
    else: print('missing',a)
c=['ffmpeg','-v','error','-y']
for f in fs: c+=['-i',f]
n=len(fs); fl=''.join(f'[{i}]scale=720:405[v{i}];' for i in range(n))+''.join(f'[v{i}]' for i in range(n))+f'xstack=inputs={n}:fill=black:layout='+'|'.join(f'{i%3*720}_{i//3*405}' for i in range(n))
subprocess.run(c+['-filter_complex',fl,sys.argv[1]],check=True)
