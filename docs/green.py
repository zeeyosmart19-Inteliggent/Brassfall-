"""Usage: green.py <folder>...  Lists pictures with bright green stripes (light data lost by the graphics chip)."""
import sys,glob,subprocess
for d in sys.argv[1:]:
    bad=[]; fs=sorted(glob.glob(d+'/*.png'))
    for f in fs:
        p=subprocess.run(['ffmpeg','-v','error','-i',f,'-vf','scale=160:90','-f','rawvideo','-pix_fmt','rgb24','-'],capture_output=True).stdout
        n=sum(1 for i in range(0,len(p),3) if p[i+1]>45 and p[i+1]>2.2*p[i] and p[i+1]>2.2*p[i+2])
        if n>150: bad.append((f.split('/')[-1],n))
    print(d,len(fs),'pictures, green in',len(bad),bad[:4])
