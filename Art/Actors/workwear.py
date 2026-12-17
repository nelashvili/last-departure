"""Fitted, closed work vests and temple hair. GLB axes, distances in millimetres."""
import numpy as np
from groom import ramp,unit

def join(attributes,extra,faces):
    assert all(np.isfinite(a).all() for a in extra)
    assert np.allclose(extra[-1].sum(1),1)
    assert faces.min()>=0 and faces.max()<len(extra[0])
    return [np.concatenate([base,add]) for base,add in zip(attributes,extra)],faces+len(attributes[0])

def vest(name,attrs,eye,bones,look):
    pilot=look["female"]
    # Height below eyes, lateral radius, front and back. The return at
    # either end gives a rolled inside edge to collar and hem.
    pilotCut=[
        (124,54,-34,-151),(101,57,-30,-154),(99,61,-27,-159),(100,65,-24,-162),
        (105,66,-23,-164),(134,71,-15,-179),(138,75,-12,-182),
        (143,104,-10,-184),(157,151,-6,-192),(169,171,-3,-198),
        (195,165,10,-204),(224,157,26,-210),(258,155,42,-211),
        (288,161,57,-210),(320,170,62,-207),(345,173,62,-202),
        (377,163,56,-192),(404,154,51,-188),(447,147,46,-185),
        (485,151,46,-188),(525,162,45,-196),(545,165,44,-199),
        (549,165,43,-199),(551,160,38,-191),(539,152,34,-187)]
    dealerCut=[
        (138,60,-28,-169),(111,62,-24,-171),(109,66,-21,-175),(110,70,-18,-180),
        (114,71,-17,-182),(143,77,-14,-194),(147,79,-12,-197),
        (150,102,-12,-200),(162,161,-11,-208),(177,195,-10,-221),
        (203,190,-3,-231),(235,181,10,-239),(263,179,23,-245),
        (292,186,35,-247),(319,192,42,-247),(350,200,45,-245),
        (385,191,42,-242),(415,184,41,-239),(448,178,42,-234),
        (485,178,45,-229),(515,182,50,-228),(540,184,54,-227),
        (544,184,53,-226),(546,178,48,-222),(535,174,44,-218)]
    cut=np.array(pilotCut if pilot else dealerCut)
    # Sample the entire circumference. Keep enough resolution under the
    # radio and pockets for relief, with no mirrored texturing on the back.
    seg=64 if look["extra"] else 128
    rows=np.r_[0,1,2,3,4,np.linspace(4,21,42 if look["extra"] else 93)[1:],22,23,24]
    indices=np.arange(len(cut))
    levels,zeta=np.meshgrid(rows,np.linspace(-np.pi,np.pi,seg+1),indexing='ij')
    y,r,f,b=[np.interp(levels,indices,c) for c in cut.T]
    s,c=np.sin(zeta),np.cos(zeta)
    x=r*s
    ax=abs(x)
    # Widen the front chest panel compared to the rounded neck.
    taper=ramp(y,133,195)
    z=(f+b)*.5+(f-b)*.5*np.sign(c)*abs(c)**(1-.4*taper)
    front=ramp(c,0,.48)
    chest=np.exp(-((y-323)/72)**2)
    z+=front*chest*(12 if pilot else 7)*np.exp(-((ax-76)/51)**2)
    y+=ramp(levels,7,11)*ramp(y,309,186)*12*abs(s)**3
    # Slope the collar below the jaw, with a lower front edge, and extend
    # the shoulders underneath each folded seam.
    y+=(8+6*front)*ramp(levels,8,3)
    shoulder=ramp(levels,5,7)*ramp(levels,11,8)
    y-=shoulder*(3 if pilot else 6)
    z+=front*shoulder*(7 if pilot else 10)
    # UV landmarks are measured on the generated 1536 x 1024 sheet.
    v=np.interp(levels,indices,[89,76,75,77,80,114,120,129,143,157,203,263,327,397,468,531,602,663,737,830,926,987,1000,1005,988])
    u=s*np.interp(levels,indices,[105,107,110,112,114,122,126,178,253,317,318,314,309,320,343,349,346,342,337,334,333,329,326,324,316])
    # Follow the shoulder from the collar seam to the armhole.
    v+=ramp(levels,6,8)*ramp(levels,12,9)*(24*abs(c)-11)
    # Bring relief forward from the fabric, especially the placket, raised
    # leather pockets, pilot badge and radio. Soften changes over the seams.
    def box(cx,cy,rx,ry,edge=12):
        return ramp(abs(u-cx),rx+edge,rx-edge)*ramp(abs(v-cy),ry+edge,ry-edge)
    lift=3.8*np.exp(-(u/24)**2)+1.4*np.exp(-(u/7)**2)
    if look['outfit']!='Workwear':
        # Collar, raised placket, quilting and patch pockets in tile coordinates.
        v=np.interp(v,[75,120,157,400,1005],[83,156,198,438,989])
        u*=.93 if look['outfit']=='Uniforms' else .96
        if look['outfit']=='Uniforms':
            if name=='officer':
                lift+=5*box(-172,413,91,93)+5*box(172,413,91,93)
            elif name=='ryn':lift+=8*box(153,366,39,80)
            elif name=='courier':lift+=5*ramp(abs(u-v*.59+290),57,41)
            else:lift+=3*box(0,200,54,23)
        else:lift+=4*box(-171,490,90,95)+3*box(176,490,90,95)
    elif pilot:
        lift+=12*box(-165,340,76,53)+3*box(169,323,80,63)+3*box(-216,400,24,219)
        lift+=5*box(-215,604,33,42)+5*box(218,604,33,42)
        lift+=5*(box(-184,799,111,76)+box(184,799,111,76))
    else:
        lift+=4*box(-210,324,26,224)+5*box(-210,245,36,20)
        lift+=7*(box(-184,455,94,99)+box(186,490,93,94))+2*box(191,249,68,36)
    crease=1.4*np.sin(y*.126+3*s)+1*np.sin(y*.22-1.7*s)
    waves=ramp(y,200,282)*ramp(y,538,506)*ramp(ax,28,130)
    z+=front*lift+crease*waves*c
    x+=waves*s*crease
    mid,top,width,height=look['tailor']
    uv=np.stack([mid+width*u/768,top+height*v/1024],axis=2)
    sx,sy,sz=look['scale']
    # Fit torso dimensions and leave the neck opening proportional to the head.
    x*=1+(sx-1)*ramp(y,110,222)
    z=(z+95)*sz-95
    # Shape the armholes and shoulder seam so the vest covers the folded
    # edges of the undershirt even when the wearer bends the elbow.
    inset=ramp(levels,6,9)*ramp(levels,15,11)*ramp(abs(s),.46,.93)
    z+=inset*c*28
    x+=inset*s*6
    if look['minor']:z+=9
    y*=1+(sy-1)*ramp(y,125,330)
    normals=np.cross(np.gradient(np.stack([x,-y,z],2),axis=0),np.gradient(np.stack([x,-y,z],2),axis=1))
    normals[:,0]=normals[:,-1]=(normals[:,0]+normals[:,-1])*.5
    pos=np.stack([x,-y,z],axis=2).reshape(-1,3)*.001+eye
    ids=np.stack([np.full_like(x,bones[k]) for k in ('Spine2','Neck','Spine1','Spine')],2).astype(int)
    y=y/sy
    neck=.56*ramp(y,182,105)
    waist=ramp(y,357,507)
    lower=ramp(y,435,546)
    weights=np.stack([1-neck-waist,neck,waist*(1-lower),waist*lower],2)
    # The sleeves intersect the vest on the hidden side of the armhole.
    grid=np.arange(len(pos)).reshape(len(rows),seg+1)[:-1,:-1]
    triangles=(grid[:,:,None,None]+np.array([[0,seg+1,1],[1,seg+1,seg+2]])).reshape(-1,3)
    extra=[pos,unit(normals.reshape(-1,3)),uv.reshape(-1,2),ids.reshape(-1,4),weights.reshape(-1,4)]
    return (*join(attrs,extra,triangles),ramp(c,.02,.51).ravel())

