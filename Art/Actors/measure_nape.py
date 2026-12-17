"""Temporary nape diagnostic for ref4 (read-only)."""
import sys,struct,json
from pathlib import Path
here=Path(__file__).resolve().parent
sys.path.insert(0,str(here))
import numpy as np
from groom import ramp
import longhair
src=here.parents[1]
f=(src/'.engine/humans/models/ref4.glb').read_bytes()
L=struct.unpack_from('<I',f,12)[0];d=json.loads(f[20:20+L]);data=memoryview(f)[28+L:]
DT=dict([(5126,'<f4'),(5125,'<u4'),(5123,'<u2'),(5121,'u1')])
def view(k):
    v=d['bufferViews'][k];o=v.get('byteOffset',0);return data[o:o+v['byteLength']]
def read(k):
    a=d['accessors'][k];return np.frombuffer(view(a['bufferView']),DT[a['componentType']]).reshape(a['count'],-1)
sk=d['skins'][0];J=sk['joints']
bind=np.linalg.inv(read(sk['inverseBindMatrices']).reshape(-1,4,4).transpose(0,2,1))
skel=dict((d['nodes'][k]['name'],i) for i,k in enumerate(J))
names=[d['nodes'][k]['name'] for k in J]
eye=bind[skel['LeftEye'],:3,3].copy();eye[0]=0
prims=d['meshes'][0]['primitives']
pos=read(prims[0]['attributes']['POSITION']).astype(float)
uv=read(prims[0]['attributes']['TEXCOORD_0'])
bones=read(prims[0]['attributes']['JOINTS_0']);wts=read(prims[0]['attributes']['WEIGHTS_0'])
P=(pos-eye)*1000
for q in prims:
    m=d['materials'][q['material']]['name']
    tri=read(q['indices']).reshape(-1,3)
    if not len(tri):continue
    c=P[tri].mean(1)
    e=np.max([np.linalg.norm(P[tri[:,i]]-P[tri[:,(i+1)%3]],axis=1) for i in range(3)],axis=0)
    nape=(-c[:,1]>70)&(-c[:,1]<170)&(-c[:,2]>60)
    print(m,len(tri),'nape tris',nape.sum(),'edge p50/p99/max in nape',np.round(np.percentile(e[nape],[50,99,100]),1) if nape.any() else '')
    if m=='Hair':
        hair=tri
        bx,half,hem=longhair.nape(P[np.unique(tri)])
        print('nape()',round(bx,1),round(half,1),hem)
        # long triangles anywhere below the eye at the back
        sel=np.flatnonzero((e>14)&(-c[:,1]>50)&(-c[:,2]>50))
        print('long hair tris',len(sel))
        for i in sel[np.argsort(-e[sel])][:30]:
            v=tri[i]
            print(i,np.round(P[v]).astype(int).tolist(),round(e[i],1),'uv',np.round(uv[v],2).tolist(),'bone',[names[b] for b in bones[v[0]][:2]])
# components of hair
from collections import defaultdict
par=np.arange(len(pos))
def find(a):
    while par[a]!=a:
        par[a]=par[par[a]];a=par[a]
    return a
for a,b,c in hair:
    for u,v in ((a,b),(b,c)):
        ru,rv=find(u),find(v)
        if ru!=rv:par[ru]=rv
ids=np.unique(hair);roots=np.array([find(i) for i in ids])
print('components',len(np.unique(roots)))
fixed=longhair.mend_points(P.copy(),hair)
moved=np.flatnonzero(np.abs(fixed-P).max(1)>.5)
print('moved',len(moved))
for v in moved[np.argsort(P[moved,1])][:40]:
    print(np.round(P[v]).astype(int).tolist(),'->',np.round(fixed[v]).astype(int).tolist())
for Q,tag in ((P,'before'),(fixed,'after')):
    c=Q[hair].mean(1)
    e=np.max([np.linalg.norm(Q[hair[:,i]]-Q[hair[:,(i+1)%3]],axis=1) for i in range(3)],axis=0)
    n=(-c[:,1]>70)&(-c[:,1]<170)&(-c[:,2]>60)&(np.abs(c[:,0])>30)
    print(tag,'lateral nape edge p50/p99/max',np.round(np.percentile(e[n],[50,99,100]),1),'lowest lateral y',np.round(Q[np.unique(hair[n])][:,1].min()))
    print(tag,'nape()',np.round(longhair.nape(Q[ids]),1))
braidv=ids[P[ids,1]<-140]
print('braid verts untouched',np.allclose(fixed[braidv],P[braidv]))
gid,weld,edges,shell=longhair.graph(fixed,hair)
sh=np.zeros(len(P),bool);sh[gid]=shell[weld]
print('shell verts',sh.sum(),'non-shell',len(gid)-sh.sum())
def push(Q,lo,hi):
    x,y,z=Q.T
    e=np.interp(-y,[46,74,99,133,181,230,320,380,470],[0,10,37,54,59,54,46,45,34])*ramp(-z,lo,hi)
    R=Q.copy();R[:,2]-=e;return R
def push2(Q,decay):
    R=Q.copy();x,y,z=Q[gid].T
    e=np.interp(-y,[46,74,99,133,181,230,320,380,470],[0,10,37,54,59,54,46,45,34])*longhair.depth_weight(Q,hair,gid,decay=decay)
    R[gid,2]-=e;return R
