"""Offline word and phone alignment for chapter recordings. No audio leaves the machine."""
from pathlib import Path
from pocketsphinx import Decoder
import json,re,hashlib,subprocess
import numpy as np
root=Path(__file__).resolve().parents[2]
assets=root/'Veyra/Assets'
out=Path(__file__).with_name('phones.json')
lines=dict(re.findall(r'new Line\("([^"]+)",\s*"[^"]*",\s*"([^"]*)"',(assets/'Vista/Script.cs').read_text()))
def signature(path,text):
    return hashlib.sha256(path.read_bytes()+text.encode()+Path(__file__).read_bytes()).hexdigest()
def uniform(samples,tokens,offset):
    # Fallback for a stubborn short segment: spread dictionary phones evenly over its voiced span.
    d=Decoder(loglevel='FATAL',samprate=16000)
    prons=[]
    for t in tokens:
        p=glossary.get(t) or d.lookup_word(t) or 'AH'
        prons.append(p.split())
    x=np.frombuffer(samples,'<i2').astype(float)
    n=len(x)//320
    e=np.sqrt(np.mean(x[:n*320].reshape(-1,320)**2,axis=1)) if n else np.zeros(1)
    voiced=np.where(e>max(1,e.max()*.08))[0]
    a,b=(int(voiced[0]),int(voiced[-1])+1) if len(voiced) else (0,max(1,n))
    total=sum(len(p) for p in prons);step=max(1,(b-a)//max(1,total))
    out=[];k=a
    for t,p in zip(tokens,prons):
        ph=[]
        for q in p:ph.append([q,k+offset,step]);k+=step
        out.append([t,ph])
    return out
def align(wav,words):
    data=subprocess.check_output(['ffmpeg','-v','error','-i',str(wav),'-ac','1','-ar','16000','-f','s16le','-'])
    def chunk(samples,tokens,offset):
        for wide in [True,False]:
            decoder=Decoder(loglevel='FATAL',samprate=16000,**(dict(beam=1e-90,wbeam=1e-70,bestpath=False) if wide else {}))
            for w,pron in glossary.items():
                if w in tokens:decoder.add_word(w,pron)
            decoder.set_align_text(' '.join(tokens))
            try:
                for step in range(2):
                    if step:decoder.set_alignment()
                    decoder.start_utt()
                    decoder.process_raw(samples+bytes(7680),full_utt=True)
                    decoder.end_utt()
                timings=[]
                for word in decoder.get_alignment():
                    if word.name.startswith('<') or word.name.startswith('['):continue
                    timings.append([word.name.split('(')[0],[[p.name,p.start+offset,p.duration] for p in word]])
                if [w for w,phones in timings]==tokens and timings[-1][1][-1][1]<offset+len(samples)//320:
                    return timings
            except RuntimeError:pass
        # No complete path. Split at a quiet boundary near the middle of
        # the line, then force the two shorter transcripts independently.
        if len(tokens)<3:return uniform(samples,tokens,offset)
        x=np.frombuffer(samples,'<i2').astype(float)
        energy=np.mean(x[:len(x)//160*160].reshape(-1,160)**2,axis=1)
        rms=np.convolve(np.sqrt(energy),np.ones(9)/9,'same')
        weights=np.cumsum([1+len(t)**.7 for t in tokens])
        options=[]
        for i in range(1,len(tokens)):
            f=weights[i-1]/weights[-1]
            if f<.24 or f>.76:continue
            frames=np.arange(len(rms))
            cost=rms/max(1,np.mean(rms))+60*(frames/len(rms)-f)**2
            options.append((cost.min()+.3*abs(f-.5),i,cost.argmin().item()))
        _,i,k=min(options)
        return chunk(samples[:320*k],tokens[:i],offset)+chunk(samples[320*k:],tokens[i:],offset+k)
    # Constrain the first sentence of the replacement take. Pin that
    # boundary to the measured pause before "Told me" on this recording.
    if wav.stem=='courier_plea' and words[:5]==['she','owns','my','debt','too']:
        cut=207
        return chunk(data[:cut*320],words[:5],0)+chunk(data[cut*320:],words[5:],cut)
    return chunk(data,words,0)
if __name__=='__main__':
    glossary={"sava's":'S AA V AH Z',"lift's":'L IH F T S',"gate's":'G EY T S','talla':'T AE L AH',
              "freelancer's":'F R IY L AE N S ER Z','wingmate':'W IH NG M EY T','ryn':'R IH N','tessaly':'T EH S AH L IY',"jedi's":'JH EH D AY Z','sith':'S IH TH'}
    cache=json.loads(out.read_text()) if out.exists() else {}
    result={}
    for wav in sorted((assets/'Resources/Voice').glob('*.wav')):
        key=wav.stem
        text=lines[key].lower()
        sig=signature(wav,text)
        if cache.get(key,{}).get('hash')==sig:
            result[key]=cache[key];continue
        text=text.replace('641','six hundred forty one').replace('17','seventeen').replace('authorised','authorized')
        words=re.findall("[a-z']+",text)
        try:info=align(wav,words)
        except Exception as e:
            print("FAILED",key,e,flush=True);continue
        print(key,len(info),info[0],flush=True)
        result[key]=dict(hash=sig,words=info)
        cache[key]=result[key]
        out.with_suffix('.tmp').write_text(json.dumps(cache))
    if len(result)!=len(list((assets/'Resources/Voice').glob('*.wav'))):raise SystemExit('Check failed alignments')
    out.write_text(json.dumps(result,sort_keys=True)+'\n')
    out.with_suffix('.tmp').unlink(missing_ok=True)
    print('Aligned',len(result),'lines')
