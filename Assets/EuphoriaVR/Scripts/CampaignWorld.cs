using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace EuphoriaVR {
    // Original procedural fallback art; no third-party asset dependencies.
    public sealed class CampaignWorld : MonoBehaviour {
        readonly List<Mesh> combinedMeshes=new();readonly List<Material> mats=new();readonly List<Texture2D> textures=new();
        public Material Wood,Dark,Dirt,Brick,Canvas,Cloth,Leather,Skin,Iron,Gold;
        public Transform OfficerHead;
        public readonly List<Transform> Heads=new();
        public void Build(bool alley){
            Wood=Mat("Cedar",new Color(.53f,.35f,.20f),1);Dark=Mat("Walnut",new Color(.26f,.15f,.085f),1);
            Dirt=Mat("Earth",alley?new Color(.38f,.28f,.20f):new Color(.63f,.45f,.29f),2);
            Brick=Mat("Brick",new Color(.48f,.26f,.19f),3);Canvas=Mat("Canvas",new Color(.83f,.75f,.57f),2);
            Cloth=Mat("Indigo",new Color(.22f,.30f,.35f),2);Leather=Mat("Hide",new Color(.34f,.16f,.075f),2);
            Skin=Mat("Skin",new Color(.64f,.43f,.29f),0);Iron=Mat("Iron",new Color(.13f,.12f,.10f),0);Gold=Mat("Brass",new Color(.76f,.55f,.24f),0);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=alley?new Color(.57f,.52f,.48f):new Color(.78f,.82f,.85f);
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogColor=alley?new Color(.53f,.43f,.35f):new Color(.80f,.70f,.57f);RenderSettings.fogStartDistance=17;RenderSettings.fogEndDistance=45;
            var sun=new GameObject("Sun").AddComponent<Light>();sun.transform.SetParent(transform,false);sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(alley?34:52,-40,0);sun.color=new Color(1,.87f,.72f);sun.intensity=alley?.85f:1.12f;
            if(alley)Alley();else Square();
            CombineStaticGeometry();
        }
        Material Mat(string name,Color color,int grain){
            var shader=Shader.Find("Standard");if(!shader)shader=Resources.Load<Shader>("CampaignSurface");var m=new Material(shader){name=name,color=color,enableInstancing=true};m.SetFloat("_Glossiness",grain==0?.16f:.05f);mats.Add(m);
            if(grain!=0){const int n=128;var t=new Texture2D(n,n,TextureFormat.RGBA32,true){name=name,wrapMode=TextureWrapMode.Repeat};var px=new Color32[n*n];uint seed=1729;
                for(int y=0;y<n;y++)for(int x=0;x<n;x++){seed=1664525u*seed+1013904223u;float v=.87f+((seed>>24)/255f-.5f)*.2f+(grain==1?Mathf.Sin(x*.35f+Mathf.Sin(y*.08f))*.1f:Mathf.Sin(x*.51f+y*.24f)*.04f);if(grain==3&&(y%24<2||(x+y/24%2*16)%32<2))v*=.65f;px[y*n+x]=new Color(v,v,v,1);}
                t.SetPixels32(px);t.Apply(true,true);m.mainTexture=t;textures.Add(t);
            }return m;
        }
        public static GameObject Visual(Transform parent,PrimitiveType type,string name,Vector3 p,Vector3 s,Material m,Quaternion q){
            var g=GameObject.CreatePrimitive(type);g.name=name;g.transform.SetParent(parent,false);g.transform.localPosition=p;g.transform.localRotation=q;g.transform.localScale=s;var c=g.GetComponent<Collider>();if(c){c.enabled=false;Destroy(c);}g.GetComponent<Renderer>().sharedMaterial=m;return g;
        }
        GameObject Solid(string name,Vector3 p,Vector3 s,Material m,Transform parent=null){
            var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(parent?parent:transform,false);g.transform.localPosition=p;g.transform.localScale=s;g.GetComponent<Renderer>().sharedMaterial=m;return g;
        }
        GameObject V(string name,Vector3 p,Vector3 s,Material m,PrimitiveType t=PrimitiveType.Cube,Transform parent=null,Quaternion? q=null)=>Visual(parent?parent:transform,t,name,p,s,m,q??Quaternion.identity);
        public static TextMesh Text(Transform parent,string value,Vector3 p,float size,Color color,Quaternion q){
            var g=new GameObject("Lettering");g.transform.SetParent(parent,false);g.transform.localPosition=p;g.transform.localRotation=q;var t=g.AddComponent<TextMesh>();t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");if(t.font)g.GetComponent<MeshRenderer>().sharedMaterial=t.font.material;t.text=value;t.characterSize=size;t.fontSize=64;t.anchor=TextAnchor.MiddleCenter;t.alignment=TextAlignment.Center;t.color=color;return t;
        }
        void Facade(Vector3 p,float w,float d,float h,string sign,bool brick,Quaternion q){
            var root=new GameObject(sign+" facade").transform;root.SetParent(transform,false);root.localPosition=p;root.localRotation=q;
            Solid("Wall",new Vector3(0,h/2,0),new Vector3(w,h,d),brick?Brick:Wood,root);
            if(!brick)for(int i=0;i<Mathf.FloorToInt(w/.28f);i++)V("Board",new Vector3(-w/2+.14f+i*.28f,h/2,-d/2-.018f),new Vector3(.267f,h,.035f),i%7==0?Dark:Wood,parent:root);
            V("Cornice",new Vector3(0,h-.06f,-d/2-.12f),new Vector3(w+.2f,.18f,.25f),Dark,parent:root);
            V("Roof",new Vector3(0,h+.11f,0),new Vector3(w+.35f,.17f,d+.35f),Dark,parent:root);
            for(int s=-1;s<=1;s+=2){
                float x=s*w*.31f;V("Window recess",new Vector3(x,1.72f,-d/2-.05f),new Vector3(.79f,1.05f,.06f),Iron,parent:root);
                for(int k=-1;k<=1;k+=2){V("Window casing",new Vector3(x+k*.43f,1.72f,-d/2-.085f),new Vector3(.075f,1.12f,.07f),Canvas,parent:root);V("Sill",new Vector3(x,1.72f+k*.54f,-d/2-.085f),new Vector3(.94f,.075f,.09f),Canvas,parent:root);}
                V("Mullion",new Vector3(x,1.72f,-d/2-.09f),new Vector3(.055f,1.0f,.08f),Wood,parent:root);
            }
            V("Door",new Vector3(0,1.0f,-d/2-.055f),new Vector3(.95f,2,.08f),Dark,parent:root);
            V("Handle",new Vector3(.31f,.99f,-d/2-.13f),Vector3.one*.065f,Gold,PrimitiveType.Sphere,root);
            V("Sign",new Vector3(0,h-.42f,-d/2-.1f),new Vector3(w*.85f,.42f,.07f),Dark,parent:root);
            Text(root,sign,new Vector3(0,h-.42f,-d/2-.15f),.055f,Canvas.color,Quaternion.identity);
        }
        public Rigidbody Crate(Vector3 p,float size){
            var root=new GameObject("Crated supplies");root.transform.SetParent(transform,false);root.transform.localPosition=p;
            var c=root.AddComponent<BoxCollider>();c.size=Vector3.one*size;
            V("Case",Vector3.zero,Vector3.one*size,Wood,parent:root.transform);
            for(int s=-1;s<=1;s+=2){V("Edge",new Vector3(0,s*size*.39f,-size*.51f),new Vector3(size,.07f,.035f),Dark,parent:root.transform);V("Brace",new Vector3(s*size*.4f,0,-size*.51f),new Vector3(.06f,size,.035f),Dark,parent:root.transform);}
            var b=root.AddComponent<Rigidbody>();b.mass=5;b.interpolation=RigidbodyInterpolation.Interpolate;b.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;b.maxDepenetrationVelocity=2;return b;
        }
        void Barrel(Vector3 p){
            var r=new GameObject("Oak barrel").transform;r.SetParent(transform,false);r.localPosition=p;
            V("Staves",Vector3.up*.40f,new Vector3(.59f,.40f,.59f),Wood,PrimitiveType.Cylinder,r);
            for(int i=0;i<3;i++)V("Iron hoop",Vector3.up*(.12f+i*.28f),new Vector3(.61f,.025f,.61f),Iron,PrimitiveType.Cylinder,r);
            var c=r.gameObject.AddComponent<CapsuleCollider>();c.center=Vector3.up*.40f;c.height=.80f;c.radius=.29f;
        }
        public Transform Person(Vector3 p,Color coat,bool hat){
            var r=new GameObject("Western townsman").transform;r.SetParent(transform,false);r.localPosition=p;
            var jacket=Mat("Wool coat",coat,2);var motion=r.gameObject.AddComponent<CampaignTownMotion>();
            V("Torso",Vector3.up*1.24f,new Vector3(.43f,.32f,.24f),jacket,PrimitiveType.Capsule,r);
            V("Vest",new Vector3(0,1.27f,-.105f),new Vector3(.22f,.25f,.07f),Canvas,PrimitiveType.Capsule,r);
            V("Pelvis",Vector3.up*.94f,new Vector3(.33f,.17f,.23f),Cloth,PrimitiveType.Sphere,r);
            for(int s=-1;s<=1;s+=2){
                int i=s<0?0:1;motion.Legs[i]=V("Trouser",new Vector3(s*.105f,.51f,0),new Vector3(.17f,.43f,.17f),Cloth,PrimitiveType.Capsule,r).transform;
                motion.Boots[i]=V("Boot",new Vector3(s*.105f,.13f,-.035f),new Vector3(.17f,.19f,.28f),Leather,PrimitiveType.Sphere,r).transform;
                motion.Arms[i]=V("Sleeve",new Vector3(s*.23f,1.12f,0),new Vector3(.13f,.28f,.13f),jacket,PrimitiveType.Capsule,r,Quaternion.Euler(0,0,s*9)).transform;
                motion.Hands[i]=V("Hand",new Vector3(s*.25f,.84f,0),new Vector3(.085f,.13f,.09f),Skin,PrimitiveType.Sphere,r).transform;
            }
            var head=new GameObject("Head pivot").transform;head.SetParent(r,false);head.localPosition=Vector3.up*1.64f;
            V("Face",Vector3.zero,new Vector3(.216f,.285f,.22f),Skin,PrimitiveType.Sphere,head);
            V("Nose",new Vector3(0,-.01f,-.105f),new Vector3(.055f,.066f,.06f),Skin,PrimitiveType.Sphere,head);
            for(int s=-1;s<=1;s+=2){V("Eye",new Vector3(s*.044f,.025f,-.101f),new Vector3(.032f,.018f,.018f),Iron,PrimitiveType.Sphere,head);V("Ear",new Vector3(s*.105f,0,0),new Vector3(.038f,.075f,.05f),Skin,PrimitiveType.Sphere,head);}
            V("Moustache",new Vector3(0,-.052f,-.105f),new Vector3(.105f,.024f,.026f),Dark,PrimitiveType.Sphere,head);
            if(hat){V("Hat brim",Vector3.up*.105f,new Vector3(.39f,.019f,.32f),Leather,PrimitiveType.Cylinder,head);V("Hat crown",Vector3.up*.17f,new Vector3(.235f,.069f,.22f),Leather,PrimitiveType.Cylinder,head);}
            for(int i=0;i<4;i++)V("Waistcoat button",new Vector3(0,1.12f+i*.075f,-.15f),Vector3.one*.024f,Gold,PrimitiveType.Sphere,r);
            motion.Head=head;Heads.Add(head);return head;
        }
        void Horse(Vector3 p,float yaw){
            var r=new GameObject("Saddled horse").transform;r.SetParent(transform,false);r.localPosition=p;r.localRotation=Quaternion.Euler(0,yaw,0);
            var coat=Mat("Chestnut horse coat",new Color(.35f,.20f,.10f),2);
            V("Barrel",new Vector3(0,1.22f,0),new Vector3(.69f,.81f,1.55f),coat,PrimitiveType.Sphere,r);
            V("Chest",new Vector3(0,1.23f,.56f),new Vector3(.58f,.76f,.58f),coat,PrimitiveType.Sphere,r);
            V("Haunch",new Vector3(0,1.20f,-.57f),new Vector3(.66f,.79f,.64f),coat,PrimitiveType.Sphere,r);
            V("Neck",new Vector3(0,1.65f,.67f),new Vector3(.38f,.48f,.42f),coat,PrimitiveType.Capsule,r,Quaternion.Euler(34,0,0));
            V("Mane",new Vector3(0,1.80f,.47f),new Vector3(.24f,.39f,.28f),Dark,PrimitiveType.Capsule,r,Quaternion.Euler(34,0,0));
            V("Head",new Vector3(0,1.93f,1.00f),new Vector3(.34f,.49f,.65f),coat,PrimitiveType.Sphere,r,Quaternion.Euler(-12,0,0));
            V("Muzzle",new Vector3(0,1.80f,1.23f),new Vector3(.29f,.25f,.30f),Dark,PrimitiveType.Sphere,r);
            for(int s=-1;s<=1;s+=2){
                V("Ear",new Vector3(s*.10f,2.20f,.91f),new Vector3(.08f,.12f,.08f),coat,PrimitiveType.Capsule,r,Quaternion.Euler(0,0,s*15));
                V("Eye",new Vector3(s*.157f,1.98f,1.02f),Vector3.one*.055f,Iron,PrimitiveType.Sphere,r);
                for(int e=-1;e<=1;e+=2){float z=e*.51f;V("Upper leg",new Vector3(s*.22f,.77f,z),new Vector3(.19f,.33f,.20f),coat,PrimitiveType.Capsule,r);V("Cannon",new Vector3(s*.22f,.32f,z),new Vector3(.10f,.25f,.12f),coat,PrimitiveType.Capsule,r);V("Hoof",new Vector3(s*.22f,.07f,z+.04f),new Vector3(.145f,.14f,.19f),Iron,PrimitiveType.Sphere,r);}
            }
            V("Tail",new Vector3(0,.91f,-.84f),new Vector3(.16f,.40f,.16f),Dark,PrimitiveType.Capsule,r,Quaternion.Euler(-15,0,0));
            V("Saddle blanket",new Vector3(0,1.55f,-.05f),new Vector3(.72f,.11f,.72f),Canvas,PrimitiveType.Sphere,r);
            V("Saddle",new Vector3(0,1.64f,-.09f),new Vector3(.58f,.13f,.51f),Leather,PrimitiveType.Sphere,r);
            var c=r.gameObject.AddComponent<BoxCollider>();c.center=new Vector3(0,.95f,.08f);c.size=new Vector3(.68f,1.8f,1.5f);
        }
        void Wagon(Vector3 p){
            var r=new GameObject("Freight wagon").transform;r.SetParent(transform,false);r.localPosition=p;
            Solid("Bed",new Vector3(0,.78f,0),new Vector3(1.55f,.16f,2.5f),Dark,r);
            for(int s=-1;s<=1;s+=2){V("Rail",new Vector3(s*.76f,1.10f,0),new Vector3(.10f,.50f,2.5f),Wood,parent:r);
                for(int e=-1;e<=1;e+=2){float z=e*.83f;var wheel=new GameObject("Spoked wheel").transform;wheel.SetParent(r,false);wheel.localPosition=new Vector3(s*.90f,.47f,z);wheel.localRotation=Quaternion.Euler(0,90,0);
                    V("Rim",Vector3.zero,new Vector3(.93f,.035f,.93f),Dark,PrimitiveType.Cylinder,wheel,Quaternion.Euler(90,0,0));
                    for(int i=0;i<8;i++){float a=i*Mathf.PI/4;V("Spoke",new Vector3(Mathf.Sin(a)*.22f,Mathf.Cos(a)*.22f,-.045f),new Vector3(.035f,.44f,.032f),Wood,parent:wheel,q:Quaternion.Euler(0,0,-i*45));}
                    V("Hub",new Vector3(0,0,-.07f),new Vector3(.16f,.16f,.10f),Gold,PrimitiveType.Sphere,wheel);
                }
            }
            V("Driver seat",new Vector3(0,1.35f,.83f),new Vector3(1.42f,.13f,.38f),Dark,parent:r);
        }
        void Square(){
            Solid("Square",new Vector3(0,-.15f,5),new Vector3(24,.3f,24),Dirt);
            for(int s=-1;s<=1;s+=2)for(int i=0;i<3;i++)Facade(new Vector3(s*9,0,-1+i*5.8f),5.4f,3.2f,3.6f,i==0?"LIVERY":i==1?"GENERAL STORE":"HOTEL",i==1,Quaternion.Euler(0,-s*90,0));
            Facade(new Vector3(0,0,15),10,3,3.8f,"RACE OFFICE",false,Quaternion.identity);
            Solid("Desk top",new Vector3(0,.98f,5),new Vector3(2.25f,.10f,.85f),Dark);
            for(int s=-1;s<=1;s+=2){for(int j=-1;j<=1;j+=2)Solid("Desk leg",new Vector3(s*.96f,.47f,5+j*.33f),new Vector3(.1f,.94f,.1f),Wood);for(int j=0;j<2;j++)Solid("Canopy post",new Vector3(s*1.7f,1.5f,4.15f+j*1.8f),new Vector3(.13f,3,.13f),Dark);}
            V("Canvas awning",new Vector3(0,3,5.06f),new Vector3(3.8f,.08f,2.25f),Canvas);
            V("Banner",new Vector3(0,2.59f,4.12f),new Vector3(3.2f,.56f,.035f),Cloth);
            Text(transform,"STEEL BALL RUN\nOFFICIAL REGISTRATION",new Vector3(0,2.59f,4.085f),.055f,Canvas.color,Quaternion.identity);
            Horse(new Vector3(-6.4f,0,2.2f),20);Horse(new Vector3(6.4f,0,5.4f),-30);Wagon(new Vector3(6.0f,0,9.0f));
            OfficerHead=Person(new Vector3(0,0,5.8f),new Color(.22f,.25f,.22f),true);
            for(int s=-1;s<=1;s+=2){for(int i=0;i<3;i++){var h=Person(new Vector3(s*(3.2f+i*.7f),0,2.7f+i*1.65f),new Color(.31f+i*.09f,.25f,.18f+s*.035f),true);h.parent.localRotation=Quaternion.Euler(0,s*35,0);}Barrel(new Vector3(s*5.8f,0,6));Crate(new Vector3(s*5.1f,.31f,7),.60f);}
        }
        void Alley(){
            Solid("Alley earth",new Vector3(0,-.15f,7),new Vector3(15,.3f,25),Dirt);
            for(int i=0;i<3;i++){Facade(new Vector3(-4.5f,0,2+i*5.3f),5.25f,3.6f,4.2f,i==0?"STABLE":i==1?"FEED":"SUPPLIES",i==1,Quaternion.Euler(0,90,0));Facade(new Vector3(4.5f,0,2+i*5.3f),5.25f,3.6f,4.5f,i==0?"HOTEL":i==1?"STORAGE":"WORKSHOP",i!=0,Quaternion.Euler(0,-90,0));}
            for(int s=-1;s<=1;s+=2){Barrel(new Vector3(s*2.22f,0,4.4f));Crate(new Vector3(s*2.1f,.29f,8.6f),.55f);Crate(new Vector3(s*2.12f,.24f,12),.45f);}
            Solid("Rear fence",new Vector3(0,1,-4.0f),new Vector3(5.4f,2,.15f),Wood);
            for(int i=0;i<9;i++)V("Fence slat",new Vector3(-2.4f+i*.6f,1,-3.9f),new Vector3(.49f,2,.09f),i%3==0?Dark:Wood);
            for(int i=0;i<14;i++){float z=-1f+i*1.05f;V("Scuffed earth",new Vector3(Mathf.Sin(i*1.7f)*.55f,.003f,z),new Vector3(.11f,.008f,.23f),Dark,PrimitiveType.Sphere,q:Quaternion.Euler(0,i*27,0));}
            Text(transform,"MAIN STREET",new Vector3(0,2.8f,14.8f),.07f,Canvas.color,Quaternion.identity);
        }
        void CombineStaticGeometry(){
            // Keep original collision objects. Combine render meshes by material and spatial cell.
            var buckets=new Dictionary<(Material,int,int),List<MeshRenderer>>();
            foreach(var r in GetComponentsInChildren<MeshRenderer>()){
                if(!r.enabled||r.GetComponentInParent<Rigidbody>()||r.GetComponentInParent<CampaignTownMotion>()||!r.sharedMaterial)continue;
                var filter=r.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;
                Vector3 p=r.bounds.center;var key=(r.sharedMaterial,Mathf.FloorToInt(p.x/6),Mathf.FloorToInt(p.z/6));
                if(!buckets.TryGetValue(key,out var list)){list=new List<MeshRenderer>();buckets.Add(key,list);}list.Add(r);
            }
            foreach(var pair in buckets){var list=pair.Value;if(list.Count<4)continue;
                var parts=new CombineInstance[list.Count];for(int i=0;i<list.Count;i++){var r=list[i];parts[i]=new CombineInstance{mesh=r.GetComponent<MeshFilter>().sharedMesh,transform=transform.worldToLocalMatrix*r.localToWorldMatrix};}
                var mesh=new Mesh{name="Western static sector",indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(parts,true,true);mesh.RecalculateBounds();combinedMeshes.Add(mesh);
                var g=new GameObject("Combined static scenery");g.transform.SetParent(transform,false);g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=pair.Key.Item1;
                foreach(var r in list)r.enabled=false;
            }
        }
        void LateUpdate(){
            var cam=Camera.main;if(!cam)return;
            foreach(var h in Heads){if(!h)continue;Vector3 d=cam.transform.position-h.position;if(d.sqrMagnitude>36||d.sqrMagnitude<.1f)continue;var local=h.parent.InverseTransformDirection(d.normalized);float yaw=Mathf.Clamp(Mathf.Atan2(-local.x,-local.z)*Mathf.Rad2Deg,-52,52);h.localRotation=Quaternion.Slerp(h.localRotation,Quaternion.Euler(0,yaw,0),Time.deltaTime*2);}
        }
        void OnDestroy(){foreach(var mesh in combinedMeshes)if(mesh)Destroy(mesh);foreach(var m in mats)if(m)Destroy(m);foreach(var t in textures)if(t)Destroy(t);}
    }
    public sealed class CampaignTownMotion:MonoBehaviour{
        public readonly Transform[] Legs=new Transform[2],Boots=new Transform[2],Arms=new Transform[2],Hands=new Transform[2];
        public Transform Head;Vector3 last;float cycle;bool ready;
        void LateUpdate(){
            if(!ready){last=transform.position;ready=true;return;}
            float dt=Mathf.Max(.001f,Time.deltaTime);float speed=Vector3.Distance(transform.position,last)/dt;last=transform.position;
            cycle+=dt*(speed>.05f?speed*7f:1.6f);
            float amount=Mathf.Clamp01(speed/.85f);
            for(int i=0;i<2;i++){if(!Legs[i]||!Boots[i]||!Arms[i]||!Hands[i])continue;float s=i==0?-1:1;float wave=Mathf.Sin(cycle+i*Mathf.PI);
                Legs[i].localRotation=Quaternion.Euler(wave*20*amount,0,0);
                Boots[i].localPosition=new Vector3(s*.105f,.13f+Mathf.Max(0,wave)*.085f*amount,-.035f+wave*.16f*amount);
                Arms[i].localRotation=Quaternion.Euler(-wave*18*amount+Mathf.Sin(cycle)*1.5f,0,s*9);
                Hands[i].localPosition=new Vector3(s*.25f,.84f,-wave*.10f*amount);
            }
        }
    }
}
