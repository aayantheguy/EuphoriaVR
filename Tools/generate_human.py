"""Original implicit-surface human mesh. Requires numpy, scipy, scikit-image.
Produces a binary Unity TextAsset with positions, normals, weights and submesh indices.
Coordinates in metres; no third-party art assets.
"""
from pathlib import Path
import numpy as np, struct
from scipy.spatial import cKDTree
from skimage.measure import marching_cubes
ROOT=Path(__file__).resolve().parents[1]
# Physics reference centers are exactly the midpoint of EuphoriaRig.Part endpoints.
names=['Pelvis','Chest','Head']+[s+' '+n for s in ('Left','Right') for n in ('Upper Arm','Forearm','Hand','Thigh','Shin','Foot')]
segments=[((0,.89,0),(0,1.11,0)),((0,1.11,0),(0,1.47,0)),((0,1.47,0),(0,1.79,0))]
for s in (-1,1):
 sh=(s*.19,1.43,0);el=(s*.33,1.16,0);wr=(s*.36,.91,.025);hi=(s*.11,.96,0);kn=(s*.13,.53,.015);an=(s*.14,.10,0)
 segments += [(sh,el),(el,wr),(wr,(s*.36,.76,.045)),(hi,kn),(kn,an),(an,(s*.14,.085,.19))]
# Field: rounded elliptical segments, shaped anatomical masses, smooth intersections.
step=.0105
lo=np.array([-.49,-.015,-.19]); hi=np.array([.49,1.88,.28]); axes=[np.arange(a,b+step,step,dtype=np.float32) for a,b in zip(lo,hi)]
X,Y,Z=np.meshgrid(*axes,indexing='ij',sparse=True)
shape=tuple(len(a) for a in axes); field=np.full(shape,10,np.float32); tags=np.zeros(shape,np.uint8); nearest=np.full(shape,10,np.float32)
# material IDs 0 skin, 1 shirt, 2 trousers, 3 shoes, 4 hair, 5 eyes
parts=[]
def ell(center,radii,bone,mat,blend=.023,angle=0):
 global field,tags,nearest
 x=X-center[0]; y=Y-center[1]; z=Z-center[2]; a=np.deg2rad(angle); xx=x*np.cos(a)+y*np.sin(a); yy=-x*np.sin(a)+y*np.cos(a)
 d=(np.sqrt((xx/radii[0])**2+(yy/radii[1])**2+(z/radii[2])**2)-1)*min(radii)
 h=np.clip(.5+.5*(d-field)/blend,0,1);field=(d*(1-h)+field*h)-blend*h*(1-h)
 mask=d<nearest;tags[mask]=mat;nearest=np.minimum(nearest,d)
 parts.append((center,radii,bone,mat,angle))
def limb(a,b,rw,rd,bone,mat,blend=.021,extend=.025):
 a=np.array(a);b=np.array(b); v=b-a; c=(a+b)/2; angle=-np.rad2deg(np.arctan2(v[0],v[1]));ell(c,(rw,np.linalg.norm(v)/2+extend,rd),bone,mat,blend,angle)
ell((0,.995,-.006),(.156,.152,.111),0,2);ell((0,1.15,-.009),(.159,.19,.104),1,1);ell((0,1.31,-.008),(.213,.185,.117),1,1);ell((0,1.405,-.009),(.221,.083,.105),1,1)
ell((0,1.47,0),(.068,.105,.067),2,0,.016);ell((0,1.62,.006),(.091,.126,.100),2,0,.019);ell((0,1.576,.037),(.073,.067,.079),2,0,.017);ell((0,1.54,.048),(.05,.039,.063),2,0,.014);ell((0,1.635,.109),(.018,.039,.025),2,0,.010)
for s in (-1,1):
 ell((s*.088,1.628,.002),(.018,.033,.021),2,0,.010);ell((s*.050,1.609,.067),(.036,.046,.042),2,0,.012)
 # eye/brow inset on face; small ellipsoids rather than floating eyeballs
 ell((s*.036,1.66,.091),(.017,.008,.009),2,5,.002)
