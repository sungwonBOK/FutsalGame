# The new head as numbers: base mesh, shapes, and how face points move with each slider. Units: mm, x = the character's left, y up, z toward the viewer.
import numpy as np, gzip, os, re
HERE=os.path.dirname(os.path.abspath(__file__)); D=os.path.join(HERE,"..","blender_user","extensions","user_default","mpfb","data"); T=os.path.join(D,"targets")
import people
def obj():
    v=[];vt=[];F={};g=None
    for l in open(os.path.join(D,"3dobjs","base.obj")):
        p=l.split()
        if not p: continue
        if p[0]=="v": v.append([float(x) for x in p[1:4]])
        elif p[0]=="vt": vt.append([float(x) for x in p[1:3]])
        elif p[0]=="g": g=p[1]
        elif p[0]=="f": F.setdefault(g,[]).append([[int(y)-1 for y in x.split("/")[:2]] for x in p[1:]])
    return np.array(v)*100,np.array(vt),{k:np.array(f) for k,f in F.items()}
V0,VT,FACES=obj(); N=len(V0); BODY=FACES["body"]
EYES=[np.unique(FACES["helper-%s-eye"%s][:,:,0]) for s in "lr"]
def find():
    out={}
    for r,_,fs in os.walk(T):
        for f in fs:
            if f.endswith(".target.gz"): out.setdefault(f[:-10],os.path.join(r,f)) if "expression" not in r else out.setdefault("expr/"+os.path.basename(r)+"/"+f[:-10],os.path.join(r,f))
    return out
PATH=find(); _c={}
def target(n):
    if n not in _c:
        d=np.zeros((N,3))
        for l in gzip.open(PATH[n],"rt"):
            p=l.split()
            if len(p)==4 and p[0][0]!="#": d[int(p[0])]=[float(x) for x in p[1:]]
        _c[n]=d*100
    return _c[n]
def corner(race,sex,age,muscle=.6,weight=.38):
    d=target(f"{race}-{sex}-{age}").copy(); mm={"averagemuscle":1-(muscle-.5)*2,"maxmuscle":(muscle-.5)*2}; ww={"averageweight":weight*2,"minweight":1-weight*2}
    for a,x in mm.items():
        for b,y in ww.items():
            n=f"universal-{sex}-{age}-{a}-{b}"
            if n in PATH: d+=x*y*target(n)
    return d
RACES=("asian","caucasian","african")
# sliders a player would get: left and right move together, each pair is one slider
def sliders():
    out=[]
    for n in sorted(PATH):
        if n.startswith(("r-","expr/","asym")): continue
        r=os.path.basename(os.path.dirname(PATH[n]))
        if r not in ("head","forehead","eyebrows","eyes","nose","mouth","cheek","chin"): continue
        if re.search(r"(nose|mouth|head)-trans-(in|out)$|head-trans|head-back|head-angle|laugh-lines|dimples|eye-bag|septum|nostrils-angle|eye-push|eyefold|philtrum-volume",n): continue
        out.append(n)
    return out
SL=sliders()
def sym(n): return target(n)+target("r-"+n[2:]) if n.startswith("l-") else target(n)
OPP=[("decr","incr"),("down","up"),("in","out"),("backward","forward"),("concave","convex"),("compress","uncompress")]
def pair(n):
    for a,b in OPP:
        for x,y in((a,b),(b,a)):
            if n.endswith("-"+x) and n[:-len(x)]+y in SL: return SL.index(n[:-len(x)]+y)
    return -1
PAIR=np.array([pair(n) for n in SL])
def recipe(race): t=people.FACE[race]["t"]; return np.array([t.get(n,0.) for n in SL])
RECIPE=np.array([recipe(r) for r in RACES])
FIXED=sum(v*target(n) for n,v in people.REAL.items() if n not in SL)+sum(.4*target(s_+n) for s_ in("l-","r-") for n in("eye-bag-decr","ear-wing-decr"))+sum(.2*target(s_+"ear-scale-decr") for s_ in("l-","r-"))
MALE=[(r,"male","young") for r in RACES]; ALL=[(r,s,a) for r in RACES for s in("male","female") for a in("young","old")]
def base_mix(race):
    m=people.FACE[race]["race"]; return np.array([m[RACES.index(c[0])] if c[1:]==("male","young") else 0. for c in ALL])
_all=None
def tensor():
    global _all
    if _all is None: _all=(np.array([corner(*c) for c in ALL]),np.array([sym(n) for n in SL]))
    return _all
def build(mix,s,extra=0):
    C,Q=tensor(); return V0+FIXED+np.tensordot(mix,C,1)+np.tensordot(s,Q,1)+extra
if __name__=="__main__": print(len(SL),"shapes",sum(PAIR>=0)//2,"pairs"); print(SL)
