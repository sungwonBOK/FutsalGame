# Builds the game's player model: one body with its clothes, eyes, lashes and brow cards (Player.fbx),
# and the list of shape changes every slider and choice makes (Player.morphs).
#
# Needs Blender with the MPFB 2.0.18 extension and the MakeHuman CC0 system assets pack, both installed under
# ../blender_user (set BLENDER_USER_RESOURCES to that folder). Run from the folder that holds this scripts folder:
#   blender -b -P scripts/build_player.py -- game_out
# then: python scripts/headframe.py, python scripts/tex_face.py <Textures>, tex_brows.py <Textures>, tex_kit.py <Textures>
# Copy Player.fbx to Assets/_Game/Characters/Player, Player.morphs, Player.json and HeadFrame.json to this folder,
# and run Tools/Futsal/Appearance/Build Assets in Unity.
import bpy, bmesh, sys, os, importlib.util, math, importlib, numpy as np, time, struct, json
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
HERE=os.path.dirname(os.path.abspath(sys.argv[sys.argv.index("-P")+1]))
sp=importlib.util.spec_from_file_location("mk",os.path.join(HERE,"make.py")); mk=importlib.util.module_from_spec(sp); sp.loader.exec_module(mk)
HS,AS,TS,OUT,B=mk.HS,mk.AS,mk.TS,mk.OUT,mk.B
ES=importlib.import_module(B+"exportservice").ExportService; OS=importlib.import_module(B+"objectservice").ObjectService
A=sys.argv[sys.argv.index("--")+1:]; WHO,KIND="player","normal"; T0=time.time()
def log(*a): print("LOG",round(time.time()-T0),*a,flush=True)
sys.path.insert(0,HERE); import space; from people import FACE,BODY,REAL,both
import sliders as SLD
MIX=(1/3,1/3,1/3); HEIGHT=.55; NORMAL,NORMAL_T=BODY["normal"]; MUSCLE,MUSCLE_T=BODY["muscle"]
def T(n): return space.target(n)[:,[0,2,1]]*np.array([1,-1,1])/1000
def tw(d): return sum((w*T(n) for n,w in d.items()),np.zeros((space.N,3)))
def sw(d): return sum((w*(T(n)+T("r-"+n[2:]) if n.startswith("l-") else w*T(n)) for n,w in d.items()),np.zeros((space.N,3)))
# the start face: what the three origin recipes share
keys=sorted(set().union(*[FACE[r]["t"] for r in space.RACES])); BASE_T={k:round(sum(FACE[r]["t"].get(k,0) for r in space.RACES)/3,3) for k in keys}
for k in list(BASE_T):
    for a,b_ in space.OPP:
        for x,y in ((a,b_),(b_,a)):
            o=k[:-len(x)]+y
            if k in BASE_T and k.endswith("-"+x) and o in BASE_T and BASE_T[k]>=BASE_T[o]: BASE_T[k]-=BASE_T.pop(o)
# eyes a little more open than the recipes' average: the average reads as tired
for k in ("l-eye-height2-decr","r-eye-height2-decr"): BASE_T.pop(k,None)
for k in ("l-eye-scale-incr","r-eye-scale-incr"): BASE_T[k]=.1
def coords(o):
    kb=o.data.shape_keys.key_blocks; n=len(o.data.vertices); basis=np.zeros(n*3); kb[0].data.foreach_get("co",basis); out=basis.copy(); t=np.zeros(n*3)
    for k in kb[1:]:
        if k.value: k.data.foreach_get("co",t); out+=k.value*(t-basis)
    return out.reshape(-1,3)
def variant(race=MIX,**k):
    m=dict(NORMAL); m.update(k); o=HS.create_human(macro_detail_dict=mk.macro(*race,height=HEIGHT,**m)); c=coords(o); bpy.data.objects.remove(o); return c
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
VAR={"base":variant(),"muscle":variant(**MUSCLE),"heavy":variant(weight=.72),"light":variant(weight=.12),"female":variant(gender=0.0,muscle=.5,weight=.40)}
for i,r in enumerate(space.RACES): VAR[r]=variant(race=tuple(1.0 if j==i else 0.0 for j in range(3)))
log("VARIANTS",{k:(round(float(v[:13380,2].max()),3),round(float(v[:13380,2].min()),3)) for k,v in VAR.items()})
b=HS.create_human(macro_detail_dict=mk.macro(*MIX,height=HEIGHT,**NORMAL)); b.name=WHO
c0=coords(b); TS.load_target(b,TS.target_full_path("head-oval"),weight=1.0,name="head-oval"); err=np.abs(coords(b)-c0-T("head-oval")).max(); log("TARGET CHECK m",err,np.abs(T("head-oval")).max())
assert err<1e-5
for k in b.data.shape_keys.key_blocks:
    if k.name=="head-oval": k.value=0
for n,v in {**BASE_T,**NORMAL_T}.items():
    p=TS.target_full_path(n)
    if not p: log("NO TARGET",n); continue
    TS.load_target(b,p,weight=v,name=n)
HS.set_character_skin(AS.find_asset_absolute_path("young_caucasian_male.mhmat",asset_subdir="skins"),b,skin_type="GAMEENGINE")
HS.add_builtin_rig(b,"game_engine")
for sub,f,t in [("eyes","low-poly.mhclo","Eyes"),("eyebrows","eyebrow001.mhclo","Eyebrows"),("eyelashes","eyelashes02.mhclo","Eyelashes"),("clothes","shoes06.mhclo","Clothes")]:
    HS.add_mhclo_asset(AS.find_asset_absolute_path(f,asset_subdir=sub),b,asset_type=t,material_type="GAMEENGINE")
root=ES.create_character_copy(b,name_suffix="_x"); body=OS.find_object_of_type_amongst_nearest_relatives(root,"Basemesh")
for o in [root]+list(OS.get_list_of_children(root)):
    if o.type=="MESH" and o.data.shape_keys:
        bpy.context.view_layer.objects.active=o; bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.ops.object.shape_key_remove(all=True,apply_mix=True)
P0=np.array([v.co[:] for v in body.data.vertices]); assert len(P0)==space.N
G0={g.name:np.zeros(space.N) for g in body.vertex_groups}; gn=[g.name for g in body.vertex_groups]
for v in body.data.vertices:
    for g in v.groups: G0[gn[g.group]][v.index]=g.weight
