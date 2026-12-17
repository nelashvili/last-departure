"""Reconstruct each lid margin in bind space. Distances are millimetres."""
import numpy as np
from groom import unit
from workwear import join

def ribbons(count,steps):
    return (np.arange(count)[:,None,None,None]*steps*2+np.arange(steps-1)[None,:,None,None]*2+
            np.array([[0,1,2],[2,1,3]])).reshape(-1,3)

def corneas(attrs,ids,eye,half,look):
    # A continuous ocular coordinate system across both source UV seams.
    pos,norm,uv,bones,weights=attrs
    pos,norm,uv=pos.copy(),norm.copy(),uv.copy()
    params={'grey':[.15,.195,.19],'bluegreen':[.085,.185,.159],
            'darkbrown':[.061,.028,.013],'brownlight':[.153,.078,.033]}
    look['iris']=params.get(look['eyes'],[.125,.057,.023])
    for sign in (-1,1):
        take=ids[(pos[ids,0]*sign)>0]
        centre=eye+[sign*half,0,0]
        local=(pos[take]-centre)*1000
        # Use the iris centre from the imported mesh, with limited nasal
        # offset for actors whose eye bone and iris are slightly displaced.
        target=np.array([.292,.706] if sign==1 else [.706,.297])
        closest=np.argsort(np.linalg.norm(uv[take]-target,axis=1))[:6]
        origin=np.median(local[closest],axis=0)
        x=local[:,0]-np.clip(origin[0],-.48,.48)
        y=local[:,1]-np.clip(origin[1],-1.45,.15)
        r=np.hypot(x,y)
        # Restore the transparent dome above the recessed source iris.
        # Blend into the existing sclera before the rim of the eyeball.
        surf=np.clip(1-(r/6.35)**2,0,1)
        bump=1.51*surf**2
        bump[local[:,2]<8]=0
        pos[take,2]+=bump*.001
        base=unit(np.column_stack([x,y,np.full_like(x,10.3)]))
        blend=np.clip((8.5-r)*.5,0,1)[:,None]*(local[:,2:3]>8)
        norm[take]=unit(norm[take]*(1-blend)+base*blend)
        uv[take]=np.column_stack([-x,1-y])
    return [pos,norm,uv,bones,weights]

def lashes(attrs,tri,eye,half,look):
    pos,norm,uv,joints,weights=attrs
    base=len(pos)
    pts=(pos-eye)*1000
    skin=np.unique(tri)
    rng=np.random.default_rng(look['seed']+817)
    strips=[];mapping=[];palette=[];offset=[];surfaces=[]
    # Find the outward edge of the near-horizontal wet lid surface. Fit a
    # smooth curve through it and carry the same blend shapes into the hairs.
    steps=5
    t=np.linspace(0,1,steps)[None,:,None]
    extent=10.9 if look['minor'] else 12.2
    for sign in (-1,1):
        for top in (True,False):
            side=1 if top else -1
            x=pts[skin,0]*sign-half*1000
            y,z=pts[skin,1:].T
            valid=(np.abs(x)<14.7)&(z>7)&(side*norm[skin,1]<-.53)
            valid&=((y>-2.6)&(y<5.25)) if top else ((y<-.72)&(y>-9.1))
            ids=skin[valid]
            assert len(ids)>=5
            span=np.linspace(-extent*.84,extent,51)
            # Favour the front of the margin, rejecting upper socket creases.
            a,b,c=pts[ids].T
            a=a*sign-half*1000
            rating=c[None,:]-.47*abs(b[None,:]-(1.55 if top else -4.9))-((a[None,:]-span[:,None])/.89)**2
            knots=ids[rating.argmax(1)]
            axis=np.linspace(-extent*.65,extent,73 if top else 35)
            axis+=rng.normal(0,.095,len(axis));n=len(axis)
            influence=np.exp(-.5*((axis[:,None]-span[None,:])/1.03)**2)
            influence/=influence.sum(1,keepdims=True)
            root=influence@pts[knots]
            root[:,0]=(axis+half*1000)*sign
            root[:,1]-=side*.065
            root[:,2]+=.14
            k=(axis+extent)/(2*extent)
            length=rng.uniform(.7,1.22,n)*(.58+.46*np.sin(np.pi*k**1.6))*(4.8 if top else 2.45)
            length*=1.0 if look['female'] else .79
            if look['minor']:length*=.79
            # A small fan of curved lashes, with a fine taper towards each tip.
            dx=(.64*(k-.28)+rng.normal(0,.106,n))*sign
            bow=rng.uniform(.39,.72,n)
            d=np.stack([dx,np.full(n,-.085 if top else -.33),np.ones(n)],1)
            centres=root[:,None]+length[:,None,None]*(d[:,None]*t+np.array([0,side,0])*bow[:,None,None]*t*t)
            radius=rng.uniform(.05,.085,n)[:,None,None]*(1-t**1.4)*np.array([1,0,0])
            strips.append(np.stack([centres-radius,centres+radius],axis=2).reshape(-1,3))
            mapping.append((knots,influence))
            palette.append(np.column_stack([np.repeat(rng.uniform(.15,.78,n),2*steps),np.tile(np.repeat(t.ravel(),2),n)]))
            offset.append((length[:,None]*(-1.01 if top else .32)*t.ravel()**1.65))
            surfaces.append(knots[influence.argmax(1)])
    anchor=np.repeat(np.concatenate(surfaces),steps*2)
    points=np.concatenate(strips)*.001+eye
    extra=[points,norm[anchor],np.vstack(palette),joints[anchor],weights[anchor]]
    combined,faces=join(attrs,extra,ribbons(len(anchor)//(steps*2),steps))
    def follow(ids,delta,key):
        if not key.startswith('eye'):return ids,delta
        field=np.zeros_like(pos);field[ids]=delta
        movement=np.vstack([blend@field[knots] for knots,blend in mapping])
        values=np.repeat(movement,steps*2,axis=0)
        if 'Blink' in key:
            extent=np.clip(np.abs(movement[:,1])/.0045,0,1)
            values[:,1]+=np.repeat((np.vstack(offset)*extent[:,None]).ravel(),2)*.001
        which=np.flatnonzero(np.any(values!=0,axis=1))
        return np.r_[ids,base+which],np.vstack([delta,values[which]])
    return combined,faces,follow
