"""Coarticulate ARPAbet phones into 14 independent facial controls at 50 Hz."""
import json,base64,hashlib,re
import numpy as np
from pathlib import Path
here=Path(__file__).resolve().parent
assets=here.parents[1]/'Veyra/Assets'
script=(assets/'Vista/Script.cs').read_text()
text=dict(re.findall(r'new Line\("([^"]+)",\s*"[^"]*",\s*"([^"]*)"',script))
phones=json.loads((here/'phones.json').read_text())
keys='PP FF TH DD kk CH SS nn RR aa E I O U'.split()
groups={'PP':'B M P','FF':'F V','TH':'TH DH','DD':'D T L','kk':'K G NG','CH':'CH JH SH','SS':'S Z',
        'nn':'N','RR':'R ER','aa':'AA AE AH HH','E':'EH EY','I':'IH IY Y','O':'AO OW','U':'UH UW W'}
table={p:k for k,items in groups.items() for p in items.split()}
glides={'AW':('aa','U'),'AY':('aa','I'),'OY':('O','I'),'EY':('E','I'),'OW':('O','U')}
gains=dict(zip(keys,[.94,.53,.51,.49,.53,.57,.59,.5,.52,.63,.68,.7,.72,.7]))
def pose(key,amplitude):
    path=assets/'Resources/Voice'/(key+'.wav')
    auth=hashlib.sha256(path.read_bytes()+text[key].lower().encode()+(here/'align.py').read_bytes()).hexdigest()
    if phones[key]['hash']!=auth:raise ValueError('Changed recording or script. Run align.py before speech.py for '+key)
    t=np.arange(len(amplitude))*.02
    curves=np.zeros((len(t),len(keys)))
    for word,seq in phones[key]['words']:
        for phone,start,duration in seq:
            start*=.01;length=duration*.01
            pair=glides.get(phone)
            units=[(pair[0],0,.56),(pair[1],.56,1)] if pair else [(table[phone],0,1)]
            for channel,a,b in units:
                # Closures peak on the closed portion before the plosive release.
                lo=start+length*a
                hi=start+length*b
                if phone in ('P','B'):hi=max(lo+.025,hi-.026)
                width=max(.024,hi-lo)
                centre=(lo+hi)/2
                spread=.041 if channel in ('O','U','RR','PP') else .027
                distance=t-centre
                sigma=np.where(distance<0,spread,.025)
                w=np.exp(-.5*(np.maximum(abs(distance)-.31*width,0)/sigma)**2)
                i=keys.index(channel)
                curves[:,i]=np.maximum(curves[:,i],w)
    # Blend overlapping gestures. Reserve full closure for bilabials.
    curves[:,1:]*=(1-curves[:,0:1])**2
    curves/=np.maximum(1,curves.sum(1,keepdims=True))
    curves*=np.array(list(gains.values()))
    curves[:,9:]*=.43+.65*np.sqrt(amplitude[:,None])
    curves[:,1:9]*=.76+.24*np.sqrt(amplitude[:,None])
    return base64.b64encode(np.rint(curves*255).astype('uint8').tobytes()).decode()
