import OpenEXR, numpy as np, cv2, os, math
out='../../src/AF.Mixer.Visuals/Android'; os.makedirs(out,exist_ok=True); rng=np.random.default_rng(1)
def read(n):
    p=OpenEXR.File(f'lay2/{n}.exr').channels(); a=p['RGBA'].pixels if 'RGBA' in p else np.dstack([p[c].pixels for c in 'RGBA']); return np.maximum(a.astype(np.float32),0)
def code(x): return np.sqrt(x/(x+.6))
def save(n,x,q=93): cv2.imwrite(f'{out}/{n}.jpg',np.clip(x*255+rng.random(x.shape)-.5+.5*0,0,255).round().astype(np.uint8),[cv2.IMWRITE_JPEG_QUALITY,q,cv2.IMWRITE_JPEG_SAMPLING_FACTOR,cv2.IMWRITE_JPEG_SAMPLING_FACTOR_444])
key=read('key'); al=np.clip(key[:,:,3],0,1); H,W=al.shape; print(W,H)
un=np.maximum(al,1/64)[...,None]                                  # Farben ohne Deckkraft: saubere Kanten
save('key',code(key[:,:,:3]/un)[:,:,::-1],92); save('mask',al,96)
lum=lambda n:(read(n)[:,:,:3]/un).max(2)
for n,s in dict(rimleft='left',rimright='right',low='low',mid='middle',high='high',inner='inner',face='lines').items(): save(s,code(lum(n)))
cup=lum('cup'); x0=1920-W; hot=(cup>5).astype(np.uint8); hot[:,:1300-x0]=0; hot[:480]=0
ys,xs=np.nonzero(hot); hull=cv2.convexHull(np.c_[xs,ys].astype(np.int32)); (cx,cy),(d1,d2),deg=cv2.fitEllipse(hull); print('RING',x0,cx+x0,cy,d1/2,d2/2,deg)
t=math.radians(deg); yy,xx=np.mgrid[0:H,0:W]; u=((xx-cx)*math.cos(t)+(yy-cy)*math.sin(t))/(d1/2); v=(-(xx-cx)*math.sin(t)+(yy-cy)*math.cos(t))/(d2/2); r=np.hypot(u,v); m=((r<1.03)&(r>.76)).astype(np.float32); m=cv2.GaussianBlur(m,(0,0),.8)
save('ring',code(cup*m)); save('cup',code(cup*(1-m)))
ang=np.abs(np.arctan2(u,v))/math.pi; seg=(np.floor(np.clip(ang*24,0,23.99))+.5)/24; cv2.imwrite(f'{out}/segments.png',np.where((r<1.2)&(r>.6),(seg*255).round(),0).astype(np.uint8))
print(sum(os.path.getsize(f'{out}/{f}') for f in os.listdir(out))//1024,'KB')
