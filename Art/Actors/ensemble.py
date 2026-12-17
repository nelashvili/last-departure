"""Body measurements, appearance presets and surface-following scalp locks."""
from pathlib import Path
import json, hashlib
import numpy as np
from groom import unit, ramp
from workwear import join
here=Path(__file__).resolve().parent

def look_for(key):
    variant=here/'variants'/f'{key}.json'
    if variant.exists():
        record=json.loads(variant.read_text())
        params=record['profile']['params']
        opts=record['look']
    else:
        params=json.loads((here/'profiles'/f'{key}.json').read_text())['params']
        opts={'base':key,'seed':int(hashlib.sha1(key.encode()).hexdigest()[:7],16)}
    atlas=json.loads((here/'atlas.json').read_text())
    preset=dict(atlas['cast'][opts['base']],**opts)
    if 'coat' in opts:
        preset['outfit']='TravelWear'
        preset['hairColor']=params['hairTint'].lstrip('#')
    preset['tailor']=atlas['clothing'][preset['outfit']][preset['coat']]
    preset.update(eyes=params['eyes'],years=params['ageYears'],female=params['gender']==0,minor=params['ageYears']<18,
                  hair=params['hair'],extra=key.startswith('ref') or variant.exists())
    return preset

def fit(look,bind,skeleton,eye):
    def position(j):return (bind[skeleton[j],:3,3]-eye)*[1000,-1000,1000]
    arm=position('LeftArm')
    waist=position('Hips')[1]
    female=look['female']
    look['scale']=[arm[0]/(155 if female else 184),waist/(651 if female else 646),
                   abs(arm[2])/(90 if female else 111)]
    if look['minor']:look['scale']=[.89,.86,.94]
    look['arm']=float(arm[0])
    look['waist']=float(waist)
    look.setdefault('tint',[1,1,1])
    if look['base'] in ('ivo','talla'):look['scale']=[1,1,1]

def is_shirt(name):
    return name.startswith(('Overcoat','Open racing jacket','Racing jacket red','Techwear jacket',
                            'Uniform shirt','Fatigue shirt','Scrub top','Tunic','Oversized tee','Resort shirt','Silk blouse'))

def tuck(pos,indices,eye,look):
    # Ease the original fabric into the sides of the new vest in bind space.
    # This also hides cut edges as the shoulder rotates from T pose to rest.
    idx=np.unique(indices)
    local=(pos[idx]-eye)*[1000,-1000,1000]
    x,y,z=local.T
    arm=look['arm']
    root=ramp(abs(x)/arm,1.32,.93)*ramp(y/arm,2.25,1.45)
    center=-90 if look['female'] else -109
    if look['minor']:center=-74
    local[:,2]=z+(center-z)*root*.69
    pos[idx]=eye+local*[.001,-.001,.001]

def trim(name,idx,attrs,eye,skeleton,look):
    # Keep all represented limbs even on models with the underlying skin
    # hidden. Tuck original layers into the lining of the new garment.
    pos,_,_,bones,weights=attrs
    if name.startswith(('Biker vest','Epaulettes','Neck scarf','Stethoscope','Medical cross',
                       'Gold pendant','Scrub top lower','Racing jacket edge','Tee rib','Overcoat buttons')):
        return None
    if not is_shirt(name):
        return name,idx
    pts=(pos[idx].mean(1)-eye)*[1000,-1000,1000]
    if pts[:,1].min()>look['waist']*.65:return name,idx
    arms=[skeleton[side+joint] for side in ('Left','Right') for joint in ('Arm','ForeArm','Hand')]
    influence=(weights*np.isin(bones,arms)).sum(axis=1)[idx].mean(axis=1)
    x,y,z=pts.T
    w=look['arm']
    sleeves=(abs(x)>w*.70)&((influence>.11)|(abs(x)>w*1.25))
    # Retain undershirts at the waist and tall coat skirts. The upper
    # torso may have been removed by the GLB clothing occlusion masks.
    keep=sleeves | (y>look['waist']*.74)
    return ('Sleeves',idx[keep]) if keep.any() else None

