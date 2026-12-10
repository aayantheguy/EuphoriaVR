"""Offline structural checks, not a C# compiler or Unity test runner."""
from pathlib import Path
import json, re, struct, math, hashlib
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
for name in ('androidjni','animation','physics','xr','imgui','audio','ui','uielements','jsonserialize','particlesystem','imageconversion'): assert m['com.unity.modules.'+name]=='1.0.0'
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
assert 'Physics.SphereCastNonAlloc(shoulder,.035f,ray,rayBuffer,reach' in (assets/'EuphoriaVR/Scripts/EuphoriaBalance.cs').read_text()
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
assert 'downTime>.25f||recoveryStart>=0' in balance and 'recoveryStableTime>.35f' in balance and 'SupportedFeet==2&&tilt<27f' in balance and 'plantedFeet>=1' in balance and 'if(planted==0)lift=0' in balance
assert 'otherSupports' in balance and 'AnkleAboveGround' in balance

# The approved cast is checked against the actual local bake, not a placeholder.
cast_hashes={
 'Rider':'048beb7b7ffb6ca43ccdeaa88b9d1c0738bfbd40dfff0bcd817fcee28a3e9d2a',
 'Clerk':'37228d46395af958f2ddb1844da1adc59b7d1363d046a0707cacccdc092d9838',
 'Stranger':'1dead49aeb0f312365a3fd4651a64707cfdbebc354e13a82352d364b27f60e5e',
 'Deputy':'7211f155d4ec241a59889ac10077d3959b2a56c01235eab565c37cb1a7e48396',
}
for role,digest in cast_hashes.items():
 raw=(assets/'EuphoriaVR/Resources/WesternCast'/f'{role}.bytes').read_bytes()
 assert hashlib.sha256(raw).hexdigest()==digest, f'{role}: approved mesh hash changed'
 magic,n,k=struct.unpack_from('<4sII',raw)
 assert magic==b'WC01' and 10000<n<65536 and k%3==0 and len(raw)==12+48*n+2*k
 assert all(math.isfinite(x[0]) for x in struct.iter_unpack('<f',raw[12:12+24*n]))
 assert max(raw[12+28*n:12+32*n])<15
 for w in struct.iter_unpack('<4f',raw[12+32*n:12+48*n]):
  assert abs(sum(w)-1)<1e-5 and min(w)>=0
 assert all(x[0]<n for x in struct.iter_unpack('<H',raw[12+48*n:]))
 print(f'PASS: {role} exact approved asset, {n:,} vertices, {k//3:,} triangles, 15-bone weights')
assert 'rig.Build(feet,"Stranger")' in (assets/'EuphoriaVR/Scripts/CampaignChapter.cs').read_text()
assert 'false,"Clerk"' in (assets/'EuphoriaVR/Scripts/CampaignWorld.cs').read_text()
assert 'true,false,"Rider"' in (assets/'EuphoriaVR/Scripts/EuphoriaPlayerAvatar.cs').read_text()


# Catch the duplicate MonoBehaviour lifecycle callback regression before Unity import.
# These callbacks have one signature per component in this project.
callback_pattern=re.compile(r'^\s*(?:(?:public|private|protected|internal|static|override|virtual)\s+)*void\s+(Awake|Start|Update|LateUpdate|FixedUpdate|OnEnable|OnDisable|OnDestroy|OnApplicationPause|OnApplicationFocus)\s*\(([^)]*)\)',re.M)
for p in scripts:
 callbacks=callback_pattern.findall(p.read_text())
 assert len(callbacks)==len(set(callbacks)), f'duplicate lifecycle callback: {p}'
ci=(assets/'Editor/EuphoriaQuestCI.cs').read_text()
assert 'scenes = scenes' in ci and 'EditorBuildSettings.scenes' in ci and 'TitleScreen.unity' in ci, 'CI must export campaign startup'
assert 'new FileInfo(apk).Length == 0' in ci, 'empty APK guard missing'
assert 'splitApplicationBinary=false' in build, 'standalone APK settings missing'
assert 'PlanWoundCover' in balance and 'CoveringHands' in balance
dialogue=(assets/'EuphoriaVR/Scripts/CampaignDialogue.cs').read_text()
assert 'void OnDisable(){Cancel();}' in dialogue and 'voice.Stop();voice.clip=null' in dialogue, 'voice cleanup regression'
print('PASS: duplicate lifecycle callback scan, campaign APK scene list, nonempty APK guard, standalone Android packaging, wound coverage and dialogue lock source checks.')


# Unity 6000.0.66f2 build 13: explicit RaycastHit overload when specifying trigger policy.
for p in scripts:
 for line in p.read_text().splitlines():
  if 'Physics.SphereCast(' in line and 'QueryTriggerInteraction.' in line:
   assert re.search(r'\bout\s+',line), f'{p.name}: SphereCast trigger policy requires an out hit argument'
chapter=(assets/'EuphoriaVR/Scripts/CampaignChapter.cs').read_text()
assert 'purseGrip.MountOn(rig.pelvis.transform,' in chapter, 'purse mount must receive Transform rather than Rigidbody'
print('PASS: build 13 SphereCast overload and purse mount argument regression checks.')

# Redevelopment invariants. These are structural tests, not physical simulation.
condition=(assets/'EuphoriaVR/Scripts/EuphoriaCondition.cs').read_text()
opponent=(assets/'EuphoriaVR/Scripts/CampaignOpponent.cs').read_text()
motion=(assets/'EuphoriaVR/Scripts/CampaignTownMotion.cs').read_text()
writing=(assets/'EuphoriaVR/Scripts/CampaignWriting.cs').read_text()
horse=(assets/'EuphoriaVR/Scripts/CampaignHorse.cs').read_text()
world=(assets/'EuphoriaVR/Scripts/CampaignWorld.cs').read_text()
assert 'Fatigue' in condition and 'Endurance' in condition
assert 'SetCombatIntent' in opponent and 'IsArmCovering' in opponent
assert 'GroundAnkle(Vector3 p,Vector3 fallback)' in balance
assert 'SpawnLaw(' not in chapter and 'UpdateEscape(' not in chapter
assert 'void Pursue(Vector3 goal,float speed)' in motion
assert 'sealedDocument=true;StopStroke()' in writing and 'activeGrip.TipContact' in writing
assert 'r.AddComponent<CampaignHorse>().Build' in world
assert 'mesh.SetUVs(0,uv)' in horse and 'mesh.bindposes' in horse and 'AddBlendShapeFrame("Breathing"' in horse
assert 'grain<=7' in (assets/'Editor/CampaignMaterialBake.cs').read_text()
print('PASS: recovery support gates, combat ownership, direct chapter completion, signature sealing and horse integration checks.')

# Validate every original textured prop from the exact binary transfer.
import zipfile,gzip
pack=root/'Tools/ApprovedArt/WesternProps.zip'
assert hashlib.sha256(pack.read_bytes()).hexdigest()=='a6acc9e40f030a3fb89097dd9ce5c00f123add5f1e955bd0838ee13917fccd22','approved prop archive hash changed'
with zipfile.ZipFile(pack) as z:
 assert z.testzip() is None
 props=[p for p in z.namelist() if p.endswith('.bytes')]
 textures=[p for p in z.namelist() if p.endswith('.png')]
 assert len(props)==39 and len(textures)==28
 total=0;texture_set={Path(p).stem for p in textures}
 for p in props:
  data=gzip.decompress(z.read(p));magic,groups=struct.unpack_from('<4sI',data);assert magic==b'WA02' and 0<groups<=128
  off=8
  for _ in range(groups):
   for _ in range(2):
    k=data[off];off+=1;name=data[off:off+k].decode();off+=k;assert name in texture_set
   n,k=struct.unpack_from('<II',data,off);off+=8;assert 3<=n<=200000 and k%3==0 and k>0
   assert all(math.isfinite(x[0]) for x in struct.iter_unpack('<f',data[off:off+n*32]));off+=n*32
   assert all(0<=x[0]<n for x in struct.iter_unpack('<i',data[off:off+k*4]));off+=k*4;total+=k//3
  assert off==len(data),p
 assert total==93384
for p in props:
 name=Path(p).stem
 if name in ('registration_pencil','race_entry_medal','record_cabinet','canvas_rider_tent'): continue # replaced, original archive remains verified
 assert '"'+name+'"' in world+writing+chapter, f'prop not placed: {name}'
print('PASS: all 39 approved original prop meshes, 93,384 triangles, shared PBR texture references and placement bindings.')

# Original cast archive transfer integrity and all 60 Hz source motion references.
actor_hashes={
 'Rider':'3a30436ef95257c446c75380e30ff28c9bcb969f2ae49493c65043e15f268cb2',
 'Clerk':'3b4d2e5c4a872cca30e78c99f8bedbabb04c622693854001549c99bb0b03316b',
 'Stranger':'2ab2e8a773f7176672d1b6237955b2a38028a937a8ff247995255f75d672807d',
 'Deputy':'efc90b76a6a5055284c791a83e7a3ccf17c337e75fe44eab780748f9bef3850b'}
import io
actor_counts=[0,0,0,0]
def read_string(data,off):
 n=data[off];off+=1;return data[off:off+n].decode(),off+n
