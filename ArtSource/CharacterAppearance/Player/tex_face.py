# Face and body skin pictures for the game's player: neutral skin, short hair strokes, hair and beard places, detail, relief.
# usage: python tex_face.py <out Textures folder>
import sys, numpy as np
sys.path.insert(0,"scripts")
from tex_common import *
from PIL import Image
from scipy.spatial import cKDTree
OUT=sys.argv[1]+"/"; N=2048; rng=np.random.default_rng(11)
SKIN="blender_user/extensions/.user/user_default/mpfb/data/skins/young_caucasian_male/young_lightskinned_male_diffuse.png"
noise=lambda s:(lambda n:n/n.std())(nd.gaussian_filter(rng.standard_normal((N,N)),s,mode='wrap'))
lin=lambda x:np.where(x<=.04045,x/12.92,((x+.055)/1.055)**2.4); srgb=lambda x:np.where(x<=.0031308,x*12.92,1.055*np.clip(x,1e-9,None)**(1/2.4)-.055)
def resize(im,size): return Image.merge(im.mode,[c.resize((size,size),Image.BICUBIC) for c in im.split()])
def save(name,x,size=None):
    im=Image.fromarray((np.clip(x,0,1)*255+.5).astype('u1')); (resize(im,size) if size else im).save(OUT+name+'.png')
