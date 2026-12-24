"""Sixteen frames of one burning flame in a 4 by 4 sheet, brightest at the root and torn into tongues at the top. Loops."""
import numpy as np, sys, bpy   # run with: blender -b --python flame.py -- <out.png>
N=256; F=16; rng=np.random.default_rng(4)
def layer(cx,cy,ct): return rng.random((ct,cy,cx))
def noise(g,x,y,t):
    ct,cy,cx=g.shape; x=x%cx; y=y%cy; t=t%ct; x0,y0,t0=np.floor(x).astype(int),np.floor(y).astype(int),int(t); f=lambda v:v*v*(3-2*v); fx,fy,ft=f(x-x0),f(y-y0),f(t-t0); a=0
    for k,wt in((0,1-ft),(1,ft)):
        G=g[(t0+k)%ct]; a=a+wt*((G[y0%cy,x0%cx]*(1-fx)+G[y0%cy,(x0+1)%cx]*fx)*(1-fy)+(G[(y0+1)%cy,x0%cx]*(1-fx)+G[(y0+1)%cy,(x0+1)%cx]*fx)*fy)
    return a
Ls=[(layer(4*2**o,4*2**o,4),2**o) for o in range(5)]
def fbm(x,y,t,rise): return sum(noise(g,x*4*m,(y*4*m+rise*(4*m if o==0 else 4*m)),t+o)*0.5**o for o,(g,m) in enumerate(Ls))/1.94
X,Y=np.meshgrid((np.arange(N)+.5)/N*2-1,1-(np.arange(N)+.5)/N); sheet=np.zeros((N*4,N*4,4),np.uint8)
for i in range(F):
    p=i/F; w=fbm(X*.35+3,Y*.6,p*4,-p)-.5; w2=fbm(X*.35+7,Y*.6+2,p*4,-p)-.5; x=X+w*1.5*Y**.8+.0; y=np.clip(Y-.04+w2*.35,0,1.2)
    wide=.46*np.sqrt(np.clip(y*7,0,1))*np.clip(1-y,0,1)**.75; core=1-np.abs(x)/np.maximum(wide,1e-3); n=fbm(X*.7,Y*.8+1,p*4,-p); I=np.clip(core*1.25+(n-.5)*2.6*(0.35+y)-y*.35,0,1)
    edge=np.clip((1-np.abs(X))*5,0,1)*np.clip(Y*12,0,1)*np.clip((1-Y)*6,0,1); I=I*I*(3-2*I)*edge; rgb=np.stack([I**.9,.42*I**1.9,.10*I**3.6],-1); s=np.where(rgb<=.0031308,rgb*12.92,1.055*np.maximum(rgb,1e-6)**(1/2.4)-.055)
    r,c=divmod(i,4); sheet[r*N:(r+1)*N,c*N:(c+1)*N,:3]=np.clip(s*255,0,255); sheet[r*N:(r+1)*N,c*N:(c+1)*N,3]=255
px=np.ones((N*4,N*4,4),np.float32); px[...,:3]=sheet[::-1,:,:3]/255.0   # Blender keeps the bottom row first
im=bpy.data.images.new('flame',N*4,N*4); im.pixels.foreach_set(px.ravel()); im.filepath_raw=sys.argv[-1]; im.file_format='PNG'; im.save(); print('FLAME_OK')