for role,digest in actor_hashes.items():
 parts=sorted((root/'Tools/ApprovedArt').glob(role+'.zip.part*'));assert len(parts)==(5 if role=='Rider' else 4)
 raw=b''.join(p.read_bytes() for p in parts);assert hashlib.sha256(raw).hexdigest()==digest
 with zipfile.ZipFile(io.BytesIO(raw)) as z:
  assert z.testzip() is None
  folder='Assets/EuphoriaVR/Resources/ApprovedActors/'
  data=gzip.decompress(z.read(folder+role+'.bytes'))
  magic,n,k=struct.unpack_from('<4sII',data);assert magic==b'AC02' and 10000<n<65536 and k%3==0
  actor_counts[0]+=n;actor_counts[1]+=k//3
  off=12;assert all(math.isfinite(x[0]) for x in struct.iter_unpack('<f',data[off:off+n*32]));off+=n*32
  tiles=data[off:off+n*2];assert all(tiles[i]<8 and tiles[i+1]<4 for i in range(0,len(tiles),2));off+=n*2
  assert max(data[off:off+n*4])<15;off+=n*4
  for w in struct.iter_unpack('<4f',data[off:off+n*16]): assert min(w)>=0 and abs(sum(w)-1)<1e-4
  off+=n*16;assert all(i[0]<n for i in struct.iter_unpack('<H',data[off:off+k*2]));off+=k*2
  for _ in range(12):
   name,off=read_string(data,off);count,=struct.unpack_from('<I',data,off);off+=4;assert count<=n
   assert all(i[0]<n for i in struct.iter_unpack('<H',data[off:off+count*2]));off+=count*2
   assert all(math.isfinite(x[0]) for x in struct.iter_unpack('<f',data[off:off+count*12]));off+=count*12
   actor_counts[2]+=1
  assert off==len(data)
  data=gzip.decompress(z.read(folder+role+'_Motion.bytes'));magic,count=struct.unpack_from('<4sI',data);assert magic==b'MO02' and count==21
  off=8+15*12;clip_names=set()
  for _ in range(count):
   name,off=read_string(data,off);assert name not in clip_names;clip_names.add(name)
   frames,=struct.unpack_from('<I',data,off);off+=4;assert 2<=frames<=1024
   times=struct.unpack_from('<'+'f'*frames,data,off);off+=frames*4;assert all(math.isfinite(t) for t in times) and times[0]>=0 and times[-1]>0 and all(b>a for a,b in zip(times,times[1:]))
   for pose in struct.iter_unpack('<7f',data[off:off+frames*15*28]):
    assert all(math.isfinite(x) for x in pose) and abs(sum(x*x for x in pose[3:])-1)<.002
   off+=frames*15*28;actor_counts[3]+=1
  assert off==len(data)
  required={'Idle_Relaxed','Idle_Alert','Talk_Angry','Guard_Bounce','Walk','Left_Jab','Right_Cross','Left_Hook','Right_Uppercut','Body_Punch','Crouch_Recovery','Brace_Wall','Brace_Forward','Stumble_Right','Stumble_Left','Stumble_Back'} if role=='Stranger' else {'Idle_Relaxed','Idle_Alert','Idle_Weight_Shift','Walk','Run','Talk_Explain','Talk_Calm'}
  assert required<=clip_names,(role,required-clip_names)
  print('Motion inventory',role,':',', '.join(sorted(clip_names)))
assert actor_counts==[91629,132078,48,84],actor_counts
print('PASS: exact original actor archive hashes, 91,629 vertices, 132,078 triangles, 48 facial morphs and 84 motion reference clips.')

# The source pencil graphite is on -Y; Unity -90° X maps -Y to +Z.
craft=(assets/'EuphoriaVR/Scripts/RegistrationCraft.cs').read_text()
assert 'RegistrationCraft.At(p.transform).PencilModel' in writing and 'Quaternion.Euler(90,0,0)' in craft and 'P(.00025f,.080f)' in craft and 'tip.transform.localPosition=Vector3.forward*.080f' in writing,'Graphite mesh must match the writing contact tip'
assert 'Hollow spun brass cup' in craft and 'sparePencils.Add(sb)' in writing and 'activePencil.TransformPoint(Vector3.forward*.080f)' in writing
assert 'Raised polished die lettering and emblem' in craft and 'Ninety-six dimensional edge reeds' in craft and 'HingeJoint' in world
grip=(assets/'EuphoriaVR/Scripts/CampaignPencilGrip.cs').read_text()
assert 'ShaftSamples' in grip and 'ClearPose(accepted,acceptedRotation' in grip and 'Physics.OverlapSphereNonAlloc' in grip
print('PASS: original graphite orientation, sampled rotational shaft clearance and prop archive checksum.')

# Approved architecture archive: exact exported geometry, independent collision, all materials present.
import zipfile, gzip, hashlib, struct, math
from pathlib import Path
archive=root/"Tools/ApprovedArt/WesternEnvironments.zip"
assert hashlib.sha256(archive.read_bytes()).hexdigest()=="6eb02f372eb8250f8a7b72aa0b943cd549d5866da011ffd425d34bf81c37fd6b"
with zipfile.ZipFile(archive) as z:
    assert z.testzip() is None
    paths=z.namelist();asset_prefix="Assets/EuphoriaVR/Resources/ApprovedArt/"
    assert sum(p.endswith(".png") for p in paths)==43
    for name,expected,col in (("env_race_camp",16583,7242),("env_flashback_town",32168,15572),("env_coastal_title",20286,4042)):
        b=gzip.decompress(z.read(asset_prefix+name+".bytes"));assert b[:4]==b"WA02";groups=struct.unpack_from("<I",b,4)[0];off=8;count=0
        for _ in range(groups):
            for i in range(2):
                length=b[off];off+=1;tex=b[off:off+length].decode();off+=length;assert asset_prefix+"Textures/"+tex+".png" in paths
            n,k=struct.unpack_from("<II",b,off);off+=8;assert 3<=n<=200000 and k%3==0
            assert all(math.isfinite(x[0]) for x in struct.iter_unpack("<f",b[off:off+32*n]));off+=32*n
            assert all(0<=x[0]<n for x in struct.iter_unpack("<i",b[off:off+4*k]));off+=4*k;count+=k//3
        assert off==len(b) and count==expected
        c=gzip.decompress(z.read(asset_prefix+name+"_collision.bytes"));assert c[:4]==b"EC01";n,k=struct.unpack_from("<II",c,4);assert k==col*3 and len(c)==12+12*n+4*k
        assert all(0<=x[0]<n for x in struct.iter_unpack("<i",c[12+12*n:]))
print("Approved environments PASS: three maps, architecture and collision")

# Verify the actual original horse transfer and every sparse deformation.
horse_pack=root/'Tools/ApprovedArt/BayHorse.zip'
assert hashlib.sha256(horse_pack.read_bytes()).hexdigest()=='50456debedbfe9eeb677bc3b6670ef37827304c49db2c994be1da419dd8df844'
with zipfile.ZipFile(horse_pack) as z:
 assert z.testzip() is None and z.namelist()==['Assets/EuphoriaVR/Resources/ApprovedArt/BayHorse.bytes']
 d=gzip.decompress(z.read(z.namelist()[0]))
 assert struct.unpack_from('<4sII',d)==(b'HO03',2,9)
 off=12
 for expected in [(39980,80225),(13313,30405)]:
  groups,=struct.unpack_from('<I',d,off);off+=4;assert groups==4
  vertices=triangles=0
  for group in ['Coat','Hardware','Tack','Hair']:
   name,off=read_string(d,off);assert name==group
   n,k=struct.unpack_from('<II',d,off);off+=8;assert 3<=n<65536 and k>0 and k%3==0
   assert all(math.isfinite(x[0]) for x in struct.iter_unpack('<f',d[off:off+n*32]));off+=n*36
   for a,b,c in struct.iter_unpack('<III',d[off:off+k*4]):assert a<n and b<n and c<n and len({a,b,c})==3
   off+=k*4;vertices+=n;triangles+=k//3
   for _ in range(9):
    count,=struct.unpack_from('<I',d,off);off+=4;assert count<=n
    previous=-1
    for index, in struct.iter_unpack('<I',d[off:off+count*4]):assert previous<index<n;previous=index
    off+=count*10
  assert (vertices,triangles)==expected
 assert off==len(d)
assert 'approved.Build(coat,leather,dark,iron)' in horse
assert 'CampaignApprovedHorseImport.Import();' in build
print('PASS: original approved horse LOD data, all 72 mesh morph frames, UVs and triangle indices; native bake wired.')

# Expanded town bounds must match mission prop recovery, and heavy horse meshes must be distance-limited.
assert '!CampaignWorld.FrontierContains(p,.25f)' in chapter and 'TryRestoreBag()' in chapter and 'ground.normal.y<.65f' in chapter
approved_horse=(assets/'EuphoriaVR/Scripts/CampaignApprovedHorse.cs').read_text()
assert 'SelectLOD(next)' in approved_horse and 'activeLOD==0?near+.5f:near' in approved_horse
print('PASS: expanded-town lost purse recovery and distance-bounded horse LOD policy.')

# Recovery checkpoint: guard against stale APKs and discontinuous horse tracking.
assert ci.index('File.Delete(apk)') < ci.index('EuphoriaQuestBuild.Prepare()'), 'preflight failure must not leave a stale APK'
assert ci.count('File.Delete(apk)') >= 3, 'failed/exceptional builds must remove partial artifacts'
assert 'for(int i=0;i<applied.Length;i++)applied[i]=-1;' in approved_horse, 'LOD switch must invalidate the morph cache'
assert 'Mathf.Exp(-5f*dt)' in approved_horse and 'lookInfluence=Mathf.MoveTowards' in approved_horse, 'horse attention boundary must be smoothed'
assert 'weights[i]=applied[i]*.01f;' in approved_horse, 'contact proxy must use the submitted morph weights'
print('PASS: APK cleanup ordering, horse attention smoothing and morph-cache invalidation source guards.')

# Animation integration contract: references drive existing IK/torque targets; planted contacts and reflexes win.
assert 'SetCombatMotion(attacking?attackClip:null' in opponent and 'attackClip=comboLeft' not in opponent
assert 'RefreshAuthoredPose(campaignHostile&&hasStance&&grounded&&rig.GrabCount==0' in balance
assert 'Time.time>=recoilUntil' in balance and 'if(!safe||motionReference==null){motionWeight=Mathf.MoveTowards(motionWeight,0,dt*9f)' in balance
assert 'AuthoredOffset(upper+2,upper,.15f)' in balance and 'AuthoredOffset(upper+1,upper,.10f)' in balance
assert 'LegAim(l,l.plant,l.plantForward)' in balance and 'LegAim(l,target,l.plantForward,true)' in balance
assert 'stepHeadingEnd=heading??forward' in balance and 'BeginStep(i,stepGoal,combatMove.magnitude,nextFront)' in balance
assert 'if(!a.contact.Grounded&&release>.01f&&motionReference!=null)' in balance
assert 'FindBrace(a,fallDir,tilt)' in balance and 'rig.GrabCount==0&&braceWeight>.05f' in balance
assert 'if(!hostile)ClearAuthoredPose()' in balance
assert '.MovePosition(' not in balance and '.MoveRotation(' not in balance
print('PASS: physical motion references, contact priority, single-strike clips and planted turn wiring (source assertions, not runtime).')

assert 'if(!Application.isFocused||Time.deltaTime<=0f||navigation&&navigation.Paused)return;' in motion
assert 'if(after>52f&&after>before)return;' in motion and 'if(!TryFootGoal(i,out var g))continue;' in motion
assert 'if(after>.38f&&after>before)' in motion and 'externalDrive=false;driveSpeed=0' in motion
assert 'MotionOffset(upper+2,upper,.19f)' in motion and 'MotionOffset(thigh+1,thigh,.075f)' in motion
assert 'Vector3.Cross(impactTwist,Vector3.up)' in balance and 'DefensePhase' in balance
assert 'bool aligned=facing.sqrMagnitude>.01f&&Vector3.Angle(facing,front)<58f' in opponent
assert '&&!brace&&tilt<25f' in balance and '&&!rig.Condition.NeedsProtection&&CoveringHands==0' not in balance
print('PASS: authored motion inventory, ambient step/turn/pause integration and combat reaction priority (source assertions).')

