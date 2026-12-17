"""Localised facial sculpt in the rest pose. All distances in millimetres."""
import numpy as np

def sculpt(name, attributes, triangles, eye, look):
    positions,normals,*rest=attributes
    positions,normals=positions.copy(),normals.copy()
    ids=np.unique(triangles)
    scale=np.array([1000,-1000,1000])
    face=(positions[ids]-eye)*scale
    ids=ids[(face[:,2]>-50)&(abs(face[:,0])<85)&(face[:,1]<150)]
    base=(positions[ids]-eye)*scale
    strengths=np.random.default_rng(look['seed']).uniform(-1,1,5)
    def deform(p):
        x,y,z=p.T
        side=np.tanh(x*.09)
        u=np.abs(x)
        def brush(a,b,w,h):
            return np.exp(-((u-a)/w)**2-((y-b)/h)**2)
        def gate(t):
            t=np.clip(t,0,1)
            return t*t*(3-2*t)
        front=gate((z+37)/39)*gate((78-u)/16)*gate((137-y)/24)
        if name=='ivo':
            # Wider mandibular angle, crooked nasal bridge, a heavier brow and
            # the transition between infraorbital fat and the cheek.
            dx=side*(4.8*brush(48,79,20,31)+2.2*brush(12,44,8,12))+1.8*brush(0,26,11,17)
            dy=1.35*brush(2,40,12,12)-side*.9*brush(31,18,18,10)
            dz=3.7*brush(40,25,20,16)-2.8*brush(44,54,18,20)+3.8*brush(4,104,21,15)
            dz+=2.4*brush(26,-15,24,8)+1.4*brush(28,10,16,4)-.9*brush(28,15,15,3)
            dz-=1.4*brush(15+(y-46)*.45,55,3.8,16)
        elif name!='talla':
            # Keep silhouette changes continuous and local to this identity.
            cheek,chin,bridge,arch,lean=strengths
            dx=side*(cheek*2.7*brush(45,32,20,22)+chin*3.5*brush(35,77,20,19))+lean*brush(2,32,10,13)
            dy=arch*1.35*side*brush(32,-14,16,8)
            dz=bridge*2.4*brush(1,31,11,14)+1.8*brush(36,24,18,13)+chin*2*brush(3,86,20,11)
        else:
            # Softer nose profile, higher cheekbones, less pointed chin.
            dx=side*(2.6*brush(43,27,19,19)+2.2*brush(29,85,13,19)+.9*brush(11,35,6,9))
            dy=-1.3*brush(0,31,14,9)+.6*side*brush(37,20,13,10)
            dz=3.1*brush(38,25,17,16)-1.7*brush(40,51,14,20)-4.5*brush(0,30,15,15)
            dz+=2.5*brush(5,88,16,12)+1.4*brush(25,-14,21,9)
        # Preserve fit at the eyelid margins and animated mouth opening.
        front*=gate((np.hypot(u-28.5,y*2.2)-14)/8)
        front*=gate((np.hypot(x,(y-look['marks'][6])*2)-22)/9)
        return p+np.stack([dx,dy,dz],axis=1)*front[:,None]
    result=deform(base)
    # Inverse transpose of the local deformation preserves smoothed normals
    # on both sides of texture seams without changing mesh connectivity.
    jac=np.stack([(deform(base+d)-deform(base-d))/.2 for d in np.eye(3)*.1],axis=1)
    assert np.min(np.linalg.det(jac))>.15
    n=np.linalg.solve(jac,(normals[ids]*np.sign(scale))[:,:,None])[:,:,0]
    normals[ids]=n/np.linalg.norm(n,axis=1,keepdims=True)*np.sign(scale)
    positions[ids]=eye+result/scale
    return [positions,normals,*rest]
