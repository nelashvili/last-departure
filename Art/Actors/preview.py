"""Render the baked cast in the macOS player and publish a local comparison board."""
from pathlib import Path
import argparse, json, os, re, subprocess
root=Path(__file__).resolve().parents[2]
out=root/'Art/Ensemble'
photos=out/'Portraits'
names={'sava':'Sava','officer':'Watch officer','ryn':'Ryn Vale','courier':'Courier','ivo':'Ivo','talla':'Talla','mira':'Mira'}
roles=dict(sava='Broker',officer='Customs',ryn='Medical',courier='K-17',ivo='Dealer',talla='Pilot',mira='Passenger')
shots=dict(sava='sava_Broker',officer='officer_Gate',ryn='ryn_Ryn',courier='Courier',ivo='ivo_Leads',talla='talla_Leads')
def gallery(ids):
    records=[]
    for key in ids:
        if not (photos/(key+'.png')).is_file(): raise RuntimeError(f'Missing portrait for {key}')
        variant=root/'Art/Actors/variants'/(key+'.json')
        group='Generated' if variant.exists() else 'Residents' if key.startswith('ref') else 'Principals'
        label=names.get(key,'Resident '+key[3:] if group=='Residents' else key.replace('_',' ').title())
        info=json.loads(variant.read_text()) if variant.exists() else {}
        tag=f"Seed {info['seed']}" if info else roles.get(key,key)
        shot=shots.get(key)
        if not (out/'Walk'/f'{shot}.png').exists():shot=None
        records.append(dict(id=key,name=label,group=group,tag=tag,shot=shot))
    page=Path(__file__).with_name('board.html').read_text()
    (out/'Review.html').write_text(page.replace('/*PROFILES*/[]',json.dumps(records)))
    print(out/'Review.html')
def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('ids',nargs='*')
    parser.add_argument('--gallery-only',action='store_true')
    args=parser.parse_args()
    photos.mkdir(exist_ok=True,parents=True)
    prefabs=root/'Veyra/Assets/Vista/Cast/Resources/People'
    available={p.stem for p in prefabs.glob('*.prefab') if re.fullmatch('[a-z][a-z0-9_]*',p.stem)}
    ids=args.ids or [k for k in names if k in available]+sorted(available-set(names))
    if not ids or set(ids)-available:parser.error('Choose baked profile IDs')
    if not args.gallery_only:
        (photos/'ids.txt').write_text('\n'.join(ids)+'\n')
        log=photos/'Portraits.log'
        app=root/'Last Departure - Chapter One.app/Contents/MacOS/Last Departure'
        subprocess.run([app,'-batchmode','-force-metal','-logFile',log,'-screen-width','1440','-screen-height','810'],
            cwd=root,env=dict(os.environ,DEPARTURE_CHECK=str(photos),DEPARTURE_PORTRAITS=str(photos)),check=True)
        if f'PORTRAITS COMPLETE {len(ids)}' not in log.read_text():raise RuntimeError(f'See {log}')
    gallery(ids)
if __name__=='__main__':main()
