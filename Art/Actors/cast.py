#!/usr/bin/env python3
"""Seeded local casting and incremental GLB -> Unity prefab builds."""
from pathlib import Path
import argparse, concurrent.futures, hashlib, json, random, re, subprocess
here=Path(__file__).resolve().parent
root=here.parents[1]
cache=root/'.engine/humans'
profiles=here/'profiles'
variants=here/'variants'
actors=root/'Veyra/Assets/Vista/Cast/Resources/People'
def digest(*parts):
    h=hashlib.sha256()
    for data in parts:
        if isinstance(data,Path): data=data.read_bytes()
        if isinstance(data,str): data=data.encode()
        h.update(data)
    return h.hexdigest()
def save(path,value):
    path.parent.mkdir(exist_ok=True,parents=True)
    tmp=path.with_suffix('.tmp')
    tmp.write_text(json.dumps(value,indent=2)+'\n')
    tmp.replace(path)
def sample(index,seed,prefix):
    key=f'{prefix}_{index:03d}'
    rng=random.Random(f'{seed}:{index}')
    # Reuse the base rig and its hidden-body masks. Match face variants to
    # the rig family while varying outfit, colour, build and proportions.
    deck=[1,2,3,4,5,6]
    random.Random(f'{seed}:{index//6}').shuffle(deck)
    donor=deck[index%6]
    data=json.loads((profiles/f'ref{donor}.json').read_text())
    p=data['params']
    p['name']=key
    p['ageYears']=max(22,min(72,p['ageYears']+rng.randint(-6,8)))
    p['weight']=round(rng.uniform(.32,.69),3)
    p['muscle']=round(rng.uniform(.36,.72),3)
    p['eyes']=rng.choice(['brownlight','darkbrown','grey','bluegreen'])
    p['hairTint']=rng.choice(['#543a31','#342224','#93644e','#70635c','#4c403b'])
    # Keep long hair clear of scarves, hats and high collars.
    p['hair']=rng.choice(['short01','short03','short02'] if p['gender'] else ['ponytail01','elvs_reverse_french_braid_bun','afro01','toigo_inverted_bob'])
    look=dict(base=f'ref{donor}',coat=rng.choice([0,1,2,3,4,5,7]),
              tint=[round(rng.uniform(.62,1.24),3) for _ in range(3)],seed=rng.getrandbits(31))
    return key,dict(profile=data,look=look,seed=seed)
def run(cmd,**kw):
    print(' '.join(map(str,cmd)),flush=True)
    subprocess.run(cmd,cwd=root,check=True,**kw)
def build(ids,jobs,force,pack_only):
    import convert
    inputs={p.stem:p for p in profiles.glob('*.json')}
    for path in variants.glob('*.json'):
        if path.stem in inputs:raise SystemExit(f'Variant shadows a named character: {path.stem}')
        inputs[path.stem]=path
    if not ids:ids=list(sorted(inputs))
    missing=set(ids)-inputs.keys()
    if missing:raise SystemExit('Unknown profiles '+', '.join(sorted(missing)))
    version=digest(*[here/p for p in ['convert.py','longhair.py','gaze.py','hairline.py','head.py','groom.py','sculpt.py','workwear.py','ensemble.py','atlas.json']],root/'Veyra/Assets/Editor/StationCastImport.cs')
    index=cache/'generation.json'
    state=json.loads(index.read_text()) if index.exists() else {}
    def export(key):
        source=inputs[key]
        if source.parent==variants:
            source=cache/'generated'/f'{key}.json'
            save(source,json.loads(inputs[key].read_text())['profile'])
        if json.loads(source.read_text())['params']['name']!=key:
            raise SystemExit(f'Profile name must match its ID: {key}')
        glb=cache/'models'/f'{key}.glb'
        source_hash=digest(source,'ara3d-0.29.0')
        prev=state.get(key,{})
        if force or not glb.exists() or prev.get('src')!=source_hash:
            # Each job owns one filename. Never treat an interrupted export as current.
            out=cache/'export'/key
            out.mkdir(parents=True,exist_ok=True)
            run([cache/'node_modules/.bin/ara3d','export','--no-animations','--params',source,'--out',out],stdout=subprocess.DEVNULL)
            (out/glb.name).replace(glb)
        sig=digest(inputs[key],source_hash,version)
        return key,glb,source_hash,sig
    (cache/'models').mkdir(exist_ok=True,parents=True)
    changed=[]
    with concurrent.futures.ThreadPoolExecutor(max_workers=jobs) as pool:
        for key,glb,src,sig in pool.map(export,ids):
            prev=state.get(key,{})
            exists=all((cache/'packed'/f'{key}.{ext}').exists() for ext in ['rig','look.json'])
            if force or prev.get('packed')!=sig or not exists:
                report=convert.convert(glb)
                state[key]={'src':src,'packed':sig,**report}
                # Resume large batches after an interruption without repacking.
                if len(ids)>20 and len(changed)%10==9:save(index,state)
            if force or state[key].get('baked')!=sig or not all((actors/f'{key}.{ext}').exists() for ext in ['asset','prefab']):
                changed.append(key)
    save(index,state)
    if changed and not pack_only:
        manifest=cache/'batch.txt'
        manifest.write_text('\n'.join(changed)+'\n')
        run([root/'.engine/run-editor','StationCastImport.BakeBatch'])
        for k in changed:
            if not (actors/f'{k}.prefab').exists():raise RuntimeError(k)
            state[k]['baked']=state[k]['packed']
        save(index,state)
    print(f'{len(ids)} requested, {len(changed)} pending' if pack_only else f'{len(ids)} requested, {len(changed)} baked, {len(ids)-len(changed)} unchanged')
def main():
    ap=argparse.ArgumentParser(description=__doc__)
    sub=ap.add_subparsers(dest='command',required=True)
    gen=sub.add_parser('generate',help='Write deterministic variant profiles without changing any named character')
    gen.add_argument('--count',type=int,required=True)
    gen.add_argument('--seed',type=int,default=218)
    gen.add_argument('--prefix',default='traveler')
    b=sub.add_parser('build',help='Export, pack and bake selected IDs or the full cast')
    b.add_argument('ids',nargs='*')
    b.add_argument('--jobs',type=int,choices=range(1,5),default=2)
    b.add_argument('--force',action='store_true')
    b.add_argument('--pack-only',action='store_true')
    args=ap.parse_args()
    if args.command=='generate':
        if args.count<1 or not re.fullmatch('[a-z][a-z0-9_]{0,31}',args.prefix):ap.error('Use a positive count and a lowercase profile prefix')
        items=[sample(i,args.seed,args.prefix) for i in range(args.count)]
        for key,item in items:
            dest=variants/f'{key}.json'
            if (profiles/dest.name).exists() or (dest.exists() and json.loads(dest.read_text())!=item):
                ap.error(f'{key} already has a different profile. Use a distinct prefix.')
        for key,item in items:
            dest=variants/f'{key}.json'
            if not dest.exists():save(dest,item)
        print(f'{len(items)} profiles in {variants}')
    else:build(list(dict.fromkeys(args.ids)),args.jobs,args.force,args.pack_only)
if __name__=='__main__':main()
