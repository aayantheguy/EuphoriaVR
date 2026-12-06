"""Sample clearance against the exact new world manifest, not a concept drawing."""
from pathlib import Path
import json, math
p=Path(__file__).resolve().parents[1]/"Assets/EuphoriaVR/Resources/FrontierTown.json"
assert p.exists(), "new frontier manifest absent"
d=json.loads(p.read_text())
assert d["bounds"]==[-47,-24,47,82]
assert len(d["lots"])>=18 and len(set(l["kind"] for l in d["lots"]))>=10
assert len(d["parts"])>=1000 and len(d["signs"])>=24
assert all(q["a"]>0 and q["b"]>0 and q["c"]>0 and all(math.isfinite(q[k]) for k in ("x","y","z","a","b","c","rx","ry","rz")) for q in d["parts"])
def blocked(x,z,phase):
    for q in d["parts"]:
        if not q["solid"] or q["phase"] not in (0,phase) or q["y"]+q["b"]/2<.16 or q["y"]-q["b"]/2>1.78: continue
        r=math.radians(q["ry"]); dx=x-q["x"]; dz=z-q["z"]
        if abs(dx*math.cos(r)-dz*math.sin(r))<q["a"]/2+.24 and abs(dx*math.sin(r)+dz*math.cos(r))<q["c"]/2+.24: return q["n"]
count=0
for route in d["routes"]:
    for a,b in zip(route["points"],route["points"][1:]):
        n=max(1,math.ceil(math.dist(a,b)/.25))
        for j in range(n+1):
            x=a[0]+(b[0]-a[0])*j/n; z=a[1]+(b[1]-a[1])*j/n
            assert not blocked(x,z,route["phase"]), (route["name"],x,z,blocked(x,z,route["phase"]))
            count+=1
counter=next(q for q in d["parts"] if q["n"]=="Registration / counter top")
assert abs(counter["y"]+counter["b"]/2-1.03)<1e-5 and counter["solid"] and counter["phase"]==1
print(f'PASS: {len(d["lots"])} authored lots, {len(d["parts"])} parts, {count} route samples, registration counter height. No Unity physics or render quality tested.')

# Every civilian stroll and every declared entrance must be clear in its own date.
def clear_segment(a,b,phase,step=.25):
    n=max(1,math.ceil(math.dist(a,b)/step))
    for j in range(n+1):
        x=a[0]+(b[0]-a[0])*j/n; z=a[1]+(b[1]-a[1])*j/n
        assert not blocked(x,z,phase),(x,z,phase,blocked(x,z,phase))
for person in d["people"]:
    for phase in ([person["phase"]] if person["phase"] else [1,2]):
        clear_segment((person["x"],person["z"]),(person["x"]+person["dx"],person["z"]+person["dz"]),phase)
for lot in d["lots"]:
    angle=math.radians(lot["yaw"])
    def point(z): return lot["x"]+z*math.sin(angle),lot["z"]+z*math.cos(angle)
    for phase in ([lot["phase"]] if lot["phase"] else [1,2]):
        clear_segment(point(-lot["d"]/2-2.1),point(-lot["d"]/2+1.5),phase,.1)
for horse in d["horses"]:
    for phase in ([horse["phase"]] if horse["phase"] else [1,2]):
        assert not blocked(horse["x"],horse["z"],phase),("horse",horse,phase)
print("PASS: civilian routes, authored doorway approaches, horse marker clearance.")

# Original custom geometry is loaded by the world; validate indices and triangles.
mesh_file=p.with_name("FrontierMeshes.json")
models=json.loads(mesh_file.read_text())["models"]
assert len(models)==18
assert sum(q["shape"]>=5 for q in d["parts"])>=200
assert all(0<=q["shape"]<5+len(models) for q in d["parts"])
for m in models:
    xyz=m["xyz"]; tri=m["tri"]; uv=m["uv"]; n=len(xyz)//3
    assert len(xyz)%3==0 and len(uv)==2*n and len(tri)%3==0 and all(math.isfinite(x) for x in xyz+uv)
    assert min(tri)>=0 and max(tri)<n and len(tri)>3
    for i in range(0,len(tri),3):
        a,b,c=(xyz[tri[j]*3:tri[j]*3+3] for j in range(i,i+3))
        u=[b[k]-a[k] for k in range(3)];v=[c[k]-a[k] for k in range(3)]
        cr=[u[1]*v[2]-u[2]*v[1],u[2]*v[0]-u[0]*v[2],u[0]*v[1]-u[1]*v[0]]
        assert sum(t*t for t in cr)>1e-15,(m["name"],i)
print(f'PASS: {len(models)} custom mesh models, {sum(len(m["tri"])//3 for m in models)} source triangles; valid geometry and references.')

architecture=[json.loads(f.read_text()) for f in sorted(p.with_name("FrontierBuildings").glob("Lot*.json"))]
assert len(architecture)==20 and len({l["style"] for l in architecture})>=8
assert all(any(a["name"]==l["name"] for a in architecture) for l in d["lots"])
assert all(q.get("hidden",False) for q in d["parts"] if q["n"].split(" / ")[-1]=="rear wall")
for a in architecture:
    for m in a["meshes"]:
        xyz=m["xyz"];tri=m["tri"];uv=m["uv"]
        assert len(xyz)%3==0 and len(uv)==len(xyz)//3*2 and len(tri)%3==0 and len(tri)>0
        assert min(tri)>=0 and max(tri)<len(xyz)//3 and all(math.isfinite(v) for v in xyz+uv)
        for i in range(0,len(tri),3):
            v=[xyz[tri[j]*3:tri[j]*3+3] for j in range(i,i+3)]
            u=[v[1][k]-v[0][k] for k in range(3)];w=[v[2][k]-v[0][k] for k in range(3)]
            cr=[u[1]*w[2]-u[2]*w[1],u[2]*w[0]-u[0]*w[2],u[0]*w[1]-u[1]*w[0]]
            assert sum(t*t for t in cr)>1e-12,(a["name"],m["m"],i)
print("PASS: 19 individually authored architecture meshes and rolling outskirts; original collider clearances preserved.")
