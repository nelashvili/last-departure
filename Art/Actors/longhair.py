"""Continuous, tapered outer locks in eye-relative millimetres."""
import numpy as np
from workwear import join
from groom import ramp

def normalize(a):
    return a/np.maximum(1e-8,np.linalg.norm(a,axis=-1,keepdims=True))

def nape(xyz):
    """Braid axis, braid half width and the cap's lower edge behind the neck.
    Measured on the rest haircut in eye-relative millimetres."""
    x,y,z=xyz.T
    back=-z>70
    tail=back&(-y>150)&(-y<235)
    if tail.sum()<12:return 0.,30.,105.
    bx=float(np.median(x[tail]))
    half=.5*float(np.percentile(x[tail],95)-np.percentile(x[tail],5))+6
    # Lateral density falls sharply below the hem; only stray card tips remain.
    side=back&(abs(x-bx)>half+4)
    bands=np.arange(40,170,3)
    count=np.array([np.sum(side&(abs(-y-h)<3)) for h in bands])
    ref=max(np.median(count[(bands>=40)&(bands<=70)]),1)
    low=np.flatnonzero((bands>62)&(count<.25*ref))
    hem=float(bands[low[0]]) if len(low) else 105.
    return bx,half,float(np.clip(hem,70,135))

def graph(P,tri):
    """Welded vertex graph of a haircut: (vertex ids, weld index per id,
    welded edges, shell flag per weld). Scalp shells reach the crown;
    braid pieces start below the nape."""
    ids=np.unique(tri)
    _,weld=np.unique(np.round(P[ids],2),axis=0,return_inverse=True)
    weld=weld.ravel()
    lookup=np.zeros(len(P),int);lookup[ids]=weld
    t=lookup[tri]
    edges=np.concatenate([t[:,[0,1]],t[:,[1,2]],t[:,[2,0]]])
    edges=np.unique(np.concatenate([edges,edges[:,::-1]]),axis=0)
    edges=edges[edges[:,0]!=edges[:,1]]
    m=weld.max()+1
    parent=np.arange(m)
    for _ in range(64):
        low=parent.copy()
        np.minimum.at(low,edges[:,0],parent[edges[:,1]])
        low=low[low]
        if np.array_equal(low,parent):break
        parent=low
    top=np.full(m,-np.inf)
    np.maximum.at(top,parent[weld],P[ids,1])
    return ids,weld,edges,top[parent]>0

def mend_points(P,tri):
    """Pull stray cap-shell vertices that hang far below their neighbours at
    the nape back into the hem. P is eye-relative mm, modified in place."""
    ids,weld,edges,shell=graph(P,tri)
    m=len(shell)
    Q=np.zeros((m,3));np.add.at(Q,weld,P[ids])
    Q/=np.bincount(weld,minlength=m)[:,None]
    count=np.bincount(edges[:,0],minlength=m)
    changed=np.zeros(m,bool)
    for _ in range(3):
        total=np.zeros_like(Q)
        np.add.at(total,edges[:,0],Q[edges[:,1]])
        mean=total/np.maximum(count,1)[:,None]
        drop=mean[:,1]-Q[:,1]
        bad=shell&(count>0)&(-Q[:,1]>85)&(-Q[:,2]>50)&(drop>14)
        if not bad.any():break
        k=(8/drop[bad])[:,None]
        Q[bad]=mean[bad]+(Q[bad]-mean[bad])*k
        changed|=bad
    # The hem tucks steeply in toward the neck. Seen edge-on these long flaps
    # read as straight dark lines over the collar; shorten the tuck depth.
    for _ in range(2):
        deep=np.zeros(m);np.maximum.at(deep,edges[:,0],-Q[edges[:,1],2])
        gap=deep+Q[:,2]
        tuck=shell&(-Q[:,1]>70)&(-Q[:,2]>50)&(gap>28)
        if not tuck.any():break
        Q[tuck,2]-=.6*(gap[tuck]-28)
        changed|=tuck
    hit=changed[weld]
    P[ids[hit]]=Q[weld[hit]]
    return P

