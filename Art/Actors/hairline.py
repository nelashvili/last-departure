"""Fit hairline ribbons to the visible intersection of the haircut and skull."""
from groom import unit,ramp
from gaze import ribbons
from workwear import join
import numpy as np
import struct,subprocess

def coverage(path):
    # Read the original cutout at export time. Hidden triangles often extend
    # as far as the eyebrows, so mesh depth alone is not a valid hairline.
    with path.open('rb') as f:
        header=f.read(24)
    assert header.startswith(b'\x89PNG')
    w,h=struct.unpack('>II',header[16:24])
    mask=subprocess.check_output(['ffmpeg','-v','error','-i',str(path),'-vf','format=rgba,alphaextract','-f','rawvideo','-pix_fmt','gray','-'])
    return np.frombuffer(mask,np.uint8).reshape(h,w)

def opaque(mask,texcoords):
    h,w=mask.shape
    return mask[(texcoords[...,1]*h).astype(int)%h,(texcoords[...,0]*w).astype(int)%w]>95

def raster(pts,faces,uv=None,mask=None):
    p=pts[faces]
    keep=(p[:,:,2].max(1)>-46)&(p[:,:,1].max(1)>-22)&(p[:,:,1].min(1)<106)
    p=p[keep]
    a,b,c=p.transpose(1,0,2)
    res=np.full((166,155),-180.)
    start=np.floor(p[:,:,:2].min(1)).astype(int)
    n=np.ceil(p[:,:,:2].max(1)).astype(int)-start+1
    count=n[:,0]*n[:,1]
    i=np.repeat(np.arange(len(p)),count)
    flat=np.arange(len(i))-(np.cumsum(count)-count)[i]
    x=start[i,0]+flat%n[i,0]
    y=start[i,1]+flat//n[i,0]
    ax,ay,az=a.T;bx,by,bz=(b-a).T;cx,cy,cz=(c-a).T
    det=(bx*cy-by*cx)[i]
    d=np.where(abs(det)<1.e-6,1,det)
    u=((x-ax[i])*cy[i]-(y-ay[i])*cx[i])/d
    v=((y-ay[i])*bx[i]-(x-ax[i])*by[i])/d
    ok=(u>=0)&(v>=0)&(u+v<=1)&(abs(det)>1.e-6)&(abs(x)<83)&(y>=-40)&(y<115)
    if mask is not None:
        ta,tb,tc=uv[faces[keep]].transpose(1,0,2)
        sample=ta[i]+(tb-ta)[i]*u[:,None]+(tc-ta)[i]*v[:,None]
        ok&=opaque(mask,sample)
    np.maximum.at(res,(x[ok]+83,y[ok]+40),(az[i]+bz[i]*u+cz[i]*v)[ok])
    return res

