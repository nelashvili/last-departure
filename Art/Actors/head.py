"""Local curved subdivision, skin binding and anatomical relief, in GLB space."""
import numpy as np
from groom import ramp,unit

def refine(attrs,tri,eye,look):
    pos,norm,uv,joints,weights=attrs
    count=len(pos)
    # Every selected edge is shared by its neighbours, including transition
    # triangles on the border. Select in rest space, identically on UV seams.
    tri=tri.astype(np.int32)
    edges=np.stack((tri,np.roll(tri,-1,axis=1)),axis=2).reshape(-1,2)
    edges.sort(axis=1)
    edges,inv=np.unique(edges,axis=0,return_inverse=True)
    a,b=edges.T
    mid=(pos[a]+pos[b])*.5
    x,y,z=((mid-eye)*[1000,-1000,1000]).T
    patch=(np.abs(x)<87)&(y>-85)&(y<121)&(z>-69)
    if look['extra']:patch&=(z>-21)&(y>-41)&(y<101)
    assert patch.sum()>500
    a,b=edges[patch].T
    # Cubic point-normal patch evaluated at t=1/2. Limit displacement
    # on hard creases inside the nostrils and between the lips.
    n0,n1=norm[a],norm[b]
    edge=pos[b]-pos[a]
    dot=lambda v,w:(v*w).sum(1,keepdims=True)
    bend=(dot(edge,n1)*n1-dot(edge,n0)*n0)*.125*ramp(dot(n0,n1),.34,.8)
    curve=mid[patch]+np.clip(bend,-.00042,.00042)
    boneids=np.column_stack([joints[a],joints[b]])
    w=np.column_stack([weights[a],weights[b]])*.5
    totals=np.zeros((len(a),int(joints.max())+1),dtype=np.float32)
    np.add.at(totals,(np.arange(len(a))[:,None],boneids),w)
    chosen=np.argsort(-totals,axis=1)[:,:4]
    blend=np.take_along_axis(totals,chosen,axis=1)
    extra=[curve,unit(n0+n1),(uv[a]+uv[b])*.5,chosen,blend/blend.sum(1,keepdims=True)]
    merged=[np.concatenate([u,v]) for u,v in zip(attrs,extra)]
    cuts=np.full(len(edges),-1,np.int32)
    cuts[patch]=count+np.arange(len(a))
    mids=cuts[inv].reshape(-1,3)
    table=np.column_stack([tri,mids])
    # First three entries are A, B, C, last three are AB, BC, CA.
    patterns=[[(0,1,2)],[(0,3,2),(3,1,2)],[(0,1,4),(0,4,2)],
              [(3,1,4),(0,3,2),(3,4,2)],[(0,1,5),(5,1,2)],
              [(0,3,5),(3,1,2),(5,3,2)],[(4,2,5),(0,1,4),(0,4,5)],
              [(0,3,5),(3,1,4),(5,4,2),(3,4,5)]]
    flags=(mids>=0)@[1,2,4]
    faces=np.concatenate([table[flags==i][:,pattern].reshape(-1,3) for i,pattern in enumerate(patterns)])
    assert faces.min()>=0 and len(faces)>len(tri)
    def interpolate(ids,delta):
        full=np.zeros_like(pos)
        full[ids]=delta
        diff=(full[a]+full[b])*.5
        moving=np.flatnonzero(np.any(diff!=0,axis=1))
        return np.r_[ids,count+moving],np.concatenate([delta,diff[moving]])
    if not look['minor']:relief(merged,faces,eye,look)
    print(look['base'],'face +',len(a),'vertices,',len(faces)-len(tri),'triangles')
    return merged,faces,interpolate,len(a)

def relief(attrs,faces,eye,look):
    # Preserve the silhouette at contact with eyeballs, teeth and the scalp.
    pos,normal=attrs[:2]
    ids=np.unique(faces)
    scale=np.array([1000,-1000,1000])
    pts=(pos[ids]-eye)*scale
    ids=ids[(abs(pts[:,0])<77)&(pts[:,1]>-68)&(pts[:,1]<120)&(pts[:,2]>-27)]
    p=(pos[ids]-eye)*scale
    nose,lip=look['marks'][5:7]
    age=np.clip((look['years']-20)/46,.04,1)
    def sculpt(points):
        x,y,z=points.T
        u=np.abs(x);side=np.tanh(.18*x)
        def g(cx,cy,w,h):return np.exp(-((u-cx)/w)**2-((y-cy)/h)**2)
        mask=ramp(z,-12,10)*ramp(u,72,55)*ramp(y,116,97)*ramp(y,-59,-40)
        # Lower orbital rim, crease and lid fold, tapering into the temple.
        lid=7.3-.012*(u-29)**2
        dz=(.84+.55*age)*g(30,lid+2,14,3.6)-(.32+.5*age)*g(29,lid+5,14,1.95)
        dz+=1.33*g(28,-14,18,5)-.65*g(27,-lid-2.5,14,2.05)
        dz+=1.23*g(39,23,18,13)-1.4*g(42,50,15,19)
        for slope in (-.27,.1,.51):
            dz-=.42*age*g(49,2+slope*(u-43),6.1,1.1)
        # Alar cartilage, nasolabial furrow, philtrum and mental crease.
        dz+=1.26*g(11.6,nose-2,4.4,4.3)-.68*g(15.8,nose,2.5,4.9)
        dz+=.95*g(2,nose-7,6,5)-.64*g(7,nose+2,3.5,2.1)
        furrow=16+.55*(y-nose)-.005*(y-lip)**2
        dz+=(.53+.84*age)*(g(furrow+5,lip-8,6,16)-g(furrow,lip-8,2.3,16))
        dz+=.69*g(3.5,lip-9,2.1,4)-.52*g(0,lip-9,2.3,4)
        dz+=.91*g(6,lip-3,9,2.8)+1.24*g(3,lip+4,13,3.4)-.79*g(7,lip+11,12,2.7)
        dz-=1.2*g(23,lip+1,3.2,3.8)
        dz+=1.8*g(8,lip+24,17,9)-.73*g(0,lip+24,3.6,7)
        mask*=ramp(np.hypot(u-29,2.4*y),13.9,18)
        mask*=.2+.8*ramp(np.hypot(x,4*(y-lip)),5,11)
        dx=side*(1.48*g(45,26,18,13)-1.34*g(43,54,17,17)+.69*g(11,nose,6,5))
        return points+mask[:,None]*np.column_stack([dx,np.zeros_like(dx),dz])
    jac=np.stack([(sculpt(p+d)-sculpt(p-d))/.16 for d in np.eye(3)*.08],axis=1)
    assert np.linalg.det(jac).min()>.12
    pos[ids]=eye+sculpt(p)/scale
    normal[ids]=unit(np.linalg.solve(jac,(normal[ids]*np.sign(scale))[:,:,None])[:,:,0])*np.sign(scale)