def depth_weight(P,tri,ids,lo=83,hi=128,decay=.8):
    """Collar-push weight per vertex in ids. On the scalp shells the weight
    spreads across welded edges so the tucked inner layer of the hem moves
    with its outer layer instead of stretching into long edge-on flaps."""
    W=np.zeros(len(P))
    W[ids]=ramp(-P[ids,2],lo,hi)
    gid,weld,edges,shell=graph(P,tri)
    m=len(shell)
    E=np.zeros(m);np.maximum.at(E,weld,W[gid])
    band=shell&(np.bincount(weld,weights=-P[gid,1],minlength=m)/np.bincount(weld,minlength=m)>40)
    for _ in range(6):
        spread=np.zeros(m);np.maximum.at(spread,edges[:,0],E[edges[:,1]]*decay)
        E=np.where(band,np.maximum(E,spread),E)
    W[gid]=np.maximum(W[gid],E[weld])
    # Short locks and nape wisps follow the shell vertex they sit on.
    other=np.setdiff1d(ids,gid)
    if len(other):
        base=gid[band[weld]]
        for chunk in np.array_split(other,max(1,len(other)//2000)):
            # A smooth field, so both edges of a ribbon move together.
            dist=np.linalg.norm(P[chunk][:,None]-P[base][None],axis=-1)
            g=np.exp(-(dist/10)**2)
            s=g.sum(1)
            field=(g@W[base])/np.maximum(s,1e-9)
            W[chunk]=np.where(s>.05,np.maximum(W[chunk],field),W[chunk])
    return W[ids]

def mend(attrs,tri,eye,look):
    """Remove the angular nape spikes from the braid haircut at source."""
    if look['hair']!='braid01':return
    P=(attrs[0]-eye)*1000
    before=P.copy()
    mend_points(P,tri)
    hit=np.flatnonzero(np.abs(P-before).max(1)>0)
    attrs[0][hit]=eye+.001*P[hit]

def wisps(attrs,tri,eye,look):
    """Fine tapered loose strands that soften the nape above the braid."""
    rng=np.random.default_rng(look['seed']+593)
    pos,nrm=attrs[0],attrs[1]
    bx,half,hem=nape((pos[np.unique(tri)]-eye)*1000)
    a,b,c=pos[tri].transpose(1,0,2)
    area=np.linalg.norm(np.cross(b-a,c-a),axis=1)
    cx,cy,cz=(((a+b+c)/3-eye)*1000).T
    gid,weld,_,shell=graph((pos-eye)*1000,tri)
    cap=np.zeros(len(pos),bool);cap[gid]=shell[weld]
    ok=cap[tri].all(1)&(-cz>80)&(-cy>hem-17)&(-cy<hem-3)&(area>1e-12)&(abs(cx-bx)<half+50)
    if ok.sum()<8:return attrs,None
    count,steps=120,8
    p=area.astype(float)*ok*(.35+.65*ramp(abs(cx-bx),half*.5,half+10))
    faces=tri[rng.choice(len(tri),count,p=p/p.sum())]
    bary=rng.dirichlet([1,1,1],count)
    def sample(v):return np.einsum('ij,ijk->ik',bary,v[faces])
    root=(sample(pos)-eye)*1000
    rad=normalize(root-[0,30,-72])
    n=sample(nrm)
    n=np.where((n*rad).sum(1,keepdims=True)<0,-n,n)
    n=normalize(normalize(n)+.6*rad)
    t=np.linspace(0,1,steps)[None,:,None]
    # Lateral drift is a smooth monotone function of the root position so
    # neighbouring strands run side by side and never cross into an X.
    pull=bx-root[:,0]
    flow=normalize(np.column_stack([.14*pull/(abs(pull)+40),-np.ones(count),
                                    -.14+rng.normal(0,.03,count)]))
    length=rng.uniform(10,20,(count,1,1))
    path=root[:,None]+length*flow[:,None]*t+n[:,None]*(.3+.6*np.sin(np.pi*t))
    along=normalize(np.gradient(path,axis=1))
    side=normalize(np.cross(along,n[:,None]))
    normal=normalize(np.cross(side,along))
    fine=rng.uniform(0,1,(count,1,1))<.4
    w=rng.uniform(.38,.95,(count,1,1))*np.where(fine,.45,1)
    width=w*(.3+.7*ramp(t,0,.16))*(1-t)**1.2+.015
    strip=np.stack([path-side*width,path+side*width],2)
    normals=normalize(np.stack([normal-side*.36,normal+side*.36],2))
    uv=np.empty((count,steps,2,2))
    uv[...,0]=np.arange(count)[:,None,None]+np.array([.001,.999])
    uv[...,1]=t
    anchors=faces[np.arange(count),bary.argmax(1)]
    extra=[eye+.001*strip.reshape(-1,3),normals.reshape(-1,3),uv.reshape(-1,2)]
    extra.extend(np.repeat(v[anchors],steps*2,axis=0) for v in attrs[3:])
    idx=(np.arange(count)[:,None,None,None]*steps*2+np.arange(steps-1)[None,:,None,None]*2+np.array([[0,1,2],[2,1,3]])).reshape(-1,3)
    return join(attrs,extra,idx)

def groom(attrs,tri,eye,look):
    style=look['hair']
    if style=='braid01':return wisps(attrs,tri,eye,look)
    if style not in ('toigo_inverted_bob','ponytail01'):return attrs,None
    rng=np.random.default_rng(look['seed']+371)
    xyz=(attrs[0][np.unique(tri)]-eye)*1000
    pony=style=='ponytail01'
    count=256 if pony else 420
    steps=29
    def sample(a,b):return rng.uniform(a,b,(count,1))
    t=np.linspace(0,1,steps)[None,:]
    phase=sample(0,np.pi*2)
    fine=sample(0,1)<.31
    if pony:
        # Keep the tie compact. Fan neighbouring locks together before
        # separating into slightly curled, staggered points at the ends.
        sy=-xyz[:,1].min()/250
        sz=-xyz[:,2].min()/228
        a=sample(-np.pi,np.pi)
        group=np.round(a*3)
        end=sample(.82,1.05)+.045*np.cos(group*1.6)
        u=t*end
        theta=a+.33*np.sin(u*7+group*.23)+.18*np.sin(u*3)
        radius=np.interp(u,[0,.1,.23,.4,.57,.76,1.1],[8,17,27,33,29,21,11])
        radius=radius*sample(.76,1.11)+np.sin(u*12+phase)*2.1+fine*3.4
        radius+=ramp(u,.61,1)*sample(-8,8)
        y=49-305*u
        z=np.interp(u,[0,.035,.07,.16,.32,.52,.73,.88,1.1],[-165,-179,-185,-190,-195,-198,-195,-187,-198])
        x=radius*np.sin(theta)+2.6*np.sin(10*u)+7*np.sin(group+u*10)*u*u
        z+=radius*np.cos(theta)+2*np.sin(u*17+group)*u
        y*=sy
        z*=sz
        width=sample(.59,1.8)*(.57+.43*ramp(t,0,.2))
        # A second family of finer ribbons runs from the temples across
        # the crown into the tie. Fit sections to the scalp, excluding
        # the tail behind it. Keep the ends buried under the gathered hair.
        nc=240
        def pick(a,b):return rng.uniform(a,b,(nc,1))
        angle=pick(-2.35,2.35)
        start=np.interp(abs(angle),[0,.9,1.5,2,2.35],[6,-4,-13,-29,-66])+pick(-8,3)
        depth=start*(1-t)-158*t
        sweep=angle+(.08*np.sin(t*5+angle*2)+.04*np.sin(t*8+pick(0,6.28)))*np.sin(np.pi*t)
        px,py,pz=xyz.T/sz
        py-=45
        phi=np.arctan2(px,py)
        distance=np.hypot(px,py)
        cap=np.zeros((33,120))
        for j,h in enumerate(np.arange(-170,25,6)):
            ix=np.flatnonzero((abs(pz-h)<17)&(pz>-162))
            if not len(ix):continue
            d=np.arange(120)[:,None]*np.pi/60-phi[ix]
            w=np.exp(99*(np.cos(d)-1)-((pz[ix]-h)/9)**2)
            cap[j]=(w@distance[ix])/np.maximum(w.sum(1),1e-14)
        # Interpolate between samples so fibres don't stair-step at seams.
        v=(depth+170)/6
        l=sweep*60/np.pi
        i=np.floor(v).astype(int)
        k=np.floor(l).astype(int)
        def surface(j):
            return cap[j,k%120]*(1-(l-k))+cap[j,(k+1)%120]*(l-k)
        r=surface(i)*(1-(v-i))+surface(i+1)*(v-i)
        for _ in range(3):
            r[:,1:-1]=.25*(r[:,:-2]+2*r[:,1:-1]+r[:,2:])
        r+=pick(1,4.2)+.85*np.sin(t*9+angle*16)-5*(1-ramp(t,0,.19))-6*ramp(t,.83,1)
        x=np.vstack([x,r*np.sin(sweep)*sz])
        y=np.vstack([y,(45+r*np.cos(sweep))*sz])
        z=np.vstack([z,depth*sz])
        theta=np.vstack([theta,sweep])
        width=np.vstack([width,pick(.26,1.05)+0*t])
        fine=np.vstack([fine,pick(0,1)<.3])
        count+=nc
    else:
        # Follow the cut's asymmetric hem and sample the actual surface.
        # The front curtains extend below the short rounded nape.
        theta=sample(.53,np.pi)*rng.choice([-1,1],size=(count,1))
        q=np.abs(theta)
        end=np.interp(q,[.53,.74,1.1,1.6,2,2.6,np.pi],[-177,-156,-130,-109,-98,-86,-79])
        end+=sample(-11,11)+5*np.sin(17*theta)
        y=sample(69,99)*(1-t)+end*t
        theta=theta+np.sign(theta)*(.122*np.sin(t*4.6)-.04*t)+.024*np.sin(9*t+phase)
        theta+=np.sign(theta)*ramp(y,32,90)*(-.24)
        ax,ay,az=xyz.T
        aa=np.arctan2(ax,az+68)
        rr=np.hypot(ax,az+68)
        # Sample a periodic height/angle field on the rest mesh.
        field=np.zeros((61,120))
        for j,h in enumerate(np.arange(-195,110,5)):
            ids=np.flatnonzero(abs(ay-h)<14)
            if not len(ids):continue
            d=np.arange(120)[:,None]*np.pi/60-aa[ids]
            w=np.exp(123*(np.cos(d)-1)-((ay[ids]-h)/10)**2)
            field[j]=np.where(w.sum(1)>.05,(w@rr[ids])/np.maximum(w.sum(1),1e-9),85)
        v=(y+195)/5
        l=theta*60/np.pi
        i=np.floor(v).astype(int)
        k=np.floor(l).astype(int)
        def radius(j):
            return field[j,k%120]*(1-(l-k))+field[j,(k+1)%120]*(l-k)
        r=radius(i)*(1-(v-i))+radius(i+1)*(v-i)
        r+=sample(.9,4.8)+fine*2+1.8*np.cos(11*t+phase)-10*(1-ramp(t,0,.24))
        r+=ramp(t,.72,1)*sample(-7,5)
        x,z=r*np.sin(theta),r*np.cos(theta)-68
        width=sample(.55,1.64)
    points=np.stack([x,y,z],-1)
    for _ in range(2):
        points[:,1:-1]=.25*(points[:,:-2]+2*points[:,1:-1]+points[:,2:])
    along=normalize(np.gradient(points,axis=1))
    outward=np.stack([np.sin(theta),np.zeros_like(theta),np.cos(theta)],-1)
    side=normalize(np.cross(along,outward))
    normal=normalize(np.cross(side,along))
    half=width*np.where(fine,.17,1)*(.012+ramp(t,0,.11)*(1-ramp(t,.57,1)**2))
    strip=np.stack([points-side*half[...,None],points+side*half[...,None]],2)
    normals=normalize(np.stack([normal-side*.36,normal+side*.36],2))
    # Whole UV tiles distinguish locks. Fractions span the ribbon.
    uv=np.empty((count,steps,2,2))
    uv[...,0]=np.arange(count)[:,None,None]+np.array([.001,.999])
    uv[...,1]=t[...,None]
    head=tri[0,0]
    extra=[eye+.001*strip.reshape(-1,3),normals.reshape(-1,3),uv.reshape(-1,2)]
    extra.extend(np.repeat(a[head:head+1],count*steps*2,axis=0) for a in attrs[3:])
    faces=(np.arange(count)[:,None,None,None]*steps*2+np.arange(steps-1)[None,:,None,None]*2+np.array([[0,1,2],[2,1,3]])).reshape(-1,3)
    return join(attrs,extra,faces)

def collar(attrs,groups,eye,look):
    """Set the rest curve outside the work vest before skinning."""
    style=look['hair']
    if style not in ('ponytail01','braid01'):return
    ids=np.unique(np.concatenate([g.reshape(-1) for g in groups]))
    pos=attrs[0]
    x,y,z=((pos[ids]-eye)*1000).T
    if style=='braid01':
        extra=np.interp(-y,[46,74,99,133,181,230,320,380,470],[0,10,37,54,59,54,46,45,34])
        extra*=depth_weight((pos-eye)*1000,groups[0].reshape(-1,3),ids,decay=.9)
    else:
        extra=np.interp(-y,[19,80,125,175,225,285],[0,9,24,38,42,33])
        extra*=ramp(-z,121,152)
    pos[ids,2]-=extra*.001
