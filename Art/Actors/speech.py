"""Bake 50 Hz jaw, rounding, frication and closure from the local voice recordings."""
from pathlib import Path
import wave
import numpy as np
root=Path(__file__).resolve().parents[2]/'Veyra/Assets/Resources'
from articulation import pose
lines=[]
poses=[]
for wav in sorted((root/'Voice').glob('*.wav')):
    with wave.open(str(wav)) as f:
        assert f.getsampwidth()==2 and f.getnchannels()==1
        rate=f.getframerate()
        x=np.frombuffer(f.readframes(f.getnframes()),'<i2').astype(float)/32768
    hop=rate//50
    frames=np.lib.stride_tricks.sliding_window_view(np.pad(x,hop),hop*2)[::hop]
    rms=np.sqrt(np.mean(frames**2,axis=1))
    amplitude=np.clip((rms-.006)/max(.05,np.percentile(rms,98)),0,1)**.72
    spec=np.abs(np.fft.rfft(frames*np.hanning(hop*2)))
    hz=np.fft.rfftfreq(hop*2,1/rate)
    def band(low,high):return spec[:,(hz>=low)&(hz<high)].mean(1)
    # Low second formants tend to accompany rounded vowels. High-frequency
    # frication reduces jaw opening. Neither measurement identifies phonemes.
    dark=band(550,1250)
    bright=band(1550,2700)
    ratio=np.clip(np.log((dark+.04)/(bright+.04))*.73-.7,-1,1)
    # Detect noisy consonants independently of overall volume. Close lips
    # briefly during short valleys before an onset, never through long rests.
    noise=band(3700,7000)
    # Some voices are low-pass filtered. Estimate their upper band from
    # the surviving spectrum. A per-line floor rejects constant radio hiss.
    if np.percentile(noise,98)<.22*np.percentile(band(3100,4100),98):
        noise=band(3100,4100)
    ratio_noise=noise/(dark+bright+.08)
    floor=max(.16,np.percentile(ratio_noise,60))
    hiss=np.clip((ratio_noise-floor)*1.35,0,1)*np.clip(noise*7,0,1)
    amplitude*=1-.77*hiss
    windows=np.lib.stride_tricks.sliding_window_view(np.pad(amplitude,5),11)
    previous=windows[:,:5].max(1)
    upcoming=windows[:,6:].max(1)
    seal=np.clip((upcoming-amplitude)*2.7,0,1)*np.clip(previous*3,0,1)
    seal*=np.clip(1-3*amplitude,0,1)*(1-hiss)
    poses.append(wav.stem+" "+pose(wav.stem,amplitude))
    signals=np.stack([amplitude,.5+.5*ratio,hiss,seal],axis=1)
    signals=np.rint(255*signals).astype('uint8')
    import base64
    lines.append(wav.stem+' '+base64.b64encode(signals.tobytes()).decode())
(root/'MouthMotion.txt').write_text('\n'.join(lines)+'\n')
(root/'Articulation.txt').write_text('\n'.join(poses)+'\n')
print('Baked speech curves',len(lines))
