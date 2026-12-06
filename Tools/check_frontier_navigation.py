"""Verify destination connectivity and every grid edge against actual map collision proxies."""
import json, math
from pathlib import Path
from collections import deque
root=Path(__file__).resolve().parents[1]/"Assets/EuphoriaVR/Resources"
g=json.loads((root/"FrontierNavigation.json").read_text())
d=json.loads((root/"FrontierTown.json").read_text())
w,h=g["w"],g["h"];dirs=[(1,0),(-1,0),(0,1),(0,-1)]
for ph in (1,2):
    rows=g[f"rows{ph}"];edges=g[f"edges{ph}"];dest=g[f"destinations{ph}"]
    assert len(rows)==len(edges)==h and all(len(r)==w for r in rows+edges)
    solids=[]
    for p in d["parts"]:
        if not p["solid"] or p["phase"] not in (0,ph) or p["y"]+p["b"]/2<.14 or p["y"]-p["b"]/2>1.90:continue
        r=math.radians(p["ry"]);solids.append((p["x"],p["z"],p["a"]/2+.36,p["c"]/2+.36,math.cos(r),math.sin(r),math.hypot(p["a"],p["c"])/2+.6))
    # Spatial buckets keep the exhaustive check cheap.
    buckets={}
    for a in solids:
        for x in range(math.floor((a[0]-a[6])/4),math.floor((a[0]+a[6])/4)+1):
            for z in range(math.floor((a[1]-a[6])/4),math.floor((a[1]+a[6])/4)+1):buckets.setdefault((x,z),[]).append(a)
    def blocked(x,z):
        for px,pz,a,c,co,si,r in buckets.get((math.floor(x/4),math.floor(z/4)),[]):
            dx=x-px;dz=z-pz
            if abs(dx*co-dz*si)<a and abs(dx*si+dz*co)<c:return True
        return False
    links=0
    for z in range(h):
        for x in range(w):
            mask=int(edges[z][x],16)
            if mask:assert rows[z][x]=="."
            for i,(dx,dz) in enumerate(dirs):
                if not mask&(1<<i):continue
                xx=x+dx;zz=z+dz
                assert 0<=xx<w and 0<=zz<h and rows[zz][xx]=="." and int(edges[zz][xx],16)&(1<<(i^1))
                if i in (0,2):
                    for t in (.25,.5,.75):assert not blocked(g["x"]+x+dx*t,g["z"]+z+dz*t),(ph,x,z,t)
                    links+=1
    seen={dest[0]};q=deque(seen)
    while q:
        n=q.popleft();x=n%w;z=n//w
        for i,(dx,dz) in enumerate(dirs):
            if int(edges[z][x],16)&(1<<i):
                k=n+dx+dz*w
                if k not in seen:seen.add(k);q.append(k)
    assert set(dest)<=seen and len(dest)==27 and len(seen)>7000
    print(f"PASS: phase {ph}, {len(seen)} reachable cells, {links} checked undirected edges, {len(dest)} mutually reachable destinations.")
