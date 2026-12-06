"""Offline asset preview: approved AC02 mesh, atlas, weights and MO02 poses.
Not Unity gameplay; no active ragdoll physics or gameplay controller is executed.
"""
from pathlib import Path
import gzip, io, struct, zipfile, hashlib, json
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'preview-output'
OUT.mkdir(exist_ok=True)
ROLES=['Rider','Clerk','Stranger','Deputy']
PREFIX='Assets/EuphoriaVR/Resources/ApprovedActors/'
SIZE=480
def read_string(f):
    n=0; shift=0
    while True:
        c=f.read(1)[0]; n|=(c&127)<<shift
        if not c&128: break
        shift+=7
    return f.read(n).decode('utf-8')
def arr(f,dtype,n):
    return np.frombuffer(f.read(np.dtype(dtype).itemsize*n),dtype=dtype,count=n).copy()
def load(role):
    raw=b''.join(p.read_bytes() for p in sorted((ROOT/'Tools/ApprovedArt').glob(role+'.zip.part*')))
    with zipfile.ZipFile(io.BytesIO(raw)) as z:
        f=io.BytesIO(gzip.decompress(z.read(PREFIX+role+'.bytes')))
        magic,n,k=struct.unpack('<4sII',f.read(12)); assert magic==b'AC02'
        v=arr(f,'<f4',n*3).reshape(n,3); norm=arr(f,'<f4',n*3).reshape(n,3)
        uv=arr(f,'<f4',n*2).reshape(n,2); tile=arr(f,'u1',n*2).reshape(n,2)
        bone=arr(f,'u1',n*4).reshape(n,4); weight=arr(f,'<f4',n*4).reshape(n,4)
        tri=arr(f,'<u2',k).reshape(-1,3)
        texture=np.asarray(Image.open(io.BytesIO(z.read(PREFIX+role+'_Albedo.png'))).convert('RGB'))
        uvface=uv[tri].mean(axis=1); tileface=tile[tri[:,0]]
        xy=(tileface+.015625+np.mod(uvface,1)*.96875)/np.array([8,4])
        tx=np.clip((xy[:,0]*texture.shape[1]).astype(int),0,texture.shape[1]-1)
        ty=np.clip(((1-xy[:,1])*texture.shape[0]).astype(int),0,texture.shape[0]-1)
        colors=texture[ty,tx].astype(float)
        f=io.BytesIO(gzip.decompress(z.read(PREFIX+role+'_Motion.bytes')))
        magic,count=struct.unpack('<4sI',f.read(8)); assert magic==b'MO02' and count==21
        rest=arr(f,'<f4',45).reshape(15,3); clips={}
        for _ in range(count):
            name=read_string(f); count_frames=struct.unpack('<I',f.read(4))[0]
            ts=arr(f,'<f4',count_frames); pose=arr(f,'<f4',count_frames*15*7).reshape(count_frames,15,7)
            clips[name]=(ts,pose)
        assert not f.read(1)
    return dict(role=role,v=v,norm=norm,bone=bone,weight=weight,tri=tri,colors=colors,rest=rest,clips=clips,sha=hashlib.sha256(raw).hexdigest())
def rotate(q,v):
    t=2*np.cross(q[...,:3],v)
    return v+q[...,3:4]*t+np.cross(q[...,:3],t)
def skin(a,pose):
    if pose is None: return a['v'],a['norm']
    b=a['bone']; w=a['weight'][...,None]; q=pose[b,3:]
    local=a['v'][:,None,:]-a['rest'][b]
    vv=(w*(rotate(q,local)+pose[b,:3])).sum(axis=1)
    nn=(w*rotate(q,np.broadcast_to(a['norm'][:,None,:],local.shape))).sum(axis=1)
    return vv,nn
def pose_at(clip,t):
    ts,poses=clip
    i=int(np.clip(np.searchsorted(ts,t),1,len(ts)-1)); u=float(np.clip((t-ts[i-1])/(ts[i]-ts[i-1]),0,1))
    a,b=poses[i-1],poses[i]
    p=a*(1-u)+b*u
    q0=a[:,3:]; q1=b[:,3:].copy()
    q1[(q0*q1).sum(1)<0]*=-1
    q=q0*(1-u)+q1*u
    p[:,3:]=q/np.maximum(np.linalg.norm(q,axis=1,keepdims=True),1e-8)
    return p