ES.bake_modifiers_remove_helpers(body,bake_masks=False,bake_subdiv=True,remove_helpers=True,also_proxy=True)
key={tuple(np.round(p,6)):i for i,p in enumerate(P0)}; BIDX=np.array([key[tuple(np.round(v.co[:],6))] for v in body.data.vertices]); log("BODY VERTS",len(BIDX),"max index",BIDX.max(),"in order",bool((np.diff(BIDX)>0).all()))
mine=[root]+list(OS.get_list_of_children(root)); rig=[o for o in mine if o.type=="ARMATURE"][0]
for o in list(bpy.data.objects):
    if o not in mine: bpy.data.objects.remove(o)
sc=bpy.context.scene; vl=bpy.context.view_layer
J=lambda n,t=False:(rig.matrix_world@(rig.data.bones[n].tail_local if t else rig.data.bones[n].head_local))
def only(o):
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); vl.objects.active=o
# ---- close the lips: find the slit from the front, bring both edges to its middle
def slit(x,z0,tr,yf):
    z=z0-.012; gap=[]
    while z<z0+.012:
        h=tr.ray_cast(Vector((x,yf-.2,z)),Vector((0,1,0)))
        if h[0] is None or h[0].y>yf+.013+abs(x)*.55: gap.append(z)
        z+=.0002
    return (min(gap),max(gap)) if gap else None
lg=body.vertex_groups.get("lips") or body.vertex_groups.get("Lips")
if lg:
    for it in range(3):
        me=body.data; LV=[v.index for v in me.vertices if any(g.group==lg.index and g.weight>.5 for g in v.groups)]; Lc=np.array([me.vertices[i].co for i in LV]); z0=Lc[:,2].mean(); yf=Lc[:,1].min(); wx=np.abs(Lc[:,0]).max()
        tr=BVHTree.FromPolygons([v.co[:] for v in me.vertices],[p.vertices[:] for p in me.polygons]); xs=np.linspace(-wx*.9,wx*.9,41); g=[slit(x,z0,tr,yf) for x in xs]; op=np.array([q[1]-q[0] if q else 0 for q in g]); md=np.array([(q[0]+q[1])/2 if q else np.nan for q in g]); log("LIPGAP mm",round(op.max()*1000,2))
        if op.max()<.0004: break
        ok=~np.isnan(md); md=np.interp(xs,xs[ok],md[ok])
        for v in me.vertices:
            c=v.co
            if abs(c.x)<wx and c.y<yf+.03 and abs(c.z-z0)<.03:
                o_=np.interp(c.x,xs,op)+.0003; m_=np.interp(c.x,xs,md); t=c.z-m_; k=math.exp(-(max(0,abs(t)-o_/2)/.007)**2)*(1-max(0,(c.y-yf-.018)/.012)); c.z-=math.copysign(o_/2,t)*k
# ---- body data
names=[g.name for g in body.vertex_groups]; N=len(body.data.vertices); V=np.array([v.co for v in body.data.vertices])
W={}
for v in body.data.vertices:
    for g in v.groups: W.setdefault(names[g.group],np.zeros(N))[v.index]=g.weight
gw=lambda *p:sum((x for k,x in W.items() if k.startswith(p)),np.zeros(N))
log("GROUPS",[k for k in W if k not in rig.data.bones],"VERTS",N)
arm=gw("upperarm","lowerarm","hand","index","middle","ring","pinky","thumb"); head=gw("head"); neckw=gw("neck"); thigh=gw("thigh"); calf=gw("calf","foot","ball")
ua,el=J("upperarm_l"),J("lowerarm_l"); th,kn,an=J("thigh_l"),J("calf_l"),J("foot_l"); neck=J("neck_01"); chest=J("spine_03").z; S1=1 if ua.x>0 else -1
print("JOINTS",ua,el,th,kn,neck,chest)
def grow(P,c,e):
    d=P-c; d[:,2]*=0; l=np.linalg.norm(d,axis=1,keepdims=True)+1e-6; return P+d/l*e
def solid(name,pieces,voxel,smooth):
    bm=bmesh.new()
    for P in pieces:
        if len(P)<4: continue
        vs=[bm.verts.new(p) for p in P]; r=bmesh.ops.convex_hull(bm,input=vs); bmesh.ops.delete(bm,geom=list({g for g in r["geom_interior"]+r["geom_unused"] if isinstance(g,bmesh.types.BMVert)}),context="VERTS")
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:]); me=bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o=bpy.data.objects.new(name,me); sc.collection.objects.link(o)
    only(o); me.remesh_voxel_size=voxel; me.use_remesh_fix_poles=False; me.use_remesh_preserve_volume=False; bpy.ops.object.voxel_remesh()
    bm=bmesh.new(); bm.from_mesh(me)
    for i in range(smooth): bmesh.ops.smooth_vert(bm,verts=bm.verts[:],factor=.5,use_axis_x=True,use_axis_y=True,use_axis_z=True)
    bm.to_mesh(me); bm.free(); log(name,len(me.vertices)); return o
def bands(P,lo,hi,h,step):
    z=lo
    while z<hi:
        s=P[(P[:,2]>=z)&(P[:,2]<=z+h)]
        if len(s)>3: yield z+h/2,s
        z+=step
