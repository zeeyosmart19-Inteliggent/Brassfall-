"""Suggests where a 4 m screen would cut the most over-long sight lines. Input: captures/sightlines.txt from MapTests."""
import re,sys
seg=[[float(x) for x in re.findall(r"-?\d+\.\d",l)][:6] for l in open("captures/sightlines.txt")]
def cut(s,x,z,ax,w=2.0):
    x0,y0,z0,x1,y1,z1=s
    if ax=='x':
        if (x0-x)*(x1-x)>=0: return False
        t=(x-x0)/(x1-x0); return abs(z0+t*(z1-z0)-z)<w
    if (z0-z)*(z1-z)>=0: return False
    t=(z-z0)/(z1-z0); return abs(x0+t*(x1-x0)-x)<w
print(len(seg)); rem=seg
for _ in range(10):
    if not rem: break
    b=max(((sum(cut(s,x,z,a) for s in rem),x,z,a) for x in range(-46,47,2) for z in range(-25,28,1) for a in 'xz'),key=lambda b:b[0]); print(b, [s for s in rem if cut(s,*b[1:])][0]); rem=[s for s in rem if not cut(s,*b[1:])]
