
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;
namespace EuphoriaVR {
    // Actual original art geometry and authored UVs, packed in Tools/ApprovedArt/WesternProps.zip.
    // All textures are imported as ASTC by the editor before exporting Android.
    public static class CampaignApprovedArt {
        public static readonly string[] Names={"open_horse_trough","notice_and_poster_board","oil_lantern","race_entry_medal","timber_ladder","leather_mission_purse","twelve_spoke_wheel","bound_hay_bale","round_stool","freight_wagon","wooden_bench","draped_race_banner","wall_drain_pipe","cast_iron_water_pump","three_rail_fence","tied_feed_sack","registration_pencil","hand_seal_stamp","wooden_pail","canvas_rider_tent","hitching_rail","ribbed_waste_bin","handcart","strapped_bedroll","spindle_back_chair","hanging_shop_sign","brass_desk_lamp","coiled_lariat","plank_writing_table","corked_glass_bottle","western_saddle","tin_camp_mug","open_produce_box","oak_barrel","leather_travel_trunk","open_ruled_ledger","record_cabinet","ink_bottle","cross_braced_crate"};
        sealed class Part {public Mesh mesh;public Material material;}
        sealed class Model {public Part[] parts;public Bounds bounds;}
        static readonly Dictionary<string,Model> models=new();
        static readonly Dictionary<string,Material> materials=new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRuntimeCache(){models.Clear();materials.Clear();environmentCollision.Clear();}
        public static void ClearEditorCache(){
            if(Application.isPlaying)return;
            foreach(var model in models.Values)foreach(var part in model.parts)if(part!=null&&part.mesh)UnityEngine.Object.DestroyImmediate(part.mesh);
            foreach(var material in materials.Values)if(material)UnityEngine.Object.DestroyImmediate(material);
            foreach(var mesh in environmentCollision.Values)if(mesh)UnityEngine.Object.DestroyImmediate(mesh);
            environmentCollision.Clear();models.Clear();materials.Clear();
        }
        static float Number(BinaryReader r){float f=r.ReadSingle();if(float.IsNaN(f)||float.IsInfinity(f))throw new InvalidDataException("Nonfinite approved model");return f;}
        static Vector3 V3(BinaryReader r)=>new Vector3(Number(r),Number(r),Number(r));
        static Material Surface(string a,string d){
            string key=a+"/"+d;if(materials.TryGetValue(key,out var m)&&m)return m;
            var albedo=Resources.Load<Texture2D>("ApprovedArt/Textures/"+a);
            var detail=Resources.Load<Texture2D>("ApprovedArt/Textures/"+d);
            if(!albedo||!detail)throw new InvalidDataException("Missing approved art texture "+key);
            var shader=Resources.Load<Shader>("CampaignSurface");if(!shader)throw new InvalidDataException("Missing campaign material shader");
            // A headless editor may report a graphics shader unsupported even though Android import is valid.
            // Shader compilation is checked by EuphoriaBuildChecks; editor geometry validation needs only the asset.
            m=new Material(shader){name="Approved / "+a,mainTexture=albedo,color=Color.white,enableInstancing=true};
            m.SetTexture("_SurfaceDetail",detail);m.SetFloat("_DetailStrength",.75f);m.SetFloat("_Glossiness",.16f);
            return materials[key]=m;
        }
        static Model Load(string name){
            if(models.TryGetValue(name,out var found))return found;
            var data=Resources.Load<TextAsset>("ApprovedArt/"+name);
            if(!data)return null;
            var model=new Model();
            using var input=new MemoryStream(data.bytes);using var zip=new GZipStream(input,CompressionMode.Decompress);using var r=new BinaryReader(zip);
            if(new string(r.ReadChars(4))!="WA02")throw new InvalidDataException(name+" header");
            int groups=r.ReadInt32();if(groups<1||groups>128)throw new InvalidDataException(name+" group count");
            model.parts=new Part[groups];
            for(int g=0;g<groups;g++){
                string a=r.ReadString(),d=r.ReadString();int n=r.ReadInt32(),k=r.ReadInt32();
                if(n<3||n>200000||k<3||k>1000000||k%3!=0)throw new InvalidDataException(name+" vertex/index count");
                var p=new Vector3[n];var normals=new Vector3[n];var uv=new Vector2[n];var ix=new int[k];
                for(int i=0;i<n;i++)p[i]=V3(r);for(int i=0;i<n;i++)normals[i]=V3(r);for(int i=0;i<n;i++)uv[i]=new Vector2(Number(r),Number(r));
                for(int i=0;i<k;i++){ix[i]=r.ReadInt32();if(ix[i]<0||ix[i]>=n)throw new InvalidDataException(name+" index");}
                var mesh=new Mesh{name=name+" "+g,indexFormat=n>65535?IndexFormat.UInt32:IndexFormat.UInt16};
                mesh.vertices=p;mesh.normals=normals;mesh.uv=uv;mesh.triangles=ix;mesh.RecalculateBounds();
                model.parts[g]=new Part{mesh=mesh,material=Surface(a,d)};
                if(g==0)model.bounds=mesh.bounds;else model.bounds.Encapsulate(mesh.bounds);
            }
            if(r.BaseStream.ReadByte()!=-1)throw new InvalidDataException(name+" trailing bytes");
            return models[name]=model;
        }
        static readonly Dictionary<string,Mesh> environmentCollision=new();
        public static readonly string[] EnvironmentNames={"env_race_camp","env_flashback_town","env_coastal_title"};
        static Mesh Collision(string name){
            if(environmentCollision.TryGetValue(name,out var mesh)&&mesh)return mesh;
            var asset=Resources.Load<TextAsset>("ApprovedArt/"+name+"_collision");
            if(!asset)throw new InvalidDataException("Environment collision missing: "+name);
            using var input=new MemoryStream(asset.bytes);using var zip=new GZipStream(input,CompressionMode.Decompress);using var r=new BinaryReader(zip);
            if(new string(r.ReadChars(4))!="EC01")throw new InvalidDataException("Environment collision header");
            int n=r.ReadInt32(),k=r.ReadInt32();if(n<3||n>100000||k<3||k>300000||k%3!=0)throw new InvalidDataException("Environment collision size");
            var vertices=new Vector3[n];var indices=new int[k];for(int i=0;i<n;i++)vertices[i]=V3(r);
            for(int i=0;i<k;i++){indices[i]=r.ReadInt32();if(indices[i]<0||indices[i]>=n)throw new InvalidDataException("Environment collision index");}
            if(r.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Environment collision trailing bytes");
            mesh=new Mesh{name=name+" static collision",indexFormat=n>65535?IndexFormat.UInt32:IndexFormat.UInt16};mesh.vertices=vertices;mesh.triangles=indices;mesh.RecalculateBounds();
            return environmentCollision[name]=mesh;
        }
        public static int ValidateEnvironments(){
            int triangles=0;foreach(string name in EnvironmentNames){var model=Load(name);if(model==null)throw new InvalidDataException("Environment missing "+name);
                foreach(var part in model.parts)triangles+=(int)part.mesh.GetIndexCount(0)/3;
                if(Collision(name).GetIndexCount(0)<3)throw new InvalidDataException("Environment empty collision");
            }return triangles;
        }
        public static bool Environment(Transform parent,string name){
            var model=Load(name);if(model==null)return false;
            var collision=Collision(name);
            var root=new GameObject("Approved architecture / "+name);root.transform.SetParent(parent,false);
            foreach(var part in model.parts){var go=new GameObject(part.mesh.name);go.transform.SetParent(root.transform,false);
                go.AddComponent<MeshFilter>().sharedMesh=part.mesh;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=part.material;
                if(part.mesh.bounds.size.x>100)renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
            var c=root.AddComponent<MeshCollider>();c.sharedMesh=collision;c.convex=false;
            return true;
        }
        public static int ValidateAll(){
            int triangles=0;foreach(string name in Names){
                var model=Load(name);if(model==null)throw new InvalidDataException("Approved prop missing: "+name);
                foreach(var p in model.parts)triangles+=(int)p.mesh.GetIndexCount(0)/3;
            }return triangles;
        }
        // Keep physical colliders, grip points and joints. Only replace the visual renderers.
        // Rotation is applied to source geometry before fitting into the intended mission bounds.
        public static bool Dress(Transform parent,string name,Vector3 center,Vector3 size,Quaternion rotation,bool replace=true){
            Model model=Load(name);if(model==null)return false;
            Vector3 min=model.bounds.min,max=model.bounds.max;
            var bounds=new Bounds(rotation*min,Vector3.zero);
            for(int i=0;i<8;i++)bounds.Encapsulate(rotation*new Vector3((i&1)==0?min.x:max.x,(i&2)==0?min.y:max.y,(i&4)==0?min.z:max.z));
            var existing=replace?parent.GetComponentsInChildren<MeshRenderer>(true):Array.Empty<MeshRenderer>();
            var fit=new GameObject("Approved model / "+name).transform;fit.SetParent(parent,false);
            var s=new Vector3(size.x/Mathf.Max(.001f,bounds.size.x),size.y/Mathf.Max(.001f,bounds.size.y),size.z/Mathf.Max(.001f,bounds.size.z));
            fit.localScale=s;fit.localPosition=center-Vector3.Scale(bounds.center,s);
            var pivot=new GameObject("Source orientation").transform;pivot.SetParent(fit,false);pivot.localRotation=rotation;
            foreach(var part in model.parts){
                var obj=new GameObject("Textured source mesh");obj.transform.SetParent(pivot,false);
                obj.AddComponent<MeshFilter>().sharedMesh=part.mesh;var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=part.material;
                renderer.shadowCastingMode=Mathf.Max(size.x,Mathf.Max(size.y,size.z))>.25f?ShadowCastingMode.On:ShadowCastingMode.Off;
            }
            foreach(var r in existing)r.enabled=false;return true;
        }
        public static GameObject Place(Transform parent,string name,Vector3 floor,Vector3 size,float yaw,bool solid=true,float mass=0){
            var root=new GameObject(name);root.transform.SetParent(parent,false);root.transform.localPosition=floor;root.transform.localRotation=Quaternion.Euler(0,yaw,0);
            if(!Dress(root.transform,name,Vector3.up*size.y*.5f,size,Quaternion.identity,false)){UnityEngine.Object.Destroy(root);return null;}
            if(solid){var c=root.AddComponent<BoxCollider>();c.center=Vector3.up*size.y*.5f;c.size=size*.94f;}
            if(mass>0&&solid){var b=root.AddComponent<Rigidbody>();b.mass=mass;b.interpolation=RigidbodyInterpolation.Interpolate;b.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;b.maxDepenetrationVelocity=1.5f;}
            return root;
        }
    }
}
