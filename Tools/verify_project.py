"""Offline geometry/metadata verifier; does not compile Unity C#."""
from pathlib import Path
import math,json,struct,gzip
P=Path(__file__).resolve().parents[1]
R=P/'Assets/Resources/Parcel'
raw=(R/'world.bytes').read_bytes()
if raw.startswith(b'\x1f\x8b'):raw=gzip.decompress(raw)
at=0
def read(fmt):
 global at
 out=struct.unpack_from('<'+fmt,raw,at);at+=struct.calcsize('<'+fmt)
 return out[0] if len(out)==1 else out
def i():return read('i')
def s():
 global at
 n=i();assert n>=0 and at+n<=len(raw)
 out=raw[at:at+n].decode('utf8');at+=n;return out
def fa():
 global at
 n=i();assert n>=0 and at+n*4<=len(raw)
 out=struct.unpack_from('<'+str(n)+'f',raw,at);at+=n*4
 assert all(math.isfinite(x) for x in out)
 return out
assert i()==0x50444c31
ng=i();verts=[]
for j in range(ng):
 p,n,u,c=(fa() for k in range(4))
 assert len(p)%3==0 and len(n) in (0,len(p)) and len(u) in (0,len(p)//3*2) and len(c) in (0,len(p))
 count=i();assert count%3==0
 idx=read(str(count)+'i') if count else ()
 if count:
  assert min(idx)>=0 and max(idx)<len(p)//3
 else: assert len(p)//3%3==0
 verts.append(len(p)//3)
nm=i();signs=0
for j in range(nm):
 kind,col,em=s(),s(),s();op,shine=read('ff');transparent,label=i(),i()
 assert len(col)==6 and len(em)==6 and 0<=op<=1
 if label:
  assert (R/'Textures'/f'sign_{j}.jpg').exists();signs+=1
def node():
 name=s();m=read('16f');visible,g,mat,count=read('4i')
 assert all(math.isfinite(v) for v in m) and visible in (0,1) and 0<=count<=2000
 assert g==-1 or 0<=g<ng
 if g>=0:assert 0<=mat<nm
 n=1;mesh=int(g>=0)
 for k in range(count):
  a,b=node();n+=a;mesh+=b
 return n,mesh
nn=i();node_count=mesh_count=0
for j in range(nn):
 a,b=node();node_count+=a;mesh_count+=b
nb=i();instances=lod_count=0
for j in range(nb):
 g,lod,mat=read('3i');cx,cz=read('2f');count=i()
 assert 0<=g<ng and (lod==-1 or 0<=lod<ng) and 0<=mat<nm and 0<count<=1023
 instances+=count;lod_count+=lod>=0
 for k in range(count):
  m=read('16f');color=i();assert all(math.isfinite(v) for v in m) and 0<=color<=0xffffff
models=i();mn=[]
for j in range(models):
 name=s();n,m=node();assert m>0;mn.append(name)
assert at==len(raw)
cp=json.loads((R/'checkpoints.json').read_text())['items']
assert len(cp)==115 and cp[0]['cash']==0 and cp[-1]['cash']==1750000
assert all(c['id']==j and len(c['pos'])==2 and len(c['target'])==2 and len(c['doors'])==4 for j,c in enumerate(cp))
graph=json.loads((R/'graph.json').read_text())['nodes']
assert len(graph)==9114 and all(all(0<=j<len(graph) for j in g['edges']) for g in graph)
# The roads are connected from the spawn to both neighboring villages.
def near(x,z):return min(range(len(graph)),key=lambda i:(graph[i]['x']-x)**2+(graph[i]['z']-z)**2)
start=near(-46,42);seen={start};todo=[start]
while todo:
 i0=todo.pop()
 for k in graph[i0]['edges']:
  if k not in seen:seen.add(k);todo.append(k)
assert near(700,42) in seen and near(-1210,42) in seen
meta=json.loads((R/'map.json').read_text())
assert len(meta['obstacles'])==9994 and len(meta['villaBlocks'])==3 and len(meta['villaRamps'])==2
voices=json.loads((R/'voices.json').read_text())['items']
assert len(voices)==52 and all((R/'Voices'/(v['id']+'.mp3')).stat().st_size>1000 for v in voices)
assert all((P/'Assets/EditableModels'/(n+'.fbx')).stat().st_size>12000 for n in mn)
assert (P/'Assets/Scenes/Main.unity').exists()
print(f"Verified binary: {ng} geometry types, {nm} materials, {signs} signs, {nb} batches / {instances} instances, {lod_count} LOD groups, {models} editable models, {len(cp)} checkpoints, {len(voices)} voice recordings, {len(graph)} road nodes.")
print("Offline data validation PASSED. Unity compile/runtime and Android build NOT tested.")
