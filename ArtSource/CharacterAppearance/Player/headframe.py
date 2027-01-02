# Where the new head sits in the old head's coordinates, so hair, sculpting and photo fitting keep their numbers.
import numpy as np, json
d=np.load("game_out/Player_skin.npz"); info=json.load(open("game_out/Player.json")); U=lambda p:np.stack([-p[...,0],p[...,2],-p[...,1]],-1)
new=U(d["V"][d["head"]>.5]); eye=U(np.array(info["eye"])); eye=np.array([abs(eye[:,0]).mean(),eye[:,1].mean(),eye[:,2].mean()])
def marks(v,e):
    mid=np.abs(v[:,0])<.012; front=v[:,2]>v[:,2].max()-.06
    return dict(eyex=e[0],eyey=e[1],eyez=e[2],top=v[:,1].max(),back=v[:,2].min(),nose=v[:,2].max(),chin=v[mid&front][:,1].min(),ear=np.abs(v[:,0]).max(),nosey=v[np.argmax(v[:,2])][1])
# the old model's head, measured once from its mesh in its own head coordinates
mo=dict(eyex=.0307,eyey=.0625,eyez=.0793,top=.1708,back=-.0946,nose=.129,chin=-.0606,ear=.1324,nosey=.0251); mn=marks(new,eye); print("new",{k:round(float(x),4) for k,x in mn.items()})
# old = s*new + t (t only in y and z)
rows=[];rhs=[];wt={"eyex":3,"eyey":3,"eyez":3,"top":1,"back":1,"nose":1,"chin":1,"ear":0,"nosey":1}
for k in mo:
    ax="x" if k in("eyex","ear") else "y" if k in("eyey","top","chin","nosey") else "z"; w=wt[k]
    rows.append([w*mn[k],w*(ax=="y"),w*(ax=="z")]); rhs.append(w*mo[k])
s,ty,tz=np.linalg.lstsq(np.array(rows,float),np.array(rhs),rcond=None)[0]; print("scale",s,"shift",ty,tz)
print("fit",{k:round(float(s*mn[k]+(ty if k in("eyey","top","chin","nosey") else tz if k in("eyez","back","nose") else 0)),4) for k in mn})
hj=U(np.array(info["head"])); print("head joint",hj,"frame origin in model m",[0,-ty/s,-tz/s])
json.dump(dict(scale=float(s),origin=[0.0,float(-ty/s),float(-tz/s)],headJoint=[float(x) for x in hj]),open("game_out/HeadFrame.json","w"))