def cut(o,planes,hole=None):
    bm=bmesh.new(); bm.from_mesh(o.data)
    for p,n,sel in planes:
        g=set(f for f in bm.faces if sel(f.calc_center_median()))
        for f in list(g): g.update(f.verts); g.update(f.edges)
        bmesh.ops.bisect_plane(bm,geom=list(g),plane_co=p,plane_no=n,clear_outer=True)
    if hole:
        # cut exactly along the neckline: split every edge it crosses, then every face between two crossings
        f=hole[0]; val={v:f(v.co) for v in bm.verts}; new=set()
        for e in list(bm.edges):
            p,q=e.verts; fp,fq=val[p],val[q]
            if (fp<0)!=(fq<0):
                lo,hi=0.0,1.0; A_,B_=p.co.copy(),q.co.copy()
                for _ in range(12):
                    m=(lo+hi)/2
                    if (f(A_.lerp(B_,m))<0)==(fp<0): lo=m
                    else: hi=m
                _,nv=bmesh.utils.edge_split(e,p,(lo+hi)/2); val[nv]=0.0; new.add(nv)
        for fc in list(bm.faces):
            on=[v for v in fc.verts if v in new]
            if len(on)==2 and not any(v in on[0].link_edges[0].verts and False for v in on): 
                try: bmesh.utils.face_split(fc,on[0],on[1])
                except ValueError: pass
        bmesh.ops.delete(bm,geom=[q for q in bm.faces if min(val.get(v,0) for v in q.verts)<0],context="FACES")
    for i in range(12): # no ears or pinched points along the edge, or the collar strip breaks there
        bad=[f for f in bm.faces if sum(e.is_boundary for e in f.edges)>=len(f.verts)-1 or any(sum(e.is_boundary for e in v.link_edges)>2 for v in f.verts if v.is_boundary)]
        if not bad: break
        bmesh.ops.delete(bm,geom=bad,context="FACES")
    seen=set(); isl=[]
    for f in bm.faces:
        if f in seen: continue
        st=[f]; seen.add(f); c=[]
        while st:
            q=st.pop(); c.append(q)
            for e in q.edges:
                for r in e.link_faces:
                    if r not in seen: seen.add(r); st.append(r)
        isl.append(c)
    isl.sort(key=len); bmesh.ops.delete(bm,geom=[f for c in isl[:-1] for f in c],context="FACES")
    bmesh.ops.remove_doubles(bm,verts=[v for v in bm.verts if v.is_boundary],dist=.004)
    for i in range(14 if hole else 10):
        new={}
        for v in bm.verts:
            if v.is_boundary:
                n=[e.other_vert(v).co for e in v.link_edges if e.is_boundary]
                if len(n)==2: new[v]=(v.co*2+n[0]+n[1])/4
        for v,c in new.items(): v.co=c
    bm.to_mesh(o.data); bm.free()
def loops(bm):
    left={e for e in bm.edges if e.is_boundary}; out=[]
    while left:
        e=left.pop(); L=[e]; st=[e]
        while st:
            for v in st.pop().verts:
                for q in v.link_edges:
                    if q in left: left.remove(q); L.append(q); st.append(q)
        out.append(L)
    return out
def center(L): 
    vs={v for e in L for v in e.verts}; return sum((v.co for v in vs),Vector())/len(vs)
def ring(bm,L,move,mat):
    r=bmesh.ops.extrude_edge_only(bm,edges=L); nv=[g for g in r["geom"] if isinstance(g,bmesh.types.BMVert)]; ne=[g for g in r["geom"] if isinstance(g,bmesh.types.BMEdge) and g.is_boundary]
    for f in r["geom"]:
        if isinstance(f,bmesh.types.BMFace): f.material_index=mat; f.smooth=True
    c=sum((v.co for v in nv),Vector())/len(nv)
    for v in nv: v.co=move(v.co.copy(),c)
    return ne
def simulate(o,pin,frames,mass,bend,tension,shrink=0,fine=False):
    g=o.vertex_groups.new(name="PIN")
    for v in o.data.vertices:
        w=pin(v.co)
        if w>0: g.add([v.index],w,"REPLACE")
    m=o.modifiers.new("Cloth","CLOTH"); s=m.settings; s.quality=7; s.mass=mass; s.tension_stiffness=tension; s.compression_stiffness=tension*.6; s.shear_stiffness=tension*.35; s.bending_stiffness=bend; s.tension_damping=8; s.air_damping=2; s.vertex_group_mass="PIN"; s.shrink_min=shrink
    c=m.collision_settings; c.use_collision=True; c.distance_min=.004; c.collision_quality=3; c.use_self_collision=True; c.self_distance_min=.003
    m.point_cache.frame_start=1; m.point_cache.frame_end=frames; sc.frame_start=1; sc.frame_end=frames
    for f in range(1,frames+1): sc.frame_set(f)
    dg=bpy.context.evaluated_depsgraph_get(); e=o.evaluated_get(dg); me=bpy.data.meshes.new_from_object(e); o.modifiers.clear(); o.vertex_groups.clear(); o.data=me; only(o)
    if fine: m=o.modifiers.new("S","SUBSURF"); m.levels=1; bpy.ops.object.modifier_apply(modifier="S")   # the collar needs the finer edge to sit cleanly
    sc.frame_set(1); log("SIM",o.name)
def collider(o,th=.004):
    m=o.modifiers.new("Collision","COLLISION"); o.collision.thickness_outer=th; o.collision.cloth_friction=3
arms_mod=[m for m in body.modifiers if m.type=="ARMATURE"]
for m in arms_mod: m.show_viewport=False
collider(body)
# ---- shorts
leg=th.z+(kn.z-th.z)*.62; waist=th.z+.085; crotch=th.z-.075; cy=J("pelvis").y
P=V[(arm<.3)&(calf<.9)]; pcs=[]
for z,s in bands(P,crotch-.02,waist+.03,.045,.03):
    c=np.array([0,s[:,1].mean(),0]); pcs.append(grow(s,c,.010+.012*max(0,min(1,(waist-z)/(waist-crotch)))))
for sg in (1,-1):
    Q=P[P[:,0]*sg>0]
    for z,s in bands(Q,leg-.05,crotch+.05,.05,.035):
        c=np.array([s[:,0].mean(),s[:,1].mean(),0]); k=max(0,min(1,(crotch+.05-z)/(crotch+.05-leg))); g=grow(s,c,.016+.016*k); g[:,0]=sg*np.maximum(g[:,0]*sg,.024); pcs.append(g)
shorts=solid("Shorts",pcs,.013,5); cut(shorts,[(Vector((0,0,leg)),Vector((0,0,-1)),lambda c:True),(Vector((0,0,waist)),Vector((0,0,1)),lambda c:True)])
simulate(shorts,lambda c:max(0,min(1,(c.z-waist+.05)/.03)),50,.3,1.6,13)
collider(shorts,.003)
# ---- shirt
hem=th.z-.055; d=(el-ua).normalized(); L=(el-ua).length; P=V[(arm<.45)&(head<.3)]; pcs=[]; ref=None
bs=list(bands(P,hem-.06,neck.z+.05,.04,.025))
C=min(bs,key=lambda t:abs(t[0]-(ua.z-.10)))[1]; cc=np.array([0,C[:,1].mean(),0]); fall=.66 if KIND=="muscle" else .86
for z,s in bs:
    c=np.array([0,s[:,1].mean(),0]); t=max(0,min(1,(chest-z)/(chest-hem))); e=.010+(.004 if KIND=="muscle" else .012)*t
    if z>neck.z-.03: s=s[(np.abs(s[:,0])<.2)]; e=.012
    g=grow(s,c,e)
    if z<ua.z-.10:
        q=(C-cc)*np.array([fall,fall,0])+cc; q[:,2]=z; g=np.vstack([g,grow(q,cc,.012)])
    pcs.append(g)
