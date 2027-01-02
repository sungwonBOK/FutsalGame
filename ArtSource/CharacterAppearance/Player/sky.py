# How open each head point is to the sky, 0 to 1. Slow, so it runs on several processes and keeps its last answer.
import numpy as np, os, hashlib
from multiprocessing import Pool
from scipy.spatial import cKDTree
from tex_common import V, NRM, T, HEAD, NECK, EYE, info, hf
RAYS,REACH=64,.045
def _setup():
    global A,B,D,tree,hemi,ec,er
    keep=(HEAD+NECK)[T].max(1)>.1; A,B,D=(V[T[keep][:,k]] for k in range(3)); tree=cKDTree((A+B+D)/3)
    g=np.pi*(1+5**.5)*np.arange(RAYS); z=np.sqrt((np.arange(RAYS)+.5)/RAYS); r=np.sqrt(1-z*z); hemi=np.c_[r*np.cos(g),r*np.sin(g),z]
    ec=EYE.reshape(2,-1,3).mean(1); er=info["eyeRadius"]*hf["scale"]
def _some(ids):
    out=[]
    for i in ids:
        p,n=V[i],NRM[i]/(np.linalg.norm(NRM[i])+1e-9); t=np.cross(n,[0,1,0] if abs(n[1])<.9 else [1,0,0]); t/=np.linalg.norm(t); dr=hemi@np.array([t,np.cross(n,t),n])
        near=tree.query_ball_point(p,REACH+.006); e1,e2,o=B[near]-A[near],D[near]-A[near],p+n*.0006-A[near]
        h=np.cross(dr[:,None],e2[None]); det=(e1[None]*h).sum(-1); f=1/np.where(abs(det)<1e-14,1e-14,det); u=f*(o[None]*h).sum(-1); q=np.cross(o,e1); v=f*(dr@q.T); dist=f*(e2*q).sum(-1)[None]
        hit=np.where((u>=0)&(v>=0)&(u+v<=1)&(dist>0)&(dist<REACH),dist,REACH).min(1)
        for c in ec:   # the eyeball shades the lid edge too
            oc=p+n*.0006-c; b=dr@oc; disc=b*b-(oc@oc-er*er); tt=np.where(disc>0,-b-np.sqrt(np.maximum(disc,0)),REACH); hit=np.minimum(hit,np.where((tt>0)&(tt<REACH),tt,REACH))
        out.append((hit/REACH).mean())
    return out
def open_sky():
    key=hashlib.md5(V.tobytes()).hexdigest()[:12]; path=f"game_out/sky_{key}.npy"
    if os.path.exists(path): return np.load(path)
    use=np.nonzero(HEAD+NECK>.3)[0]; parts=np.array_split(use,64); res=np.ones(len(V))
    with Pool(7,initializer=_setup) as pool:
        for ids,vals in zip(parts,pool.map(_some,parts)): res[ids]=vals
    np.save(path,res); return res
