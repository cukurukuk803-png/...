"""From project root: python Tools/bake.py <extracted ZIP root>. No external packages."""
from pathlib import Path
from struct import pack, unpack_from
import json, math, sys, wave, random, copy, shutil

src = Path(sys.argv[1])/'public'
out = Path('Raw/Models')
out.mkdir(parents=True, exist_ok=True)
for path in (src/'textures').iterdir():
    shutil.copy(path, 'Raw/Textures')
for name in ('mark.svg','cover.png','logo.svg'):
    shutil.copy(src/name, 'Raw')

def write(name, doc, data):
    header = json.dumps(doc, separators=(',',':')).encode()
    header += b' '*(-len(header)%4)
    data += bytes(-len(data)%4)
    (out/(name+'.glb')).write_bytes(pack('<4sIII4s',b'glTF',2,28+len(header)+len(data),len(header),b'JSON')+header+pack('<I4s',len(data),b'BIN\0')+data)

# Compact each static draw group to just the referenced accessors and storage.
def split(name, roots):
    d=dict(asset=g['asset'],scenes=[dict(nodes=[])],scene=0,nodes=[],meshes=[],materials=[],accessors=[],bufferViews=[])
    b=bytearray()
    mapping={}
    def take(key,index):
        if (key,index) in mapping:
            return mapping[key,index]
        val=copy.deepcopy(g[key][index])
        j=len(d[key])
        d[key].append(val)
        mapping[key,index]=j
        if key=='nodes':
            if 'children' in val: val['children']=[take('nodes',i) for i in val['children']]
            if 'mesh' in val: val['mesh']=take('meshes',val['mesh'])
        if key=='meshes':
            for p in val['primitives']:
                p['material']=take('materials',p['material'])
                p['indices']=take('accessors',p['indices'])
                p['attributes']={k:take('accessors',i) for k,i in p['attributes'].items()}
        if key=='accessors':
            val['bufferView']=take('bufferViews',val['bufferView'])
        if key=='bufferViews':
            start=val.get('byteOffset',0)
            b.extend(bytes(-len(b)%4))
            val['byteOffset']=len(b)
            b.extend(data[start:start+val['byteLength']])
        if key=='materials' and val['name']=='Glass':
            val['alphaMode']='BLEND'
            val['pbrMetallicRoughness']=dict(baseColorFactor=[.01,.02,.035,.44],roughnessFactor=.06,metallicFactor=.39)
        return j
    d['scenes'][0]['nodes']=[take('nodes',i) for i in roots]
    d['buffers']=[dict(byteLength=len(b))]
    write(name,d,b)

for path in sorted((src/'models').glob('*.glb')):
    raw=path.read_bytes()
    n=unpack_from('<I',raw,12)[0]
    g=json.loads(raw[20:20+n])
    data=raw[28+n:]
    roots=g['scenes'][0]['nodes']
    if path.stem=='hero_car':
        split('Vanta',[i for i in roots if 'children' not in g['nodes'][i]])
        for node in g['nodes']:
            if 'children' in node:
                split(node['name'],[i for i in node['children'] if 'mesh' in g['nodes'][i]])
    else:
        for i in roots:
            node=g['nodes'][i]
            split(node['name'],node['children'])

# PBR material swatches. Flax imports each named slot and its referenced maps.
mats=[]
textures=[]
def swatch(name,color,rough=.8,metal=0,tex=None,emission=None):
    rgb=[(int(color[i:i+2],16)/255)**2.2 for i in (0,2,4)]
    pbr=dict(baseColorFactor=rgb+[1],metallicFactor=metal,roughnessFactor=rough)
    m=dict(name=name,pbrMetallicRoughness=pbr,doubleSided=True)
    if emission: m['emissiveFactor']=emission
    if tex:
        if tex not in textures: textures.append(tex)
        idx=textures.index(tex)*2
        pbr['baseColorTexture']=dict(index=idx)
        m['normalTexture']=dict(index=idx+1)
    mats.append(m)
for i,c in enumerate(['ea0718','11131a','e9e8e3','044ded','737981']): swatch('Paint'+str(i),c,.218,.41)
for i,c in enumerate(['44454a','151518','d5d6d6','ae7947']): swatch('Finish'+str(i),c,.29,.76)
swatch('Road','ffffff',.77,0,'asphalt_02')
swatch('RainRoad','999ca2',.19,0,'asphalt_02')
swatch('Grass','eaedbe',.9,0,'aerial_grass_rock')
swatch('Rock','ded1c8',.92,0,'rock_face')
swatch('Dirt','b2815a',.93,0,'rock_face')
swatch('Gravel','a79a85',.86,0,'asphalt_02')
swatch('Mud','71543a',.4,0,'rock_face')
swatch('Sand','e6be89',.98,0,'asphalt_02')
swatch('Ocean','176581',.14,.36)
swatch('Stripe','edead8',.52)
swatch('Pine','2b492f')
swatch('Bark','553d2b')
swatch('Leaf','577838')
swatch('Brake','ed1516',.2,.1,emission=[1,.01,0])
swatch('Head','e1efff',.2,.1,emission=[.8,.9,1])
swatch('Structure','777980')
swatch('Mark','1c1e20')
images=[dict(uri='../Textures/'+t+'-'+suffix+'.jpg') for t in textures for suffix in ('diff','nor_gl')]
buf=bytearray()
views=[]
acc=[]
prims=[]
def field(v,typ,count,component):
    buf.extend(bytes(-len(buf)%4))
    views.append(dict(buffer=0,byteOffset=len(buf),byteLength=len(v)))
    buf.extend(v)
    acc.append(dict(bufferView=len(views)-1,componentType=component,count=count,type=typ))
    return len(acc)-1
idx=field(pack('<3H',0,1,2),'SCALAR',3,5123)
uv=field(pack('<6f',0,0,1,0,0,1),'VEC2',3,5126)
for i in range(len(mats)):
    pos=field(pack('<9f',i,0,0,i+.9,0,0,i,1,0),'VEC3',3,5126)
    acc[pos].update(min=[i,0,0],max=[i+.9,1,0])
    prims.append(dict(attributes=dict(POSITION=pos,TEXCOORD_0=uv),indices=idx,material=i))
write('Finishes',dict(asset=dict(version='2.0'),scene=0,scenes=[dict(nodes=[0])],nodes=[dict(mesh=0)],
    meshes=[dict(primitives=prims)],materials=mats,images=images,textures=[dict(source=i) for i in range(len(images))],
    accessors=acc,bufferViews=views,buffers=[dict(byteLength=len(buf))]),buf)

rng=random.Random(5)
for sound in ('V8','Skid','Rain','Horn'):
    samples=[]
    noise=0
    for i in range(44100):
        t=i*math.tau/44100
        white=rng.uniform(-1,1)
        noise=.78*noise+.22*white
        if sound=='V8':
            s=sum(a*math.sin(t*k+.35*math.sin(40*t)) for k,a in [(40,.16),(80,.19),(160,.29),(320,.13),(480,.07),(640,.03)])
        elif sound=='Skid': s=noise*.6+.17*math.sin(945*t+4*math.sin(t*29))
        elif sound=='Horn': s=.34*math.sin(400*t)+.33*math.sin(505*t)
        else: s=.45*white+.44*noise
        samples.append(int(s*32000))
    with wave.open('Raw/Audio/'+sound+'.wav','wb') as f:
        f.setparams((1,2,44100,44100,'NONE',''))
        f.writeframes(pack('<44100h',*samples))
