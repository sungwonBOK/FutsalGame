# Shared by the texture scripts: the new head in the old head's coordinates, and drawing into texture space.
import numpy as np, json
from scipy import ndimage as nd
G="game_out/"; d=np.load(G+"Player_skin.npz"); info=json.load(open(G+"Player.json")); hf=json.load(open(G+"HeadFrame.json"))
U=lambda p:np.stack([-p[...,0],p[...,2],-p[...,1]],-1)
def frame(p): return (U(np.asarray(p))-np.array(hf["origin"]))*hf["scale"]   # head coordinates, metres
V=frame(d["V"]); NRM=U(d["N"]); T=d["T"]; UV=d["UV"]; PART=d["part"]; HEAD=d["head"]; NECK=d["neck"]; LIP=d["lip"]; SCALP=d["scalp"]; RIM=d["rim"]; EYE=frame(d["eye"]); LASH=frame(d["lash"])
ss=lambda e0,e1,x:(lambda t:t*t*(3-2*t))(np.clip((x-e0)/(e1-e0),0,1))
def raster(N,part,values):
    """Bake per-vertex values into the texture space of one part; uncovered texels take the nearest value."""
    k=values.shape[1]; out=np.zeros((N,N,k),'f4'); M=np.zeros((N,N),bool)
    for t,uv in zip(T[PART==part],UV[PART==part]):
        q=values[t]; x,y=uv[:,0]*N,(1-uv[:,1])*N
        x0,x1,y0,y1=int(max(x.min()-1,0)),int(min(x.max()+2,N)),int(max(y.min()-1,0)),int(min(y.max()+2,N))
        dd=(y[1]-y[2])*(x[0]-x[2])+(x[2]-x[1])*(y[0]-y[2])
        if x1<=x0 or y1<=y0 or abs(dd)<1e-9: continue
        X,Y=np.meshgrid(np.arange(x0,x1)+.5,np.arange(y0,y1)+.5)
        u=((y[1]-y[2])*(X-x[2])+(x[2]-x[1])*(Y-y[2]))/dd; v=((y[2]-y[0])*(X-x[2])+(x[0]-x[2])*(Y-y[2]))/dd; c=(u>-.02)&(v>-.02)&(u+v<1.02)
        out[y0:y1,x0:x1][c]=(u[...,None]*q[0]+v[...,None]*q[1]+(1-u-v)[...,None]*q[2])[c]; M[y0:y1,x0:x1]|=c
    i=nd.distance_transform_edt(~M,return_distances=False,return_indices=True)
    return out[i[0],i[1]],M