# Kinematic dialogue must not preload joint separation at the dynamic handoff.
assert 'idleParent[i]=parent;idleChildAnchor[i]=joint.anchor;idleParentAnchor[i]=joint.connectedAnchor;' in opponent
assert 'return parentPosition+parentRotation*connectedAnchor-childRotation*childAnchor;' in opponent
assert 'bones[i].MovePosition(ResolveIdlePosition(i))' in opponent and 'p+=heading*Vector3.ClampMagnitude(offset' not in opponent
assert 'idlePositions[i]=p;idleRotations[i]=q;idleResolved[i]=false;' in opponent
print('PASS: joint-anchored pre-fight performance and physical handoff wiring (source assertions).')

# Local contact response is independent of total damage; a single available hand remains in combat.
assert 'ProtectionEnvelope(Time.time,protectionStart,protectionEnd,protectionPeak)' in condition
assert 'localContact=body.transform.InverseTransformPoint(point)' in condition and 'amount>=.038f' in condition
assert 'protectionPeak=protectionStart=protectionEnd=0' in condition
assert 'if(best>=0&&woundBlend[1-best]>.06f)best=-1' in balance
assert 'dist<a.a+a.b-.015f&&!a.contact.Grounded&&!a.contact.WallSupported' in balance
assert 'if(coverSafe)end=BlendCoverTarget(a,end)' in balance and 'campaignArm==armIndex&&!IsArmCovering(armIndex)' in balance
assert 'ChooseAttackArm(arm,rig.Balance.IsArmCovering(0),rig.Balance.IsArmCovering(1))' in opponent
assert 'rig.Balance.IsArmCovering(contactArm)' in opponent and 'combatTwist*.45f' in balance
assert 'c.Severity>.32f' not in balance and 'bool two=reachable' not in balance
print('PASS: local contact protection, one-hand reservation, free-hand attack/release and bounded hip drive (source guards).')

assert 'readonly Rigidbody[] woundAnchorBodies' in balance
assert 'anchor.transform.TransformPoint(woundLocalTargets[i])' in balance
assert 'woundAnchorBodies[best]=body' in balance and 'woundAnchorBodies[i]=null' in balance
assert 'Mathf.InverseLerp(reach-.015f,reach+.09f' in balance
assert 'woundTargets[i]' not in balance
print('PASS: moving contact anchor, continuous retarget and reach-limited release source guards.')

# Unity Cloud Build #15: retain the successful ARM64/GLES3 configuration while addressing native page-size compatibility.
assert m['com.unity.xr.openxr']=='1.15.1', 'OpenXR release containing the Android 16 KB native-library fix'
assert m['com.unity.xr.management']=='4.5.0' and m['com.unity.inputsystem']=='1.11.2', 'Unrelated XR dependencies changed'
assert 'FindProperty("optimizeBufferDiscards")' in build and 'bufferDiscards.boolValue=false;' in build
assert 'bufferDiscards.propertyType!=SerializedPropertyType.Boolean' in build and 'if(bufferDiscards.boolValue)throw' in build
assert 'new[]{GraphicsDeviceType.OpenGLES3}' in build and 'AndroidArchitecture.ARM64' in build
assert 'ScriptingImplementation.IL2CPP' in build and 'OpenXRSettings.RenderMode.SinglePassInstanced' in build
print('PASS: pinned OpenXR 16 KB compatibility release and explicit GLES3 buffer-discard configuration (source guards, APK still requires validation).')

# Validate the active new map, not just old archived geometry.
frontier=(assets/'EuphoriaVR/Scripts/CampaignWorld.Frontier.cs').read_text()
assert 'BuildFrontierStages(alley,report)' in world and 'yield return world.BuildStages(alley,title,presentation.Report)' in chapter
assert 'BuildFrontierTerrain();' in frontier and 'BuildFrontierBuilding(b,alley);' in frontier
assert 'g.AddComponent<MeshCollider>().sharedMesh=mesh' in frontier
assert 'Player.SetCampaignBounds(title?new Rect(-11,-5,22,21):world.PlayableBounds)' in chapter
assert 'FrontierPoint("stranger")' in chapter and 'FrontierPoint("escape")' not in chapter
assert 'FrontierPursuitGoal(law[i].position,Head)' not in chapter and 'StartCoroutine(Finish(true));return;' in chapter
assert 'campaign.FrontierActive?CampaignWorld.FrontierHeight' in player and 'if(campaign&&campaign.FrontierActive)' in player
assert 'ValidateFrontierLayout()>=28' in (assets/'Editor/EuphoriaBuildChecks.cs').read_text()
assert 'frontierCrowd.Add(root)' in frontier and 'actor.gameObject.SetActive(false)' in frontier
print('PASS: active frontier runtime construction, mission anchors, player/purse bounds, terrain and ambient performance source checks.')

assert 'normal.sqrMagnitude<.000001f' in frontier and 'n.sqrMagnitude<.000001f' in frontier
assert 'Stock shelf board' in frontier and 'Stock shelf end' in frontier
bake=(assets/'Editor/CampaignMaterialBake.cs').read_text()
assert 'grain==1||grain==3||grain==4?1024:512' in bake and 'GenerateMaterialTextures(grain,true,size)' in bake
assert 'baked.width!=size||baked.height!=size' in bake and 'android.maxTextureSize=size' in bake
print('PASS: roof degeneracy guards, open shelf geometry and 1024 px key material bake wiring.')

assert 'if(FrontierActive)AuditFrontierRuntime();' in world and 'Physics.CheckCapsule' in frontier
assert 'Frontier collider audit ' in frontier and 'Physics.SyncTransforms();' in frontier
print('PASS: runtime collider audit wiring; actual results require Unity execution.')

# Human motion refinement source guards; device observation remains separate.
hand=(assets/'EuphoriaVR/Scripts/EuphoriaPhysicalHand.cs').read_text()
face=(assets/'EuphoriaVR/Scripts/EuphoriaSmoothHuman.cs').read_text()
assert 'weightShift' in motion and 'turnDemand' in motion and 'TryFootGoal' in motion and 'idleGesture' in motion
assert 'smoothedGaze' in face and 'nextSaccade' in face
assert 'ref curlVelocity[f]' in hand and 'CanClose(f,mid)' in hand
assert 'previousPoseAt=Time.fixedTime' in opponent and 'sampleDt<=Time.fixedDeltaTime*1.6f' in opponent
print('PASS: procedural motion, gaze, finger contact and bounded handoff source guards.')

# Export reliability: guard strict APK output and regression fixes.
assert 'BuildOptions.StrictMode' in ci and 'ValidateApk(apk)' in ci and 'lib/arm64-v8a/libUnityOpenXR.so' in ci
assert 'PostProcessBuild(999)' in ci and 'ZipFile.OpenRead(apk)' in ci
assert 'Directory.SetCurrentDirectory(project)' in build and 'Directory.SetCurrentDirectory(original)' in build
assert 'FindProperty("m_optimizeBufferDiscards")' in build
assert 'if(!TryFootGoal(0,out var left)||!TryFootGoal(1,out var right))' in motion
print('PASS: Android build path, APK archive validation and terrain initialization guards.')

# Advanced combat: physical contact ownership, finite reaction windows and bounded drive.
assert 'PredictThreat' in opponent and 'defenseReady=now+' in opponent and 'nextDefenseAt=defenseUntil+' in opponent
assert 'if(attacking&&age<windup)' in opponent and 'commitOrigin+Vector3.ClampMagnitude' in opponent
assert 'Striking=allowed&&!feint&&!spent' in opponent and 'SetStrikeDrive(Striking?attackPower:0)' in opponent
assert 'a.hand.AddForce(force,ForceMode.Force);chest.AddForce(-force,ForceMode.Force)' in balance
assert 'defenseSafe&&armIndex==campaignArm' in balance and '!a.contact.WallSupported' in balance
assert 'FighterPersonality' in opponent and 'CombatHand(int side)' in player
print('PASS: advanced combat timing, defensive reaction, hand drive and contact ownership source guards.')

assert 'if(campaignHostile)return;' in balance and 'contactExtension' in opponent and 'defenseSafe=defenseSafe&&!brace' in balance
assert 'Defense.DodgeLeft' in opponent and 'Defense.DodgeRight' in opponent and 'Defense.Block' in opponent and 'if(hitLanded&&attacking)rig.Balance.SetCombatMotion(null,0)' in opponent
print('PASS: single defensive owner and contact-driven strike release guards.')

# Cinematic strike focus: one time owner, actual hit callbacks and bounded pooled echoes.
focus=(assets/'EuphoriaVR/Scripts/CampaignStrikeFocus.cs').read_text()
assert 'MaximumRealTime=1.10f' in focus and 'Cooldown=5.5f' in focus and 'EchoCount=6' in focus
assert 'chapter.Player.SetStrikeFocusScale(1)' in focus and 'void OnDisable(){Abort();}' in focus
assert 'FocusMajor&&chapter.StrikeFocus' in opponent and 'chapter.StrikeFocus.Contact(this,torso!=null)' in opponent
assert 'float scale=slow?SlowSpeed:strikeFocusScale' in player and 'campaign.StrikeFocus.Abort()' in player
assert 'STRIKE FOCUS' in (assets/'EuphoriaVR/Scripts/EuphoriaHeightMenu.cs').read_text()
print('PASS: cinematic strike focus time ownership, contact cleanup and bounded echo pool source guards.')

assert 'if(!attacker.FocusCommitted)Finish(attacker.FocusPastPeak&&avoided?1:0)' in focus and 'focusRecoveryBonus' in opponent
assert 'CreateFocusHandMesh' in opponent and 'FocusHandMesh' in focus
print('PASS: strike window completion, persistent counter recovery and original hand silhouette source guards.')

# Alley reunion: paced narrative beats, free VR movement and a single physical stance owner.
assert 'enum ReunionBeat' in chapter and 'ReunionBeat.Recognition' in chapter and 'ReunionBeat.Silence' in chapter
assert 'HasPassedFriend()' in chapter and 'PrepareReunionStance()' in chapter
assert 'public bool DialogueActive=>dialogue&&dialogue.Active' in chapter and 'SetCampaignLock' not in dialogue
assert 'bool choosing=campaign&&campaign.DialogueActive' in player and 'if(rd.isValid&&!choosing)' in player
assert 'preparingReunion&&chapter.State==CampaignChapter.Phase.Argument' in opponent and 'lookYaw=Mathf.MoveTowards' in opponent
assert 'Shader.SetGlobalFloat("_ReunionMood",0)' in chapter and 'ReunionTheme()' not in chapter
print('PASS: alley reunion beat sequencing, locomotion ownership, stance handoff and atmosphere cleanup source guards.')

