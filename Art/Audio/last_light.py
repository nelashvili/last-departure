"""Last Light, original eight-bar seamless stereo cue. Run with Python and numpy."""
from pathlib import Path
import numpy as np
import wave
rate = 32000
length = 32 * rate
mix = np.zeros((length, 2))
def note(start, key, seconds, gain, pan=0, bell=False):
    t = np.arange(round(seconds*rate)) / rate
    freq = 440 * 2**((key-69)/12)
    phase = 2*np.pi*freq*t
    if bell:
        tone = sum(np.sin(phase*f)*a*np.exp(-t*f*.9)
                   for f,a in [(1,1),(2.002,.31),(3.01,.13),(4.86,.068)])
        tone *= (1-np.exp(-t*95))*np.minimum(1,(seconds-t)*4)
    else:
        tone = 0
        for offset in (-.004, 0, .004):
            ph = phase*(1+offset)+.19*np.sin(t*4+key)
            tone += (np.sin(ph)+.26*np.sin(2*ph)+.11*np.sin(3*ph)+.04*np.sin(5*ph))/3
        tone *= np.sin(np.pi*t/seconds)**1.6
    pos = (np.arange(t.size)+round(start*rate))%length
    mix[pos] += gain*tone[:,None]*np.sqrt([1-pan,1+pan])
for bar,chord in enumerate([(38,45,53,64),(34,41,53,57),(29,41,48,60),(36,43,52,62),
                            (38,45,53,60),(34,41,50,65),(31,43,53,58),(33,40,55,62)]):
    for i,key in enumerate(chord):
        note(bar*4-1+i*.13,key,6.6,[.15,.087,.075,.05][i],[0,.3,-.56,.5][i])
for start,key in [(1,69),(2.5,72),(3,76),(5,77),(8.5,72),(10,69),(14,67),
                  (17,69),(18.5,72),(19,76),(21,81),(22.5,77),(24,74),(27,69),(29.5,64)]:
    note(start,key,5,.089,.28,True)
    note(start+.75,key,5,.024,-.54,True)
for i in range(1,8):
    mix += .055*np.roll(mix[:,::-1],int(rate*(.127*i+.043)),axis=0)
out = Path(__file__).resolve().parents[2]/'Veyra/Assets/Resources/LastLight.wav'
with wave.open(str(out),'wb') as audio:
    audio.setparams((2,2,rate,0,'NONE',''))
    audio.writeframes((mix*23500/np.abs(mix).max()).astype('<i2').tobytes())