for sg in (1,-1):
    u=np.array([ua.x*sg,ua.y,ua.z]); ax=np.array([d.x*sg,d.y,d.z]); Q=V[(arm>.15)&(V[:,0]*sg>0)]; t=(Q-u)@ax; pos=-.03
    while pos<L*(.58 if KIND=="muscle" else .64):
        s=Q[(t>=pos)&(t<=pos+.05)]
        if len(s)>3:
            tt=(s-u)@ax; r=s-u-tt[:,None]*ax; m=r.mean(0); r=r-m; n=np.linalg.norm(r,axis=1,keepdims=True)+1e-6; k=max(0,min(1,pos/(L*.6))); pcs.append(u+m+tt[:,None]*ax+r+r/n*(.006+(.005 if KIND=="muscle" else .012)*k))
        pos+=.03
shirt=solid("Shirt",pcs,.013,5)
nw=V[(neckw>.5)&(np.abs(V[:,2]-neck.z-.03)<.015)]; rx=np.abs(nw[:,0]).max()+.020; ny=(nw[:,1].max()+nw[:,1].min())/2; ry=(nw[:,1].max()-nw[:,1].min())/2+.030; nc=(0,ny-.014); print("NECK",rx,ry,nc)
def fn(c): return -1 if c.z<neck.z-.2 or abs(c.x)>.15 else 0
Zc=neck.z+.004
Zl=neck.z-.080
def parts(c): return math.hypot((c.x-nc[0])/rx,(c.y-nc[1])/(ry*(.95 if c.y<nc[1] else 1))),Zc+.10*(c.y-nc[1])-c.z
def hole(c):
    if c.z<neck.z-.17 or abs(c.x)>.15: return 1
    # the round back of the neckline and the dip at the front meet in a corner; blend them so the collar built on the edge does not fold there
    k,h=parts(c); a=min(k-1,h/.07); b_=(Zl+25*c.x*c.x-c.z)/.07; m=max(a,b_); return m+math.log(math.exp(8*(a-m))+math.exp(8*(b_-m)))/8
def snap(c):
    if c.z<neck.z-.17 or abs(c.x)>.14: return None
    k,h=parts(c)
    lo=Zl+25*c.x*c.x
    if (lo-c.z)/.07>min(k-1,h/.07): return Vector((c.x,c.y,lo))
    if h<.07*(k-1): return Vector((c.x,c.y,c.z+h))
    return Vector((nc[0]+(c.x-nc[0])/k,nc[1]+(c.y-nc[1])/k,c.z))
planes=[(Vector((0,0,hem)),Vector((0,0,-1)),lambda c:abs(c.x)<abs(ua.x)*1.25)]
for sg in (1,-1):
    p=ua.lerp(el,.50 if KIND=="muscle" else .56); planes.append((Vector((p.x*sg,p.y,p.z)),Vector((d.x*sg,d.y,d.z)),lambda c,sg=sg:c.x*sg>abs(ua.x)*.95 and c.z>hem+.12))
cut(shirt,planes,(hole,snap))
simulate(shirt,lambda c:1 if hole(c)<.12 else max(0,.6-(hole(c)-.12)*4),60,.28,.95,11,fine=True)
# ---- hems, collar, cuffs
def finish(o,fn):
    bm=bmesh.new(); bm.from_mesh(o.data)
    for f in bm.faces: f.material_index=0; f.smooth=True
    bmesh.ops.smooth_vert(bm,verts=[v for v in bm.verts if not v.is_boundary],factor=.35,use_axis_x=True,use_axis_y=True,use_axis_z=True)
    for Lp in loops(bm):
        if len(Lp)<12:   # a small tear left where the neckline's corner was cut: close it
            bmesh.ops.holes_fill(bm,edges=Lp,sides=0); continue
        for i in range(6):
            new={}
            for v in {v for e in Lp for v in e.verts}:
                n=[e.other_vert(v).co for e in v.link_edges if e.is_boundary]
                if len(n)==2: new[v]=(v.co*2+n[0]+n[1])/4
            for v,c in new.items(): v.co=c
        fn(bm,Lp,center(Lp))
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:]); bm.to_mesh(o.data); bm.free(); idx=[p.material_index for p in o.data.polygons]; o.data.materials.clear(); o.data.materials.append(bpy.data.materials.new(o.name)); o.data.materials.append(bpy.data.materials.new(o.name+"Trim")); o.data.polygons.foreach_set("material_index",idx); print("TRIM",o.name,sum(idx))
def radial(ax):
    def f(c,m,along,inn): r=c-m; r-=ax*r.dot(ax); return c+ax*along-r.normalized()*inn
    return f
tree=BVHTree.FromPolygons([tuple(v) for v in V.tolist()],[p.vertices[:] for p in body.data.polygons if max(head[i] for i in p.vertices)<.6])
def clear(p,gap):
    q,n,_,_=tree.find_nearest(p)
    if q is None: return p
    k=(p-q).dot(n); return p+n*(gap-k) if k<gap and (p-q).length<.04 else p
