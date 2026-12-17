"""Render one line with Kokoro v1.0 (Apache-2.0) through sherpa-onnx. Called by VoiceBake.Say for 'kokoro:<sid>' voices.

usage: kokoro_say.py <speaker id> <speed> <text file> <out.wav> <sample rate>
Writes 16-bit mono PCM WAV at the requested rate. Model: Art/Audio/.tools/kokoro-multi-lang-v1_0 (not committed).
"""
import sys,re,wave
from pathlib import Path
import numpy as np
import sherpa_onnx
sid,speed,txt,out,rate=int(sys.argv[1]),float(sys.argv[2]),sys.argv[3],sys.argv[4],int(sys.argv[5])
d=Path(__file__).with_name('.tools')/'kokoro-multi-lang-v1_0'
british=20<=sid<=27
base=d/('lexicon-gb-en.txt' if british else 'lexicon-us-en.txt')
extra=Path(__file__).with_name('lexicon-extra.txt')
lexicon={}
for f in (base,extra):
    for l in f.read_text(encoding='utf-8').splitlines():
        p=l.split(' ',1)
        if len(p)==2:lexicon[p[0]]=p[1]
def derive(w):
    # possessives, contractions and simple inflections built from a known stem
    if w in lexicon:return lexicon[w]
    def tail(stem,voiced,voiceless,sibilant):
        b=derive(stem)
        if not b:return None
        last=b.split()[-1]
        return b+' '+(sibilant if last in 'szʃʒʧʤ' else voiceless if last in 'ptkfθ' else voiced)
    for suf,add in (("'ll",'l'),("'re",'ɹ'),("'ve",'v'),("'d",'d')):
        if w.endswith(suf) and derive(w[:-len(suf)]):return derive(w[:-len(suf)])+' '+add
    if w.endswith("'s"):return tail(w[:-2],'z','s','ɪ z')
    if w.endswith('ies') and derive(w[:-3]+'y'):return derive(w[:-3]+'y')+' z'
    if w.endswith("s'"):return derive(w[:-1])
    if w.endswith('es') and derive(w[:-2]):return tail(w[:-2],'z','s','ɪ z')
    if w.endswith('s') and len(w)>3:return tail(w[:-1],'z','s','ɪ z')
    if w.endswith('ed') and len(w)>4:
        for stem in (w[:-2],w[:-1]):
            b=derive(stem)
            if b:
                last=b.split()[-1]
                return b+(' ɪ d' if last in 'td' else ' t' if last in 'pkfθsʃʧ' else ' d')
    return None
text=Path(txt).read_text(encoding='utf-8')
def words(n):
    ones='zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen'.split()
    tens='_ _ twenty thirty forty fifty sixty seventy eighty ninety'.split()
    if n<20:return ones[n]
    if n<100:return tens[n//10]+('' if n%10==0 else ' '+ones[n%10])
    if n<1000:return ones[n//100]+' hundred'+('' if n%100==0 else ' '+words(n%100))
    return words(n//1000)+' thousand'+('' if n%1000==0 else ' '+words(n%1000))
text=text.replace('641','six forty one')
text=re.sub(r'\d[\d,]*',lambda m:words(int(m.group().replace(',',''))),text)
added=[]
for w in set(re.findall(r"[a-z][a-z']*",text.lower())):
    if w not in lexicon:
        p=derive(w)
        if p:lexicon[w]=p;added.append(w)
merged=Path(out).with_suffix('.lexicon.txt')
merged.write_text(''.join(k+' '+v+'\n' for k,v in lexicon.items()),encoding='utf-8')
lex=str(merged)
cfg=sherpa_onnx.OfflineTtsConfig(model=sherpa_onnx.OfflineTtsModelConfig(kokoro=sherpa_onnx.OfflineTtsKokoroModelConfig(
    model=str(d/'model.onnx'),voices=str(d/'voices.bin'),tokens=str(d/'tokens.txt'),lexicon=lex,
    data_dir=str(d/'espeak-ng-data'),lang='en-gb' if british else 'en-us'),num_threads=4),max_num_sentences=1)
tts=sherpa_onnx.OfflineTts(cfg)
text=re.sub(r'\[\[[^\]]*\]\]','',text).strip()
a=tts.generate(text,sid=sid,speed=speed)
x=np.asarray(a.samples,dtype=np.float32)
if len(x)==0:sys.exit('kokoro produced no audio')
if a.sample_rate!=rate:
    n=int(len(x)*rate/a.sample_rate)
    x=np.interp(np.linspace(0,len(x)-1,n),np.arange(len(x)),x).astype(np.float32)
merged.unlink(missing_ok=True)
y=(np.clip(x,-1,1)*32767).astype('<i2')
w=wave.open(out,'wb');w.setnchannels(1);w.setsampwidth(2);w.setframerate(rate);w.writeframes(y.tobytes());w.close()
