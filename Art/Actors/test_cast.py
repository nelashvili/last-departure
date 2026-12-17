"""Run with .engine/music/bin/python Art/Actors/test_cast.py from the project root."""
import base64, collections, json, tempfile, unittest
from unittest.mock import patch
from pathlib import Path
import cast

class CastTests(unittest.TestCase):
    def test_seeded_batch(self):
        batch=[cast.sample(i,936,'port') for i in range(500)]
        self.assertEqual(len(set(k for k,v in batch)),500)
        self.assertEqual(batch[211],cast.sample(211,936,'port'))
        self.assertNotEqual(batch[211],cast.sample(211,937,'port'))
        freq=collections.Counter(v['look']['base'] for k,v in batch)
        self.assertEqual(len(freq),6)
        self.assertLessEqual(max(freq.values())-min(freq.values()),1)
        self.assertEqual(len({v['look']['seed'] for k,v in batch}),500)
        for key,v in batch:
            self.assertEqual(key,v['profile']['params']['name'])
            self.assertFalse((cast.profiles/(key+'.json')).exists())
    def test_protect_existing_profiles(self):
        with tempfile.TemporaryDirectory() as temp, patch.object(cast,'variants',Path(temp)):
            argv=['cast','generate','--count','2','--prefix','port','--seed','2']
            with patch('sys.argv',argv):cast.main()
            old=(Path(temp)/'port_001.json').read_bytes()
            with patch('sys.argv',argv):cast.main()
            with patch('sys.argv',argv[:-1]+['3']),self.assertRaises(SystemExit),patch('sys.stderr'):
                cast.main()
            self.assertEqual(old,(Path(temp)/'port_001.json').read_bytes())
    def test_audio_curves(self):
        assets=cast.root/'Veyra/Assets/Resources'
        lines=dict(line.split() for line in (assets/'MouthMotion.txt').read_text().splitlines())
        self.assertEqual(set(lines),{p.stem for p in (assets/'Voice').glob('*.wav')})
        for key,v in lines.items():
            data=base64.b64decode(v,validate=True)
            self.assertEqual(len(data)%4,0,key)
            self.assertGreater(max(data[::4]),0,key)
            if key in ['sava_open','officer_open','ivo_open','talla_open','ryn_first','courier_plea']:
                for offset in range(4):self.assertGreater(max(data[offset::4]),96,(key,offset))
    def test_aligned_tracks(self):
        assets=cast.root/'Veyra/Assets/Resources'
        tracks=dict(s.split() for s in (assets/'Articulation.txt').read_text().splitlines())
        phonemes=json.loads((cast.here/'phones.json').read_text())
        self.assertEqual(set(tracks),{p.stem for p in (assets/'Voice').glob('*.wav')})
        self.assertEqual(set(tracks),set(phonemes))
        for key,payload in tracks.items():
            data=base64.b64decode(payload,validate=True)
            self.assertEqual(len(data)%14,0,key)
            previous=-1
            for word,seq in phonemes[key]['words']:
                for symbol,start,length in seq:
                    self.assertGreaterEqual(start,previous,key)
                    self.assertGreater(length,0,key)
                    previous=start
            self.assertGreater(max(data),50,key)
        # The M and P in "compass" should close Ivo's mouth before release.
        data=base64.b64decode(tracks['ivo_open'])
        frame=data[14*77:14*78]
        self.assertGreater(frame[0],210)
        self.assertLess(frame[9],8)

    def test_baked_assets(self):
        records=json.loads((cast.cache/'generation.json').read_text())
        for key,entry in records.items():
            if 'baked' not in entry: continue
            self.assertEqual(entry['packed'],entry['baked'])
            self.assertEqual(entry['shapes'],34)
            self.assertGreater(entry['headAdded'],500)
            self.assertTrue((cast.actors/(key+'.prefab')).exists())
            self.assertTrue((cast.actors/(key+'.asset')).exists())
    def test_length_drivers(self):
        for key in ['talla','mira','sava','ref4','ryn']:
            prefab=(cast.actors/(key+'.prefab')).read_text()
            count=5 if key=='sava' else 0 if key=='ryn' else 1
            self.assertEqual(prefab.count('m_Name: HairGuide0\n'),1)
            self.assertEqual(prefab.count('m_Name: Length_'),max(0,6*count-1-int(key=="ref4")))
            for c in range(count):
                for i in range(0 if c else 1,6):
                    name="BraidEnd" if key=="ref4" and i==5 else f"Length_{c}_{i}"
                    self.assertIn(f'm_Name: {name}\n',prefab)
    def test_eye_and_hair_binding(self):
        import struct
        import numpy as np
        records=json.loads((cast.cache/'generation.json').read_text())
        for key,entry in records.items():
            if 'baked' not in entry: continue
            with self.subTest(actor=key), (cast.cache/'packed'/(key+'.rig')).open('rb') as f:
                def number():return struct.unpack('<i',f.read(4))[0]
                def name():return f.read(number()).decode()
                for _ in range(number()):
                    name();f.seek(16,1)
                n=number()
                xyz=np.fromfile(f,dtype='<f4',count=n*3).reshape(-1,3)
                f.seek(n*12,1)
                uv=np.fromfile(f,dtype='<f4',count=n*2).reshape(-1,2)
                f.seek(n*24,1)
                groups={}
                for _ in range(number()):
                    group=name();name();f.seek(28,1)
                    count=number()
                    if group in ('Eyes','Lashes','Eyelashes','Roots','Hair','Tresses'):
                        groups[group]=np.unique(np.fromfile(f,dtype='<i4',count=count))
                    else:f.seek(count*4,1)
                    if group=='Workwear':number();f.seek(4*number(),1)
                    if group=='Whiskers':f.seek(n*4,1)
                style=json.loads((cast.cache/'packed'/(key+'.look.json')).read_text())['hair']
                layered=style in ('ponytail01','toigo_inverted_bob')
                braid=style=='braid01'
                self.assertEqual('Tresses' in groups,layered or braid)
                if braid:
                    # Fine tapered nape strands soften the hem above the braid.
                    ids=groups['Tresses']
                    self.assertEqual(len(ids),120*8*2)
                    strands=uv[ids].reshape(120,8,2,2)
                    self.assertTrue(np.isfinite(strands).all())
                    self.assertTrue(np.all(np.diff(strands[:,:,0,1])<0))
                    self.assertTrue(np.allclose(strands[:,:,0,1],strands[:,:,1,1]))
                    self.assertTrue(np.allclose(strands[:,0,0,1],1) and np.allclose(strands[:,-1,0,1],0))
                    self.assertTrue(np.all(strands[:,:,1,0]-strands[:,:,0,0]>.99))
                    self.assertTrue(np.array_equal(np.floor(strands[:,0,0,0]),np.arange(120)))
                    pts=xyz[ids].reshape(120,8,2,3)
                    self.assertTrue(np.isfinite(pts).all())
                    width=np.linalg.norm(pts[:,:,1]-pts[:,:,0],axis=-1)*1000
                    self.assertTrue(np.all(width[:,-1]<width[:,2]))
                    # Pointed tips; the collar push shears the two edges a little.
                    self.assertLess(width[:,-1].max(),.15)
                    self.assertLess(width.max(),4)
                    self.assertTrue(np.all(width[:,-1]<.15*width.max(1)))
                    mid=pts.mean(2)
                    self.assertTrue(np.all(mid[:,-1,1]<mid[:,0,1]))
                    length=np.linalg.norm(np.diff(mid,axis=1),axis=-1).sum(1)*1000
                    self.assertTrue(np.all((length>8)&(length<40)))
                if layered:
                    strands=uv[groups['Tresses']].reshape(-1,29,2,2)
                    self.assertGreaterEqual(len(strands),256)
                    self.assertTrue(np.isfinite(strands).all())
                    self.assertTrue(np.all(np.diff(strands[:,:,0,1])<0))
                    self.assertTrue(np.all(strands[:,:,1,0]-strands[:,:,0,0]>.99))
                self.assertNotIn('Eyelashes',groups)
                self.assertEqual('Roots' in groups, 'Hair' in groups)
                self.assertGreater(len(groups['Lashes']),1000)
                radius=np.linalg.norm(uv[groups['Eyes']],axis=1)
                self.assertGreater((radius<2.1).sum(),6)
                self.assertGreater((radius>5.65).sum(),40)
                moved=[]
                for _ in range(number()):
                    shape=name();count=number()
                    ids=np.fromfile(f,dtype='<i4',count=count)
                    if shape.startswith('eyeBlink'):
                        moved.append(np.intersect1d(groups['Lashes'],ids).size)
                    f.seek(count*12,1)
                self.assertEqual(len(moved),2)
                self.assertGreater(min(moved),500)

if __name__=='__main__':unittest.main()
