"""Match the fixed-angle studio takes by frame and add the unchanged dialogue once."""
import subprocess,tempfile,wave,os
from pathlib import Path
root=Path(__file__).resolve().parents[2]
folder=root/'Art'/os.environ.get('TAKE_SET','Performance')
takes=[('sava','sava_open',64),('ivo','ivo_open',212),('talla','talla_open',237),
       ('officer','officer_open',65),('ryn','ryn_first',125)]
if folder.name=='Gaze':
    takes.append(('courier','courier_plea',62))
def encode(*args):
    subprocess.run(['ffmpeg','-loglevel','error','-y',*map(str,args)],check=True)
with tempfile.TemporaryDirectory() as tmp:
    scratch=Path(tmp)
    subprocess.run(['swift',root/'Art/Actors/TakeTitles.swift',scratch],check=True)
    with wave.open(str(scratch/'sound.wav'),'wb') as track:
        track.setparams((1,2,24000,0,'NONE','not compressed'))
        for name,line,count in takes:
            with wave.open(str(root/'Veyra/Assets/Resources/Voice'/(line+'.wav')),'rb') as clip:
                assert clip.getparams()[:3]==(1,2,24000)
                track.writeframes(clip.readframes(count*800))
            sources=[]
            for version in ['Before','After']:
                base=folder/version/'Frames'
                assert len(list(base.glob(name+'_*.jpg')))==count
                sources.extend(['-framerate',30,'-i',base/(name+'_%04d.jpg')])
            # Identical framing and colour conversion for both halves.
            encode(*sources,'-framerate',30,'-loop','1','-i',scratch/(name+'.png'),'-frames:v',count,
                '-filter_complex','[0:v][1:v]hstack=inputs=2:shortest=1,scale=out_color_matrix=bt709,format=yuv420p,drawbox=x=719:y=0:w=2:h=800:color=0x10181c:t=fill[pair];[2:v]scale=out_color_matrix=bt709,format=yuv420p[bar];[bar][pair]vstack=inputs=2:shortest=1',
                '-colorspace','bt709','-c:v','libx264','-preset','veryfast','-crf',15,scratch/(name+'.mp4'))
    (scratch/'takes.txt').write_text(''.join("file '"+k+".mp4'\n" for k,_,_ in takes))
    encode('-f','concat','-safe',0,'-i',scratch/'takes.txt','-i',scratch/'sound.wav','-c:v','copy','-c:a','aac','-b:a','128k','-movflags','+faststart',folder/'Comparison.mp4')
    if folder.name=='Gaze':
        for name,index in [('sava',4),('courier',6),('talla',1),('ryn',6),('ivo',9),('officer',9)]:
            encode('-i',scratch/(name+'.mp4'),'-vf',f'select=eq(n\\,{index})','-frames:v',1,folder/(name+'.png'))
        encode('-i',folder/'sava.png','-i',folder/'courier.png','-filter_complex',
               '[0:v]crop=1440:454:0:0[a];[1:v]crop=1440:454:0:0[b];[a][b]vstack=inputs=2','-frames:v',1,folder/'Detail.png')
    else:
        encode('-i',scratch/'sava.mp4','-vf','select=eq(n\\,23)','-frames:v',1,folder/'Sava.png')
