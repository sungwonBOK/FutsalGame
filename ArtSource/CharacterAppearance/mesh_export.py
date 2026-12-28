import numpy as np,struct,sys
def load(p):
    b=open(p,'rb').read(); nv,ns=struct.unpack_from('ii',b,0); o=8
    a=np.frombuffer(b,'<f4',nv*8,o).reshape(nv,8); o+=nv*32; subs=[]
    for s in range(ns):
        n=struct.unpack_from('i',b,o)[0]; o+=4; subs.append(np.frombuffer(b,'<i4',n,o).reshape(-1,3)); o+=n*4
    return a,subs
if __name__=='__main__':
    a,subs=load(sys.argv[1]+'/BASE.bin')
    for i in [0,1,4,6,9,10,12,13]:
        v=a[np.unique(subs[i])]
        print(i,len(v),'pos',v[:,:3].min(0).round(3),v[:,:3].max(0).round(3),'uv',v[:,6:].min(0).round(3),v[:,6:].max(0).round(3))
    v=a[np.unique(subs[0])]
    # profile at midline
    m=v[abs(v[:,0])<0.004]; m=m[np.argsort(-m[:,1])]
    for r in m[::3]: print(r[[0,1,2,6,7]].round(3))