print('=== pipeline')
look=dict(hair='braid01',seed=12345)
nrm=read(prims[0]['attributes']['NORMAL']).astype(float)
attrs=[pos.copy(),nrm,uv.astype(float),bones.astype(np.int64),wts.astype(float)]
base_before=attrs[0].copy()
longhair.mend(attrs,hair,eye,look)
attrs,tres=longhair.groom(attrs,hair,eye,look)
tv=np.unique(tres)
W=(attrs[0][tv]-eye)*1000
S=W.reshape(120,8,2,3).mean(2)
print('wisps',tres.shape,'root y range',np.round([S[:,0,1].min(),S[:,0,1].max()]),'tip y',np.round([S[:,-1,1].min(),S[:,-1,1].max()]))
# crossing test in the back-view plane (x,y)
cross=0
for i in range(120):
    for j in range(i+1,120):
        if np.linalg.norm(S[i,0,:2]-S[j,0,:2])>25:continue
        a=S[i,:,0]-np.interp(S[i,:,1],S[j,::-1,1],S[j,::-1,0])
        lo=max(S[i,:,1].min(),S[j,:,1].min());hi=min(S[i,:,1].max(),S[j,:,1].max())
        m=(S[i,:,1]>=lo)&(S[i,:,1]<=hi)
        if m.sum()>2 and (np.sign(a[m]).min()<0<np.sign(a[m]).max()) and abs(S[i,0,2]-S[j,0,2])<6:
            di=S[i,-1,:2]-S[i,0,:2];dj=S[j,-1,:2]-S[j,0,:2]
            ang=np.degrees(np.arccos(np.clip(di@dj/np.linalg.norm(di)/np.linalg.norm(dj),-1,1)))
            cross=max(cross,ang)
print('max angle between crossing wisps (deg)',round(cross,1))
d2=S[:,-1,:2]-S[:,0,:2]
print('wisp direction from vertical deg max',round(np.degrees(np.arctan2(abs(d2[:,0]),-d2[:,1])).max(),1))
groups=[hair,tres]
longhair.collar(attrs,groups,eye,look)
F=(attrs[0]-eye)*1000
e=np.max([np.linalg.norm(F[hair[:,i]]-F[hair[:,(i+1)%3]],axis=1) for i in range(3)],axis=0)
c=((base_before[hair].mean(1))-eye)*1000
n=(-c[:,1]>40)&(-c[:,2]>40)&sh[hair[:,0]]
print('final shell nape max edge',round(e[n].max(),1),'edges>60',(e[n]>60).sum(),'lowest shell y',round(F[np.unique(hair[n]),1].min()))
bv=np.unique(hair[~sh[hair[:,0]]])
ref=push(P,83,128)
print('braid pieces identical to original pipeline',np.allclose(F[bv],ref[bv],atol=1e-3))
tw=F[tv].reshape(120,8,2,3)
wd=np.linalg.norm(tw[:,:,1]-tw[:,:,0],axis=-1)
L=np.linalg.norm(np.diff(tw.mean(2),axis=1),axis=-1).sum(1)
print('test rules: tip<.15*max all',np.all(wd[:,-1]<.15*wd.max(1)),'worst ratio',(wd[:,-1]/wd.max(1)).max().round(3),'tip<w2',np.all(wd[:,-1]<wd[:,2]))
print('wisp tip width max',wd[:,-1].max().round(3),'max width',wd.max().round(2),'len',np.round([L.min(),L.max()],1),'tips below roots',np.all(tw.mean(2)[:,-1,1]<tw.mean(2)[:,0,1]))
R0=push(P,83,128)
c0=P[hair].mean(1)
eo=np.max([np.linalg.norm(R0[hair[:,i]]-R0[hair[:,(i+1)%3]],axis=1) for i in range(3)],axis=0)
n0=(-c0[:,1]>40)&(-c0[:,2]>40)&sh[hair[:,0]]
print('ORIGINAL pipeline shell nape max edge',round(eo[n0].max(),1),'edges>50',(eo[n0]>50).sum(),'lowest shell y',round(P[np.unique(hair[n0])][:,1].min()))
print('moved tuck/spike verts',(np.abs(fixed-P).max(1)>.5).sum())
for lo,hi in ((83,128),(.9,0)):
    R=push(fixed,lo,hi) if hi else push2(fixed,lo)
    if not hi:
        moved=np.abs(R-push(fixed,83,128)).max(1)
        print('  braid verts changed by weight',np.abs(moved[braidv]).max().round(2),'max shell change',moved.max().round(1))
        for v in np.argsort(-moved)[:4]:print('    moved',np.round(fixed[v]).astype(int).tolist(),round(moved[v],1),'shell',sh[v])
    c=fixed[hair].mean(1)
    e=np.max([np.linalg.norm(R[hair[:,i]]-R[hair[:,(i+1)%3]],axis=1) for i in range(3)],axis=0)
    e0=np.max([np.linalg.norm(fixed[hair[:,i]]-fixed[hair[:,(i+1)%3]],axis=1) for i in range(3)],axis=0)
    nn=(-c[:,1]>40)&(-c[:,2]>40)&sh[hair[:,0]]
    st=e[nn]-e0[nn]
    print('ramp',lo,hi,'shell nape max edge',round(e[nn].max(),1),'edges>50',(e[nn]>50).sum(),'lowest shell y',round(fixed[np.unique(hair[nn])][:,1].min()),'stretch p99/max',np.round(np.percentile(st,[99,100]),1),'n>15',(st>15).sum())
    worst=np.flatnonzero(nn)[np.argsort(-st)[:3]]
    for i in worst:print('   ',np.round(fixed[hair[i]]).astype(int).tolist(),round(e0[i],1),'->',round(e[i],1))