assert 'opponent.SetReunionAct(2);opponent.PrepareReunionStance()' in chapter and 'SetReunionPerformance(true,actBlend,wave)' in opponent
assert 'reunionPerformance?reunionGuard:1' in balance and 'SetReunionPerformance(false,0,0)' in balance
assert 'reunionFootsteps.PlayOneShot' in chapter and 'Resources.Load<AudioClip>("CampaignVoices/"+id)' in dialogue
assert 'dialogue.Open(' in chapter and 'NPC speech / overhead bubble' not in dialogue and 'subtitle=CampaignWorld.Text' not in chapter
print('PASS: grounded recognition turn, staged physical guard, distant ambience and dialogue input release guards.')

assert 'VoiceFinished' in chapter and 'voice.UnPause()' in dialogue and 'voice.dopplerLevel=0' in dialogue
assert 'writing.Present()' in chapter and 'clerk_01_registration' in chapter and 'friend_03_demand' in chapter
print('PASS: voice-only dialogue, optional voice playback and no speech overlays.')

assert 'speaker.position+Vector3.up' in dialogue and 'Physics.Raycast' in dialogue and 'bubbleAlpha' in dialogue
assert 'RegistrationReply' not in chapter and 'StrangerReply' in chapter and 'dialogue.CancelChoices()' in chapter
assert all(line not in chapter for line in ('clerk_route','clerk_prize','clerk_sign','Where does the race end?','What happens to the winner?'))
assert all(line in chapter for line in ('clerk_01_registration','clerk_02_reminder','clerk_03_registered'))
assert 'RIGHT STICK / SELECT     A / REPLY' not in dialogue and 'if(!choosing&&!inputNeedsNeutral&&a&&!slowHeld)' in player
print('PASS: overhead speaker anchoring, line-of-sight, fade, restored branching and input conflict guards.')

# Graphics overhaul keeps shader assets in Resources and bounds local atmosphere work.
surface=(assets/'Resources/CampaignSurface.shader').read_text()
assert '_FrontierRoomAxis' in surface and '_Metallic' in surface and 'reflect(-viewDir,n)' in surface
assert 'UpdateFrontierLighting(cam)' in world and 'const int Revision=4' in bake
assert 'CampaignAtmosphericBeam' in (assets/'Editor/EuphoriaBuildChecks.cs').read_text()
assert 'RenderSettings.fog=false' in world and 'maxParticles=24' not in frontier, 'retired volumetric particles must not be restored'
print('PASS: graphics room lighting, texture revision, disabled fog and shader build guards.')

assert '_FrontierFogFloor' in surface and 'fogFloor=Mathf.MoveTowards' in world and '_RoughnessBias' in surface
assert 'CameraClearFlags.Skybox' in world and 'RenderSettings.skybox==frontierSky' in world and 'r.name=="Moving soft contact"' in world
print('PASS: stable fog altitude, independent roughness response, sky ownership and moving contact shadow batching guards.')

# Left waist equipment: no head-right socket, one item and deliberate physical release.
waist=(assets/'EuphoriaVR/Scripts/CampaignWaistEquipment.cs').read_text()
assert 'beltAnchor' not in chapter and 'purseGrip.Settled&&equipment&&equipment.Contains(purseGrip)' in chapter
assert 'new Vector3(-.30f*size' in waist and 'InsertionZone' in waist and 'StowSmooth(seat)' in waist
assert 'Equipment.TryStore(this,grab,releaseVelocity)' in grip and 'PickupColliders(true,Purse)' in grip
assert 'pencil.Stowed&&!freshPress' in (assets/'EuphoriaVR/Scripts/EuphoriaGrab.cs').read_text()
print('PASS: physical left waist storage, deliberate retrieval and secure purse completion source guards.')

assert 'WaistUpdated+=AfterAvatarPose' in waist and 'RefreshStoredVisual(ready)' in waist
assert 'forceRenderingOff=!visible' in grip and 'Inward belt attachment' in waist
print('PASS: avatar-aligned stored visual, tracking recovery and physical attachment source guards.')

# Physical scenery: only explicitly supported props, bounded fragments and real fixtures.
environment=(assets/'EuphoriaVR/Scripts/CampaignEnvironmentPhysics.cs').read_text()
physical_prop=(assets/'EuphoriaVR/Scripts/CampaignPhysicalProp.cs').read_text()
assert 'FragmentLimit=18' in environment and 'ContinuousDynamic' in environment and 'body.IsSleeping()' in environment
assert 'RegisterLoose(movable,name,size,profile,mass)' in frontier and 'BuildInteractiveCabinet' in frontier
assert 'BuildFrontierDoor' in frontier and 'BuildFrontierWindow' in frontier and 'BuildBreakablePane' in frontier
assert 'ReleaseHolders()' in physical_prop and 'impulse>=threshold' in physical_prop and 'body.detectCollisions=false' in physical_prop
assert 'GripForce(mass,SharedLoad,heldEnvironment.Fixture)' in (assets/'EuphoriaVR/Scripts/EuphoriaGrab.cs').read_text()
print('PASS: material physics, physical fixtures, break threshold, fragment pool and mission exclusions source guards.')

assert 'prop.SuspendDistant()' in environment and 'distance<35*35' in environment and 'if(heldEnvironment)heldEnvironment.Wake()' in (assets/'EuphoriaVR/Scripts/EuphoriaGrab.cs').read_text()
assert 'BuildHangingRope' in frontier and 'joint.connectedBody=previous' in frontier and 'ShardMesh()' in environment
assert 'SupportsBrace' in (assets/'EuphoriaVR/Scripts/EuphoriaFootContact.cs').read_text() and 'Vector3 Detour(' in (assets/'EuphoriaVR/Scripts/CampaignTownMotion.cs').read_text()
print('PASS: dormant physics wake, bounded rope joints, glass shard mesh, dynamic brace stability and obstacle detours.')

assert 'RegisterLoose(chair.gameObject,' in world and 'RegisterLoose(chair,' not in world
print('PASS: approved furniture Transform converted to GameObject at registration integration.')

# Catch the actual shader regression: declarations inside comments do not exist to the compiler.
import re as _stability_re
shader_code=_stability_re.sub(r'/\*.*?\*/|//[^\n]*','',surface,flags=_stability_re.S)
for uniform in ('_StrikeFist','_StrikeElbow','_StrikeView','_ReunionAnchor'):
 assert _stability_re.search(r'\bfloat4\s+[^;]*\b'+uniform+r'\b[^;]*;',shader_code), 'missing active shader uniform '+uniform
assert 'if(State==Phase.Retrieve&&(!bag||!purseGrip||!equipment))' in chapter
assert 'transition=true;Player.SetCampaignLock(true);StopVoice()' in chapter
assert 'if(!r.isValid||(r.TryGetFeatureValue(CommonUsages.isTracked' in dialogue
assert 'EuphoriaStabilityChecks.Run()' in (assets/'Editor/EuphoriaBuildChecks.cs').read_text()
print('PASS: uncommented shader uniforms, transition input ownership, essential prop guards and tracking rearm.')

assert 'for(int ring=0;ring<3;ring++)for(int i=0;i<8;i++)' in chapter and 'purseNeedsRecovery=!TryRestoreBag()' in chapter
assert 'StartCoroutine(Finish(true));return;' in chapter and 'Enter(Phase.Escape' not in chapter
assert 'if(Application.isPlaying)Destroy(obj);else DestroyImmediate(obj)' in environment
assert 'euphoria-runtime-diagnostics.txt' in (assets/'EuphoriaVR/Scripts/CampaignPerformance.cs').read_text()
print('PASS: bounded essential-item recovery, direct chapter completion, edit-mode cleanup and local diagnostic export.')

# Release interface pass: common palette, preserved NPC bubbles and explicit confirmations.
interface=(assets/'EuphoriaVR/Scripts/CampaignInterfaceStyle.cs').read_text()
menu=(assets/'EuphoriaVR/Scripts/EuphoriaHeightMenu.cs').read_text()
assert 'CampaignInterfaceStyle.Gold' in menu and 'CampaignInterfaceStyle.Ivory' in dialogue and 'CampaignInterfaceStyle.Ivory' in chapter
assert '()=>Page(11)' in menu and '()=>Page(12)' in menu and 'case 10:' in menu and 'case 13:' in menu
assert 'objectivePanel.SetActive(false)' in chapter and 'PURSE SECURED IN LEFT SATCHEL' in waist
assert 'CampaignInterfaceStyle.ReadScale' in dialogue and 'CampaignInterfaceStyle.OpeningScale' in menu
assert 'NPC speech / overhead bubble' not in dialogue and 'subtitle=CampaignWorld.Text' not in chapter
print('PASS: release interface palette, confirmations, guides, accessibility and storage feedback.')

assert 'stored&&stored.Settled&&!storageAnnounced' in waist
assert 'objectivePanel.SetActive(false)' in chapter and 'vitalityPanel.SetActive(false)' in chapter
assert 'Page(interfaceReturn)' in menu and 'OpenInterface(6)' in menu
print('PASS: settled-only storage cue, hidden gameplay HUD and correct submenu return.')

# Exact original file reconstructed from binary parts.
parts=sorted((assets.parent/'Tools/CampaignMusicParts').glob('*.part'))
assert len(parts)==11
audio=b''.join(part.read_bytes() for part in parts)
assert len(audio)==4530419 and hashlib.sha256(audio).hexdigest()=='0697824f874759a1db7867e4e028d5f29ba91a6b0de1345ea3d0c75b427b4f6b'
assert not list((assets/'Resources/CampaignMusic').glob('0[1-5]_*.mp3'))
assert 'Resources.Load<AudioClip>("CampaignMusic/Dance_with_STEEL_BALL_RUN_2")' in chapter and 'music.loop=true' in chapter
assert chapter.count('music.Play();')==1 and chapter.count('music.Stop();')==1 and 'musicStarted=true' in chapter
assert 'if(registration&&music){music.Stop();musicStarted=false;music.volume=0;}' in chapter and 'if(registration){musicEnding=false;StartContinuousMusic();}' in chapter
assert all(name not in chapter for name in ('openingMusic','chapterLoopMusic','flashbackMusic','firstPunchMusic','MenuTheme()','ReunionTheme()'))
assert 'CampaignMusicImport.Ensure();' in (assets/'Editor/EuphoriaQuestBuild.cs').read_text()
assert 'chapter.PlayPunchCue(point,strength,blocked)' in opponent and 'chapter.PlayPunchCue(point,Mathf.Clamp' in opponent
print('PASS: original continuous MP3, single loop source, registration ending stops and restarts title music.')
assert 'medalGrip.Purse=true;medalGrip.Medal=true;' in world and 'entryMedalGrip.Equipment=equipment' in chapter
assert 'PresentEntryCase()' in world and 'EntryItemsReady=true' in world and 'entryCaseBase.enabled=true' in world
assert 'if(!world.EntryItemsReady){' in chapter and 'writing.SetClerk' in chapter
assert 'paperStart=paperRest+Vector3.forward*.24f' in writing and 'Walnut pencil cradle' in writing
assert 'entryMedalGrip.Settled&&equipment.Contains(entryMedalGrip)&&Head.z<2.65f' in chapter
assert 'StartCoroutine(Finish(true,true))' in chapter and 'chapter.State==CampaignChapter.Phase.Registered' in waist
assert 'Medal?Vector3.down*.07f:Vector3.zero' in grip and 'MEDAL SECURED IN LEFT SATCHEL' in waist
assert 'purseGrip.Settled&&equipment&&equipment.Contains(purseGrip)' in chapter and 'StartCoroutine(Finish(true));return;' in chapter
assert 'SpawnLaw(' not in chapter and 'UpdateEscape(' not in chapter and 'Enter(Phase.Escape' not in chapter
assert 'PlayerPrefs.SetInt("Euphoria.Chapter1Complete",1);PlayerPrefs.DeleteKey("Euphoria.Chapter1Checkpoint")' in chapter
print('PASS: legacy purse-storage completion and no chase.')