# ---- how open each point is to the sky (dark in nostrils, between lips, in the ear, under the lids)
from sky import open_sky
# chin, lip bottom, lip top, nose tip, eye, top of the skull: where this head has them
_h=V[HEAD>.5]; _l=V[LIP>.5]; _m=_h[(np.abs(_h[:,0])<.008)&(_h[:,2]>.05)]
MARKS=[float(_m[:,1].min()),float(_l[:,1].min()),float(_l[:,1].max()),float(_h[np.argmax(_h[:,2])][1]),float(EYE[:,1].mean()),float(_h[:,1].max())]
if __name__=="__main__":
    sky=open_sky(); print("sky",sky[HEAD>.5].mean(),"marks",np.round(MARKS,4),"eye",np.round(EYE[EYE[:,0]>0].mean(0),4),"r",info["eyeRadius"]*hf["scale"],"lip z",float(_l[:,2].max()))
    face,faceM=raster(N,0,np.c_[V,sky,LIP,SCALP,HEAD]); P,sky,lipw,scw=face[...,:3],face[...,3],face[...,4],face[...,5]
    lips=nd.gaussian_filter(ss(.35,.65,lipw),2.5)
    # the old head's numbers: warp heights so chin, lips, nose tip and eyes sit where the old formulas expect them
    x=np.abs(P[...,0]); hy=np.interp(P[...,1],MARKS,[-.0606,-.022,.004,.0251,.0625,.1708]); hz=P[...,2]; yr=P[...,1]
    HAIR=np.array([[0,.132],[30,.128],[48,.110],[58,.092],[66,.078],[72,.058],[82,.057],[90,.062],[100,.066],[110,.050],[125,.020],[150,-.008],[180,-.012]])
    angle=lambda Q:np.degrees(np.arctan2(np.abs(Q[...,0]),Q[...,2]-.016)); hairline=lambda Q:Q[...,1]-np.interp(angle(Q),*HAIR.T)
    BEARD_TOP=np.array([[0,-.0282],[14,-.0272],[20,-.0092],[35,-.0032],[55,.0128],[70,.0468],[82,.0508],[90,-.025],[180,-.625]])
    Pw=np.stack([P[...,0],hy,hz],-1)
    def beard_area():
        t=angle(Pw); low=np.interp(t,[0,30,60,85],[-.0652,-.0632,-.0502,-.0152])
        return ss(-.004,.004,np.interp(t,*BEARD_TOP.T)-hy)*ss(-.006,.008,hy-low)*(t<88)
    # ears: points far to the side whose surface faces sideways or lies outside the skull line
    EAR=(x>.066)&(yr<.085)&(yr>.005)&(hz<.03)&(hz>-.045)&faceM
    notlip=1-nd.gaussian_filter((lipw>.3).astype(float),3)
    must=ss(-.001,.003,np.interp(x,[0,.02,.034,.04],[.0133,.0118,-.0012,-.0132])-hy)*ss(-.001,.003,hy-np.interp(x,[0,.02,.03,.036],[.0018,-.0022,-.0152,-.0192]))*(hz>.075)*notlip*(1-ss(.034,.039,x))
    goat=ss(0,.005,np.interp(x,[0,.012,.022,.028],[-.0272,-.0252,-.0282,-.0402])-hy)*ss(-.004,.004,hy+.0652)*(1-ss(.020,.027,x))*notlip*(hz>.04)
    full=np.maximum(beard_area()*notlip,must)*faceM
    soft=lambda m:np.clip(nd.gaussian_filter(m,5)*1.5,0,1); beardF,mustF,goatF=soft(full),soft(must),soft(goat)
    def strokes(field,where,count,length,width,dark=.75):
        gy,gx=np.gradient(nd.gaussian_filter(field,4)); size=np.hypot(gx,gy)+1e-9; gx,gy=gx/size,gy/size
        pick=np.flatnonzero(where>.02); seed=rng.choice(pick,count,p=where.ravel()[pick]/where.ravel()[pick].sum())
        sy,sx=np.divmod(seed,N); sy,sx=sy+rng.random(count),sx+rng.random(count); out=np.zeros((N,N)); turn=rng.normal(0,.28,count); dx,dy=gx.ravel()[seed],gy.ravel()[seed]
        dx,dy=dx*np.cos(turn)-dy*np.sin(turn),dx*np.sin(turn)+dy*np.cos(turn); size=length*rng.uniform(.6,1.2,count); strong=dark*rng.uniform(.55,1,count)
        for s in np.arange(0,length*1.2,.7):
            on=s<size; cx,cy=sx[on]+dx[on]*s,sy[on]+dy[on]*s; ix,iy=np.floor(cx).astype(int),np.floor(cy).astype(int)
            for ox in (0,1):
                for oy in (0,1):
                    w=np.where(ox,cx-ix,1-cx+ix)*np.where(oy,cy-iy,1-cy+iy)*strong[on]*(1-.6*s/size[on]); np.add.at(out,((iy+oy)%N,(ix+ox)%N),w*.7*width)
        return 1-np.exp(-1.25*out)
    under=lambda s,area,k:np.clip(s+(1-s)*area*k,0,1)
    CROWN=np.array([0,.165,-.044]); crown=np.linalg.norm(P-CROWN,axis=-1)
    scalpF=ss(-.0045,.0075,hairline(P)+.0016*noise(9)+.0012*noise(3))*~EAR*faceM
    top=strokes(crown,scalpF,150000,8,1.15); down=-yr+.25*x
    save('FaceHairMask',np.stack([under(top,scalpF,.28),under(strokes(down,beardF,40000,7,1.1),beardF,.16)*(1-lips),under(strokes(down,mustF,6000,7,1.15),mustF,.2)*(1-lips),under(strokes(down,goatF,9000,7,1.15),goatF,.2)*(1-lips)],2))
    # ---- where hair grows: r distance to the edge, g height on the side, b distance behind the front hairline, a distance from the crown
    hv=V[HEAD>.5]; edge=hv[(np.abs(hairline(hv))<.006)&(angle(hv)<64)]
    def places(Q):
        low=np.interp(angle(Q),*HAIR.T); side=ss(60,74,angle(Q)); rise=1-side*(1-np.clip((Q[...,1]-low)/(.147-low),0,1))
        behind=cKDTree(edge).query(Q.reshape(-1,3))[0].reshape(Q.shape[:2])*(hairline(Q)>0); temple=np.exp(-((np.abs(Q[...,0])-.050)/.020)**2)*ss(.0,.05,Q[...,2])
        behind=behind/(.085*(1+.9*temple))+side*ss(.03,-.01,Q[...,2])
        return np.stack([np.clip(.5+hairline(Q)/.03,0,1),rise,np.clip(behind,0,1),np.clip(np.linalg.norm(Q-CROWN,axis=-1)/.10,0,1)],2)
    chin=np.exp(-(x/.040)**2)*ss(.030,-.045,hy)*(hz>-.02)
    save('BeardMap',np.stack([beardF,mustF,goatF,chin],2)[::4,::4]); sp=places(P[::4,::4]); sp[...,0]*=(~EAR&faceM)[::4,::4]; save('ScalpMap',sp)
    # ---- colour: the photo skin made neutral, then redness, blotches, lips, lash line
    src=np.asarray(Image.open(SKIN).convert('RGB'),float)/255; S0=src.shape[0]; lo=np.array(info["faceUv"][:2]); size=info["faceUv"][2]
    box=(int(lo[0]*S0),int((1-lo[1]-size)*S0),int((lo[0]+size)*S0),int((1-lo[1])*S0)); crop=np.asarray(Image.fromarray((src*255).astype('u1')).crop(box).resize((N,N),Image.LANCZOS),float)/255
    inside=nd.binary_erosion(faceM,iterations=6); fill=lambda a,m:a[tuple(nd.distance_transform_edt(~m,return_distances=False,return_indices=True))]
    plain=(hz>.03)&(yr>-.05)&(yr<.1)&(lipw<.05)&inside&(scw<.2); mean=lin(crop[plain]).mean(0); print("mean",mean)
    def neutral(a,m,keep,power=.7):
        a=fill(a,m); blur=np.stack([nd.gaussian_filter(a[...,c],24,mode='nearest') for c in range(3)],2); a=a-(blur-a[m&~keep].mean(0))*.6*(1-nd.gaussian_filter(keep.astype(float),6))[...,None]
        return np.clip(.62*(lin(np.clip(a,0,1))/mean)**power,0,1)
    skin=neutral(crop,inside,lipw>.3)
    near=lambda cx,cy,r:np.exp(-(((x-cx)**2+(hy-cy)**2)/r**2))*(hz>.02)
    red=np.clip((.55*near(.042,.018,.022)+.75*near(.0,.031,.013)+.5*near(.014,.026,.010)+.35*near(0,-.045,.018)+.5*nd.gaussian_filter(EAR.astype(float),4))*(1+.25*noise(20)),0,1.2)
    skin=skin*(1+.006*noise(38)+.005*noise(14)+.008*noise(5))[...,None]*(1-red[...,None]*np.array([.0,.125,.115]))
    skin=skin*(1-near(.0,.10,.05)[...,None]*np.array([0,.005,.035]))
    crack=nd.gaussian_filter(rng.standard_normal((N,N)),(9,1.3)); crack/=crack.std(); skin=skin*(1-lips[...,None]*(np.array([.02,.20,.17])+.025*crack[...,None]))
    spots=np.zeros((N,N)); k=rng.integers(0,N,(150,2)); np.add.at(spots,(k[:,0],k[:,1]),rng.uniform(3,9,150)); skin=skin*(1-np.clip(nd.gaussian_filter(spots,1.6),0,.16)[...,None]*np.array([.6,.9,1.]))
    # lash line and the shade the lids cast: measured from the lashes' roots, so it follows the eye whatever its shape
    hs=cKDTree(V[HEAD>.5]); roots=LASH[hs.query(LASH)[0]<.0015]; dl=cKDTree(roots).query(P.reshape(-1,3))[0].reshape(N,N); print("lash roots",len(roots))
    ec=EYE.reshape(2,-1,3).mean(1); upper=(yr[...,None]>ec[None,None,:,1]).any(-1)&(np.minimum(np.linalg.norm(P-ec[0],axis=-1),np.linalg.norm(P-ec[1],axis=-1))<.03)
    line=np.exp(-(dl/.0011)**2)*np.where(upper,.62,.30); skin=skin*(1-line[...,None]*np.array([.80,.86,.86]))
    save('SkinFace',srgb(skin))
    # ---- detail the player can add: r wrinkles, g freckles, b shade around the eye, a lips
    n6=noise(6)
    def fold(points,width,strength):
        p=np.array(points,float); best=np.full((N,N),9.); along=np.zeros((N,N)); seg=np.r_[0,np.cumsum(np.hypot(*np.diff(p,axis=0).T))]
        for k in range(len(p)-1):
            dd=p[k+1]-p[k]; t=np.clip(((x-p[k,0])*dd[0]+(hy-p[k,1])*dd[1])/(dd@dd),0,1); q=np.hypot(x-p[k,0]-t*dd[0],hy-p[k,1]-t*dd[1]); c=q<best
            best=np.where(c,q,best); along=np.where(c,(seg[k]+t*(seg[k+1]-seg[k]))/seg[-1],along)
        return (.55*np.exp(-(best/width)**2)+.45*np.exp(-(best/(width*3))**2))*ss(0,.18,along)*ss(0,.25,1-along)*strength*np.clip(1+.22*n6,.4,1.3)
    folds=[([(.0165,.031),(.024,.020),(.031,.006),(.0345,-.008)],.0016,.85),([(.030,-.012),(.0325,-.024),(.031,-.036)],.0013,.55),([(.005,.080),(.006,.088),(.0055,.098)],.0011,.6),
     ([(.016,.0515),(.023,.0475),(.032,.0462),(.043,.050)],.0016,.6),([(.018,.046),(.028,.0405),(.039,.041)],.0014,.35),([(.0505,.066),(.057,.071),(.063,.077)],.0009,.6),([(.051,.0625),(.058,.0632),(.0645,.0645)],.0009,.65),([(.0505,.059),(.057,.0555),(.063,.051)],.0009,.6),([(.044,.030),(.050,.015),(.051,-.002)],.0014,.35)]
    folds+=[([(-.004,h),(.012,h+.0022),(.027,h+.001),(.043,h-.0045)],.0011,s) for h,s in ((.106,.6),(.116,.65),(.127,.5))]
    wrinkle=np.max([fold(*f) for f in folds],0)*(hz>.035)
    sp2=np.zeros((N,N)); k=rng.integers(0,N,(5200,2)); sz=rng.uniform(.25,1,5200)
    for s in (2.6,4.2):
        layer=np.zeros((N,N)); pick=sz>.6 if s>4 else sz<=.6; np.add.at(layer,(k[pick,0],k[pick,1]),sz[pick]*2*np.pi*s*s); sp2=np.maximum(sp2,nd.gaussian_filter(layer,s))
    freckle=np.clip(sp2,0,1)*np.exp(-((x-.026)/.026)**2-((hy-.036)/.021)**2)*notlip*(hz>.03)
    shade=np.clip(np.exp(-(dl/.0085)**2)*np.where(upper,.9,.5)*(hz>.05),0,1)
    Image.fromarray((np.clip(np.stack([wrinkle,freckle,shade,lips],2),0,1)*255+.5).astype('u1'),'RGBA').save(OUT+'FaceDetailMask.png')
    # ---- relief: r pores and fine grain, g wrinkle depth, b shade from the sky, a gloss
    grain=crop.mean(2); grain=nd.gaussian_filter(grain,1.2)-nd.gaussian_filter(grain,7); grain=np.clip(grain*inside/grain[inside].std(),-2.5,2.5)
    pit=np.zeros((N,N)); k=rng.integers(0,N,(52000,2)); np.add.at(pit,(k[:,0],k[:,1]),rng.uniform(.4,1,52000)); pit=nd.gaussian_filter(pit,1.5)*9
    porous=np.clip(.30+1.1*near(0,.035,.024)+.9*near(.030,.030,.020)+.5*near(0,.1,.04)+.4*near(0,-.045,.025),0,1.4)
    height=.5+(.034*noise(1.6)*.6+.05*grain-.14*np.clip(pit,0,1.5)*porous)*(1-lips)+.075*lips*crack
    gloss=.62+.20*near(0,.1,.045)+.26*near(0,.035,.022)+.08*near(.035,.02,.02)+.30*lips-.12*beardF+.03*n6
    Image.fromarray((np.clip(np.stack([height,nd.gaussian_filter(wrinkle,2.0),np.clip(ss(.12,.80,sky),0,1),gloss],2),0,1)*255+.5).astype('u1'),'RGBA').save(OUT+'FaceRelief.png')
    # ---- the rest of the body keeps the photo skin's own layout
    full_=np.asarray(Image.fromarray((src*255).astype('u1')).resize((N,N),Image.LANCZOS),float)/255; _,bm=raster(N,1,np.zeros((len(V),1)))
    save('SkinBody',srgb(neutral(full_,nd.binary_erosion(bm,iterations=4),np.zeros((N,N),bool))))
    Image.fromarray((np.stack([faceM,EAR,scalpF>.5],2)*255).astype('u1')).resize((512,512)).save("game_out/tex_check.png")
    boots=np.asarray(Image.open(OUT+"Boots.png").convert("RGB"),float)/255; g=boots.mean(2); g=np.clip(g/np.percentile(g,97),0,1)**.8; save("Boots",np.stack([g,g,g],2))
    # ---- pores repeated over the body
    Mp=512
    def tile(sg): n=nd.gaussian_filter(rng.standard_normal((Mp,Mp)),sg,mode='wrap'); return n/n.std()
    pit=np.zeros((Mp,Mp)); k=rng.integers(0,Mp,(2600,2)); np.add.at(pit,(k[:,0],k[:,1]),1); pit=nd.gaussian_filter(pit,2.2,mode='wrap'); pit/=pit.max()
    cells=np.sort(cKDTree(np.vstack([k+[ox*Mp,oy*Mp] for ox in (-1,0,1) for oy in (-1,0,1)])).query(np.stack(np.mgrid[0:Mp,0:Mp],-1).reshape(-1,2),k=2)[0],1)
    crease=np.exp(-((cells[:,1]-cells[:,0]).reshape(Mp,Mp)/1.6)**2); hh=nd.gaussian_filter(-.9*pit-.55*crease+.12*tile(2),.8,mode='wrap'); gx=np.roll(hh,-1,1)-np.roll(hh,1,1); gy=np.roll(hh,1,0)-np.roll(hh,-1,0)
    nn=np.stack([-gx*2.2,-gy*2.2,np.ones((Mp,Mp))],2); nn/=np.linalg.norm(nn,axis=2,keepdims=True); save('SkinPores',nn*.5+.5)
    print("done")