def temple_hair(attrs,eye,bones):
    # Draw a broken hairline from the forehead around both temples. Sweep
    # layered locks over the existing tied-back hair with a few loose ends.
    rng=np.random.default_rng(7281)
    count=1230
    q=rng.uniform(-1,1,count)
    a,sign=abs(q),np.sign(q)
    def along(vals):
        return np.interp(a,[0,.24,.48,.68,.79,.90,1],vals)
    x=sign*along([0,18,35,48,54,59,62])
    y=along([-67,-67,-61,-48,-37,-23,-3])+rng.normal(0,2.5,count)+np.sin(q*18)*1.25+np.sin(q*29)*1.2
    z=along([13,11,7,3,0,-6,-15])+rng.uniform(-1.4,1,count)
    fringe=(a>.77)&(rng.random(count)<.19)
    direction=rng.uniform(.79,1.12,count)
    root=np.stack([x,-y,z],1)
    # Smoothly comb across the centre, then back above the ears.
    sweep=along([8,11,12,12,12,9,7])*np.tanh(q*3.1)
    curl=3.8*np.sin(q*12)+1.6*np.sin(q*34)
    d1=np.stack([sweep-10+curl,along([33,33,32,28,26,23,21]),along([2,2,3,3,2,1,1])],1)
    d2=np.stack([sweep-3+curl,along([51,48,44,41,37,35,30]),-along([51,54,51,44,43,49,47])],1)
    d3=np.stack([-x*.23,along([32,32,33,28,25,26,27]),-along([112,109,100,87,77,75,72])],1)
    d1[fringe]=np.stack([sign*4,-np.ones(count)*11,np.ones(count)*6],1)[fringe]
    d2[fringe]=np.stack([sign*11,-np.ones(count)*23,np.ones(count)*4],1)[fringe]
    d3[fringe]=np.stack([sign*4,-rng.uniform(25,51,count),-rng.uniform(1,21,count)],1)[fringe]
    d1+=rng.normal(0,2.1,d1.shape)
    d2+=rng.normal(0,3,d2.shape)
    t=np.linspace(0,1,12)[None,:,None]
    centers=root[:,None,:]+(3*t*(1-t)**2*d1[:,None]+3*t*t*(1-t)*d2[:,None]+t**3*d3[:,None])*direction[:,None,None]
    n=unit((centers-[0,25,-63]).reshape(-1,3)).reshape(centers.shape)
    across=unit(np.cross(n,np.gradient(centers,axis=1)).reshape(-1,3)).reshape(centers.shape)
    width=(rng.uniform(.06,.155,count)*np.where(fringe,.49,1))[:,None,None]
    offset=across*width*(.14+.86*np.sin(np.pi*t)**.54)
    pos=np.stack([centers-offset,centers+offset],2).reshape(-1,3)*.001+eye
    norm=np.stack([n,n],2).reshape(-1,3)
    tone=.33+.09*np.cos(q*64)+rng.uniform(-.20,.20,count)
    uv=np.column_stack([np.repeat(tone,24),np.tile(np.repeat(t.ravel(),2),count)])
    ids=np.zeros((len(pos),4),int);ids[:,0]=bones['Head']
    weights=np.zeros_like(ids,float);weights[:,0]=1
    faces=(np.arange(count)[:,None,None,None]*24+np.arange(11)[None,:,None,None]*2+np.array([[0,1,2],[2,1,3]])).reshape(-1,3)
    return join(attrs,[pos,norm,uv,ids,weights],faces)