def shirt_ends(bm,Lp,c):
    if c.z>neck.z-.12 and abs(c.x)<.05:
        f=radial(Vector((0,0,1)))
        for v in {v for e in Lp for v in e.verts}: v.co=clear(v.co,.007)
        E=ring(bm,Lp,lambda p,m:clear(f(p,m,.002,-.0018),.0085),1); E=ring(bm,E,lambda p,m:clear(f(p,m,.014,.005),.0075),1); E=ring(bm,E,lambda p,m:clear(f(p,m,.0008,.0035),.003),1); ring(bm,E,lambda p,m:clear(f(p,m,-.007,-.001),.002),1)   # the turned-in edge stays shorter than the band, or it shows below it at the front
    elif abs(c.x)>abs(ua.x):
        f=radial(Vector((d.x*(1 if c.x*ua.x>0 else -1),d.y,d.z))); E=ring(bm,Lp,lambda p,m:f(p,m,.0015,-.0018),1); E=ring(bm,E,lambda p,m:f(p,m,.016,.0),1); E=ring(bm,E,lambda p,m:f(p,m,.0005,.004),1); ring(bm,E,lambda p,m:f(p,m,-.035,.001),1)
    else:
        f=radial(Vector((0,0,-1))); E=ring(bm,Lp,lambda p,m:f(p,m,.012,.0),0); E=ring(bm,E,lambda p,m:f(p,m,.0005,.004),0); ring(bm,E,lambda p,m:f(p,m,-.03,.001),0)
def shorts_ends(bm,Lp,c):
    if c.z>waist-.03: return
    f=radial(Vector((0,0,-1))); E=ring(bm,Lp,lambda p,m:f(p,m,.0015,-.0015),1); E=ring(bm,E,lambda p,m:f(p,m,.012,.0),1); E=ring(bm,E,lambda p,m:f(p,m,.0005,.004),1); ring(bm,E,lambda p,m:f(p,m,-.035,.001),1)
finish(shirt,shirt_ends); finish(shorts,shorts_ends)
# ---- socks follow the leg, with a shin guard underneath
top=kn.z-.065
socks=body.copy(); socks.data=body.data.copy(); socks.name="Socks"; sc.collection.objects.link(socks); socks.modifiers.clear()
bm=bmesh.new(); bm.from_mesh(socks.data); w=calf; keep=set(np.nonzero((calf>.4)&(V[:,2]<top+.05)&(V[:,2]>an.z-.02))[0].tolist())
bmesh.ops.delete(bm,geom=[f for f in bm.faces if not all(v.index in keep for v in f.verts)],context="FACES"); bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],plane_co=(0,0,top),plane_no=(0,0,1),clear_outer=True)
bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context="VERTS"); bmesh.ops.subdivide_edges(bm,edges=bm.edges[:],cuts=1,use_grid_fill=True); bm.normal_update()
mid=(top+an.z)/2; lx={s:np.mean(V[(calf>.8)&(V[:,0]*s>0)&(np.abs(V[:,2]-mid)<.05)][:,0]) for s in (1,-1)}
for v in bm.verts:
    s=1 if v.co.x>0 else -1; g=math.exp(-((v.co.x-lx[s])/.035)**4)*max(0,1-((v.co.z-mid-.01)/.115)**4)*(1 if v.normal.y<-.2 else 0); wr=.0012*math.sin(v.co.z*330+3*math.sin(v.co.x*60+v.co.y*40))*max(0,1-abs(v.co.z-an.z-.07)/.06)
    v.co+=v.normal*((.0045+.007*g+wr)*max(.1,min(1,(v.co.z-an.z+.005)/.03)))
bm.to_mesh(socks.data); bm.free()
def sock_ends(bm,Lp,c):
    if c.z<top-.05: return
    f=radial(Vector((0,0,1))); E=ring(bm,Lp,lambda p,m:f(p,m,.001,-.002),1); E=ring(bm,E,lambda p,m:f(p,m,.022,-.0005),1); E=ring(bm,E,lambda p,m:f(p,m,.0005,.003),1); ring(bm,E,lambda p,m:f(p,m,-.03,.003),1)
finish(socks,sock_ends)
sh=[o for o in bpy.data.objects if "shoes" in o.name][0]; bm=bmesh.new(); bm.from_mesh(sh.data); bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],plane_co=(0,0,an.z-.002),plane_no=(0,0,1),clear_outer=True); bm.to_mesh(sh.data); bm.free()
# ---- flat front and back pattern space: left half front, right half back, 1 unit = 1.3 m
def uv(o,ref,base):
    me=o.data
    while me.uv_layers: me.uv_layers.remove(me.uv_layers[0])
    l=me.uv_layers.new(name="UVMap"); mid=J("spine_02").y if o is shirt else J("pelvis").y
    for p in me.polygons:
        back=p.normal.y>0 if abs(p.normal.y)>.15 else p.center.y>mid
        for i in p.loop_indices:
            c=me.vertices[me.loops[i].vertex_index].co; x=c.x/1.3; l.data[i].uv=((.75-x if back else .25+x),(c.z-ref)/1.3+base+(.32 if o is shirt and abs(p.center.x)>abs(ua.x)-.006 and p.center.z>hem+.2 else 0))
uv(shirt,hem,.12); uv(shorts,waist,.5); uv(socks,top,.5)
print("UVREF",(neck.z-hem)/1.3+.12,(chest-hem)/1.3+.12,abs(ua.x)/1.3)
# ---- weights
body.modifiers.remove([m for m in body.modifiers if m.type=="COLLISION"][0])
for o in (shirt,shorts,socks):
    for m in list(o.modifiers): o.modifiers.remove(m)
    if o is not socks:
        only(o); m=o.modifiers.new("W","DATA_TRANSFER"); m.object=body; m.use_vert_data=True; m.data_types_verts={"VGROUP_WEIGHTS"}; m.vert_mapping="POLYINTERP_NEAREST"; m.layers_vgroup_select_src="ALL"; m.layers_vgroup_select_dst="NAME"
        bpy.ops.object.datalayout_transfer(modifier="W"); bpy.ops.object.modifier_apply(modifier="W")
        bad=[g for g in o.vertex_groups if g.name not in rig.data.bones or g.name.startswith(("head","hand","index","middle","ring","pinky","thumb","ball","foot"))]
        for g in bad: o.vertex_groups.remove(g)
        nm=[g.name for g in o.vertex_groups]; M=np.zeros((len(o.data.vertices),len(nm)))
        for v in o.data.vertices:
            for g in v.groups: M[v.index,g.group]=g.weight
        E=np.array([e.vertices[:] for e in o.data.edges]); D=np.zeros(len(M)); np.add.at(D,E[:,0],1); np.add.at(D,E[:,1],1)
        for i in range(14):
            Q=np.zeros_like(M); np.add.at(Q,E[:,0],M[E[:,1]]); np.add.at(Q,E[:,1],M[E[:,0]]); M=.5*M+.5*Q/np.maximum(D,1)[:,None]
        M/=np.maximum(M.sum(1,keepdims=True),1e-6); o.vertex_groups.clear()
        for k,n in enumerate(nm):
            g=o.vertex_groups.new(name=n)
            for i in np.nonzero(M[:,k]>.004)[0]: g.add([int(i)],float(M[i,k]),"REPLACE")
