import bpy, addon_utils, sys, os, importlib, math
from mathutils import Vector
addon_utils.enable("bl_ext.user_default.mpfb", default_set=True)
B="bl_ext.user_default.mpfb.services."
HS=importlib.import_module(B+"humanservice").HumanService
AS=importlib.import_module(B+"assetservice").AssetService
TS=importlib.import_module(B+"targetservice").TargetService
OUT=os.path.abspath(sys.argv[sys.argv.index("--")+1]); os.makedirs(OUT,exist_ok=True)
def macro(a,c,f,**k):
    d=TS.get_default_macro_info_dict(); d.update(gender=1.0,age=.5,muscle=.72,weight=.42,proportions=.75,height=.55); d.update(k); d["race"]={"asian":a,"caucasian":c,"african":f}; return d
PEOPLE=[("asian",macro(1,0,0),"young_asian_male","short02","eyebrow001"),("caucasian",macro(0,1,0,height=.6),"young_caucasian_male","short04","eyebrow006"),("african",macro(0,0,1,muscle=.78),"young_african_male","afro01","eyebrow010")]
def build(name,m,skin,hair,brow):
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    b=HS.create_human(macro_detail_dict=m); b.name=name
    HS.set_character_skin(AS.find_asset_absolute_path(skin+".mhmat",asset_subdir="skins"),b,skin_type="GAMEENGINE")
    HS.add_builtin_rig(b,"game_engine")
    for sub,f,t in [("eyes","low-poly.mhclo","Eyes"),("eyebrows",brow+".mhclo","Eyebrows"),("eyelashes","eyelashes02.mhclo","Eyelashes"),("tongue","tongue01.mhclo","Tongue"),("teeth","teeth_base.mhclo","Teeth"),("hair",hair+".mhclo","Hair")]:
        p=AS.find_asset_absolute_path(f,asset_subdir=sub)
        if p: HS.add_mhclo_asset(p,b,asset_type=t,material_type="GAMEENGINE")
        else: print("MISSING",f)
    return b
if __name__=="__main__":
    sc=bpy.context.scene
    for n,(name,m,skin,hair,brow) in enumerate(PEOPLE):
        b=build(name,m,skin,hair,brow)
        for o in bpy.data.objects: print("OBJ",name,o.name,o.type,len(o.data.vertices) if o.type=="MESH" else len(o.data.bones),tuple(round(x,2) for x in o.dimensions))
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT,name+".blend"))
        eng=[e.identifier for e in sc.render.bl_rna.properties["engine"].enum_items]
        sc.render.engine="BLENDER_EEVEE" if "BLENDER_EEVEE" in eng else eng[0]
        w=sc.world or bpy.data.worlds.new("w"); sc.world=w; w.color=(.12,.13,.15)
        def light(p,e,c):
            l=bpy.data.lights.new("l","AREA"); l.energy=e; l.color=c; l.size=1.2; o=bpy.data.objects.new("l",l); o.location=p; o.rotation_euler=(Vector((0,0,1.5))-Vector(p)).to_track_quat("-Z","Y").to_euler(); sc.collection.objects.link(o)
        light((1.6,-2.2,2.6),110,(1,.93,.85)); light((-1.8,-1.2,1.9),35,(.8,.9,1)); light((-.8,2,2.5),90,(.7,.85,1))
        h=max((o.matrix_world@Vector(c)).z for o in bpy.data.objects if o.type=="MESH" and o.name.startswith(name) for c in o.bound_box)
        cam=bpy.data.cameras.new("c"); co=bpy.data.objects.new("c",cam); sc.collection.objects.link(co); sc.camera=co
        top=b.matrix_world@Vector((0,0,0)); H=[o for o in bpy.data.objects if o.type=="ARMATURE"][0]; hb=H.matrix_world@H.data.bones["head"].head_local; print("HEAD",hb)
        for tag,yaw,dist,z,lens in (("f0",0,1.0,hb.z+.06,85),("f1",35,1.0,hb.z+.06,85),("f2",90,1.0,hb.z+.06,85),("b0",15,5.2,hb.z*.58,70)):
            a=math.radians(yaw); t=Vector((0,hb.y if tag[0]=="f" else 0,z)); co.location=t+Vector((math.sin(a)*dist,-math.cos(a)*dist,0)); co.rotation_euler=(t-co.location).to_track_quat("-Z","Y").to_euler(); cam.lens=lens
            sc.render.resolution_x,sc.render.resolution_y=560,720; sc.render.filepath=os.path.join(OUT,f"{name}_{tag}.png"); bpy.ops.render.render(write_still=True)
