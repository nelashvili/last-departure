"""Pair the two unretouched studio passes by exact sample number."""
from pathlib import Path
import subprocess,tempfile

root=Path(__file__).resolve().parents[2]
folder=root/'Art/Hair'
names=['talla','sava','mira','ref4','ryn']
frames=150

def encode(*args):
    subprocess.run(['ffmpeg','-loglevel','error','-y',*map(str,args)],check=True)

with tempfile.TemporaryDirectory() as tmp:
    scratch=Path(tmp)
    subprocess.run(['swift',root/'Art/Actors/TakeTitles.swift',scratch],check=True)
    for name in names:
        sources=[]
        for version in ['Before','After']:
            base=folder/version/'Frames'
            assert all((base/f'{name}_{n:04}.jpg').is_file() for n in range(frames))
            assert 'PORTRAITS COMPLETE 5' in (base/'Takes.log').read_text()
            sources.extend(['-framerate',30,'-i',base/(name+'_%04d.jpg')])
        encode(*sources,'-framerate',30,'-loop','1','-i',scratch/(name+'.png'),'-frames:v',frames,
               '-filter_complex','[0:v][1:v]hstack=inputs=2:shortest=1,scale=out_color_matrix=bt709,format=yuv420p,drawbox=x=719:y=0:w=2:h=800:color=0x10181c:t=fill[pair];[2:v]scale=out_color_matrix=bt709,format=yuv420p[bar];[bar][pair]vstack=inputs=2:shortest=1',
               '-colorspace','bt709','-c:v','libx264','-preset','veryfast','-crf',14,scratch/(name+'.mp4'))
    (scratch/'takes.txt').write_text(''.join("file '"+k+".mp4'\n" for k in names))
    encode('-f','concat','-safe',0,'-i',scratch/'takes.txt','-c:v','copy','-movflags','+faststart',folder/'Comparison.mp4')
    for name,n in [('talla',59),('sava',5)]:
        encode('-i',scratch/(name+'.mp4'),'-vf',f'select=eq(n\\,{n})','-frames:v',1,folder/(name+'.png'))
    encode('-i',folder/'talla.png','-i',folder/'sava.png','-filter_complex',
           '[0:v]crop=1440:810:0:0[a];[1:v]crop=1440:704:0:0[b];[a][b]vstack=inputs=2','-frames:v',1,folder/'Detail.png')

    # One complete reversal, played at half speed. The camera is stationary.
    encode('-i',scratch/'talla.mp4','-filter_complex',
           'trim=start_frame=107:end_frame=150,setpts=2*(PTS-STARTPTS),fps=15,scale=850:-2:flags=lanczos,split[a][b];[a]palettegen=stats_mode=full[p];[b][p]paletteuse=dither=bayer:bayer_scale=3',
           '-loop',0,folder/'Turn.gif')