log("WEIGHTS")
# ---- what the coarse body looks like to everything that follows it
me=body.data; CV=np.array([v.co[:] for v in me.vertices]); tris=[]
for p in me.polygons:
    vs=p.vertices[:]
    for k in range(1,len(vs)-1): tris.append((vs[0],vs[k],vs[k+1]))
near=BVHTree.FromPolygons([tuple(x) for x in CV.tolist()],tris)
def bary(p,a,b_,c):
    v0=b_-a; v1=c-a; v2=np.array(p)-a; d00=v0@v0; d01=v0@v1; d11=v1@v1; d20=v2@v0; d21=v2@v1; den=d00*d11-d01*d01
    if abs(den)<1e-18: return (1.0,0.0,0.0)
    v=(d11*d20-d01*d21)/den; w=(d00*d21-d01*d20)/den; return (1-v-w,v,w)
def follow(o,rounds=2):
    rows=[]
    for v in o.data.vertices:
        loc,_,fi,_=near.find_nearest(o.matrix_world@v.co); a,b_,c=tris[fi]; w=bary(loc,CV[a],CV[b_],CV[c]); r={}
        for k,x in zip((a,b_,c),w): r[int(BIDX[k])]=r.get(int(BIDX[k]),0)+float(x)
        rows.append(r)
    nb=[[] for _ in rows]
    for e in o.data.edges: a,b_=e.vertices; nb[a].append(b_); nb[b_].append(a)
    for _ in range(rounds):
        new=[]
        for i,r in enumerate(rows):
            if not nb[i]: new.append(r); continue
            d={k:w*.5 for k,w in r.items()}; n=len(nb[i])
            for j in nb[i]:
                for k,w in rows[j].items(): d[k]=d.get(k,0)+w*.5/n
            top=sorted(d.items(),key=lambda t:-t[1])[:8]; s=sum(w for _,w in top); new.append({k:w/s for k,w in top})
        rows=new
    return rows
def clo(path):
    L=open(path,encoding="utf8").read().split("\n"); i=[k for k,l in enumerate(L) if l.startswith("verts")][0]; rows=[]
    for l in L[i+1:]:
        p=l.split()
        if not p or not p[0].lstrip("-").isdigit(): break
        rows.append({int(p[0]):1.0} if len(p)==1 else {int(p[k]):float(p[3+k]) for k in range(3)})
    return rows
ROWS={}; shoes=[o for o in bpy.data.objects if "shoes" in o.name][0]; eyes=[o for o in bpy.data.objects if "low-poly" in o.name][0]; lashes=[o for o in bpy.data.objects if "eyelash" in o.name][0]; browp=[o for o in bpy.data.objects if "eyebrow" in o.name][0]
for o,n in ((shirt,"Shirt"),(shorts,"Shorts"),(socks,"Socks")): o.name=n; ROWS[n]=follow(o); log("FOLLOW",n,len(ROWS[n]))
shoes.name="Shoes"; ROWS["Shoes"]=[{} for _ in shoes.data.vertices]
for o,n,f in ((eyes,"Eyes","eyes/low-poly/low-poly.mhclo"),(lashes,"Lashes","eyelashes/eyelashes02/eyelashes02.mhclo")):
    r=clo(os.path.join(HERE,"..","blender_user","extensions",".user","user_default","mpfb","data",f)); o.name=n
    if len(r)==len(o.data.vertices): log("PROXY",n,len(r),"off by m",np.mean([np.abs(sum(w*P0[k] for k,w in q.items())-np.array(v.co[:])).max() for q,v in zip(r,o.data.vertices)]),max(np.abs(sum(w*P0[k] for k,w in q.items())-np.array(v.co[:])).max() for q,v in zip(r,o.data.vertices)))
    else: log("PROXY COUNT DIFFERS",n,len(r),len(o.data.vertices)); r=follow(o,0)
    ROWS[n]=r
# ---- hide covered skin
def covered(i):
    c=V[i]; sg=1 if c[0]*ua.x>0 else -1; u=np.array([ua.x*sg,ua.y,ua.z]); ax=np.array([d.x*sg,d.y,d.z]); t=(c-u)@ax/L
    if head[i]>.3 or gw_low[i]>.3: return False
    if arm[i]>.5: return t<.34
    if c[2]>leg+.10: return c[2]<neck.z-.06 and hole(Vector(c))>.22
    return c[2]<top-.035
# the hidden points sit well inside the clothes, so every face that touches one can go
gw_low=gw("lowerarm","hand","index","middle","ring","pinky","thumb"); hid=set(i for i in range(N) if covered(i))
bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.delete(bm,geom=[f for f in bm.faces if any(v.index in hid for v in f.verts)],context="FACES_ONLY"); bm.to_mesh(me); bm.free()
assert len(me.vertices)==N
# ---- smooth the body once (Catmull-Clark) and keep the recipe, so every shape change can be smoothed the same way
def subdivide(nv,faces,fuv):
    edges={}; vf=[[] for _ in range(nv)]
    for fi,f in enumerate(faces):
        for k in range(len(f)):
            a,b_=f[k],f[(k+1)%len(f)]; edges.setdefault((min(a,b_),max(a,b_)),[]).append(fi)
        for v in f: vf[v].append(fi)
    ve=[[] for _ in range(nv)]
    for e in edges: ve[e[0]].append(e); ve[e[1]].append(e)
    eid={e:nv+i for i,e in enumerate(edges)}; f0=nv+len(edges)
    frow=[{v:1/len(f) for v in f} for f in faces]; erow=[]
    def add(q,k,w): q[k]=q.get(k,0)+w
    for e,fs in edges.items():
        q={}
        if len(fs)==2:
            add(q,e[0],.25); add(q,e[1],.25)
            for fi in fs:
                for v,w in frow[fi].items(): add(q,v,.25*w)
        else: add(q,e[0],.5); add(q,e[1],.5)
        erow.append(q)
    vrow=[]
    for v in range(nv):
        es=ve[v]; n=len(es); bnd=[e for e in es if len(edges[e])!=2]; q={}
        if n==0 or len(bnd) not in (0,2): q={v:1.0}
        elif bnd:
            add(q,v,.75)
            for e in bnd: add(q,e[0] if e[1]==v else e[1],.125)
        else:
            add(q,v,(n-3)/n)
            for fi in vf[v]:
                for u,w in frow[fi].items(): add(q,u,w/(n*len(vf[v])))
            for e in es: add(q,v,1/(n*n)); add(q,e[0] if e[1]==v else e[1],1/(n*n))
        vrow.append(q)
    quads=[]; quv=[]; parent=[]
    for fi,f in enumerate(faces):
        n=len(f); uv=np.array(fuv[fi]); c=uv.mean(0)
        for k in range(n):
            a,b_,p=f[k],f[(k+1)%n],f[k-1]; quads.append((a,eid[(min(a,b_),max(a,b_))],f0+fi,eid[(min(a,p),max(a,p))])); quv.append((uv[k],(uv[k]+uv[(k+1)%n])/2,c,(uv[k]+uv[k-1])/2)); parent.append(fi)
    return vrow+erow+frow,quads,quv,parent
