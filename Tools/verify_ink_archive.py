from pathlib import Path
import hashlib, io, json, zipfile, gzip, struct
parts=sorted(Path('Tools/InkCast').glob('InkCast.zip.part*'))
assert len(parts)==30
assert [p.name for p in parts]==[f'InkCast.zip.part{i:03d}' for i in range(30)]
assert [p.stat().st_size for p in parts]==[1350000]*29+[1077924]
data=b''.join(p.read_bytes() for p in parts)
assert len(data)==40227924
assert hashlib.sha256(data).hexdigest()=='9219522ef266d01f02b6497f36d57594f71b850c035c17795bed2aaab61ac1c3'
folder='Assets/EuphoriaVR/Resources/InkActors/'
with zipfile.ZipFile(io.BytesIO(data)) as z:
    assert z.testzip() is None
    m=json.loads(z.read(folder+'InkCastManifest.json'))
    assert m['format']=='IK01'
    assert set(m['roles'])=={'ShadowRider','Marshal','Gambler','Rancher','Prospector','Gunslinger','Clerk'}
    expected={folder+role+s for role in m['roles'] for s in ('.bytes','_Low.bytes','_Albedo.png','_Detail.png')}
    expected.update(folder+s for s in ('InkCastManifest.json','PlayerHandSkin.png','PlayerHand_Detail.png'))
    expected.update(p+'.meta' for p in list(expected))
    expected.update((folder.rstrip('/')+'.meta','INSTALL.txt'))
    assert set(z.namelist())==expected and len(z.namelist())==len(expected)
    for role, levels in m['roles'].items():
        for level, suffix in [('high','.bytes'),('low','_Low.bytes')]:
            raw=z.read(folder+role+suffix)
            assert hashlib.sha256(raw).hexdigest()==levels[level]['sha256']
            magic,n,a,b=struct.unpack_from('<4siii',gzip.decompress(raw))
            assert magic==b'IK01' and n==levels[level]['vertices']
            assert a==levels[level]['base_triangles']*3 and b==levels[level]['outline_triangles']*3
    for p in expected:
        if p.endswith('.png'): assert z.read(p).startswith(b'\x89PNG\r\n\x1a\n')
print('PASS: exact 40,227,924-byte archive; seven characters and fourteen validated mesh LODs.')
