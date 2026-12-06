"""Offline geometry tests of the exact approved architecture collision meshes.
These rays are conservative sampling checks, not a substitute for Unity physics."""
import gzip
import math
import struct
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ARCHIVE = ROOT / "Tools/ApprovedArt/WesternEnvironments.zip"
PREFIX = "Assets/EuphoriaVR/Resources/ApprovedArt/"

def read_triangles(archive, name):
    data = gzip.decompress(archive.read(PREFIX + name + "_collision.bytes"))
    magic, n, k = struct.unpack_from("<4sII", data)
    assert magic == b"EC01" and k % 3 == 0
    assert len(data) == 12 + n * 12 + k * 4
    vertices = list(struct.iter_unpack("<3f", data[12:12+n*12]))
    assert all(math.isfinite(x) for v in vertices for x in v)
    ids = [x[0] for x in struct.iter_unpack("<i", data[12+n*12:])]
    assert all(0 <= i < n for i in ids)
    return [(vertices[ids[i]], vertices[ids[i+1]], vertices[ids[i+2]])
            for i in range(0, k, 3)]

def projected(triangles, axis):
    # Precompute barycentric coefficients and 2D bounds perpendicular to the ray.
    u, v = [i for i in range(3) if i != axis]
    out = []
    for a, b, c in triangles:
        ux, uy = b[u]-a[u], b[v]-a[v]
        vx, vy = c[u]-a[u], c[v]-a[v]
        det = ux*vy-uy*vx
        if abs(det) <= 1e-10:
            continue
        out.append((min(a[u],b[u],c[u]),max(a[u],b[u],c[u]),
                    min(a[v],b[v],c[v]),max(a[v],b[v],c[v]),
                    a[u],a[v],a[axis],ux,uy,vx,vy,1/det,
                    b[axis]-a[axis],c[axis]-a[axis]))
    return out

def intersections(projection, x, y):
    result = []
    for xmin,xmax,ymin,ymax,ax,ay,az,ux,uy,vx,vy,inv,dz1,dz2 in projection:
        if not (xmin-1e-5 <= x <= xmax+1e-5 and ymin-1e-5 <= y <= ymax+1e-5):
            continue
        px,py=x-ax,y-ay
        b=(px*vy-py*vx)*inv
        c=(ux*py-uy*px)*inv
        if b>=-1e-5 and c>=-1e-5 and b+c<=1.00001:
            result.append(az+b*dz1+c*dz2)
    return result

def check_route(tris, name, end):
    floor=projected(tris,1)
    wall=projected(tris,2)
    steps=max(1,math.ceil(end/.10))
    for k in range(steps+1):
        z=end*k/steps
        for x in (-.22,0,.22):
            surfaces=[y for y in intersections(floor,x,z) if -.20<=y<=.35]
            assert surfaces, (name,"missing floor",x,z)
            assert abs(max(surfaces))<.05,(name,"floor height",x,z,max(surfaces))
    for x in (-.22,0,.22):
        for y in (.24,.60,1.0,1.4,1.8):
            blockers=[z for z in intersections(wall,x,y) if -.20<=z<=end]
            assert not blockers,(name,"blocked mission corridor",x,y,blockers)
    return floor

def main():
    with zipfile.ZipFile(ARCHIVE) as archive:
        camp=check_route(read_triangles(archive,"env_race_camp"),"registration",4.25)
        check_route(read_triangles(archive,"env_flashback_town"),"flashback",16.5)
        check_route(read_triangles(archive,"env_coastal_title"),"title spawn",0)
        for x,z in ((-.10,4.83),(.24,4.84),(.24,5.18)):
            top=max(y for y in intersections(camp,x,z) if y<2.65)
            assert abs(top-1.03)<.005,("registration counter",x,z,top)
        floor=max(y for y in intersections(camp,0,5.85) if y<.35)
        assert abs(floor)<.05,"clerk floor"
    print("PASS: sampled architecture clearance, continuous mission floors, 1.030 m registration counter and pencil slide support.")
    print("Dynamic props, player capsule contacts and actual Quest performance still require Unity testing.")

if __name__=="__main__":
    main()
