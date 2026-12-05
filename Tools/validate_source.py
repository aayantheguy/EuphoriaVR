"""Offline structural checks, not a C# compiler or Unity test runner."""
from pathlib import Path
import json, re, struct, math
root=Path(__file__).resolve().parents[1]
assets=root/'Assets'; scripts=list(assets.rglob('*.cs')); guids=[]
for p in assets.rglob('*'):
 if p.is_file() and p.suffix!='.meta': assert Path(str(p)+'.meta').is_file(), f'missing meta: {p}'
 if p.is_file() and p.suffix=='.meta':
  match=re.search(r'^guid: ([0-9a-f]{32})$',p.read_text(),re.M);assert match,p;guids.append(match[1])
assert len(guids)==len(set(guids)), 'duplicate GUID'
# Only lexical balance; strings/comments stripped, interpolation bodies not parsed.
pattern=r'//[^\n]*|/\*[\s\S]*?\*/|@?"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\''
for p in scripts:
 s=re.sub(pattern,'',p.read_text()); stack=[]; pairs={')':'(',']':'[','}':'{'}
 for ch in s:
  if ch in '([{':stack.append(ch)
  elif ch in pairs:assert stack and stack.pop()==pairs[ch],f'unbalanced {p.name}'
 assert not stack,p
m=json.loads((root/'Packages/manifest.json').read_text())['dependencies']
for name in ('androidjni','animation','physics','xr','imgui','audio','ui','uielements','jsonserialize'): assert m['com.unity.modules.'+name]=='1.0.0'
path=assets/'EuphoriaVR/Resources/EuphoriaHuman.bytes';raw=path.read_bytes();magic,count,bones,subs=struct.unpack_from('<4sIII',raw);assert magic==b'EH08' and 0<count<65000 and bones==15 and subs==6
pos=16; verts=struct.unpack_from('<'+'f'*count*3,raw,pos);pos+=count*12;norm=struct.unpack_from('<'+'f'*count*3,raw,pos);pos+=count*12
assert all(math.isfinite(x) for x in verts+norm);ids=struct.unpack_from('<'+'i'*count*4,raw,pos);pos+=count*16;assert min(ids)>=0 and max(ids)<bones
weights=struct.unpack_from('<'+'f'*count*4,raw,pos);pos+=count*16
for i in range(0,len(weights),4): assert abs(sum(weights[i:i+4])-1)<1e-5 and min(weights[i:i+4])>=0
tris=0;edges={}
for i in range(subs):
 k,=struct.unpack_from('<I',raw,pos);pos+=4;assert k%3==0;idx=struct.unpack_from('<'+'i'*k,raw,pos);pos+=k*4;assert min(idx)>=0 and max(idx)<count;tris+=k//3
 for j in range(0,k,3):
  a,b,c=idx[j:j+3];assert len({a,b,c})==3
  for x,y in ((a,b),(b,c),(c,a)):
   e=(min(x,y),max(x,y));edges[e]=edges.get(e,0)+1
assert pos==len(raw) and all(v==2 for v in edges.values())
player=(assets/'EuphoriaVR/Scripts/EuphoriaQuestPlayer.cs').read_text();assert 'AddComponent<EuphoriaPhysicalHand>()' in player and 'AddComponent<EuphoriaPunch>()' not in player
build=(assets/'Editor/EuphoriaQuestBuild.cs').read_text(); version=re.search(r'bundleVersion="(\d+)\.(\d+)\.(\d+)";PlayerSettings.Android.bundleVersionCode=(\d+);',build);assert version, 'missing version declaration'; major,minor,patch,code=map(int,version.groups());assert code==major*10000+minor*10+patch, 'version code mismatch'
assert 'Vector3.down,rayBuffer,2.1f' in (assets/'EuphoriaVR/Scripts/EuphoriaBalance.cs').read_text()
assert 'dir.normalized,rayBuffer,nearest' in (assets/'EuphoriaVR/Scripts/EuphoriaBalance.cs').read_text()
gym=json.loads((root/'MAP_GEOMETRY.json').read_text()); assert gym['map']=='Training Gym' and len(gym['objects'])==103
assert sum(o['name']=='Foundation' for o in gym['objects'])==1
assert all(all(math.isfinite(v) for v in o['position']+o['size']) and min(o['size'])>0 for o in gym['objects'])
assert (assets/'EuphoriaVR/Resources/EuphoriaSurface.shader').is_file()
tool=gym['spawnTool']; table=next(o for o in gym['objects'] if o['name']=='Spawn tool table top')
assert abs(table['position'][1]+table['size'][1]/2-tool['tableTopY'])<1e-6
assert all(abs(tool['position'][i]-table['position'][i])<table['size'][i]/2 for i in (0,2))
assert -7<tool['position'][0]<7 and -4<tool['position'][2]<10
assert .16<tool['position'][1]-tool['tableTopY']<.19
assert 'CanSpawnAt' in (assets/'EuphoriaVR/Scripts/EuphoriaLab.cs').read_text()
print(f'PASS: {len(scripts)} C# scripts lexical balance; {len(guids)} unique Unity GUIDs; required module declarations; {count:,} mesh vertices, {tris:,} triangles, valid indices, normalized skin weights, watertight edge incidence; physical-hand player wiring and build version. No Unity compilation performed.')

rig=(assets/'EuphoriaVR/Scripts/EuphoriaRig.cs').read_text();balance=(assets/'EuphoriaVR/Scripts/EuphoriaBalance.cs').read_text();lab=(assets/'EuphoriaVR/Scripts/EuphoriaLab.cs').read_text();spawn=(assets/'EuphoriaVR/Scripts/EuphoriaSpawnTool.cs').read_text()
assert 'SpawnOriginY' in rig and 'SpawnOriginY(ground.point.y)' in lab and 'SpawnOriginY(hit.point.y)' in spawn
assert 'downTime>.25f||recoveryStart>=0' in balance and 'recoveryStableTime>.22f' in balance
assert 'otherSupports' in balance and 'AnkleAboveGround' in balance
