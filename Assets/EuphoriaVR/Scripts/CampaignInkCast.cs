using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;
namespace EuphoriaVR {
    // Imported visual skins only. Physical joints, collision shapes and procedural motion remain authoritative.
    public static class CampaignInkCast {
        public static readonly string[] Roles={"ShadowRider","Marshal","Gambler","Rancher","Prospector","Gunslinger","Clerk"};
        static readonly Dictionary<string,Data> cache=new();
        static readonly HashSet<string> unavailable=new();
        static bool? available;
        public static bool Available {
            get {if(!available.HasValue)available=Resources.Load<TextAsset>("InkActors/InkCastManifest")!=null;return available.Value;}
        }
        static string Select(string role,bool firstPerson,bool ambient,Vector3 p){
            if(firstPerson)return "ShadowRider";if(role=="Clerk")return "Clerk";if(role=="Stranger")return "Gunslinger";if(role=="Deputy")return "Marshal";
            if(ambient)return p.x<0?(p.z<3?"Gambler":"Rancher"):(p.z<3?"Prospector":"Gunslinger");
            return Roles[Mathf.Abs(Mathf.RoundToInt(p.x*7+p.z*13))%6];
        }
        public static bool TryGet(string role,bool firstPerson,bool ambient,Vector3 p,out Data high,out Data low){
            high=low=null;if(!Available)return false;var surface=Resources.Load<Shader>("CampaignSurface");var outline=Resources.Load<Shader>("CampaignInkOutline");if(!surface||!surface.isSupported||!outline||!outline.isSupported)return false;string name=Select(role,firstPerson,ambient,p);
            try{high=Load(name,false);if(!firstPerson)low=Load(name,true);return high!=null&&(firstPerson||low!=null);}
            catch(Exception e){if(unavailable.Add(name))Debug.LogError("Ink cast "+name+": "+e.Message);high=low=null;return false;}
        }
        public static void ValidateAll(){cache.Clear();unavailable.Clear();available=null;if(!Available)throw new InvalidDataException("Ink cast manifest missing");try{foreach(string role in Roles){Load(role,false);Load(role,true);}}finally{cache.Clear();unavailable.Clear();}}
        static float F(BinaryReader r){float x=r.ReadSingle();if(float.IsNaN(x)||float.IsInfinity(x))throw new InvalidDataException("Nonfinite cast data");return x;}
        static Vector3 V(BinaryReader r)=>new Vector3(F(r),F(r),F(r));
        static Data Load(string role,bool low){
            string key=role+(low?"_Low":"");if(unavailable.Contains(role))return null;if(cache.TryGetValue(key,out var cached))return cached;
            var asset=Resources.Load<TextAsset>("InkActors/"+key);if(!asset)throw new InvalidDataException("Missing "+key);
            using var input=new MemoryStream(asset.bytes);using var zip=new GZipStream(input,CompressionMode.Decompress);using var r=new BinaryReader(zip);
            if(new string(r.ReadChars(4))!="IK01")throw new InvalidDataException("Ink asset version");
            int n=r.ReadInt32(),baseCount=r.ReadInt32(),inkCount=r.ReadInt32();
            if(n<1000||n>150000||baseCount<3||inkCount<3||baseCount%3!=0||inkCount%3!=0||baseCount>n*12||inkCount>n*12)throw new InvalidDataException("Ink asset counts");
            var d=new Data{vertices=new Vector3[n],normals=new Vector3[n],uv=new Vector2[n],tiles=new Vector2[n],weights=new BoneWeight[n],tags=new byte[n],faces=new[]{new int[baseCount],new int[inkCount]}};
            for(int i=0;i<n;i++)d.vertices[i]=V(r);for(int i=0;i<n;i++)d.normals[i]=V(r);
            for(int i=0;i<n;i++)d.uv[i]=new Vector2(F(r),F(r));
            for(int i=0;i<n;i++){int x=r.ReadByte(),y=r.ReadByte();if(x>=8||y>=8)throw new InvalidDataException("Ink tile");d.tiles[i]=new Vector2(x,y);}
            for(int i=0;i<n;i++){int a=r.ReadByte(),b=r.ReadByte(),c=r.ReadByte(),e=r.ReadByte();if(a>=15||b>=15||c>=15||e>=15)throw new InvalidDataException("Ink bone");d.weights[i]=new BoneWeight{boneIndex0=a,boneIndex1=b,boneIndex2=c,boneIndex3=e};}
            for(int i=0;i<n;i++){var w=d.weights[i];w.weight0=F(r);w.weight1=F(r);w.weight2=F(r);w.weight3=F(r);if(Mathf.Abs(w.weight0+w.weight1+w.weight2+w.weight3-1)>.001f||Mathf.Min(Mathf.Min(w.weight0,w.weight1),Mathf.Min(w.weight2,w.weight3))<0)throw new InvalidDataException("Ink weight");d.weights[i]=w;}
            for(int i=0;i<n;i++)d.tags[i]=r.ReadByte();
            for(int s=0;s<2;s++)for(int i=0;i<d.faces[s].Length;i++){uint k=r.ReadUInt32();if(k>=n)throw new InvalidDataException("Ink index");d.faces[s][i]=(int)k;}
            if(r.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Ink trailing data");
            d.albedo=Resources.Load<Texture2D>("InkActors/"+role+"_Albedo");d.detail=Resources.Load<Texture2D>("InkActors/"+role+"_Detail");
            if(!d.albedo||!d.detail)throw new InvalidDataException("Ink material missing "+role);
            cache[key]=d;return d;
        }
        public sealed class Data {
            public Vector3[] vertices,normals;public Vector2[] uv,tiles;public BoneWeight[] weights;public int[][] faces;public byte[] tags;public Texture2D albedo,detail;
            static bool Hidden(BoneWeight w){
                float sum=0;bool H(int i)=>i==2||i==5||i==11;
                if(H(w.boneIndex0))sum+=w.weight0;if(H(w.boneIndex1))sum+=w.weight1;if(H(w.boneIndex2))sum+=w.weight2;if(H(w.boneIndex3))sum+=w.weight3;return sum>.50f;
            }
            public Mesh CreateMesh(Matrix4x4[] bind,bool firstPerson,bool shapes){
                int n=vertices.Length;
                var m=new Mesh{name="Ink cast "+n,indexFormat=n>65535?IndexFormat.UInt32:IndexFormat.UInt16};m.vertices=vertices;m.normals=normals;m.uv=uv;m.uv2=tiles;m.boneWeights=weights;m.bindposes=bind;m.subMeshCount=2;
                var colors=new Color32[n];for(int i=0;i<n;i++)colors[i]=new Color32(255,255,255,0);m.colors32=colors;
                for(int s=0;s<2;s++){var f=faces[s];if(firstPerson){var list=new List<int>(f.Length);for(int k=0;k<f.Length;k+=3)if(!Hidden(weights[f[k]])&&!Hidden(weights[f[k+1]])&&!Hidden(weights[f[k+2]])&&!EuphoriaSmoothHuman.FirstPersonSleeveTriangle(weights[f[k]],weights[f[k+1]],weights[f[k+2]])){list.Add(f[k]);list.Add(f[k+1]);list.Add(f[k+2]);}m.SetTriangles(list,s,false);}else m.SetTriangles(f,s,false);}
                m.RecalculateBounds();if(shapes)AddShapes(m);return m;
            }
            static float Bell(float v,float c,float r){float d=(v-c)/r;return Mathf.Exp(-d*d*2);}
            void AddShapes(Mesh mesh){
                string[] names={"Blink","Speech","Smile","Tension","Fear","LookLeft","LookRight"};
                float eyeY=1.69f,mouthY=1.59f;var zero=new Vector3[vertices.Length];
                for(int s=0;s<names.Length;s++){
                    var delta=new Vector3[vertices.Length];
                    for(int i=0;i<vertices.Length;i++){
                        Vector3 p=vertices[i];if(tags[i]==0||p.z<.035f||p.y<1.48f||p.y>1.79f||Mathf.Abs(p.x)>.09f)continue;
                        float x=Mathf.Abs(p.x),eye=Bell(p.y,eyeY,.026f)*Bell(x,.036f,.036f),mouth=Bell(p.y,mouthY,.028f)*Bell(x,.016f,.043f);
                        if(s==0)delta[i].y=(eyeY-p.y)*eye*.75f;
                        else if(s==1)delta[i].y=(p.y<mouthY?-.010f:.002f)*mouth;
                        else if(s==2)delta[i].y=mouth*Mathf.Clamp01(x/.025f)*.008f;
                        else if(s==3)delta[i].y=-eye*.005f*(1-Mathf.Clamp01(x/.07f));
                        else if(s==4)delta[i].y=eye*.006f-(p.y<mouthY?.006f:0)*mouth;
                        else if(tags[i]==2)delta[i].x=(s==5?-.003f:.003f)*eye;
                    }
                    mesh.AddBlendShapeFrame(names[s],100,delta,zero,zero);
                }
            }
        }
    }
}
