"""Usage: check-bakes.py <folder with *_Mask.png>...  Fails when a baked map came out empty, which happens when the graphics memory is full."""
import sys,glob,subprocess
bad=0
for d in sys.argv[1:]:
    for f in sorted(glob.glob(d.rstrip('/')+'/*_Mask.png')):
        def top(p,c): 
            o=subprocess.run(['ffmpeg','-v','error','-i',p,'-vf','scale=32:32:flags=area','-f','rawvideo','-pix_fmt','rgba','-'],capture_output=True).stdout; return max(o[c::4])
        ao=top(f,1); col=max(top(f.replace('_Mask','_BaseColor'),c) for c in range(3))
        if ao<60 or col<10: bad+=1; print('EMPTY MAP',f.split('/')[-1],'shade %.0f colour %.0f'%(ao,col))
sys.exit(1 if bad else 0)
