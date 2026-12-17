"""Short salt-and-pepper beards anchored to skinned face triangles, in GLB coordinates."""
import numpy as np

def ramp(x, lo, hi):
    t=np.clip((x-lo)/(hi-lo),0,1)
    return t*t*(3-2*t)

def unit(v):
    return v / np.maximum(1e-8,np.linalg.norm(v,axis=1,keepdims=True))

def zones(points):
    # Millimetres from the midpoint of the eyes, positive y down.
    x,y,z=points.T
    x=abs(x)
    border=79-.0098*x*x-.11*x + 1.8*np.sin(x*.24)
    under_lip=89+3*np.sin(x*.18)
    cheek=ramp(y,border-9,border+7)*ramp(x,19,32)
    chin=ramp(y,under_lip-6,under_lip+5)
    side=ramp(x,53,66)*ramp(y,5,32)*ramp(z,-62,-25)
    jaw=np.maximum.reduce([cheek,chin,side])
    jaw*=ramp(y,129,112)*ramp(z,-57,-8)*ramp(x,75,67)
    # The philtrum, corners and lower lip stay visible in every viseme.
    moustache=(ramp(y,51+.28*x,56+.22*x)*ramp(y,67+.23*x,63+.18*x)
               *ramp(x,34,24)*(.52+.48*ramp(x,0,6))*ramp(z,10,16))
    return jaw,moustache

def build(name,attributes,tri,eye):
    rng=np.random.default_rng(703 if name=='ivo' else 331)
    vertices,normals,uv,joints,weights=attributes
    face=(vertices-eye)*[1000,-1000,1000]
    # Scatter by surface area, independent of topology and UV seams.
    p=face[tri]
    centre=p.mean(1)
    candidates=(abs(centre[:,0])<80)&(centre[:,1]>2)&(centre[:,1]<135)&(centre[:,2]>-64)
    tri=tri[candidates]
    a,b,c=face[tri].transpose(1,0,2)
    area=np.linalg.norm(np.cross(b-a,c-a),axis=1)*.5
    count=round(area.sum()*(1.36 if name=='ivo' else .77))
    anchors=tri[rng.choice(len(tri),count,p=area/area.sum())]
    bary=rng.dirichlet([1,1,1],count)
    def sample(arr):return np.einsum('ij,ijk->ik',bary,arr[anchors])
    roots=sample(face)
    jaw,lip=zones(roots)
    density=np.maximum(jaw,lip)
    keep=(rng.random(count)<density)&(sample(normals)[:,2]>-.42)
    anchors,bary,roots=anchors[keep],bary[keep],roots[keep]
    x,y,z=roots.T
    lip=lip[keep]>jaw[keep]
    count=len(x)
    normal=unit(sample(normals))
    sign=np.sign(x)
    tuft=np.cos(x*1.13+y*.23)*.10
    chin=ramp(y,78,102)*ramp(abs(x),45,16)
    # Moustache fans out. The jaw sweeps forward, then down under the chin.
    flow=np.stack([np.where(lip,sign*(.7+abs(x)*.018),-x*.006)+tuft,
                   -np.ones(count),np.where(lip,.06,.28)],1)
    flow+=rng.normal(0,.105,flow.shape)
    direction=unit(flow-normal*(flow*normal).sum(1,keepdims=True))
    lift=np.where(lip,.43,.36+.32*chin)[:,None]
    direction=unit(direction+normal*lift)
    length=np.where(lip,6.2,2.1+3.6*ramp(y,38,93)+7.2*chin)
    length*=rng.uniform(.65,1.24,count)*(.53+.47*density[keep])
    length*=1 if name=='ivo' else .63
    # Slightly wider roots in the underlayer. Vary tone by clump and by fibre.
    width=rng.uniform(.16,.32,count)*np.where(lip,.88,1)
    across=unit(np.cross(normal,direction))
    silver=rng.random(count)<(.13+.31*chin+.09*np.sin(x*.49+y*.12)+(.13 if name=='ref1' else 0))
    tone=np.where(silver,rng.uniform(.57,.94,count),rng.uniform(.09,.48,count))
    tone=.49*tone+.51*(.31+.30*chin+.12*np.cos(x*.84+y*.18)+.09*np.sin(x*.32-y*.06))
    offsets=[];coords=[];shade=[]
    for t,half in [(0,1),(.48,.84),(1,.035)]:
        bend=.12*np.sin(t*np.pi)*normal
        for side in (-1,1):
            offsets.append((direction*t+bend)*length[:,None]+across*(side*width*half)[:,None]+normal*.12)
            coords.append(np.column_stack([tone,np.full(count,1-t)]))
            shade.append(unit(normal+.22*side*across))
    pos=sample(vertices)[:,None,:]+np.stack(offsets,axis=1)*.001
    # Skin each strip to its root. The face's sparse mouth offsets are
    # interpolated using these same weights, so the beard follows the jaw.
    jointIds=joints[anchors].reshape(count,12)
    jointWeights=(weights[anchors]*bary[:,:,None]).reshape(count,12)
    combined=np.zeros((count,int(joints.max())+1))
    np.add.at(combined,(np.arange(count)[:,None],jointIds),jointWeights)
    chosen=np.argsort(-combined,axis=1)[:,:4]
    influence=np.take_along_axis(combined,chosen,axis=1)
    influence/=influence.sum(axis=1,keepdims=True)
    extra=[pos.reshape(-1,3),np.stack(shade,1).reshape(-1,3),np.stack(coords,1).reshape(-1,2),
           np.repeat(chosen,6,axis=0),np.repeat(influence,6,axis=0)]
    merged=[np.concatenate([v,w]) for v,w in zip(attributes,extra)]
    strips=(np.arange(count)[:,None,None]*6+len(vertices)+np.array([[0,1,2],[1,3,2],[2,3,4],[3,5,4]])).reshape(-1,3)
    shadow=np.zeros(len(merged[0]),dtype='<f4')
    shadow[:len(vertices)]=np.maximum(*zones(face))
    def attach(ids,delta):
        full=np.zeros_like(vertices)
        full[ids]=delta
        hair=sample(full)
        moved=np.flatnonzero(np.any(hair!=0,axis=1))
        idx=len(vertices)+(moved[:,None]*6+np.arange(6)).ravel()
        return np.concatenate([ids,idx]),np.concatenate([delta,np.repeat(hair[moved],6,axis=0)])
    assert np.isfinite(pos).all() and len(strips)>1000
    print(name,count,'whiskers,',lip.sum(),'on upper lip')
    return merged,strips,shadow,attach