# Quest visual/audio corrective candidate. Static checks do not confirm actual rendering.
assert 'GroundMaterial(Dirt)' in frontier and 'terrainRenderers.Add(r)' in frontier and 'localPosition=new Vector3(x,0,z)' in frontier
assert 'groundMaterials.ContainsValue(r.sharedMaterial)' in world and 'SignText(transform,"RACE ENTRY OFFICE"' in world
assert 'SoundtrackCount=music.clip?1:0' in chapter and 'CUSTOM MUSIC 1/1' in chapter
assert 'CampaignGround' in (assets/'Editor/EuphoriaBuildChecks.cs').read_text()
assert 'Cull Off ZWrite On ZTest LEqual' in (assets/'Resources/CampaignGround.shader').read_text()
print('PASS: independent terrain render path, visible soundtrack load status, no old music substitution.')

# Retired alley campaign and collision-aware civilian routines.
nav=(assets/'EuphoriaVR/Scripts/CampaignTownNavigation.cs').read_text()
assert 'StartCoroutine(Flashback())' not in chapter and 'StartCoroutine(StartFrom(true))' not in chapter and 'alley=false;' in chapter
assert 'REPLAY FLASHBACK' not in (assets/'EuphoriaVR/Scripts/EuphoriaHeightMenu.cs').read_text()
assert 'ConfigureRoutine(townNavigation,a.stops,variant)' in frontier and 'TrySpawn(FGround(a.x,a.z)' in frontier
assert 'ExpansionBudget=48' in nav and 'MaxExpansions=2400' in nav and 'Physics.CheckCapsule' in nav and 'CrowdClear' in nav and 'job.parent[next]=here' in nav
assert 'parent==transform&&FrontierActive?FrontierHeight(x,z)+y:y' in frontier and 'BuildStreetPolish()' in frontier
layout=json.loads((assets/'EuphoriaVR/Resources/FrontierLayout.json').read_text());assert len(layout['actors'])>=24 and all(len(a['stops'])>=3 for a in layout['actors'])
assert 'Compact cheek-height guard' in balance and 'right*a.side*.45f' in balance
print('PASS: retired alley entry, multi-stop civilian schedule, bounded route planning, grounded props and combat guard targets.')

assert 'Stopwatch.GetTimestamp()' in nav and 'edgeCache' in nav and 'ConversationFocus' in nav
assert 'BatchGroundDecor();report?.Invoke' in frontier and 'Physics.SyncTransforms();townNavigation' in frontier and 'Local ground detail group' in frontier
assert 'Distinct civilian silhouettes' in (assets/'EuphoriaVR/Scripts/EuphoriaSmoothHuman.cs').read_text()

assert 'style=arm==0?0:1;feint=false' in opponent and 'BoxingDefenseEnvelope' in opponent and 'Defense.Weave' not in opponent
assert 'boxingWaist' in balance and 'boxingHeight' in balance and 'High shell' in balance
print('PASS: five boxing actions, contact-supported waist sway, forearm high shell and smooth return.')

# Physical contact activation for civilian crowd, real incoming hand speed and bounded hit feedback.
civilian=(assets/'EuphoriaVR/Scripts/CampaignCivilianContact.cs').read_text();impact=(assets/'EuphoriaVR/Scripts/EuphoriaImpactContact.cs').read_text()
assert 'AddComponent<CampaignCivilianContact>()' in frontier and 'AddComponent<CampaignCivilianContact>()' in world
assert 'hand.ConsumePunch' in civilian and 'rig.Build(feet,role,existingSkin)' in civilian and 'gameObject.SetActive(false)' in civilian
assert 'ApplyPunch(rig,body,hand' in impact and 'ContactResponse(speed,impulse)' in impact and 'blocked?.35f:1f' in impact
assert 'freeRoam?!chapter.GameplayPaused' in opponent and 'if(torso&&!freeRoam)' in opponent
print('PASS: civilian contact activation, bounded punch impulse and feedback, non-story town combat.')

# Actual yielded loading work, live title scene, no static mockup substitution.
cinematic=(assets/'EuphoriaVR/Scripts/CampaignCinematicPresentation.cs').read_text()
assert 'BuildTitleStreetStages(report)' in world and 'Title wind / bounded drifting dust' in world and 'BuildStages' in world
assert 'built++' in frontier and 'built/(float)Plan.buildings.Length' in frontier and 'yield return null' in frontier
assert 'BootPresentation()' in chapter and 'presentation.Report(1' in chapter and 'presentation.CompleteHold()' in chapter
assert 'Live scene caption' in menu and 'Animated selection rule' in menu and 'MenuHaptic' in menu
assert 'CheckpointStamp' in chapter and 'RegistrationRecorded' in menu
assert 'Mathf.Clamp01(value)' in cinematic and 'actual construction milestones' in cinematic
print('PASS: staged scene loading, world-space title presentation, original editorial UI and actual checkpoint state.')

assert 'yield return Fade(0,fromTitle?.90f:.65f,false)' in chapter and 'yield return presentation.RevealDate()' not in chapter
assert 'transition=false;Player.SetCampaignLock(false);' in chapter and 'yield return presentation.HoldAndFadeDate()' not in chapter
assert 'CreateWesternDate()' in cinematic and 'Mathf.Lerp(1f,.63f,ease)' in cinematic and '1-Mathf.SmoothStep(0,1,u)' in cinematic
assert 'sequence==dateSequence&&dateVisible' in cinematic
print('PASS: text-free world fade and movement unlock; original title asset retained.')

# Pose ownership, kinematic-to-dynamic handoff and bounded animation sampling.
actor_source=(assets/'EuphoriaVR/Scripts/CampaignApprovedActor.cs').read_text()
skin_source=(assets/'EuphoriaVR/Scripts/EuphoriaSmoothHuman.cs').read_text()
assert 'CapturePhysicalPose()' in civilian and civilian.index('CapturePhysicalPose()')<civilian.index('motion.enabled=false')
assert 'AdoptAnimatedPose(pose,feet,facing)' in civilian and 'ApplyPunch(body.GetComponentInParent<EuphoriaRig>(),body,hand,contact.point,speed,impulse,true,toward)' in civilian
assert 'TransferToPhysicalRig(this)' in rig and 'renderer.bones=bones' in skin_source and 'transform.SetParent(owner.transform,true)' in skin_source
assert 'joint.connectedBody.position+joint.connectedBody.rotation*joint.connectedAnchor-q*joint.anchor' in rig
assert 'AnchorVelocity(parent.linearVelocity,parent.angularVelocity' in rig and 'BeginPoseHandoff()' in rig
assert 'driveBlend=fromLimp?.20f:.42f' in rig and 'if(fallen){BeginPoseHandoff(true);return;}' in rig
assert 'LimitJointDelta' in balance and 'SeedCurrentPose()' in balance and 'StablePole(' in balance
assert 'SamplePose(clip,phase,!strike,sampledOffsets,sampledRotations)' in balance and 'bank.SamplePose(current,time,true,cachedP,cachedQ)' in actor_source
assert 'CampaignApprovedActor.StepLift(t)' in balance and 'CampaignApprovedActor.StepLift(t)' in motion
assert 'rig.Balance.enabled=roaming;Animated=!roaming' in opponent and 'if(!roaming){if(!b.isKinematic)' in opponent
assert 'SetSimulationPriority(nearPriority)' in opponent and '[DefaultExecutionOrder(20)]' in rig
assert 'Registration is the current playable endpoint' in chapter and 'public void ReplayFlashback(){}' in chapter
print('PASS: pose-preserving handoff, shared skin ownership, anchor velocity, joint limits, cached animation sampling, bounded simulation quality and retired alley guards.')

# Contextual town awareness and noncombat physical ownership.
grab_source=(assets/'EuphoriaVR/Scripts/EuphoriaGrab.cs').read_text()
nav_source=(assets/'EuphoriaVR/Scripts/CampaignTownNavigation.cs').read_text()
assert 'WitnessDisturbance' in nav_source and 'probes>=8' in nav_source and 'Physics.Linecast(eye,point,Mask' in nav_source
assert 'NearbyAttention' in nav_source and 'NoticeDisturbance(point,strength)' in nav_source
assert 'NoticeIncoming' in motion and 'lead<reaction' in motion and 'protectiveHead=protectPoint.y>1.43f' in motion
assert 'AvoidanceWeight(distance,caution)*alert' in motion and 'if(seatBlend>.06f)return Vector3.zero' in motion
assert 'FloorNormal(chosenGoal)' in motion and 'Vector3.ProjectOnPlane(transform.InverseTransformDirection(plantRotation[i]*Vector3.forward),soleNormal)' in motion
assert 'AcquirePhysicalBody(point,false)' in grab_source and 'civilian.CanBecomePhysical' in grab_source and '!essential&&!converted' in civilian
assert 'if(!punch)' in civilian and 'AcquirePhysicalBody(contact.point,false)' in civilian and 'AcquirePhysicalBody(contact.point,true)' in civilian
assert 'RegisterHeldLimb(held)' in grab_source and 'ReleaseHeldLimb(held)' in grab_source and 'rig.IsLimbHeld(a.upper)' in balance
assert 'rig.Balance.AutoGetUp=false' in opponent and 'townThreatUntil' in opponent and 'NotifyTownDisturbance' in world
assert 'SetAwareness(' in balance and 'attentionGate' in balance and 'breathingRate' in balance
assert 'ContactResponse(normalSpeed,impulse)*.65f' in impact and 'bool support=contact.normal.y>.60f' in impact
print('PASS: contextual attention, bounded witness checks, terrain-aligned gait, grab/push activation, free-limb ownership, de-escalation and scenery response source guards.')