ell((0,1.714,-.006),(.096,.055,.100),2,4,.010);ell((0,1.679,-.059),(.092,.085,.047),2,4,.010)
for i,s in enumerate((-1,1)):
 b=3+i*6; sh,el=segments[b];_,wr=segments[b+1];_,tip=segments[b+2];hi,kn=segments[b+3];_,an=segments[b+4]
 ell(sh,(.086,.086,.082),b,1);mid=tuple(np.array(sh)*.60+np.array(el)*.40);limb(sh,mid,.080,.075,b,1);limb(mid,el,.062,.059,b,0);ell(el,(.056,.066,.055),b+1,0,.018);limb(el,wr,.052,.048,b+1,0,.018);ell(wr,(.034,.042,.030),b+2,0,.012);ell((s*.363,.839,.034),(.040,.071,.029),b+2,0,.011);ell((s*.326,.858,.043),(.019,.037,.022),b+2,0,.008)
 ell(hi,(.092,.113,.093),b+3,2);limb(hi,kn,.090,.092,b+3,2);ell(kn,(.067,.076,.071),b+4,2);limb(kn,an,.068,.063,b+4,2,.022);ell((s*.14,.17,.001),(.047,.088,.048),b+4,2,.014);ell((s*.14,.085,.075),(.064,.077,.133),b+5,3,.013);ell((s*.14,.045,.083),(.066,.035,.135),b+5,3,.010)
v,f,normal,_=marching_cubes(field,0,spacing=(step,)*3,allow_degenerate=False);v+=lo
# Ensure outward winding by comparing triangle cross products to gradient normals.
# skimage normals point toward decreasing values; field inside is negative, so reverse normals.
normal=-normal
cross=np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]); score=np.sum(cross*normal[f[:,0]])
if score<0:f=f[:,[0,2,1]]
# Unity uses clockwise front faces; reverse outward CCW mathematical winding when imported into left-handed coordinates.
# Mesh normals remain physically outward. Unity's procedural mesh examples use clockwise winding viewed from the outside.
# In numeric XYZ, an outward cross product is Unity's expected winding (left-hand world camera view).
# Keep cross products aligned with normals; Unity RecalculateNormals uses the same index order.
idx=np.clip(np.rint((v-lo)/step).astype(int),0,np.array(shape)-1);vm=tags[idx[:,0],idx[:,1],idx[:,2]]
# Skinning: distance to anatomically relevant segment centerlines; narrow weights near joints.
d=[]
for a,b in segments:
 a=np.array(a);b=np.array(b);ab=b-a;t=np.clip(((v-a)*ab).sum(1)/(ab@ab),0,1);d.append(np.linalg.norm(v-(a+t[:,None]*ab),axis=1))
d=np.array(d).T; order=np.argsort(d,axis=1)[:,:4]; dist=np.take_along_axis(d,order,axis=1);w=np.exp(-(dist-dist[:,0,None])/.034);w[dist-dist[:,0,None]>.115]=0;w/=w.sum(1,keepdims=True)
# Material per triangle: majority vertex tag, with centroid fallback for mixed faces.
fm=vm[f];cent=np.clip(np.rint((v[f].mean(1)-lo)/step).astype(int),0,np.array(shape)-1);m=tags[cent[:,0],cent[:,1],cent[:,2]];m=np.where(fm[:,0]==fm[:,1],fm[:,0],np.where(fm[:,1]==fm[:,2],fm[:,1],np.where(fm[:,0]==fm[:,2],fm[:,0],m)))
path=ROOT/'Assets/EuphoriaVR/Resources/EuphoriaHuman.bytes'
with path.open('wb') as out:
 out.write(struct.pack('<4sIII',b'EH08',len(v),len(names),6));out.write(v.astype('<f4').tobytes());out.write(normal.astype('<f4').tobytes());out.write(order.astype('<i4').tobytes());out.write(w.astype('<f4').tobytes());
 for i in range(6):
  ff=f[m==i].astype('<i4');out.write(struct.pack('<I',ff.size));out.write(ff.tobytes())
print(len(v),'vertices',len(f),'triangles',path.stat().st_size,'bytes; outward score',abs(score))
# Optional offline preview data; the Unity asset above is the authoritative mesh.
if '--preview' in __import__('sys').argv: np.savez(ROOT/'Tools'/'human_preview.npz',v=v,f=f,m=m,n=normal)
