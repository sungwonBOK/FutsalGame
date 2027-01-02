# Kit patterns for shirt, shorts and socks, in the flat front-and-back space game.py gives the clothes.
# usage: python tex_kit.py <out Textures folder>
import sys
from PIL import Image, ImageDraw
OUT=sys.argv[1]+"/"
# ---- kit patterns: r second colour, g accent, b shade; 2048 px = 1.3 m
K=2048; m=lambda v:v/1.3*K
def canvas(): return [Image.new("L",(K*2,K*2),0) for _ in range(3)]
def save(ch,name): Image.merge("RGB",[c.resize((K,K),Image.LANCZOS) for c in ch]).save(OUT+name+".png")
X=lambda x,back=False:((.75-x/1.3) if back else (.25+x/1.3))*K*2
Y=lambda z:(1-(.12+z/1.3))*K*2   # z above the hem
ch=canvas(); D=[ImageDraw.Draw(c) for c in ch]
for back in (False,True):
    for s in (1,-1):
        edge=[(s*.110,-.05),(s*.118,.10),(s*.128,.20),(s*.140,.30),(s*.165,.39)]; pts=[(X(x,back),Y(z)) for x,z in edge]+[(X(s*.30,back),Y(.39)),(X(s*.30,back),Y(-.05))]
        D[0].polygon(pts,fill=255); D[1].line([(X(x,back),Y(z)) for x,z in edge],fill=255,width=20,joint="curve")
        rag=[(s*.085,.66),(s*.115,.56),(s*.150,.47),(s*.168,.385)]; D[1].line([(X(x,back),Y(z)) for x,z in rag],fill=255,width=14,joint="curve")
for a,b in ((.335,.036),(.283,.015)):
    q=[(-.139,a+.045),(0,a),(.139,a+.045),(.139,a+.045-b),(0,a-b),(-.139,a+.045-b)]; D[0].polygon([(X(x),Y(z)) for x,z in q],fill=255)
def shape(pts,c,cx,cz,k,back=False): D[c].polygon([(X(cx+x*k,back),Y(cz+z*k)) for x,z in pts],fill=255)
sh=[(-1,1),(0,1.2),(1,1),(1,-.35),(0,-1.3),(-1,-.35)]; shape(sh,1,.078,.455,.023); [D[1].polygon([(X(.078+x*.0185),Y(.455+z*.0185)) for x,z in sh],fill=0)]; shape(sh,0,.078,.455,.0185); shape([(.2,.9),(-.55,-.1),(-.05,-.1),(-.25,-.9),(.55,.15),(.05,.15)],1,.078,.455,.015)
n=[(-.6,1),(.6,1),(.6,.62),(-.02,-1),(-.46,-1),(.12,.58),(-.6,.58)]; big=[(X(-x*.10,True),Y(.33+z*.125)) for x,z in n]; D[1].polygon(big,fill=255); D[0].line(big+[big[0]],fill=255,width=16,joint="curve"); D[1].line(big+[big[0]],fill=0,width=16,joint="curve")
save(ch,"KitShirt")
Y2=lambda z:(1-(.5+z/1.3))*K*2
ch=canvas(); D=[ImageDraw.Draw(c) for c in ch]
for back in (False,True):
    for s in (1,-1): D[0].polygon([(X(s*x,back),Y2(z)) for x,z in [(.165,.1),(.172,-.15),(.190,-.50),(.4,-.5),(.4,.1)]],fill=255); D[1].line([(X(s*x,back),Y2(z)) for x,z in [(.165,.1),(.172,-.15),(.190,-.50)]],fill=255,width=16)
save(ch,"KitShorts")
ch=canvas(); D=[ImageDraw.Draw(c) for c in ch]
for a,b in ((-.018,.012),(-.040,.012)): D[1].rectangle([0,Y2(a),K*2,Y2(a-b)],fill=255)
save(ch,"KitSocks")