def camera(yaw):
    y=np.deg2rad(yaw)
    eye=np.array([np.sin(y),.065,np.cos(y)])
    eye/=np.linalg.norm(eye)
    right=np.cross([0,1,0],eye);right/=np.linalg.norm(right)
    up=np.cross(eye,right)
    return np.stack([right,up,eye],axis=1)
def render(a,pose=None,yaw=27,scale=207):
    vv,nn=skin(a,pose); cam=camera(yaw); xyz=vv@cam
    im=Image.new('RGB',(SIZE,SIZE),(231,229,222)); d=ImageDraw.Draw(im)
    # A restrained neutral studio ground, no fictitious scene geometry.
    d.ellipse((116,424,364,453),fill=(201,198,188))
    center=np.array([SIZE/2,434.])
    xy=xyz[:,:2]*np.array([scale,-scale])+center
    tri=a['tri']; dep=xyz[tri,2].mean(axis=1)
    normals=nn[tri].mean(axis=1)
    normals/=np.maximum(np.linalg.norm(normals,axis=1,keepdims=True),1e-7)
    light=np.array([-.35,.78,.52]);light/=np.linalg.norm(light)
    shade=.48+.48*np.maximum(normals@light,0)+.10*np.maximum(normals@np.array([.8,.2,-.3]),0)
    rgb=np.clip(a['colors']*shade[:,None],0,255).astype(np.uint8)
    polygons=np.round(xy[tri]).astype(int)
    for i in np.argsort(dep):
        p=polygons[i]
        if p[:,0].max()<0 or p[:,0].min()>=SIZE or p[:,1].max()<0 or p[:,1].min()>=SIZE: continue
        d.polygon([tuple(p[0]),tuple(p[1]),tuple(p[2])],fill=tuple(map(int,rgb[i])))
    return im
def gif(a,name,yaw=27):
    clip=a['clips'][name]; ts,_=clip
    duration=float(ts[-1]-ts[0])
    frames=max(12,min(40,round(duration*18)))
    times=np.linspace(ts[0],ts[-1],frames,endpoint=True)
    ims=[render(a,pose_at(clip,float(t)),yaw) for t in times]
    out=OUT/(a['role'].lower()+'_'+name.lower()+'.gif')
    ims[0].save(out,save_all=True,append_images=ims[1:],duration=max(40,round(duration*1000/max(1,frames-1))),loop=0,disposal=2)
    with Image.open(out) as check: assert check.n_frames>=2
    return dict(file=out.name,role=a['role'],clip=name,duration=duration,frames=frames)
def main():
    actors={r:load(r) for r in ROLES}
    sheet=Image.new('RGB',(SIZE*2,(SIZE+34)*2),(231,229,222)); d=ImageDraw.Draw(sheet)
    for j,r in enumerate(ROLES):
        x=(j%2)*SIZE;y=(j//2)*(SIZE+34)
        sheet.paste(render(actors[r]),(x,y+34))
        d.text((x+20,y+10),r,fill=(42,38,32),font=ImageFont.load_default(size=18))
    sheet.save(OUT/'approved_cast.png')
    movies=[]
    for role,name,yaw in [('Stranger','Guard_Bounce',25),('Stranger','Left_Jab',35),('Stranger','Right_Cross',35),('Stranger','Stumble_Back',45),('Stranger','Crouch_Recovery',40),('Rider','Walk',60),('Deputy','Run',65),('Clerk','Talk_Explain',25)]:
        movies.append(gif(actors[role],name,yaw))
    (OUT/'manifest.json').write_text(json.dumps({'type':'Original archived asset playback, not Unity gameplay','source_revision':'4f9bc0ad02afd4d8a78c7eeb87dd1a73d08aa28d','actor_archive_sha256':{r:a['sha'] for r,a in actors.items()},'animations':movies},indent=2))
    print('Generated',len(movies),'GIFs and approved cast sheet')
if __name__=='__main__':main()
