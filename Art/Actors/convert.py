"""Pack Ara GLBs for the Unity editor. Preserve original texture bytes and sparse expression data."""
from pathlib import Path
import numpy as np
import groom,sculpt,workwear,ensemble,head,gaze,hairline,longhair
import struct,json,hashlib
source=Path(__file__).resolve().parents[2]
pack=source/'.engine/humans/packed'
maps=source/'Veyra/Assets/Vista/Cast/Surfaces'
maps.mkdir(parents=True,exist_ok=True)
pack.mkdir(exist_ok=True)
def convert(path):
    file=path.read_bytes()
    length=struct.unpack_from('<I',file,12)[0]
    d=json.loads(file[20:20+length]); data=memoryview(file)[28+length:]
    def view(k):
        v=d['bufferViews'][k];p=v.get('byteOffset',0)
        assert 'byteStride' not in v
        return data[p:p+v['byteLength']]
    def read(k):
        a=d['accessors'][k]
        assert not a.get('byteOffset')
        return np.frombuffer(view(a['bufferView']),{5126:'<f4',5125:'<u4',5123:'<u2',5121:'u1'}[a['componentType']]).reshape(a['count'],-1)
    def texture(mat):
        if 'baseColorTexture' not in mat:return ''
        img=d['images'][d['textures'][mat['baseColorTexture']['index']]['source']]
        blob=view(img['bufferView'])
        name=hashlib.sha256(blob).hexdigest()[:24]+('.jpg' if img['mimeType']=='image/jpeg' else '.png')
        if not (maps/name).exists():(maps/name).write_bytes(blob)
        return name
    target=pack/(path.stem+'.rig')
    out=target.with_suffix('.tmp').open('wb')
    def number(x):out.write(struct.pack('<i',x))
    def text(x):
        b=x.encode();number(len(b));out.write(b)
    def floats(x):out.write(np.asarray(x,dtype='<f4').tobytes())
    skin=d['skins'][0];joints=skin['joints']
    bind=np.linalg.inv(read(skin['inverseBindMatrices']).reshape(-1,4,4).transpose(0,2,1))
    parent={c:i for i,n in enumerate(d['nodes']) for c in n.get('children',[])}
    number(len(joints))
    for joint,b in zip(joints,bind):
        text(d['nodes'][joint]['name'])
        number(joints.index(parent[joint]) if parent[joint] in joints else -1)
        floats(b[:3,3]*[-1,1,1])
    mesh=d['meshes'][0];prim=mesh['primitives'][0];attr=prim['attributes']
    attrs=[read(attr[k]) for k in ('POSITION','NORMAL','TEXCOORD_0','JOINTS_0','WEIGHTS_0')]
    strips=None
    look=ensemble.look_for(path.stem)
    details=[]
    skeleton={d['nodes'][k]['name']:i for i,k in enumerate(joints)}
    eye=bind[skeleton['LeftEye'],:3,3].copy()
    eye[0]=0
    ensemble.fit(look,bind,skeleton,eye)
    assert d['materials'][prim['material']]['name']=='Skin'
    triangles=read(prim['indices']).reshape(-1,3)
    if not look['minor']:attrs=sculpt.sculpt(path.stem,attrs,triangles,eye,look)
    attrs,triangles,extend,added=head.refine(attrs,triangles,eye,look)
    # Fit the sleeve roots before writing the shared vertex array. The source
    # shirt continues under the vest, but the open edges must stay inside it.
    attrs[0]=attrs[0].copy()
    for part in mesh['primitives']:
        material=d['materials'][part['material']]['name']
        if ensemble.is_shirt(material) and d['accessors'][part['indices']]['count']:
            ensemble.tuck(attrs[0],read(part['indices']).ravel(),eye,look)
    eyes=next(p for p in mesh['primitives'] if d['materials'][p['material']]['name']=='Eyes')
    half=abs(bind[skeleton['LeftEye'],0,3])
    attrs=gaze.corneas(attrs,np.unique(read(eyes['indices'])),eye,half,look)
    attrs,cilia,follow=gaze.lashes(attrs,triangles,eye,half,look)
    details.append(('Lashes','',cilia))
    rootCount=0
    start=len(attrs[0])
    attrs,coat,panel=workwear.vest(path.stem,attrs,eye,skeleton,look)
    details.append(('Workwear',look['outfit']+'.png',coat))
    if path.stem=='talla':
        attrs,hair=workwear.temple_hair(attrs,eye,skeleton)
        details.append(('Wisps','',hair))
    for part in mesh['primitives']:
        if d['materials'][part['material']]['name']=='Hair' and d['accessors'][part['indices']]['count']:
            mask=hairline.coverage(maps/texture(d['materials'][part['material']]['pbrMetallicRoughness']))
            longhair.mend(attrs,read(part['indices']).reshape(-1,3),eye,look)
            attrs,hair=ensemble.locks(attrs,read(part['indices']).reshape(-1,3),eye,look,mask)
            details.append(('Locks','',hair))
            attrs,tresses=longhair.groom(attrs,read(part['indices']).reshape(-1,3),eye,look)
            if tresses is not None:details.append(('Tresses','',tresses))
            attrs,roots=hairline.growth(attrs,triangles,read(part['indices']).reshape(-1,3),eye,look,skeleton,mask)
            if roots is not None:
                details.append(('Roots','',roots))
                rootCount=len(roots)
            groups=[read(part['indices']),hair]
            if tresses is not None:groups.append(tresses)
            longhair.collar(attrs,groups,eye,look)
    if path.stem=='ivo' or look['base']=='ref1':
        attrs,strips,shadow,attach=groom.build(path.stem,attrs,triangles,eye)
    (pack/(path.stem+'.look.json')).write_text(json.dumps(look))
    vertices,normals,uv,bones,weights=attrs
    number(len(vertices))
    floats(vertices*[-1,1,1]);floats(normals*[-1,1,1])
    floats(uv*[1,-1]+[0,1])
    out.write(bones.astype('<u2').tobytes())
    floats(weights)
    parts=[]
    for p in mesh['primitives']:
        assert p['attributes']==attr
        if not d["accessors"][p["indices"]]["count"]:continue
        m=d['materials'][p['material']]
        if m['name'] in ('Skin details','Eyelashes'):continue
        if m['name']=='Eyebrows' and not look['minor']:continue
        idx=read(p['indices']).reshape(-1,3)[:,[0,2,1]]
        if p is prim:idx=triangles[:,[0,2,1]]
        part=ensemble.trim(m['name'],idx,attrs,eye,skeleton,look)
        if part:parts.append((part[0],m,part[1]))
    number(len(parts)+len(details)+int(strips is not None))
    for name,m,idx in parts:
        mat=m['pbrMetallicRoughness'];text(name);text(texture(mat))
        floats(mat.get('baseColorFactor',[1]*4))
        floats([mat.get('metallicFactor',0),mat.get('roughnessFactor',1),m.get('alphaCutoff',.22) if 'alphaMode' in m else 0])
        number(idx.size);out.write(idx.astype('<i4').tobytes())
    for name,src,idx in details:
        text(name);text(src);floats([1,1,1,1,0,.7,0])
        number(idx.size);out.write(idx[:,[0,2,1]].astype('<i4').tobytes())
        if name=='Workwear':
            number(start);number(len(panel));floats(panel)
    if strips is not None:
        text("Whiskers");text("");floats([1,1,1,1,0,.85,0])
        number(strips.size);out.write(strips[:,[0,2,1]].astype('<i4').tobytes())
        floats(shadow)
    expressions=[]
    for key,shape in zip(mesh['extras']['targetNames'],prim['targets']):
        a=d['accessors'][shape['POSITION']]
        if a.get('sparse'):
            v=a['sparse'];ids=np.frombuffer(view(v['indices']['bufferView']),{5125:'<u4',5123:'<u2'}[v['indices']['componentType']])
            delta=np.frombuffer(view(v['values']['bufferView']),'<f4').reshape(-1,3)
        else:
            delta=read(shape['POSITION']);ids=np.flatnonzero(np.any(delta!=0,axis=1));delta=delta[ids]
        ids,delta=extend(ids,delta)
        ids,delta=follow(ids,delta,key)
        if strips is not None:ids,delta=attach(ids,delta)
        if len(ids):expressions.append((key,ids,delta))
    number(len(expressions))
    for key,ids,delta in expressions:
        text(key);number(len(ids));out.write(ids.astype('<i4').tobytes());floats(delta*[-1,1,1])
    out.close()
    assert np.isfinite(vertices).all() and len(expressions)>=12
    assert np.allclose(weights.sum(axis=1),1,atol=.002)
    target.with_suffix('.tmp').replace(target)
    print(path.name,len(vertices),len(expressions),flush=True)
    return dict(lashTriangles=len(cilia),rootTriangles=rootCount,headAdded=added,vertices=len(vertices),shapes=len(expressions),materials=len(parts)+len(details)+int(strips is not None))
if __name__=='__main__':
    import sys
    for file in sorted((source/'.engine/humans/models').glob('*.glb')):
        if not sys.argv[1:] or file.stem in sys.argv[1:]:convert(file)
