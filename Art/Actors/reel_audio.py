"""Join the lossless voice takes on exact 30 fps boundaries before AAC encoding."""
from pathlib import Path
import wave,sys
root=Path(__file__).resolve().parents[2]/'Veyra/Assets/Resources/Voice'
with wave.open(sys.argv[1],'wb') as output:
    output.setparams((1,2,24000,0,'NONE','not compressed'))
    for line,frames in [('ivo_open',212),('talla_open',237),('sava_open',64),('officer_open',65),
                        ('ryn_first',125),('courier_plea',62)]:
        with wave.open(str(root/(line+'.wav')),'rb') as clip:
            assert clip.getparams()[:3]==(1,2,24000)
            count=frames*800
            assert clip.getnframes()>=count
            output.writeframes(clip.readframes(count))