faces=[list(p.vertices) for p in me.polygons]; uvl=me.uv_layers[0].data; fuv=[[tuple(uvl[i].uv) for i in p.loop_indices] for p in me.polygons]
# skin that belongs to the head's own patch of the texture gets a texture of its own
par={}
def find(x):
    while par.setdefault(x,x)!=x: par[x]=par[par[x]]; x=par[x]
    return x
for f,u in zip(faces,fuv):
    ks=[(v,round(a,5),round(b_,5)) for v,(a,b_) in zip(f,u)]
    for k in ks[1:]: par[find(k)]=find(ks[0])
nose=int(np.argmin(np.where(head>.9,V[:,1],9))); isl=[find((f[0],round(u[0][0],5),round(u[0][1],5))) for f,u in zip(faces,fuv)]
noseisl=[isl[i] for i,f in enumerate(faces) if nose in f][0]; onface=[x==noseisl for x in isl]; fu=np.array([p for f,u,k in zip(faces,fuv,onface) if k for p in u]); lo=fu.min(0); size=(fu.max(0)-lo).max()/.98; lo-=.01*size
log("FACE PATCH",sum(onface),"of",len(faces),"uv",lo,size,"lowest m",min(V[v][2] for f,k in zip(faces,onface) if k for v in f),"neck",neck.z)
rows,quads,quv,parent=subdivide(N,faces,fuv)
used=sorted({i for q in quads for i in q}); re={i:k for k,i in enumerate(used)}; rows=[rows[i] for i in used]; quads=[tuple(re[i] for i in q) for q in quads]; NF=len(rows)
R=np.array([i for i,r in enumerate(rows) for _ in r]); C=np.array([k for r in rows for k in r]); Wt=np.array([w for r in rows for w in r.values()])
def fine(x):
    x=np.asarray(x,float); out=np.zeros((NF,)+x.shape[1:]); np.add.at(out,R,(Wt[:,None]*x[C]) if x.ndim>1 else Wt*x[C]); return out
FV=fine(CV); ROWS["Body"]=[{int(BIDX[k]):w for k,w in r.items()} for r in rows]
bones=[g.name for g in body.vertex_groups if g.name in rig.data.bones]; Wc=np.zeros((N,len(bones)))
for v in me.vertices:
    for g in v.groups:
        n=body.vertex_groups[g.group].name
        if n in bones: Wc[v.index,bones.index(n)]=g.weight
Wf=fine(Wc); Wf/=np.maximum(Wf.sum(1,keepdims=True),1e-9)
def mesh(name,verts,polys,uvs,mats,weights):
    m=bpy.data.meshes.new(name); m.from_pydata([tuple(p) for p in verts],[],[tuple(p) for p in polys]); m.update(); l=m.uv_layers.new(name="UVMap"); l.data.foreach_set("uv",np.asarray(uvs,float).reshape(-1)); o=bpy.data.objects.new(name,m); sc.collection.objects.link(o)
    for n in mats[0]: m.materials.append(bpy.data.materials.new(n))
    m.polygons.foreach_set("material_index",mats[1]); m.polygons.foreach_set("use_smooth",[True]*len(m.polygons))
    for k,n in enumerate(bones):
        idx=np.nonzero(weights[:,k]>.004)[0]
        if len(idx)==0: continue
        g=o.vertex_groups.new(name=n)
        for i in idx: g.add([int(i)],float(weights[i,k]),"REPLACE")
    return o