def locks(attrs,tri,eye,look,mask):
    # Uniform area sampling on each existing haircut, preserving local
    # direction across UV seams. Ends/roots follow the source skeleton.
    pos,normal,_,bones,weights=attrs
    hair=look['hair']
    rng=np.random.default_rng(look['seed'])
    if hair=="toigo_inverted_bob":
        # Vary the hem in locks and ease the lower edge out over the collar.
        ids=np.unique(tri)
        x,y,z=((pos[ids]-eye)*1000).T
        tips=ramp(-y,62,155)
        wave=np.sin(x*.215+z*.127)+.38*np.sin(x*.642-z*.46)
        pos[ids,1]+=.001*tips*(4.6*wave+.9*np.cos(z*.94))
        pos[ids,0]+=.001*tips*np.sign(x)*(5.1+1.7*wave)
        pos[ids,2]+=.001*tips*(4.9+1.8*wave)
    a,b,c=pos[tri].transpose(1,0,2)
    area=np.linalg.norm(np.cross(b-a,c-a),axis=1)
    centre=(a+b+c)/3-eye
    keep=(centre[:,1]>-.25)&(area>1e-12)
    # The separate hairline pass covers the front edge. Avoid hanging
    # isolated strands through the underlying alpha-cut scalp.
    if hair in ('short02','short01','toigo_inverted_bob','ponytail01'):
        keep&=~((centre[:,2]>-.022)&(centre[:,1]<.066)&(centre[:,1]>.011))
    from hairline import opaque
    keep&=opaque(mask,attrs[2][tri].mean(1))
    area=area[keep]
    count=460 if look['extra'] else 2850 if hair=='toigo_inverted_bob' else 1880
    faces=tri[keep][rng.choice(len(area),count,p=area/area.sum())]
    bary=rng.dirichlet([1,1,1],count)
    def sample(v):return np.einsum('ij,ijk->ik',bary,v[faces])
    root=sample(pos)
    n=unit(sample(normal))
    rad=unit(root-eye+[0,-.03,.072])
    n=np.where((n*rad).sum(1,keepdims=True)<0,-n,n)
    n=unit(n+.33*rad)
    x,y,z=((root-eye)*1000).T
    curls=hair in ('afro01','short01','short04')
    bob=hair in ('toigo_inverted_bob','braid01')
    short=hair.startswith('short')
    swept=hair in ('ponytail01','elvs_reverse_french_braid_bun','rehmanpolanski_hair_bun_brown')
    flow=np.column_stack([-.18*np.sign(x)+.15*np.sin(y*.13),-np.ones(count),-.3*np.ones(count)])
    if swept:flow=np.column_stack([-x*.004,.55-.006*y,-np.ones(count)])
    elif short:flow[:,0]+=.75*ramp(y,20,70)
    elif bob:flow[:,0]+=.55*np.sign(x)*ramp(y,35,85)
    if hair=='ponytail01':
        tail=ramp(-z,136,161)*ramp(-y,-54,-21)
        flow=np.column_stack([-x*.006,(44-y)*.009,-np.ones(count)])*(1-tail[:,None])+np.column_stack([.06*np.sin(y*.06),-np.ones(count),.1*np.sin(y*.042)])*tail[:,None]
    flowing=hair in ('ponytail01','toigo_inverted_bob','braid01')
    flow+=rng.normal(0,.041 if flowing else .12,flow.shape)
    tangent=unit(flow-(flow*n).sum(1,keepdims=True)*n)
    cross=unit(np.cross(n,tangent))
    # Stagger the silhouette at the fringe with fine, shorter wisps.
    fringe=((z>-36)&(y<54)&(y>4))[:,None,None]
    length=rng.uniform(.54,1.27,(count,1,1))*(6 if curls else 12 if short else 23)
    if flowing:length*=.77
    if short:length*=np.where(fringe,.53,1.)
    width=rng.uniform(.11,.40,(count,1,1))*np.where(fringe,.69,1.)
    if flowing:width*=.61
    # Thin tapered clusters have finer silhouettes than a single solid strip.
    if not look['extra'] and not curls:
        width*=rng.uniform(.76,1.24,(count,1,1))
    steps=5 if look['extra'] else 8
    if hair=='toigo_inverted_bob':
        length*=1+.74*ramp(-y,51,130)[:,None,None]
        width*=1.23
    t=np.linspace(0,1,steps)[None,:,None]
    if curls:
        arc=np.sin(t*5)*.44
        lift=np.sin(np.pi*t)*.67
        side=(1-np.cos(5*t))*.26
    else:
        arc=t
        lift=.14*np.sin(np.pi*t)-.23*t*t
        side=.04*np.sin(np.pi*t*1.4)
    line=root[:,None]+.001*(length*(tangent[:,None]*arc+n[:,None]*lift+cross[:,None]*side)+n[:,None]*.18)
    thickness=cross[:,None]*width*(.01+np.sin(t*np.pi)**.7)*.001
    points=np.stack([line-thickness,line+thickness],2).reshape(-1,3)
    shade=np.clip(rng.normal(.45,.22,count)+.08*np.sin(x*.45),.02,.96)
    uv=np.column_stack([np.repeat(shade,steps*2),np.tile(np.repeat(t.ravel(),2),count)])
    anchors=faces[np.arange(count),bary.argmax(1)]
    extra=[points]+[np.repeat(v,steps*2,axis=0) for v in [n]]+[uv]+[np.repeat(v[anchors],steps*2,axis=0) for v in [bones,weights]]
    faces=(np.arange(count)[:,None,None,None]*steps*2+np.arange(steps-1)[None,:,None,None]*2+np.array([[0,1,2],[2,1,3]])).reshape(-1,3)
    return join(attrs,extra,faces)
