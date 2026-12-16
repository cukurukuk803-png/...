"""Validate content references, source GLBs, material map links and original checksums."""
import hashlib, json, struct, wave
from pathlib import Path
from zipfile import ZipFile
root=Path(__file__).resolve().parents[1]
project=json.loads((root/'RedlineHorizon.flaxproj').read_text())
content=root/'Content'
def read(p): return json.loads(p.read_text())
assets={read(p)['ID']:p for p in content.rglob('*') if p.suffix in ('.scene','.json','.prefab')}
game=read(content/'GameSettings.json')['Data']
assert game['FirstScene']==project['DefaultScene']
assert read(assets[game['FirstScene']])['Data'][-1]['TypeName']=='Redline.Horizon'
for name,id in game.items():
    if isinstance(id,str) and len(id)==32: assert id in assets,name
for p in [*content.rglob('*.scene'),*content.rglob('*.prefab')]:
    data=read(p)['Data']
    ids={a['ID'] for a in data}
    assert len(ids)==len(data)
    for obj in data:
        if 'ParentID' in obj: assert obj['ParentID'] in ids
assert read(assets[game['Physics']])['Data']['SupportCookingAtRuntime']
imported=content/'Imported'
raw=root/'Raw'
models=list((raw/'Models').glob('*.glb'))
assert len(models)==23
for file in models:
    buf=file.read_bytes()
    magic,version,length,size,kind=struct.unpack_from('<4sIII4s',buf)
    assert magic==b'glTF' and length==len(buf) and version==2 and kind==b'JSON'
    doc=json.loads(buf[20:20+size])
    assert doc['buffers'][0]['byteLength']<=len(buf)-28-size
    for view in doc['bufferViews']:
        assert view.get('byteOffset',0)+view['byteLength']<=doc['buffers'][0]['byteLength']
    for image in doc.get('images',[]): assert (file.parent/image['uri']).exists()
    for mesh in doc['meshes']:
        for p in mesh['primitives']:
            assert doc['accessors'][p['indices']]['count']%3==0
            assert doc['accessors'][p['attributes']['POSITION']]['count']>=3
            assert (imported/file.stem/(doc['materials'][p['material']]['name']+'.flax')).exists()
for f in (raw/'Audio').glob('*.wav'):
    with wave.open(str(f)) as w: assert w.getframerate()==44100 and w.getnchannels()==1
for f in (*models,*raw.rglob('*.png'),*raw.rglob('*.wav')):
    asset=imported/(f.stem+'.flax')
    assert asset.exists() and str(f.relative_to(root)).replace('\\','/').encode() in asset.read_bytes(),f
native=list(imported.rglob('*.flax'))
assert len(native)>=174 and all(b'/tmp/' not in file.read_bytes() for file in native)
print('PASS native content, scene and settings references,',len(native),'binary assets')
archive=root.parent/'Redline-Horizon (1).zip'
if archive.exists():
    assert hashlib.sha256(archive.read_bytes()).hexdigest()=='6aa221072dae07ddaaffcb9f3694fdb32a06f75be248ba665370c4293982a06c'
    with ZipFile(archive) as z:
        assert z.read('Play.html')==(root.parent/'Play.html').read_bytes()
    print('PASS original ZIP and Play.html unchanged')
