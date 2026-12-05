using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace EuphoriaVR {
    // Original procedural fallback art; no third-party asset dependencies.
    public sealed class CampaignWorld : MonoBehaviour {
        readonly List<Mesh> combinedMeshes=new();readonly List<Material> mats=new();readonly List<Texture2D> textures=new();
        readonly Dictionary<int,Texture2D> grainCache=new();
        public Material Wood,Dark,Dirt,Brick,Canvas,Cloth,Leather,Skin,Iron,Gold,EyeWhite,Hair,Sage,Ochre,Shadow;
        Material softContact;
        public Transform OfficerHead;
        public static void ApplyAtmosphere(int profile,bool alley){
            profile=Mathf.Clamp(profile,0,2);
            float start=alley?5f:10f, end=alley?37f:55f;
            float haze=profile==0?.065f:profile==1?.18f:.27f;
            float ao=profile==0?.13f:profile==1?.26f:.36f;
            Color tint=alley?new Color(.76f,.48f,.40f):new Color(.79f,.73f,.57f);
            Shader.SetGlobalVector("_CampaignAtmosphere",new Vector4(start,1f/(end-start),haze,ao));
            Shader.SetGlobalColor("_CampaignHazeColor",tint);
            RenderSettings.fogColor=tint;RenderSettings.fogStartDistance=start;RenderSettings.fogEndDistance=end;
        }
        public readonly List<Transform> Heads=new();
        public void Build(bool alley){
            Wood=Mat("Honey cedar",new Color(.76f,.50f,.28f),1);Dark=Mat("Ink walnut",new Color(.32f,.18f,.14f),1);
            Dirt=Mat("Painted ochre earth",alley?new Color(.66f,.42f,.30f):new Color(.87f,.65f,.39f),4);
            Brick=Mat("Terracotta",new Color(.72f,.35f,.26f),3);Canvas=Mat("Cream canvas",new Color(.98f,.87f,.66f),2);
            Cloth=Mat("Indigo",new Color(.22f,.30f,.35f),2);Leather=Mat("Hide",new Color(.34f,.16f,.075f),2);
            Skin=Mat("Warm skin",new Color(.88f,.60f,.43f),0);Iron=Mat("Indigo ink",new Color(.12f,.13f,.20f),0);Gold=Mat("Brass",new Color(.95f,.70f,.30f),0);
            EyeWhite=Mat("Ivory",new Color(.95f,.91f,.79f),0);Hair=Mat("Espresso",new Color(.24f,.14f,.13f),0);Sage=Mat("Desert sage",new Color(.47f,.61f,.41f),0);Ochre=Mat("Sandstone",new Color(.82f,.49f,.31f),4);Shadow=Mat("Ground contact ink",alley?new Color(.39f,.25f,.24f):new Color(.61f,.43f,.27f),0);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=alley?new Color(.57f,.52f,.48f):new Color(.78f,.82f,.85f);
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogColor=alley?new Color(.69f,.43f,.36f):new Color(.92f,.72f,.48f);RenderSettings.fogStartDistance=22;RenderSettings.fogEndDistance=65;
            CampaignPerformance.SetArea(alley);
            var contactShader=Resources.Load<Shader>("CampaignContact");if(contactShader&&contactShader.isSupported){softContact=new Material(contactShader);softContact.color=alley?new Color(.24f,.12f,.15f,.62f):new Color(.34f,.23f,.17f,.53f);mats.Add(softContact);}
            var sun=new GameObject("Sun").AddComponent<Light>();sun.transform.SetParent(transform,false);sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(alley?34:52,-40,0);sun.color=new Color(1,.87f,.72f);sun.intensity=alley?.85f:1.12f;
            Shader.SetGlobalVector("_CampaignSunDirection",-sun.transform.forward);Shader.SetGlobalColor("_CampaignShadowTint",alley?new Color(.49f,.44f,.60f):new Color(.59f,.65f,.80f));
            var camera=Camera.main;if(camera){camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=alley?new Color(.76f,.48f,.40f):new Color(.53f,.76f,.84f);}
            Horizon(alley);
            if(alley)Alley();else Square();
            CombineStaticGeometry();
        }
        Material Mat(string name,Color color,int grain){
            var shader=Resources.Load<Shader>("CampaignSurface");if(!shader||!shader.isSupported)shader=Shader.Find("Standard");var m=new Material(shader){name=name,color=color,enableInstancing=true};m.SetFloat("_Glossiness",grain==0?.16f:.05f);if(m.HasProperty("_ContactAO"))m.SetFloat("_ContactAO",grain==1||grain==3?1f:grain==4?.45f:0f);mats.Add(m);
            if(grain!=0){
                m.mainTextureScale=grain==4?new Vector2(6,6):grain==3?new Vector2(2,2):Vector2.one;
                if(grainCache.TryGetValue(grain,out var existing)){m.mainTexture=existing;return m;}
                const int n=128;var t=new Texture2D(n,n,TextureFormat.RGBA32,true){name=name,wrapMode=TextureWrapMode.Repeat};var px=new Color32[n*n];uint seed=1729;
                for(int y=0;y<n;y++)for(int x=0;x<n;x++){seed=1664525u*seed+1013904223u;float noise=((seed>>24)/255f-.5f);float v=.91f+noise*.045f;
                    if(grain==1){float bend=Mathf.Sin(y*.055f)*2.2f+Mathf.Sin(y*.13f)*.8f;float line=Mathf.Sin((x+bend)*.46f);v+=line*.055f;if(line<-.95f)v-=.09f;}
                    if(grain==2)v+=Mathf.Sin(x*.7f)*Mathf.Sin(y*.7f)*.025f;
                    if(grain==3){int row=y/16;int bx=(x+(row%2)*16)%32;if(y%16<2||bx<2)v*=.67f;else v+=(row%3-1)*.035f;}
                    if(grain==4)v+=Mathf.Sin(x*.075f+y*.055f)*.045f+Mathf.Sin(x*.14f-y*.09f)*.035f;
                    px[y*n+x]=new Color(v,v*.985f,v*.95f,1);}
                t.SetPixels32(px);t.Apply(true,true);m.mainTexture=t;textures.Add(t);grainCache.Add(grain,t);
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
        void ContactShade(Transform parent,Vector3 p,float width,float depth){
            if(!softContact)return;
            V("Soft ambient contact",p,new Vector3(width,depth,1),softContact,PrimitiveType.Quad,parent,Quaternion.Euler(90,0,0));
        }
        void Facade(Vector3 p,float w,float d,float h,string sign,bool brick,Quaternion q){
            var root=new GameObject(sign+" facade").transform;root.SetParent(transform,false);root.localPosition=p;root.localRotation=q;
            Solid("Wall",new Vector3(0,h/2,0),new Vector3(w,h,d),brick?Brick:Wood,root);
            ContactShade(root,new Vector3(0,.016f,-d/2-.12f),w+.6f,1.15f);
            if(!brick)for(int i=0;i<Mathf.FloorToInt(w/.28f);i++)V("Board",new Vector3(-w/2+.14f+i*.28f,h/2,-d/2-.018f),new Vector3(.267f,h,.035f),i%7==0?Dark:Wood,parent:root);
            V("Cornice",new Vector3(0,h-.06f,-d/2-.12f),new Vector3(w+.2f,.18f,.25f),Dark,parent:root);
            V("Roof",new Vector3(0,h+.11f,0),new Vector3(w+.35f,.17f,d+.35f),Dark,parent:root);
            V("Painted fascia",new Vector3(0,h-.22f,-d/2-.15f),new Vector3(w+.06f,.09f,.09f),Gold,parent:root);
            for(int side=-1;side<=1;side+=2){V("Corner pilaster",new Vector3(side*(w/2-.12f),h/2,-d/2-.08f),new Vector3(.17f,h,.16f),Dark,parent:root);}
            V("Stone plinth",new Vector3(0,.12f,-d/2-.06f),new Vector3(w,.24f,.15f),Ochre,parent:root);
            for(int s=-1;s<=1;s+=2){
                float x=s*w*.31f;V("Window recess",new Vector3(x,1.72f,-d/2-.05f),new Vector3(.79f,1.05f,.06f),Iron,parent:root);
                for(int k=-1;k<=1;k+=2){V("Window casing",new Vector3(x+k*.43f,1.72f,-d/2-.085f),new Vector3(.075f,1.12f,.07f),Canvas,parent:root);V("Sill",new Vector3(x,1.72f+k*.54f,-d/2-.085f),new Vector3(.94f,.075f,.09f),Canvas,parent:root);}
                V("Mullion",new Vector3(x,1.72f,-d/2-.09f),new Vector3(.055f,1.0f,.08f),Wood,parent:root);
                V("Crossbar",new Vector3(x,1.72f,-d/2-.10f),new Vector3(.80f,.05f,.07f),Wood,parent:root);
                for(int side=-1;side<=1;side+=2){V("Painted shutter",new Vector3(x+side*.65f,1.72f,-d/2-.09f),new Vector3(.33f,1.08f,.06f),Cloth,parent:root);for(int slat=0;slat<5;slat++)V("Shutter slat",new Vector3(x+side*.65f,1.32f+slat*.20f,-d/2-.13f),new Vector3(.30f,.027f,.04f),Dark,parent:root);}
            }
            V("Door",new Vector3(0,1.0f,-d/2-.055f),new Vector3(.95f,2,.08f),Dark,parent:root);
            V("Handle",new Vector3(.31f,.99f,-d/2-.13f),Vector3.one*.065f,Gold,PrimitiveType.Sphere,root);
            V("Sign",new Vector3(0,h-.42f,-d/2-.1f),new Vector3(w*.85f,.42f,.07f),Dark,parent:root);
            Text(root,sign,new Vector3(0,h-.42f,-d/2-.15f),.009f,Canvas.color,Quaternion.identity);
        }
        public Rigidbody Crate(Vector3 p,float size){
            var root=new GameObject("Crated supplies");root.transform.SetParent(transform,false);root.transform.localPosition=p;
            var c=root.AddComponent<BoxCollider>();c.size=Vector3.one*size;
            V("Case",Vector3.zero,Vector3.one*size,Wood,parent:root.transform);
            for(int s=-1;s<=1;s+=2){V("Edge",new Vector3(0,s*size*.39f,-size*.51f),new Vector3(size,.07f,.035f),Dark,parent:root.transform);V("Brace",new Vector3(s*size*.4f,0,-size*.51f),new Vector3(.06f,size,.035f),Dark,parent:root.transform);}
            var b=root.AddComponent<Rigidbody>();b.mass=5;b.interpolation=RigidbodyInterpolation.Interpolate;b.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;b.maxDepenetrationVelocity=2;return b;
        }
        void Barrel(Vector3 p){
            ContactShade(transform,p+Vector3.up*.016f,1.0f,1.0f);
            var r=new GameObject("Oak barrel").transform;r.SetParent(transform,false);r.localPosition=p;
            V("Staves",Vector3.up*.40f,new Vector3(.59f,.40f,.59f),Wood,PrimitiveType.Cylinder,r);
            for(int i=0;i<3;i++)V("Iron hoop",Vector3.up*(.12f+i*.28f),new Vector3(.61f,.025f,.61f),Iron,PrimitiveType.Cylinder,r);
            var c=r.gameObject.AddComponent<CapsuleCollider>();c.center=Vector3.up*.40f;c.height=.80f;c.radius=.29f;
        }
        public Transform Person(Vector3 p,Color coat,bool hat){
            var r=new GameObject("Western townsman").transform;r.SetParent(transform,false);r.localPosition=p;
            ContactShade(r,new Vector3(0,.018f,0),.88f,.72f);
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
            for(int s=-1;s<=1;s+=2){
                V("Ink eyelid",new Vector3(s*.045f,.028f,-.101f),new Vector3(.056f,.028f,.018f),Iron,PrimitiveType.Sphere,head,Quaternion.Euler(0,s*12,s*8));
                V("Ivory eye",new Vector3(s*.045f,.027f,-.110f),new Vector3(.045f,.019f,.013f),EyeWhite,PrimitiveType.Sphere,head);
                V("Iris",new Vector3(s*.044f,.027f,-.117f),new Vector3(.017f,.019f,.009f),Cloth,PrimitiveType.Sphere,head);
                V("Pupil",new Vector3(s*.044f,.027f,-.121f),new Vector3(.008f,.012f,.006f),Iron,PrimitiveType.Sphere,head);
                V("Expressive brow",new Vector3(s*.045f,.052f,-.105f),new Vector3(.062f,.012f,.012f),Hair,PrimitiveType.Sphere,head,Quaternion.Euler(0,s*10,s*12));
                V("Ear",new Vector3(s*.105f,0,0),new Vector3(.038f,.075f,.05f),Skin,PrimitiveType.Sphere,head);
            }
            V("Hair cap",new Vector3(0,.055f,.025f),new Vector3(.225f,.215f,.20f),Hair,PrimitiveType.Sphere,head);
            V("Mouth",new Vector3(0,-.072f,-.101f),new Vector3(.068f,.008f,.014f),Hair,PrimitiveType.Sphere,head);
            if(coat.r<.32f)V("Moustache",new Vector3(0,-.052f,-.105f),new Vector3(.095f,.018f,.024f),Hair,PrimitiveType.Sphere,head);
            V("Neckerchief",new Vector3(0,1.45f,-.015f),new Vector3(.21f,.075f,.22f),coat.r>.35f?Cloth:Leather,PrimitiveType.Sphere,r);
            for(int side=-1;side<=1;side+=2)V("Tailored lapel",new Vector3(side*.075f,1.35f,-.132f),new Vector3(.065f,.22f,.026f),Dark,parent:r,q:Quaternion.Euler(0,0,side*17));
            V("Belt",new Vector3(0,.98f,0),new Vector3(.35f,.065f,.25f),Leather,PrimitiveType.Cube,r);
            V("Buckle",new Vector3(0,.98f,-.135f),new Vector3(.076f,.052f,.02f),Gold,parent:r);
            if(hat){V("Hat brim",Vector3.up*.105f,new Vector3(.39f,.019f,.32f),Leather,PrimitiveType.Cylinder,head);V("Hat crown",Vector3.up*.17f,new Vector3(.235f,.069f,.22f),Leather,PrimitiveType.Cylinder,head);V("Hatband",Vector3.up*.125f,new Vector3(.242f,.015f,.227f),Dark,PrimitiveType.Cylinder,head);}
            for(int i=0;i<4;i++)V("Waistcoat button",new Vector3(0,1.12f+i*.075f,-.15f),Vector3.one*.024f,Gold,PrimitiveType.Sphere,r);
            motion.Head=head;Heads.Add(head);return head;
        }
        void Horse(Vector3 p,float yaw){
            ContactShade(transform,p+Vector3.up*.016f,1.5f,2.4f);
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
            ContactShade(transform,p+Vector3.up*.016f,2.4f,3.5f);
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
            V("Graphic awning shade",new Vector3(.35f,.004f,5.55f),new Vector3(3.85f,.006f,2.4f),Shadow);
            for(int side=-1;side<=1;side+=2) V("Building cast shade",new Vector3(side*7.0f,.003f,4.8f),new Vector3(1.25f,.004f,16.1f),Shadow);
            for(int s=-1;s<=1;s+=2)for(int i=0;i<3;i++)Facade(new Vector3(s*9,0,-1+i*5.8f),5.4f,3.2f,3.6f,i==0?"LIVERY":i==1?"GENERAL STORE":"HOTEL",i==1,Quaternion.Euler(0,s*90,0));
            Facade(new Vector3(0,0,15),10,3,3.8f,"RACE OFFICE",false,Quaternion.identity);
            Solid("Desk top",new Vector3(0,.98f,5),new Vector3(2.25f,.10f,.85f),Dark);
            for(int s=-1;s<=1;s+=2){for(int j=-1;j<=1;j+=2)Solid("Desk leg",new Vector3(s*.96f,.47f,5+j*.33f),new Vector3(.1f,.94f,.1f),Wood);for(int j=0;j<2;j++)Solid("Canopy post",new Vector3(s*1.7f,1.5f,4.15f+j*1.8f),new Vector3(.13f,3,.13f),Dark);}
            V("Canvas awning",new Vector3(0,3,5.06f),new Vector3(3.8f,.08f,2.25f),Canvas);
            for(int i=0;i<9;i++)V("Scalloped awning stripe",new Vector3(-1.68f+i*.42f,2.94f,4.02f),new Vector3(.40f,.21f,.05f),i%2==0?Canvas:Cloth);
            for(int side=-1;side<=1;side+=2){V("Registration pennant",new Vector3(side*1.65f,2.25f,4.06f),new Vector3(.22f,.55f,.04f),Cloth);V("Desk trim",new Vector3(side*.95f,.92f,4.55f),new Vector3(.11f,.09f,.06f),Gold);}
            V("Banner",new Vector3(0,2.59f,4.12f),new Vector3(3.2f,.56f,.035f),Cloth);
            Text(transform,"STEEL BALL RUN\nOFFICIAL REGISTRATION",new Vector3(0,2.59f,4.085f),.009f,Canvas.color,Quaternion.identity);
            Horse(new Vector3(-6.4f,0,2.2f),20);Horse(new Vector3(6.4f,0,5.4f),-30);Wagon(new Vector3(6.0f,0,9.0f));
            OfficerHead=Person(new Vector3(0,0,5.8f),new Color(.22f,.25f,.22f),true);
            for(int s=-1;s<=1;s+=2){for(int i=0;i<3;i++){var h=Person(new Vector3(s*(3.2f+i*.7f),0,2.7f+i*1.65f),new Color(.31f+i*.09f,.25f,.18f+s*.035f),true);h.parent.localRotation=Quaternion.Euler(0,s*35,0);}Barrel(new Vector3(s*5.8f,0,6));Crate(new Vector3(s*5.1f,.31f,7),.60f);}
        }
        void Alley(){
            Solid("Alley earth",new Vector3(0,-.15f,7),new Vector3(15,.3f,25),Dirt);
            V("Long graphic alley shadow",new Vector3(-1.95f,.004f,7),new Vector3(1.35f,.006f,16.4f),Shadow);
            V("Fence cast shade",new Vector3(0,.006f,-3.55f),new Vector3(5.2f,.007f,.65f),Shadow);
            for(int i=0;i<3;i++){Facade(new Vector3(-4.5f,0,2+i*5.3f),5.25f,3.6f,4.2f,i==0?"STABLE":i==1?"FEED":"SUPPLIES",i==1,Quaternion.Euler(0,-90,0));Facade(new Vector3(4.5f,0,2+i*5.3f),5.25f,3.6f,4.5f,i==0?"HOTEL":i==1?"STORAGE":"WORKSHOP",i!=0,Quaternion.Euler(0,90,0));}
            for(int s=-1;s<=1;s+=2){Barrel(new Vector3(s*2.22f,0,4.4f));Crate(new Vector3(s*2.1f,.29f,8.6f),.55f);Crate(new Vector3(s*2.12f,.24f,12),.45f);}
            Solid("Rear fence",new Vector3(0,1,-4.0f),new Vector3(5.4f,2,.15f),Wood);
            for(int i=0;i<9;i++)V("Fence slat",new Vector3(-2.4f+i*.6f,1,-3.9f),new Vector3(.49f,2,.09f),i%3==0?Dark:Wood);
            for(int i=0;i<14;i++){float z=-1f+i*1.05f;V("Scuffed earth",new Vector3(Mathf.Sin(i*1.7f)*.55f,.003f,z),new Vector3(.11f,.008f,.23f),Dark,PrimitiveType.Sphere,q:Quaternion.Euler(0,i*27,0));}
            Text(transform,"MAIN STREET",new Vector3(0,2.8f,14.8f),.012f,Canvas.color,Quaternion.identity);
        }
        void Horizon(bool alley){
            // Silhouette layers outside the navigable space; no colliders or extra lights.
            for(int i=0;i<12;i++){float a=i*Mathf.PI/6;Vector3 p=new Vector3(Mathf.Cos(a)*33,-1,5+Mathf.Sin(a)*33);V("Distant mesa",p+Vector3.up*(2+i%3),new Vector3(11+i%4,5+i%3*2,8),Ochre,PrimitiveType.Cylinder,q:Quaternion.Euler(0,i*29,0));}
            if(!alley)for(int s=-1;s<=1;s+=2)for(int i=0;i<4;i++){Vector3 p=new Vector3(s*(10.1f+i*.35f),0,-3+i*1.6f);V("Saguaro trunk",p+Vector3.up*.67f,new Vector3(.17f,.67f,.17f),Sage,PrimitiveType.Capsule);V("Saguaro branch",p+new Vector3(s*.19f,.70f,0),new Vector3(.13f,.32f,.13f),Sage,PrimitiveType.Capsule,q:Quaternion.Euler(0,0,-s*28));}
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

}