# Frontier district identity and physical openings.
assert layout['version']==2 and all(b['open'] for b in layout['buildings'] if b['id'] in ('cottage1','cottage2'))
assert 'BuildDistrictPockets();BuildFrontierTrees();BuildFrontierVegetation();BatchGroundDecor();' in frontier
assert 'BuildSideWall(root,b,wall,s)' in frontier and 'Panel(previous,dep,h*.5f,h)' in frontier and 'BuildBreakablePane(frame,Vector3.zero' in frontier
assert 'Domestic partition' in frontier and 'Laundry folding counter' in frontier and "Joiner's long workbench" in frontier and 'Examination couch frame' in frontier
assert 'RoadClearance' in frontier and 'ClearDecoration' in frontier and 'Frontier vegetation sector' in frontier
assert 'Registration is the current playable endpoint' in chapter and 'public void ReplayFlashback(){}' in chapter
print('PASS: frontier district details, residential interiors, side window apertures, bounded scenery and preserved campaign endpoint.')

assert 'Coastal shade tree' in frontier and 'CapsuleCollider' in frontier and 'ClearDecoration(p,1.6f)' in frontier

# Environment-only graphics pass: do not mutate shared character materials or shader assets.
map_visual=(assets/'EuphoriaVR/Scripts/CampaignWorld.Visuals.cs').read_text()
map_surface=(assets/'Resources/CampaignMapSurface.shader').read_text()
map_ground=(assets/'Resources/CampaignMapGround.shader').read_text()
map_bake=(assets/'Editor/CampaignMapMaterialBake.cs').read_text()
assert '(plan.version!=1&&plan.version!=2)' in frontier and layout['version']==2
assert 'ApplyFrontierVisualPass();yield return null' in frontier
assert 'GetComponentInParent<CampaignTownMotion>()' in map_visual and 'GetComponentInParent<CampaignHorse>()' in map_visual
assert 'new Material(source)' in map_visual and 'renderer.sharedMaterial=copy' in map_visual
assert 'CampaignMapMaterialBake.Bake();' in (assets/'Editor/EuphoriaQuestBuild.cs').read_text()
assert 'ASTC_6x6' in map_bake and 'ASTC_4x4' in map_bake and 'mipmapEnabled=true' in map_bake
assert '_MapWeather' in map_surface and '_MapEdge' in map_surface and 'fwidth(edge)' in map_surface
assert '1-.32*smoothstep(35,105,distanceToEye)' in map_surface and 'UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX' in map_surface
# Stereo-safe distance softening must remain material-local, with actual detail work reduction.
assert 'distantSoft=smoothstep' in map_surface and 'distantSoft=smoothstep' in map_ground
assert 'gradX*=mipScale;gradY*=mipScale' in map_surface and 'tex2Dgrad(_GroundBaseTex,uv,dx,dy)' in map_ground
assert 'distantSoft<.998' in map_surface and 'GrabPass' not in map_surface and 'GrabPass' not in map_ground
assert 'new LOD(.10f,renderers.ToArray())' in frontier
assert '_MapGroundKind' in map_ground and 'Map threshold weathering' in map_visual
assert 'Physics.Raycast' in map_visual and 'hit.rigidbody' in map_visual and 'MeshCollider' not in map_visual
print('PASS: map-specific baked textures, isolated ink materials, stereo shader guards and terrain-conforming visual wear.')

assert 'CampaignWorld.MapMaterialProfile("Frontier / Damp service yard")==10' in (assets/'Editor/EuphoriaBuildChecks.cs').read_text()
assert 'groundLevel=clamp((i.world.x-56)*.08,0,2.56)' in map_surface

ink_import=(assets/'Editor/CampaignInkArchiveImport.cs').read_text()
ink_texture=(assets/'Editor/CampaignInkTextureImport.cs').read_text()
assert 'CampaignInkBuildValidation.EnsureTexture(p)' in ink_import and 'Hash(bytes)!=Digest' in ink_import
assert 'ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport' in ink_texture
assert 'ImageConversion.LoadImage(decoded,source,false)' in ink_texture and 'AssetDatabase.CreateAsset(decoded,fallback)' in ink_texture
assert 'AssetDatabase.DeleteAsset(path)' in ink_texture and 'ResolveTexture(Folder+file)' in ink_texture
print('PASS: checksum-preserving cloud texture repair and strict resource validation.')

assert 'MAP_INK_HULL' in map_surface and 'Cull Front ZWrite Off ZTest LEqual' in map_surface
assert 'bool edge=!isGround&&(craft?kind!=6:filter.sharedMesh.vertexCount==24||renderer.name=="Lapped siding relief")' in map_visual and '_MapGroundInkMode' in map_ground
assert 'RenderSettings.fog=false' in world and 'Shader.SetGlobalFloat("_CampaignFogStrength",0f)' in world
assert 'new Vector4(0f,CampaignPerformance.GlowScale' in world and 'BuildLightShaft(' not in frontier and 'Low sun haze sheet' not in world
assert 'FogScale=>0f' in (assets/'EuphoriaVR/Scripts/CampaignPerformance.cs').read_text()
print('PASS: map ink and disabled atmospheric scattering, preserved room illumination.')

avatar=(assets/'EuphoriaVR/Scripts/EuphoriaPlayerAvatar.cs').read_text()
assert 'SleeveOverlap(wrist,handRotation*Vector3.forward)' in avatar and 'ArmReachScale(Vector3.Distance(a,end)' in avatar and 'skinBones[k+1].localScale' in avatar
assert 'bool use=visible&&westernSkin;' in avatar and 'avatar.RefreshRenderArms()' in player
assert 'PollHandPoses(true)' in player and 'HandTrackingGrace=.16f' in player
assert 'PoseFresh&&Grip' in hand and 'goalVelocity*.72f' in hand and 'farFor>.28f' in hand
assert 'if(!hand.PoseFresh){poseMissing+=' in (assets/'EuphoriaVR/Scripts/EuphoriaGrab.cs').read_text()
print('PASS: wrist-aligned first-person skin, fixed-step controller sampling, dropout grace and collision-aware fast hand following.')

# Momentum-preserving physical impact overhaul. Source assertions do not replace runtime physics tests.
assert 'ContactDirection(contact.normal,contact.point-hand.Body.worldCenterOfMass,hand.ImpactTravel)' in impact
assert '(wasKinematic||transferredContact)&&!body.isKinematic' in impact and impact.count('body.AddForceAtPosition(')==1
assert '!hand.FistIntent' in impact and 'ChainCompliance(distance)' in rig
assert 'headGive=Vector3.ClampMagnitude(headGive+' in balance and 'ImpactResistance(reactionEnergy)' in balance
assert 'stepEnd=Vector3.MoveTowards(stepEnd,revised,dt*.75f)' in balance and 'if(t<.55f&&reactionEnergy>.20f&&unstable)' in balance
assert 'Time.time>=recoilUntil&&rig.GrabCount==0' in balance
assert 'public Vector3 ImpactTravel' in hand and 'hand.PunchFeedback(speed,blocked,impulse)' in impact
print('PASS: contact-normal routing, single handoff impulse, compliance propagation, momentum yield, continuous swing retargeting and proportional haptics source guards.')

# Knockout and get-up source invariants; runtime contacts require Unity play-mode verification.
assert 'knockoutAt=Time.time;lockedDown=true;Incapacitated=true;' in condition and 'KnockoutStrength(float age)=>0f' in condition and 'if(Severity>=collapseThreshold&&!Incapacitated)LockDown();' in condition
assert 'State="Knocked out / limp"' in balance and 'if(rig.Condition.Incapacitated)' in balance
assert 'knockoutStumbling' not in balance and 'if(Condition&&Condition.Incapacitated){Fall();return;}' in rig
assert 'RecoveryStalled(age,Time.time-recoveryProgressAt)' in balance and 'recoveryAttempts=(recoveryAttempts+1)%8' in balance
assert 'RecoveryGoal(shoulder,probe' in balance and 'RecoveryGoal(hip,desired' in balance
assert 'foreach(var b in bodies)b.WakeUp()' in balance and 'if(planted==0)lift=0' in balance
print('PASS: permanent knockout latch, no active muscles after KO, and conscious-only get-up attempts.')

# Geometry-first anime environment pass: shadow receive wiring and separate shallow visual siding.
assert 'BuildReliefSiding(root,p,size,m,side' in frontier and 'mesh.SetNormals(normals)' in frontier
assert 'Quad(a,b,c,d,' in frontier and 'Quad(A,B,b,a,Vector3.down)' in frontier
assert 'r.receiveShadows=true;terrainRenderers.Add(r)' in frontier
assert 'renderer.sharedMaterial=copy;if(isGround&&!vegetation)renderer.receiveShadows=true' in map_visual
assert 'SHADOW_ATTENUATION(i)' in map_ground and 'SHADOW_ATTENUATION(i)' in map_surface and 'half cast=1;' in surface
assert 'RenderSettings.sun=sun' in world and 'sun.shadows=LightShadows.None' in world
assert 'half distanceFog=' not in map_surface and 'half distanceFog=' not in surface
print('PASS: geometry-first siding, outline classification, environment-only directional shadows and retained terrain geometry source guards.')

# Current geometry, scene-owned visual effects and renderer compatibility.
assert all(b['open'] for b in layout['buildings'])
assert 'CraftMasonry(' in frontier and 'CraftRoof(' in frontier and 'CraftFloor(' in frontier and 'CraftStreetFacingDetails(' in frontier
assert 'r.GetComponentInParent<LODGroup>()' in world and 'combined.receiveShadows=pair.Key.Item5' in world
blood_world=(assets/'EuphoriaVR/Scripts/EuphoriaBloodWorld.cs').read_text()
blood_surface=(assets/'EuphoriaVR/Scripts/EuphoriaSurfaceBlood.cs').read_text()
assert 'AddComponent<EuphoriaBloodWorld>()' in world and 'GetComponentInParent<EuphoriaBloodWorld>()' in rig
assert 'mesh.uv3=injury' in blood_surface and 'injury:TEXCOORD2' in surface
assert 'DropLimit=>Quality==2?48:24' in blood_world and 'MarkLimit=>Quality==2?80:40' in blood_world
assert 'void OnDestroy()' in blood_world and 'dropPool' in blood_world and 'markPool' in blood_world
print('PASS: accessible building plan, batched 3D detail, scene-owned injury effects and bounded pools (source checks).')

