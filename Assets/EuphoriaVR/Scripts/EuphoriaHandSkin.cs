using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace EuphoriaVR {
    // Continuous implicit rest surface. The existing collider skeleton owns all motion.
    public sealed class EuphoriaHandSkin : MonoBehaviour {
        struct Segment {
            public Vector3 a,b;public float ra,rb,length;public int bone,digit,joint;
            public float Distance(Vector3 p,out float t){
                Vector3 d=b-a;t=Mathf.Clamp01(Vector3.Dot(p-a,d)/Mathf.Max(1e-8f,d.sqrMagnitude));
                return (p-a-d*t).magnitude-Mathf.Lerp(ra,rb,t);
            }
        }
        readonly List<Segment> segments=new();
        readonly List<Vector3> vertices=new();
        readonly List<BoneWeight> weights=new();
        readonly List<Vector2> uv=new();
        readonly List<int> skinTriangles=new(),nailTriangles=new();
        readonly Dictionary<ulong,int> edges=new();
        Transform[] skinBones;Mesh mesh,inkMesh;SkinnedMeshRenderer handRenderer;Material skinMaterial,nailMaterial,inkMaterial;
        Vector3[] points;float[] field;int nx,ny,nz;float handedness;
        static readonly int[,] Tets={{0,5,1,6},{0,1,2,6},{0,2,3,6},{0,3,7,6},{0,7,4,6},{0,4,5,6}};
        static float Ellipsoid(Vector3 p,Vector3 c,Vector3 r){
            Vector3 q=p-c;float k=new Vector3(q.x/r.x,q.y/r.y,q.z/r.z).magnitude;
            return (k-1)*Mathf.Min(r.x,Mathf.Min(r.y,r.z));
        }
        static float Union(float a,float b,float k){float h=Mathf.Clamp01(.5f+.5f*(b-a)/k);return Mathf.Lerp(b,a,h)-k*h*(1-h);}
        float Palm(Vector3 p){
            float a=Ellipsoid(p,new Vector3(0,-.001f,.015f),new Vector3(.043f,.018f,.046f));
            float b=Ellipsoid(p,new Vector3(handedness*.004f,0,-.029f),new Vector3(.027f,.0145f,.027f));
            float c=Ellipsoid(p,new Vector3(-handedness*.023f,-.004f,.006f),new Vector3(.021f,.016f,.029f));
            float d=Ellipsoid(p,new Vector3(0,-.003f,.038f),new Vector3(.040f,.015f,.021f));
            return Union(Union(Union(a,b,.008f),c,.006f),d,.005f);
        }
        float Surface(Vector3 p){
            float palm=Palm(p),finger=1f;
            for(int i=0;i<segments.Count;i++){
                Segment s=segments[i];float d=s.Distance(p,out _);
                if(i>0&&segments[i-1].digit==s.digit)d=Union(segments[i-1].Distance(p,out _),d,.0028f);
                finger=Mathf.Min(finger,d);
            }
            return Union(palm,finger,.0038f);
        }
        BoneWeight Weight(Vector3 p){
            int best=0;float dist=float.PositiveInfinity,tBest=0;
            for(int i=0;i<segments.Count;i++){float d=segments[i].Distance(p,out float t);if(d<dist){dist=d;best=i;tBest=t;}}
            float palm=Palm(p);if(palm<dist-.006f)return new BoneWeight{boneIndex0=0,weight0=1};
            Segment s=segments[best];float start=tBest*s.length,end=s.length-start;
            int prior=s.joint==0?0:s.bone-1;float width=s.joint==0?.015f:.009f;
            float current=Mathf.SmoothStep(.5f,1f,Mathf.Clamp01(start/width));
            if(s.joint==0)current*=Mathf.SmoothStep(0,1,Mathf.Clamp01((palm-dist+.006f)/.010f));
            if(best+1<segments.Count&&segments[best+1].digit==s.digit&&end<.009f){
                float next=.5f*(1-Mathf.SmoothStep(0,1,end/.009f));
                return new BoneWeight{boneIndex0=s.bone,weight0=1-next,boneIndex1=s.bone+1,weight1=next};
            }
            return current>=.5f?new BoneWeight{boneIndex0=s.bone,weight0=current,boneIndex1=prior,weight1=1-current}:new BoneWeight{boneIndex0=prior,weight0=1-current,boneIndex1=s.bone,weight1=current};
        }
        public void Build(Transform[,] bones,float[,] lengths,float[,] radii,float side,Color tint){
            handedness=side;var list=new List<Transform>{transform};
            Vector3 min=new Vector3(-.055f,-.033f,-.066f),max=new Vector3(.055f,.033f,.070f);
            for(int f=0;f<5;f++)for(int j=0;j<(f==0?2:3);j++){
                Transform bone=bones[f,j];int index=list.Count;list.Add(bone);
                Vector3 a=transform.InverseTransformPoint(bone.position),b=transform.InverseTransformPoint(bone.TransformPoint(Vector3.forward*lengths[f,j]));
                float r=radii[f,j];segments.Add(new Segment{a=a,b=b,ra=r*1.035f,rb=r*(j==(f==0?1:2)?.78f:.88f),length=lengths[f,j],digit=f,joint=j,bone=index});
                min=Vector3.Min(min,Vector3.Min(a,b)-Vector3.one*.016f);max=Vector3.Max(max,Vector3.Max(a,b)+Vector3.one*.016f);
            }
            skinBones=list.ToArray();const float spacing=.0024f;
            nx=Mathf.CeilToInt((max.x-min.x)/spacing)+1;ny=Mathf.CeilToInt((max.y-min.y)/spacing)+1;nz=Mathf.CeilToInt((max.z-min.z)/spacing)+1;
            points=new Vector3[nx*ny*nz];field=new float[points.Length];
            for(int z=0;z<nz;z++)for(int y=0;y<ny;y++)for(int x=0;x<nx;x++){int i=Index(x,y,z);Vector3 p=min+new Vector3(x,y,z)*spacing;points[i]=p;field[i]=Surface(p);}
            int[] cube=new int[8],tet=new int[4],ins=new int[4],outs=new int[4];
            for(int z=0;z<nz-1;z++)for(int y=0;y<ny-1;y++)for(int x=0;x<nx-1;x++){
                cube[0]=Index(x,y,z);cube[1]=Index(x+1,y,z);cube[2]=Index(x+1,y+1,z);cube[3]=Index(x,y+1,z);
                cube[4]=Index(x,y,z+1);cube[5]=Index(x+1,y,z+1);cube[6]=Index(x+1,y+1,z+1);cube[7]=Index(x,y+1,z+1);
                int count=0;for(int i=0;i<8;i++)if(field[cube[i]]<0)count++;if(count==0||count==8)continue;
                for(int t=0;t<6;t++){for(int k=0;k<4;k++)tet[k]=cube[Tets[t,k]];Polygonize(tet,ins,outs);}
            }
            for(int f=0;f<5;f++){int j=f==0?1:2;Nail(bones[f,j],System.Array.IndexOf(skinBones,bones[f,j]),lengths[f,j],radii[f,j]);}
            mesh=new Mesh{name="Continuous anatomical VR hand",indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.boneWeights=weights.ToArray();
            var bind=new Matrix4x4[skinBones.Length];for(int i=0;i<bind.Length;i++)bind[i]=skinBones[i].worldToLocalMatrix*transform.localToWorldMatrix;mesh.bindposes=bind;
            mesh.subMeshCount=2;mesh.SetTriangles(skinTriangles,0);mesh.SetTriangles(nailTriangles,1);mesh.RecalculateNormals();mesh.RecalculateBounds();
            var go=new GameObject("Smooth articulated hand skin");go.transform.SetParent(transform,false);
            handRenderer=go.AddComponent<SkinnedMeshRenderer>();handRenderer.sharedMesh=mesh;handRenderer.bones=skinBones;handRenderer.rootBone=transform;handRenderer.quality=SkinQuality.Bone4;handRenderer.localBounds=new Bounds(new Vector3(0,0,.04f),new Vector3(.38f,.38f,.38f));handRenderer.updateWhenOffscreen=false;handRenderer.shadowCastingMode=ShadowCastingMode.Off;
            Shader shader=Resources.Load<Shader>("EuphoriaSurface");if(!shader||!shader.isSupported)shader=Shader.Find("Standard");skinMaterial=new Material(shader){name="Physical hand skin",color=tint};
            if(skinMaterial.HasProperty("_BloodEnabled"))skinMaterial.SetFloat("_BloodEnabled",0);if(skinMaterial.HasProperty("_Glossiness"))skinMaterial.SetFloat("_Glossiness",.22f);
            SetSurface(skinMaterial,tint);if(CampaignInkCast.Available)BuildInk(bind);
            points=null;field=null;edges.Clear();vertices.Clear();weights.Clear();uv.Clear();skinTriangles.Clear();nailTriangles.Clear();segments.Clear();
        }
        public void SetSurface(Material surface,Color tint){
            if(!handRenderer||!surface)return;if(nailMaterial)Destroy(nailMaterial);
            nailMaterial=new Material(surface){name="Natural fingernails",color=Color.Lerp(tint,new Color(.96f,.77f,.70f),.44f)};
            if(nailMaterial.HasProperty("_Glossiness"))nailMaterial.SetFloat("_Glossiness",.42f);nailMaterial.mainTexture=Texture2D.whiteTexture;if(nailMaterial.HasProperty("_DetailStrength"))nailMaterial.SetFloat("_DetailStrength",0);
            handRenderer.sharedMaterials=new[]{surface,nailMaterial};
        }
        void BuildInk(Matrix4x4[] bind){
            var shader=Resources.Load<Shader>("CampaignInkOutline");if(!shader||!shader.isSupported)return;
            Vector3[] v=mesh.vertices,n=mesh.normals;var nail=new bool[v.Length];foreach(int i in nailTriangles)nail[i]=true;
            for(int i=0;i<v.Length;i++){v[i]+=n[i]*(nail[i]?.00018f:.00062f);n[i]=-n[i];}
            var triangles=new List<int>(skinTriangles.Count+nailTriangles.Count);
            void Reverse(List<int> source){for(int i=0;i<source.Count;i+=3){triangles.Add(source[i]);triangles.Add(source[i+2]);triangles.Add(source[i+1]);}}
            Reverse(skinTriangles);Reverse(nailTriangles);
            inkMesh=new Mesh{name="Physical hand ink silhouette",indexFormat=mesh.indexFormat};inkMesh.vertices=v;inkMesh.normals=n;inkMesh.boneWeights=mesh.boneWeights;inkMesh.bindposes=bind;inkMesh.SetTriangles(triangles,0);inkMesh.RecalculateBounds();
            inkMaterial=new Material(shader);var g=new GameObject("Fine hand ink outline");g.transform.SetParent(transform,false);
            var r=g.AddComponent<SkinnedMeshRenderer>();r.sharedMesh=inkMesh;r.bones=skinBones;r.rootBone=transform;r.sharedMaterial=inkMaterial;r.quality=SkinQuality.Bone4;r.localBounds=handRenderer.localBounds;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.updateWhenOffscreen=false;
        }
        int Index(int x,int y,int z)=>x+nx*(y+ny*z);
        int Vertex(Vector3 p,BoneWeight w){int i=vertices.Count;vertices.Add(p);weights.Add(w);uv.Add(new Vector2(p.x*8f+.5f,p.z*5f+.2f));return i;}
        int Edge(int a,int b){
            uint lo=(uint)Mathf.Min(a,b),hi=(uint)Mathf.Max(a,b);ulong key=((ulong)lo<<32)|hi;if(edges.TryGetValue(key,out int index))return index;
            float t=Mathf.Clamp01(field[a]/(field[a]-field[b]));Vector3 p=Vector3.Lerp(points[a],points[b],t);
            index=Vertex(p,Weight(p));edges.Add(key,index);return index;
        }
        void Triangle(int a,int b,int c,Vector3 outward,List<int> target){
            if(a==b||b==c||a==c)return;Vector3 cross=Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]);if(cross.sqrMagnitude<1e-18f)return;
            if(Vector3.Dot(cross,outward)<0){int swap=b;b=c;c=swap;}target.Add(a);target.Add(b);target.Add(c);
        }
        void Polygonize(int[] tet,int[] ins,int[] outs){
            int ni=0,no=0;Vector3 inside=Vector3.zero,outside=Vector3.zero;
            for(int i=0;i<4;i++){int v=tet[i];if(field[v]<0){ins[ni++]=v;inside+=points[v];}else{outs[no++]=v;outside+=points[v];}}
            if(ni==0||no==0)return;Vector3 normal=outside/no-inside/ni;
            if(ni==1){Triangle(Edge(ins[0],outs[0]),Edge(ins[0],outs[1]),Edge(ins[0],outs[2]),normal,skinTriangles);return;}
            if(ni==3){Triangle(Edge(outs[0],ins[0]),Edge(outs[0],ins[1]),Edge(outs[0],ins[2]),normal,skinTriangles);return;}
            int a=Edge(ins[0],outs[0]),b=Edge(ins[0],outs[1]),c=Edge(ins[1],outs[0]),d=Edge(ins[1],outs[1]);Triangle(a,b,d,normal,skinTriangles);Triangle(a,d,c,normal,skinTriangles);
        }
        void Nail(Transform bone,int id,float length,float radius){
            const int sides=12;Vector3 up=transform.InverseTransformDirection(bone.up);BoneWeight w=new BoneWeight{boneIndex0=id,weight0=1};
            int mid=Vertex(NailPoint(bone,0,length*.76f,radius),w),start=vertices.Count;
            for(int i=0;i<sides;i++){float a=i*2*Mathf.PI/sides;float x=Mathf.Cos(a)*radius*.52f,z=length*.76f+Mathf.Sin(a)*length*.25f;Vertex(NailPoint(bone,x,z,radius),w);}
            for(int i=0;i<sides;i++)Triangle(mid,start+i,start+(i+1)%sides,up,nailTriangles);
        }
        Vector3 NailPoint(Transform bone,float x,float z,float radius){
            float lo=0,hi=radius*1.8f;for(int i=0;i<9;i++){float mid=(lo+hi)*.5f;Vector3 p=transform.InverseTransformPoint(bone.TransformPoint(new Vector3(x,mid,z)));if(Surface(p)<0)lo=mid;else hi=mid;}
            return transform.InverseTransformPoint(bone.TransformPoint(new Vector3(x,hi+.00045f,z)));
        }
        void OnDestroy(){if(inkMesh)Destroy(inkMesh);if(inkMaterial)Destroy(inkMaterial);if(mesh)Destroy(mesh);if(skinMaterial)Destroy(skinMaterial);if(nailMaterial)Destroy(nailMaterial);}
    }
}