def growth(attrs,tri,hair,eye,look,skeleton,mask):
    pos,normal,uv,joints,weights=attrs
    pts=(pos-eye)*1000
    skull=raster(pts,tri)
    cap=raster(pts,hair,uv,mask)
    # Sweep from forehead to temples. Compare depth instead of depending
    # on a specific UV layout or numbering of the scalp vertices.
    angles=np.arange(-103,104)
    theta=np.radians(angles)
    r=np.arange(17,82)[:,None]
    ix=np.rint(np.sin(theta)*r).astype(int)+83
    iy=np.rint(np.cos(theta)*r).astype(int)+40
    on=(cap[ix,iy]>=skull[ix,iy]-.07)&(cap[ix,iy]>-42)
    on&=(np.roll(on,-1,0)|np.roll(on,-2,0))
    first=np.argmax(on,axis=0)
    dist=first+17
    gap=(cap-skull)[ix[first,np.arange(len(theta))],iy[first,np.arange(len(theta))]]
    valid=on.any(0)&(dist>18)&(dist<80)&(gap<55)
    if not np.any(valid):return attrs,None
    smooth=np.median(np.lib.stride_tricks.sliding_window_view(np.pad(dist,2,mode='edge'),5),axis=1)
    look['edge']=[round(float(v),2) if ok and g<6 else 0 for v,ok,g in zip(smooth,valid,gap)]
    rng=np.random.default_rng(look['seed']+741)
    count=460 if look['extra'] else 1500
    pick=rng.choice(np.where(valid)[0],size=count)
    angle=theta[pick]+rng.normal(0,.0065,count)
    radius=.42*dist[pick]+.58*smooth[pick]
    # Vary clusters and spacing to avoid a regular line of equally long hairs.
    flick=np.sin(angle*20+1.6*np.sin(angle*17))*.77+.42*np.sin(angle*41)
    temple=ramp(abs(angle),.78,1.57)
    start=radius-np.clip(rng.gamma(2.3,.84,count)+flick*.77,.16,5.8)*(1-.59*temple)
    side=np.sin(angle);up=np.cos(angle)
    short=look['hair'].startswith('short') or look['hair']=='afro01'
    bang=gap[pick]>5
    start=np.where(bang,radius-rng.uniform(.25,2.5,count),start)
    def sample(surface,x,y):
        a=np.clip(x+83,0,164.99);b=np.clip(y+40,0,153.99)
        i=a.astype(int);j=b.astype(int);f=a-i;g=b-j
        return ((1-g)*((1-f)*surface[i,j]+f*surface[i+1,j])+g*((1-f)*surface[i,j+1]+f*surface[i+1,j+1]))
    x=side*start;y=up*start
    depth=sample(skull,x,y)
    # Fringes that overhang the face taper toward their free edge.
    stop=radius+rng.uniform(3.5,11,count)*(1-.58*temple)
    drift=(.22*side+.10*np.sin(angle*14)+rng.normal(0,.15,count))*(stop-start)
    if short:drift+=1.7
    drift-=np.sign(side)*temple*rng.uniform(2.2,6.4,count)
    if look['hair']=='toigo_inverted_bob':drift=np.where(angle<.28,-1,1)*(4.7+3*temple)+rng.normal(0,.87,count)
    ex=side*stop+up*drift;ey=up*stop-side*drift
    # Do not interpolate the sentinel at alpha gaps into a strand.
    visible=np.maximum(cap,skull)
    end=sample(visible,ex,ey)
    edgeDepth=sample(visible,side*(radius+1.6),up*(radius+1.6))
    depth=np.where(bang,edgeDepth+.17,depth)
    ok=(depth>-40)&(end>-49)&(abs(depth-end)<18)&(y>rng.uniform(-4,7,count))
    if look['hair']=='toigo_inverted_bob':
        ok&=(y>rng.uniform(12,27,count))
    ok&=bang | (y>17) | (abs(x)>48)
    root=np.column_stack([x,y,depth+.046])[ok]
    tip=np.column_stack([ex,ey,end-.22])[ok]
    count=len(root)
    if count<4:return attrs,None
    steps=5 if look['extra'] else 7
    t=np.linspace(0,1,steps)[None,:,None]
    guide=np.column_stack([side[ok],up[ok],np.full(count,.92)])
    curl=np.column_stack([up[ok],-side[ok],np.zeros(count)])*rng.normal(0,.57,(count,1))
    path=root[:,None]+(tip-root)[:,None]*t
    path+=np.sin(np.pi*t)*(guide[:,None]*rng.uniform(.22,1.09,(count,1,1))+curl[:,None])
    # Follow the skull around the temples. Do not cut across the forehead.
    floor=sample(skull,path[:,:,0],path[:,:,1])
    path[:,:,2]=np.maximum(path[:,:,2],floor+.08)
    normal=unit(np.column_stack([root[:,0],root[:,1]-23,root[:,2]+69]))
    cross=unit(np.cross(normal,tip-root))
    width=rng.uniform(.048,.142,(count,1,1))
    width*=np.where(bang[ok],1.15,1)[:,None,None]
    offset=cross[:,None]*width*(.055+.945*np.sin(np.pi*t)**.73)
    points=np.stack([path-offset,path+offset],axis=2).reshape(-1,3)*.001+eye
    tone=rng.uniform(.04,.62,count)
    uv=np.column_stack([np.repeat(tone,steps*2),np.tile(np.repeat(t.ravel(),2),count)])
    ids=np.zeros((len(points),4),int);ids[:,0]=skeleton['Head']
    bind=np.zeros_like(ids,float);bind[:,0]=1
    return join(attrs,[points,np.repeat(normal,steps*2,axis=0),uv,ids,bind],ribbons(count,steps))