# Faint environmental shadows, no character or contact shadows.
performance=(assets/'EuphoriaVR/Scripts/CampaignPerformance.cs').read_text()
assert 'ApplyEnvironmentShadows' in performance and 'LightShadows.Soft' in performance and 'EnvironmentShadowStrength(bool on)=>on?.72f:0f' in performance and 'sun.shadowStrength=EnvironmentShadowStrength(on)' in performance
assert 'const float ao=0f' in world and 'new Material(contactShader)' not in world and 'c.rgb*=ao*materialAO' not in map_surface and 'c.rgb*=ao*materialAO' not in surface
assert 'SHADOW QUALITY' not in (assets/'EuphoriaVR/Scripts/EuphoriaHeightMenu.cs').read_text()
print('PASS: weak environment shadows, no character/contact shadows; retain material lighting and outlines.')

# Character shadow exclusion, geometry-face maps and analytic sun effects.
sky=(assets/'Resources/CampaignSky.shader').read_text()
assert 'MapTextureCount=13' in map_visual and 'case 11:case 13:' in map_visual and 'case 12:' in map_visual
assert 'FrontierMap2' in map_bake and 'varied masonry face' in frontier
assert 'coreGlow' in sky and 'spokes' in sky and '_Time.y*.075' in sky
assert 'TRANSFER_SHADOW' not in surface and 'AutoLight.cginc' not in surface and 'SHADOWCASTER' not in surface
assert 'TRANSFER_SHADOW' in map_surface and 'TRANSFER_SHADOW' in map_ground and 'SHADOWCASTER' in map_surface
assert 'detailFade' in surface and 'detailFade' in map_surface
print('PASS: character shadow exclusion, distance relief LOD, geometry-face textures and sky glow source guards.')

# Persistent independent MSAA preference, including XR eye-buffer request and menu placement.
menu=(assets/'EuphoriaVR/Scripts/EuphoriaHeightMenu.cs').read_text()
assert 'public static int MsaaChoice=>4;' in performance and 'public const int FixedProfile=1;' in performance
assert 'QualitySettings.antiAliasing=samples' in performance and 'display.SetMSAALevel(xrSamples)' in performance
assert 'Mathf.Max(1,samples)' in performance and 'lastXrMsaa==xrSamples' in performance
assert 'ANTI-ALIASING (MSAA)' not in menu and 'campaign.Performance.CycleMsaa()' not in menu and 'campaign.Performance.MsaaLabel' not in menu
assert 'QualitySettings.antiAliasing=Profile==0?2:4' not in performance
print('PASS: fixed 4x MSAA and XR display source guards.')

# Ground texture and terrain safety invariants.
assert '_GroundRelief' in map_ground and 'tex2Dgrad(_SurfaceDetail' in map_ground and '_GroundBaseTex' in map_ground
assert 'groundMode==3' in map_visual and 'MapTextures(8).albedo' in map_visual
assert 'FrontierMap2-ground3' in map_bake
assert 'new Color(.90f,.78f,.43f)' in world
assert 'g.AddComponent<MeshCollider>().sharedMesh=mesh' in frontier
print('PASS: yellow ochre earth, packed ground relief, feathered road shoulders and unchanged terrain collision source guards.')

# Keep editor preflight synchronized with the map texture bank; clean import of reconstructed soundtrack.
checks=(assets/'Editor/EuphoriaBuildChecks.cs').read_text()
assert 'MapTextureCount==13' in checks and 'MapTextureCount==10' not in checks
assert 'kind<=CampaignWorld.MapTextureCount' in checks and 'MapTextureSize(kind)==expected' in checks
music_import=(assets/'Editor/CampaignMusicImport.cs').read_text()
assert 'SoundtrackImporter.template' in music_import and 'File.Copy(metaTemplate,metaPath)' in music_import
assert (root/'Tools/CampaignMusicParts/SoundtrackImporter.template').is_file()
assert 'guid: 31fb3a870c13494985a1328b18d1f8ee' in (root/'Tools/CampaignMusicParts/SoundtrackImporter.template').read_text()
assert 'SkinnedMeshRenderer handRenderer' in (assets/'EuphoriaVR/Scripts/EuphoriaHandSkin.cs').read_text()
assert 'activeReaction' not in (assets/'EuphoriaVR/Scripts/EuphoriaBalance.cs').read_text() and 'reactionStart' not in (assets/'EuphoriaVR/Scripts/EuphoriaBalance.cs').read_text()
assert 'bootReveal' not in chapter
print('PASS: build profile budget, soundtrack metadata pairing and compiler warning cleanup source checks.')

# Editor preflight must accept both saved environment shadow preferences.
assert 'CampaignPerformance.ShadowLevel==0' not in checks and 'Projected shadows must remain disabled' not in checks
assert 'EnvironmentShadowMode(false)==LightShadows.None' in checks and 'EnvironmentShadowMode(true)==LightShadows.Soft' in checks
assert 'EnvironmentShadowDistance(profile,true)' in checks and 'EnvironmentShadowStrength(true)' in checks
assert 'characterMaterial.FindPass("SHADOWCASTER")<0' in checks and 'environmentMaterial.FindPass("SHADOWCASTER")>=0' in checks
print('PASS: editor preflight accepts OFF and soft environment shadows with character exclusion.')

# Restore all prior graphics controls without the full-screen post-processing path.
assert 'com.unity.postprocessing' not in (root/'Packages/manifest.json').read_text()
assert 'PostProcessLayer' not in performance and 'ApplyBloom' not in performance and 'QuestRecovery' not in performance
assert 'CycleBloom' not in menu and 'SOFT ENV SHADOWS' not in menu
assert 'bool on=ShadowLevel!=0' in performance and 'if(xrWasActive){' in performance
assert 'r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;' in world
assert 'EnsureBloomResources' not in (assets/'Editor/EuphoriaQuestBuild.cs').read_text()
print('PASS: fixed graphics profile, no post-processing package and no graphics controls.')
# Optional distance-only lens blur uses an opaque material mask, not a depth prepass or PPv2.
dof=(assets/'EuphoriaVR/Scripts/CampaignDistanceBlur.cs').read_text()
dof_shader=(assets/'Resources/CampaignDistanceBlur.shader').read_text()
assert 'DISTANCE BLUR' not in menu and 'public void ToggleDistanceBlur(){}' in performance
assert 'ImageEffectOpaque' in dof and 'HasAlphaChannel' in dof and 'TextureDimension.Tex2DArray' in dof
assert 'Graphics.Blit(src,dst,material,0,eye)' in dof and 'EUPHORIA_DOF_ARRAY' in dof_shader
assert '_CampaignDofMask' in map_surface and '_CampaignDofMask' in map_ground
assert 'CampaignDistanceBlur' in checks and 'DepthTextureMode' not in dof and 'PlayerPrefs' not in dof

# Registration presentation and parked precision prop guards.
assert 'TryParkPencil' in writing and 'TryParkPencil(body)' in grip and 'filteredPaperPoint' in grip
assert 'medalCollider.enabled=false; // Case is stocked' in world and 'medalCollider.enabled=true' in world

# Compact original camp restoration: preserve archive, modern mission and independent ground.
classic=(assets/'Resources/CampaignClassicCampSurface.shader').read_text()
assert 'CampaignApprovedArt.Environment(transform,"env_race_camp")' in world and 'var campStages=BuildCompactCamp(report);while(campStages.MoveNext())' in world
assert 'floorRenderer.sharedMaterial=GroundMaterial(Dirt)' in world and 'world.ContainsPlayable(Head,1.0f)' in chapter
assert 'new Rect(-11.5f,-6.5f,23f,23f)' in world and 'world.CompactCampActive?new Vector3(0,0,-3f)' in chapter
assert 'AutoLight.cginc' in classic and 'SHADOW_ATTENUATION' in classic and 'CampaignClassicCampSurface' in checks

# Compact beach surface relief and actual collision audit.
assert 'tex2Dgrad(_SurfaceDetail,uv,dx,dy)' in (assets/'Resources/CampaignGround.shader').read_text()
assert 'normalZ' in classic and 'detailFade' in classic and 'half distanceFog=' not in classic
assert 'AuditCompactCamp()' in world and 'Saddle resting rack' in world and 'Stable eave support' in world
print('PASS: packed sand normal sampling, distance-limited surface relief, no camp fog math, supported saddle and collider audit wiring.')

# Western editorial menu and locked graphics policy.
assert 'WesternRow(' in menu and 'Railroad entry ticket' in menu and 'Pause journal insert' in menu and 'Wax seal engraving' in menu
assert 'AddButton("GRAPHICS"' not in menu and 'SAVE BENCHMARK' not in menu and 'public static int ShadowLevel=>1;' in performance
assert 'public static bool GradeEnabled=>true;' in performance and 'FixedProfile,alley' in performance
print('PASS: distinct Western page layouts and fixed Quest graphics policy.')

# Race editorial composition: independent layouts, original geometry lettering and procedural graphics.
assert 'Original SBR-inspired display lettering' in menu and 'RaceGlyphs' in menu and 'RaceLogo(' in menu
assert all(name in menu for name in ('Diagonal race broadside','Engraved transcontinental route','Dossier steel ball','Controller diagram','Animated shellac record','Comfort horseshoe'))
assert 'ClearRaceArt()' in menu and 'CampaignInterfaceStyle.ReducedMotion' in menu
race_shader=(assets/'Resources/CampaignMenu.shader').read_text()
assert '_Style>11.5' in race_shader and '_Style>7.5' in race_shader and 'UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i)' in race_shader
print('PASS: race-themed editorial layouts, custom lettering, bounded mesh cleanup and stereo-safe procedural illustrations.')

# Imported, OFL-licensed menu typefaces and polished motion.
assert (assets/'Resources/RaceRye.ttf').is_file() and (assets/'Resources/RaceBreeSerif.ttf').is_file()
assert (root/'ThirdPartyNotices/Rye-OFL.txt').is_file() and (root/'ThirdPartyNotices/BreeSerif-OFL.txt').is_file()
assert 'Dictionary<Font,Material> fontInks' in menu and 'FitMenuText' in menu and 'ClearFontInks()' in menu
assert 'artMotion.Clear()' in menu and '_Reveal' in race_shader and 'Route compass engraving' in menu
print('PASS: imported Western font faces, per-font atlas ownership, bounded menu labels and race artwork motion.')

