# Eight brow pictures for the brow card (81 x 40 mm). u runs from the nose outward, the brow's own line is the middle row.
# r strand brightness, a cover. usage: python tex_brows.py <out Textures folder>
import sys, numpy as np
from PIL import Image
from scipy import ndimage as nd
OUT=sys.argv[1]+"/"; W,H=1024,512; PX=W/81.0; U0,U1=.229*W,.8*W
ss=lambda e0,e1,x:(lambda t:t*t*(3-2*t))(np.clip((x-e0)/(e1-e0),0,1))
def brow(seed,shift=lambda a:0*a,size=1.,end=1.,flat=0.,dense=1.):
    rng=np.random.default_rng(seed); X,Y=np.meshgrid(np.arange(W)+.5,np.arange(H)+.5); a=(X-U0)/(U1-U0)
    natural=2.2*(1-(2*np.clip(a,0,1)-.9)**2)-.4*np.clip(a,0,1)+1.0          # mm above the card's middle row: a soft arch, tail a little lower
    centre=(natural*(1-flat)+shift(np.clip(a,0,1)))*PX; half=4.8*size*np.interp(a,[-.05,0,.25,.6,end*.88-.02,end*.88+.03],[.55,.82,1,.86,.38,.12])*PX
    v=(H/2-Y)-centre; area=ss(1.0,.55,np.abs(v)/np.maximum(half,1))*ss(-.09,.03,a)*ss(end*.88+.04,end*.88-.03,a)
    n=int(3000*size*end*dense); pick=np.flatnonzero(area>.03); s=rng.choice(pick,n,p=area.ravel()[pick]/area.ravel()[pick].sum()); sy,sx=np.divmod(s,W); sx=sx+rng.random(n); sy=sy+rng.random(n)
    aa=(sx-U0)/(U1-U0); vv=((H/2-sy)-centre.ravel()[s])/np.maximum(half.ravel()[s],1)
    # direction: inner hairs stand up, the rest lie outward; hairs above the line lean down, below lean up
    ang=np.radians(np.interp(aa,[-.05,.05,.3,1],[80,62,22,4])-vv*np.interp(aa,[0,.3,1],[8,24,30])+rng.normal(0,7,n))
    dx,dy=np.cos(ang),-np.sin(ang); length=rng.uniform(.55,1.15,n)*np.interp(aa,[0,.3,1],[5.5,7.5,5.0])*PX; tone=rng.uniform(.45,1,n); out=np.zeros((H,W)); lum=np.zeros((H,W)); thick=1.15
    for t in np.arange(0,length.max(),.6):
        on=t<length; cx,cy=sx[on]+dx[on]*t,sy[on]+dy[on]*t; w=(1-.75*(t/length[on])**1.5)*thick; ix,iy=np.floor(cx).astype(int),np.floor(cy).astype(int)
        for ox in (0,1):
            for oy in (0,1):
                k=np.where(ox,cx-ix,1-cx+ix)*np.where(oy,cy-iy,1-cy+iy)*w; ok=(ix+ox>=0)&(ix+ox<W)&(iy+oy>=0)&(iy+oy<H)
                np.add.at(out,(iy[ok]+oy,ix[ok]+ox),k[ok]*.55); np.add.at(lum,(iy[ok]+oy,ix[ok]+ox),k[ok]*.55*tone[on][ok])
    cover=1-np.exp(-1.1*out); shade=np.where(out>1e-3,lum/np.maximum(out,1e-3),.7)
    alpha=np.clip(cover*.92+(1-cover)*nd.gaussian_filter(area,4)*.22,0,1)
    return np.stack([shade,shade,shade,alpha],2)
STYLES=[dict(),dict(size=1.45,dense=1.15),dict(size=.62),dict(flat=.8,size=1.05),
 dict(shift=lambda a:2.6*np.interp(a,[0,.62,1],[-.6,1,-1.1]),size=1.1),dict(shift=lambda a:2.0*(1-(2*a-1)**2)-.7),dict(size=1.2,end=.72),dict(shift=lambda a:1.0-4.6*a**2)]
for i,s in enumerate(STYLES): Image.fromarray((np.clip(brow(20+i,**s),0,1)*255+.5).astype('u1'),'RGBA').save(OUT+f"Brow{i}.png")
sheet=Image.new("RGB",(W*2,H*4),(215,180,150))
for i in range(8):
    im=Image.open(OUT+f"Brow{i}.png"); dark=Image.new("RGB",im.size,(40,30,25)); sheet.paste(dark,((i%2)*W,(i//2)*H),im.getchannel("A"))
sheet.resize((W,H*2)).save("game_out/brows_check.png")
