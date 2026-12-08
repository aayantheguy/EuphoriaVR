"""Check the actual new authored layout, not the old architecture archive."""
import json, math, collections
from pathlib import Path
root=Path(__file__).resolve().parents[1]
p=json.loads((root/'Assets/EuphoriaVR/Resources/FrontierLayout.json').read_text())
bs=p['buildings']; roads=p['roads']; points={v['id']:v for v in p['points']}
def rect(b):
    w,d=(b['d'],b['w']) if abs(b['yaw'])%180==90 else (b['w'],b['d'])
    return (b['x']-w/2,b['z']-d/2,b['x']+w/2,b['z']+d/2)
def inside(x,z,r,pad=0):
    return r[0]-pad<x<r[2]+pad and r[1]-pad<z<r[3]+pad
def blocked(x,z,pad=.45,ignore=None):
    return any(b['id']!=ignore and inside(x,z,rect(b),pad) for b in bs)
def sample(a,b,step=.25):
    n=max(1,math.ceil(math.dist(a,b)/step))
    return [(a[0]+(b[0]-a[0])*i/n,a[1]+(b[1]-a[1])*i/n) for i in range(n+1)]
assert len(bs)>=28 and len({b['id'] for b in bs})==len(bs)
assert len({b['district'] for b in bs})>=7 and len({b['roof'] for b in bs})>=4
assert sum(b['open'] for b in bs)>=16
area=(p['maxX']-p['minX'])*(p['maxZ']-p['minZ'])
assert area>=14000
for i,b in enumerate(bs):
    a=rect(b)
    assert p['minX']<=a[0]<a[2]<=p['maxX'] and p['minZ']<=a[1]<a[3]<=p['maxZ'], b['id']
    assert b['yaw'] in (-90,0,90,180) and b['w']>=5 and b['d']>=(4.8 if b['id']=='registration' else 5) and b['h']>=3
    for other in bs[i+1:]:
        c=rect(other)
        assert min(a[2],c[2])<=max(a[0],c[0]) or min(a[3],c[3])<=max(a[1],c[1]),(b['id'],other['id'])
    if b['open']:
        yaw=math.radians(b['yaw']);front=(-math.sin(yaw),-math.cos(yaw))
        outside=(b['x']+front[0]*(b['d']/2+1.6),b['z']+front[1]*(b['d']/2+1.6))
        assert not blocked(*outside,.45,ignore=b['id']), ('door approach',b['id'],outside)
for r in roads:
    assert r['width']>=5
    for x,z in sample((r['x1'],r['z1']),(r['x2'],r['z2'])):
        assert not blocked(x,z,.65),('street centerline',r['id'],x,z)
# Multi-stop A* can detour around buildings: validate authored destinations, not the obsolete straight-line stroll.
for a in p['actors']:
    assert len(a['stops'])>=3 and (a['x'],a['z'])==(a['stops'][0]['x'],a['stops'][0]['z'])
    for stop in a['stops']:
        x,z=stop['x'],stop['z']
        assert p['minX']<x<p['maxX'] and p['minZ']<z<p['maxZ']
        assert not blocked(x,z,.30),('civilian destination',a['id'],x,z)
        assert 3<=stop['dwell']<=22
def flood(start):
    start=tuple(round(t) for t in start);q=collections.deque([start]);seen={start}
    while q:
        x,z=q.popleft()
        for v in [(x+1,z),(x-1,z),(x,z+1),(x,z-1)]:
            if v in seen or not(p['minX']<=v[0]<=p['maxX'] and p['minZ']<=v[1]<=p['maxZ']) or blocked(*v,.45):continue
            seen.add(v);q.append(v)
    return seen
def xy(id):return (points[id]['x'],points[id]['z'])
for start in ('race_spawn','flashback_spawn'):
    seen=flood(xy(start))
    for target in ('stranger','escape','lookout'):
        assert tuple(round(t) for t in xy(target)) in seen,(start,target)
    assert (0,2) in seen,('registration door',start)
    assert len(seen)>7000,('connected outdoor cells',start,len(seen))
seen=flood(xy('race_spawn'))
for a in p['actors']:
    for stop in a['stops']:
        x,z=stop['x'],stop['z']
        assert any((ix,iz) in seen and math.dist((x,z),(ix,iz))<=1.6 for ix in range(round(x)-1,round(x)+2) for iz in range(round(z)-1,round(z)+2)),('unreachable outdoor destination',a['id'],x,z)
print(f'PASS: {len(bs)} individually located buildings; {sum(b["open"] for b in bs)} planned accessible interiors; {len(roads)} intersecting streets; {len(p["actors"])} ambient placements; {area:,} square metres of bounded playable layout.')
print('PASS: footprint separation, conservative door approaches, outdoor connectivity and scheduled civilian destination checks. NOT a runtime or visual test.')