quv=np.array(quv); pf=np.array([onface[p] for p in parent]); quv[pf]=(quv[pf]-lo)/size
skin=mesh("Body",FV,quads,quv,(("Face","Skin"),[0 if k else 1 for k in pf]),Wf); log("BODY",NF,len(quads))
# ---- brow cards: the skin around each brow, lifted a hair, with its own flat picture space (u along the brow, v across it)
BP=np.array([browp.matrix_world@v.co for v in browp.data.vertices]); ax=np.abs(BP[:,0]); x0,x1=np.percentile(ax,[2,98]); cf=np.polyfit(ax,BP[:,2],2); yb=BP[:,1].mean(); BH=.020
bu=(np.abs(FV[:,0])-x0)/(x1-x0); bv=(FV[:,2]-np.polyval(cf,np.clip(np.abs(FV[:,0]),x0,x1)))/BH; okv=(bu>-.40)&(bu<1.35)&(np.abs(bv)<1)&(FV[:,1]<yb+.03)
cq=[q for q,k in zip(quads,pf) if k and all(okv[i] for i in q) and len({FV[i][0]>0 for i in q})==1]; cu=sorted({i for q in cq for i in q}); cr={i:k for k,i in enumerate(cu)}
skin.data.update(); SN=np.array([v.normal[:] for v in skin.data.vertices])
brows=mesh("Brows",FV[cu]+SN[cu]*.0003,[tuple(cr[i] for i in q) for q in cq],[((bu[i]+.40)/1.75,(bv[i]+1)/2) for q in cq for i in q],(("Brows",),[0]*len(cq)),Wf[cu]); ROWS["Brows"]=[ROWS["Body"][i] for i in cu]; log("BROWS",len(cu),len(cq),"x",x0,x1,"curve",cf)
bpy.data.objects.remove(browp); bpy.data.objects.remove(body)
# ---- everything joins the skeleton; every corner remembers which point it came from
meshes=[o for o in bpy.data.objects if o.type=="MESH"]
for o in meshes:
    for m in list(o.modifiers): o.modifiers.remove(m)
    m=o.modifiers.new("Armature","ARMATURE"); m.object=rig; o.parent=rig; o.data.shade_smooth() if hasattr(o.data,"shade_smooth") else None
    l=o.data.uv_layers.new(name="ID"); ids=np.array([lp.vertex_index for lp in o.data.loops]); l.data.foreach_set("uv",np.stack([(ids%1024+.5)/1024,(ids//1024+.5)/1024],1).reshape(-1))
rig.name="Player"; low=min((o.matrix_world@v.co).z for o in meshes for v in o.data.vertices); rig.location.z-=low; vl.update()
# ---- shape changes, as movements of the 19158 MakeHuman points (metres)
MORPH={}
for name,(pos,neg) in {**SLD.FACE,**SLD.BODY}.items(): MORPH["S:"+name+"+"]=sw(pos); MORPH["S:"+name+"-"]=sw(neg)
MORPH["S:BodyBuild+"]=VAR["heavy"]-VAR["base"]; MORPH["S:BodyBuild-"]=VAR["light"]-VAR["base"]
MORPH["C:BodyType:1"]=VAR["muscle"]-VAR["base"]+tw(MUSCLE_T)-tw(NORMAL_T)
fs=VAR["base"][:13380,2].max()/VAR["female"][:13380,2].max(); MORPH["C:Sex:1"]=VAR["female"]*fs-VAR["base"]
nz=J("neck_01").z; hm=np.clip((P0[:,2]-nz+.01)/.05,0,1); hm=hm*hm*(3-2*hm)*np.clip((.11-np.abs(P0[:,0]))/.03,0,1); band=(hm>.2)&(hm<.8)
bh=VAR["base"][:13380,2].max()
for i,r in enumerate(space.RACES):
    dl=VAR[r]*(bh/VAR[r][:13380,2].max())-VAR["base"]; MORPH[f"C:FaceBase:{i+1}"]=hm[:,None]*(dl-dl[band].mean(0))+tw(FACE[r]["t"])-tw(BASE_T)
for i,s in enumerate(SLD.SHAPES): MORPH[f"C:FaceShape:{i+1}"]=T("head-"+s)
# ---- write
def wstr(f,s): q=s.encode(); f.write(struct.pack("<i",len(q))); f.write(q)
with open(os.path.join(OUT,"Player.morphs"),"wb") as f:
    f.write(b"FBM1"); f.write(struct.pack("<i",len(meshes)))
    for o in meshes:
        r=ROWS[o.name]; assert len(r)==len(o.data.vertices),o.name; wstr(f,o.name); f.write(struct.pack("<i",len(r))); np.array([(o.matrix_world@v.co)[:] for v in o.data.vertices],"<f4").tofile(f)
        np.cumsum([0]+[len(q) for q in r]).astype("<i4").tofile(f); np.array([k for q in r for k in q],"<i4").tofile(f); np.array([w for q in r for w in q.values()],"<f4").tofile(f)
    f.write(struct.pack("<ii",space.N,len(MORPH)))
    for n,dl in MORPH.items():
        idx=np.nonzero(np.abs(dl).max(1)>2e-5)[0]; wstr(f,n); f.write(struct.pack("<i",len(idx))); idx.astype("<i4").tofile(f); dl[idx].astype("<f4").tofile(f)
log("MORPHS",len(MORPH),"largest m",{n:round(float(np.abs(dl).max()),4) for n,dl in list(MORPH.items())[-14:]})
EC=[np.array([(eyes.matrix_world@v.co)[:] for v in eyes.data.vertices if (v.co.x>0)==s]) for s in (True,False)]
info=dict(head=list(J("head")),neck=list(J("neck_01")),eye=[list(map(float,e.mean(0))) for e in EC],eyeRadius=float((EC[0].max(0)-EC[0].min(0)).max()/2),femaleScale=float(1/fs),browX=[float(x0),float(x1)],browCurve=[float(x) for x in cf],browHalf=BH,faceUv=[float(lo[0]),float(lo[1]),float(size)],lift=float(-low))
json.dump(info,open(os.path.join(OUT,"Player.json"),"w"),indent=1)
sm=skin.data; sm.calc_loop_triangles(); ul=sm.uv_layers["UVMap"].data; lipc=G0.get("lips",G0.get("Lips",np.zeros(space.N)))[BIDX]; scc=G0.get("scalp",np.zeros(space.N))[BIDX]
ecount={}
for q in quads:
    for k in range(4): e=(min(q[k],q[k-1]),max(q[k],q[k-1])); ecount[e]=ecount.get(e,0)+1
rim=sorted({i for e,c in ecount.items() if c==1 for i in e})
np.savez(os.path.join(OUT,"Player_skin.npz"),V=np.array([(skin.matrix_world@v.co)[:] for v in sm.vertices]),N=np.array([v.normal[:] for v in sm.vertices]),T=np.array([t.vertices[:] for t in sm.loop_triangles]),UV=np.array([[ul[i].uv[:] for i in t.loops] for t in sm.loop_triangles]),part=np.array([sm.polygons[t.polygon_index].material_index for t in sm.loop_triangles]),
 head=fine(head),neck=fine(neckw),lip=fine(lipc),scalp=fine(scc),rim=np.array(rim),eye=np.vstack(EC),lash=np.array([(lashes.matrix_world@v.co)[:] for v in lashes.data.vertices]),browuv=np.stack([bu,bv],1),groups=np.array(sorted(G0)))
bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT,"Player.fbx"),use_selection=True,add_leaf_bones=False,bake_anim=False,mesh_smooth_type="FACE",object_types={"ARMATURE","MESH"},apply_scale_options="FBX_SCALE_ALL")
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT,"Player.blend"))
log("EXPORTED",[(o.name,len(o.data.vertices),len(o.data.polygons)) for o in meshes])