# Registration recovery, tracked menu input, and current race number.
assert 'RecoverPencil' in writing and 'currentWritingBody!=previousWritingBody' in writing and 'precision.TipContact' in writing
assert 'EntryPresentationRunning' in world and 'Age>12f&&!world.EntryPresentationRunning' in chapter
assert 'lt&&l && !prevLeftTrigger' in menu and 'rt&&r && !prevRightTrigger' in menu
assert 'Number(strokes,"369"' in craft and 'Text(EntryBadge.transform,"369"' in world and '"Race number","369"' in menu and '"Ticket serial","369"' in menu
assert 'B-637' not in world+chapter+craft+menu
print('PASS: registration prop recovery, presentation retry, tracked menu input and racer number 369.')

# Surface footstep playback is wired to gait/physical contact, not a head-distance timer.
assert 'void UpdateFootsteps()' not in chapter and 'CampaignFootsteps/Sand_Footstep_' in chapter and 'NextStepVariant' in chapter
assert 'CampaignChapter.FootPlanted(stepEnd,.10f' in (assets/'EuphoriaVR/Scripts/CampaignTownMotion.cs').read_text()
assert 'CampaignChapter.FootPlanted(stepEnd,.065f' in (assets/'EuphoriaVR/Scripts/EuphoriaPlayerAvatar.cs').read_text()
assert 'contact&&!l.wasContact&&!rig.LegCaptured(i)' in (assets/'EuphoriaVR/Scripts/EuphoriaBalance.cs').read_text()
print('PASS: contact-synchronized player/NPC footsteps, spatial voice pool and optional supplied sand samples.')

# Randomized contact-local punch SFX; unfinished fifth take is not loaded.
assert 'CampaignPunches/Punch_' in chapter and 'NextStepVariant(punchSamples.Count,lastPunch)' in chapter
assert 'if(selected>=0)lastPunch=selected;' in chapter and 'if(!blocked&&punchSamples.Count>0)' in chapter
assert 'AudioSource[] punchVoices=new AudioSource[6]' in chapter and 'if(!voice)return;' in chapter
print('PASS: randomized contact-local punch playback, separate block feedback and bounded audio voices.')

# Adaptive muscle effort, stable recoil, actual-contact support, fatigue-aware rise and hand bracing.
assert 'BuildComplianceGraph()' in rig and 'chainWeights[index,j]' in rig and 'LoadYield(relative,localCompliance[i],fatigue)' in rig
assert 'MuscleDamping(effort,loadStrain[i],localCompliance[i])' in rig and 'RecoilSpring(ref impactGive,ref giveRate' in balance
assert 'SupportCapacity(contacts,tilt,BalanceReserve,reactionEnergy)' in balance and 'bool leftSupport=!rig.LegCaptured(0)&&left' in balance
assert 'PredictedFall(tilt,' in balance and 'ownWeight/Mathf.Max(.35f,supportWeight)' in balance and 'a.contact.WallSupported||a.contact.Grounded' in balance
assert 'Mathf.Lerp(1f,.63f,Fatigue)' in condition and 'Mathf.Lerp(1.30f,.70f,BalanceReserve)' in balance
print('PASS: adaptive muscle load, damped recoil, contact-limited balance, bracing and fatigue-aware recovery.')

# Active-ragdoll stability: bounded forces, smoothed release and support contact invalidation.
assert 'GripYieldStep(gripYield[i],IsLimbHeld(body),dt)' in rig and 'lastDriveFatigue' in rig
assert 'EuphoriaFootContact.StableSurface(surface)' in balance and 'l.airborneSince>=0' in balance and 'l.plant=l.Ankle;swing=-1' in balance
contact_source=(assets/'EuphoriaVR/Scripts/EuphoriaFootContact.cs').read_text()
assert 'CampaignPhysicalProp.SupportsBrace(c.attachedRigidbody)' in contact_source and 'body.transform.TransformPoint(sample.bodyPoint)' in contact_source
assert 'l.contact.Invalidate()' in balance and 'pelvisSupport.Invalidate()' in balance and 'Mathf.Max(effortUntil,Time.time+1.2f)' in condition
print('PASS: active-ragdoll stability guards, contact lifecycle, release ramp, footstep debounce and recovery reseeding.')

# Momentum-driven freefall, delayed protective curl, and physical contact priority.
assert 'UncontrolledFall(grounded,bodyContact,Recovering' in balance and 'FallTimeToContact' in balance and 'FallCoverWeight(fallEta)' in balance
assert 'Falling / shielding head' in balance and 'Falling / scrambling' in balance and 'fallVariation*6.283185f' in balance
assert 'Vector3.Lerp(flail,guard,curl)' in balance and 'Vector3.Lerp(loose,tucked,curl*.85f)' in balance
assert 'if(UpdateFallPose(grounded,pelvisSupport.Grounded||chestSupport.Grounded,tilt,v,dt))return;' in balance
print('PASS: airborne scramble, predicted impact shielding, body-relative curl and contact-priority fall routing.')

# Secure grab constraints and bounded held-only assistance.
assert 'fixture?ConfigurableJointMotion.Free:ConfigurableJointMotion.Locked' in grab_source and 'InverseTransformPoint(hand.GrabPoint)' in grab_source
assert 'joint.massScale=fixture?1f:.55f' in grab_source and 'ApplyGripLift(amount)' in grab_source and 'LiftFraction' in grab_source
assert 'Grab.AssistLift(liftIntent)' in (assets/'EuphoriaVR/Scripts/EuphoriaPhysicalHand.cs').read_text() and 'body.AddForce(-Physics.gravity*body.mass*fraction' in rig
print('PASS: secure palm-aligned grab, fixture isolation, mass-aware tracked follow and bounded held-only assistance.')

# Release interaction and audio robustness checks.
assert 'GripSeat(heldFor)' in grab_source and 'joint.anchor=initialPalmAnchor' in grab_source and 'desiredPalmAnchor' in grab_source
assert 'lastDirt=-1' in chapter and 'if(sand)lastSand=selected;else if(wood)lastWood=selected;else lastDirt=selected;' in chapter
assert 'obstacle.attachedRigidbody!=Body' in hand and 'EuphoriaRig.Finite(rotation.w)' in hand
print('PASS: progressive grip seating, safe tracked input, self-query filtering and audible-only footstep history.')

# First-person wrist closure and interior lining; the original approved coat remains visible.
assert 'ClosedGarmentMesh()' in avatar and 'Closed undershirt lining' in avatar and 'Overlapping sleeve cuff' in avatar
assert 'UpdateWristClosure(i,hasPose,scale)' in avatar and 'UpdateWesternSkin(visible,facing)' in avatar and 'playerSkinRenderer.updateWhenOffscreen=true' in avatar
assert 'if(!torsoVisible)return;' not in avatar and 'arms[i].upper.gameObject.SetActive(true)' in avatar
print('PASS: closed first-person garment lining, continuous wrist overlap and crouch-independent arm updates.')

# NPC clothing continuity across walking and active-ragdoll handoff.
assert 'CreateGarmentCore(bind)' in skin_source and 'TorsoBridgeWeight(height[j])' in skin_source and 'core.bones=bones' in skin_source
assert 'renderer.sharedMesh==garmentCoreMesh' in skin_source and 'lod.ForceLOD(0)' in skin_source
assert 'ConnectedChest(hipOffset,hips.localRotation,chest.localRotation,upperOffset)' in (assets/'EuphoriaVR/Scripts/CampaignTownMotion.cs').read_text()
print('PASS: closed skinned NPC torso lining, connected animated chest and physical handoff retention.')

assert 'if(!lockedDown&&!Incapacitated&&Time.time>quietUntil)' in condition and 'if(Severity<.44f)Incapacitated=false' not in condition
assert 'rig.Balance.AutoGetUp=false;if(!rig.fallen)rig.Fall();return;' in opponent

assert 'new Color(.91f,.875f,.79f)' in world and 'floorRenderer.receiveShadows=true' in world
assert 'Pale coastal sand' in (assets/'Resources/CampaignGround.shader').read_text()

assert 'Left physical registration door' in world and 'Right physical registration door' in world and 'Complete canvas roof and flaps' in world
assert 'RegistrationSurfaceY=ProbeDesk' in world and 'world.OnRegistrationDesk' in chapter
assert 'parent==transform&&FrontierActive?FrontierHeight(x,z)+y:y' in frontier

assert 'CorrectTorsoWeight(vertices[k],weights[k])' in skin_source and 'RepairTorsoWeights(lowMesh)' in skin_source
assert 'FirstPersonSleeveTriangle' in skin_source and 'Dynamic closed tailored sleeve' in avatar and 'UpdateSleeve(i,scale)' in avatar

assert 'Local soft ground contact' in world and 'TrackContact(r,.88f,.72f)' in world

# Sand uses independent packed normal/height texture, bounded stereo parallax and filtered ripple response.
assert 'GenerateCoastalSandDetail' in world and 'SetTexture("_SandGrain",CoastalSandDetail())' in world
sand_shader=(assets/'Resources/CampaignGround.shader').read_text()
assert 'tex2Dgrad(_SandGrain,grainUV+offset,gx,gy)' in sand_shader and 'grainFootprint' in sand_shader and 'rippleShade+microShade+grainTone' in sand_shader
assert 'Coastal sand shader import' in checks and 'Sand has mip-filtered height and normal variation' in checks
print('PASS: dedicated coastal sand height/normal map, bounded near parallax and world-space ripples.')

# Stable world-space porch projection plus a standing-distance sand octave.
porch=(assets/'Resources/CampaignPorchLighting.cginc').read_text()
assert 'CampPorchSunVisibility' in porch and 'CampFacadeOcclusion' in porch and 'distanceToRoof' in porch
assert 'ConfigureCampPorchLighting()' in world and 'CampPorchFootprint' in world
assert 'min(SHADOW_ATTENUATION(i),CampPorchSunVisibility(i.world,l))' in classic and 'CampFacadeOcclusion(i.world,baseNormal)' in classic
assert 'standingUV=i.world.xz*1.45' in sand_shader and 'standingFootprint' in sand_shader and 'tex2Dgrad(_SandGrain,standingUV+standingOffset,sx,sy)' in sand_shader
print('PASS: local porch shading, stronger directional shadow and standing-distance sand relief.')

# Camp-wide shared material tiers: preserve authored UVs and use a single bounded close parallax step.
assert 'ConfigureCampMaterialRelief(material,classic)' in world and 'CampPlainDetail()' in world
assert 'CampMaterialRelief(string label,float metallic,bool hasDetail)' in world
assert '_CampRelief' in classic and 'nearFade=(1-smoothstep(9,49,eyeDistance2))' in classic
assert 'tex2Dgrad(_SurfaceDetail,detailUV+shift,detailDX,detailDY)' in classic and 'if(_CampDetailOnly<.5)paintUV+=shift;' in classic
assert 'timberRelief.y>fabricRelief.y&&metalRelief.y==0' in checks
print('PASS: shared environment relief tiers and bounded near-only parallax.')
