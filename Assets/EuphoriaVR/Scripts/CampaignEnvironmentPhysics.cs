using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace EuphoriaVR {
    // Scene-owned shared materials, contact audio, limited physical fragment pool.
    public sealed class CampaignEnvironmentPhysics:MonoBehaviour {
        public enum Surface { Wood, Glass, Metal, Leather, Fabric, Stone, Earth }
        public struct Profile {public Surface surface;public float mass,fracture,curl;public Profile(Surface s,float m,float f,float c){surface=s;mass=m;fracture=f;curl=c;}}
        public static bool ProfileFor(string id,out Profile p){
            switch(id){
                case "corked_glass_bottle": case "ink_bottle":p=new Profile(Surface.Glass,.32f,1.3f,.70f);return true;
                case "tin_camp_mug":p=new Profile(Surface.Metal,.24f,0,.76f);return true;
                case "brass_desk_lamp":case "oil_lantern":p=new Profile(Surface.Metal,1.1f,0,.62f);return true;
                case "ribbed_waste_bin":p=new Profile(Surface.Metal,2.3f,0,.55f);return true;
                case "wooden_pail":p=new Profile(Surface.Wood,1.4f,0,.68f);return true;
                case "round_stool":p=new Profile(Surface.Wood,3.2f,13f,.62f);return true;
                case "spindle_back_chair":p=new Profile(Surface.Wood,5.2f,17f,.62f);return true;
                case "plank_writing_table":p=new Profile(Surface.Wood,19f,44f,.48f);return true;
                case "wooden_bench":p=new Profile(Surface.Wood,12f,32f,.52f);return true;
                case "oak_barrel":p=new Profile(Surface.Wood,13f,34f,.48f);return true;
                case "cross_braced_crate":p=new Profile(Surface.Wood,5.5f,19f,.55f);return true;
                case "open_produce_box":p=new Profile(Surface.Wood,1.2f,8f,.66f);return true;
                case "leather_travel_trunk":p=new Profile(Surface.Leather,9f,0,.54f);return true;
                case "western_saddle":p=new Profile(Surface.Leather,5.2f,0,.56f);return true;
                case "bound_hay_bale":p=new Profile(Surface.Fabric,9f,0,.48f);return true;
                case "tied_feed_sack":p=new Profile(Surface.Fabric,6.5f,0,.57f);return true;
                case "strapped_bedroll":case "coiled_lariat":p=new Profile(Surface.Fabric,1.5f,0,.66f);return true;
                case "open_ruled_ledger":p=new Profile(Surface.Leather,.85f,0,.56f);return true;
                case "twelve_spoke_wheel":p=new Profile(Surface.Wood,7f,20f,.52f);return true;
                default:p=default;return false;
            }
        }
        public static float GripForce(float mass,bool twoHands,bool fixture)=>fixture?(mass<.5f?35f:twoHands?140f:90f):Mathf.Clamp(100f+mass*14f,100f,twoHands?470f:310f);
        CampaignWorld world;static CampaignEnvironmentPhysics current;
        readonly Dictionary<Surface,PhysicsMaterial> materials=new();
        readonly Dictionary<Surface,AudioClip[]> sounds=new();
        readonly List<CampaignPhysicalProp> props=new();
        readonly List<Fragment> fragments=new();
        Mesh shardMesh,woodFragmentMesh;Material shardMaterial;
        readonly Collider[] recoveryHits=new Collider[24];
        readonly AudioSource[] voices=new AudioSource[4];
        int voiceIndex,variant,scanIndex;float nextScan,nextSound;
        const int FragmentLimit=18;
        const int SceneMask=~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer));
        sealed class Fragment { public GameObject go;public Rigidbody body;public Renderer renderer;public float expires; }
        public void Setup(CampaignWorld owner){
            world=owner;current=this;
            foreach(Surface surface in Enum.GetValues(typeof(Surface))){
                float friction=surface==Surface.Glass?.28f:surface==Surface.Metal?.38f:surface==Surface.Leather?.76f:surface==Surface.Fabric?.82f:surface==Surface.Earth?.69f:surface==Surface.Stone?.64f:.58f;
                materials[surface]=new PhysicsMaterial("Frontier / "+surface){dynamicFriction=friction,staticFriction=Mathf.Min(.95f,friction+.13f),bounciness=surface==Surface.Metal?.13f:surface==Surface.Glass?.04f:.025f,frictionCombine=PhysicsMaterialCombine.Average,bounceCombine=PhysicsMaterialCombine.Minimum};
                sounds[surface]=new[]{MakeSound(surface,0),MakeSound(surface,1),MakeSound(surface,2)};
            }
            for(int i=0;i<voices.Length;i++){
                var go=new GameObject("Pooled environmental contact audio");go.transform.SetParent(transform,false);
                var source=go.AddComponent<AudioSource>();source.playOnAwake=false;source.spatialBlend=1;source.dopplerLevel=0;source.minDistance=.65f;source.maxDistance=18;voices[i]=source;
            }
        }
        static AudioClip MakeSound(Surface type,int kind){
            const int rate=22050;float duration=kind==2?.42f:kind==1?.23f:.15f;var data=new float[(int)(duration*rate)];uint seed=(uint)(73+(int)type*1249+kind*831);float low=0;
            for(int i=0;i<data.Length;i++){seed=1664525u*seed+1013904223u;float noise=(seed>>8)/16777215f*2-1;float time=i/(float)rate;low=Mathf.Lerp(low,noise,.14f);
                float freq=type==Surface.Glass?1850:type==Surface.Metal?690:type==Surface.Wood?175:type==Surface.Stone?110:80;
                float ring=Mathf.Sin(time*freq*2*Mathf.PI)+.32f*Mathf.Sin(time*freq*3.38f*2*Mathf.PI);
                float high=type==Surface.Glass||type==Surface.Metal?.34f:.09f;
                float envelope=kind==1?Mathf.Sin(Mathf.PI*i/data.Length):Mathf.Exp(-time*(kind==2?9:24));
                float crack=kind==2?Mathf.Pow(Mathf.Abs(Mathf.Sin(time*137)),6)*noise*.48f:0;
                data[i]=Mathf.Clamp((low*.52f+noise*high+ring*(type==Surface.Fabric||type==Surface.Leather?.025f:.16f)+crack)*envelope,-.9f,.9f);
            }
            var clip=AudioClip.Create(type+" / "+kind,data.Length,1,rate,false);clip.SetData(data,0);return clip;
        }
        public void SetSurface(Collider c,Material material){
            if(!c)return;string name=material?material.name.ToLowerInvariant():"";
            Surface s=name.Contains("brass")||name.Contains("iron")||name.Contains("indigo ink")?Surface.Metal:name.Contains("leather")?Surface.Leather:name.Contains("canvas")||name.Contains("cloth")?Surface.Fabric:name.Contains("brick")||name.Contains("stone")?Surface.Stone:name.Contains("earth")||name.Contains("dirt")||name.Contains("road")||name.Contains("yard")?Surface.Earth:Surface.Wood;
            if(materials.TryGetValue(s,out var pm))c.sharedMaterial=pm;
        }
        BoxCollider Box(GameObject go,Vector3 center,Vector3 size,Surface s){
            var c=go.AddComponent<BoxCollider>();c.center=center;c.size=size;c.sharedMaterial=materials[s];return c;
        }
        void Compound(GameObject go,string id,Vector3 size,Surface s){
            float x=size.x,y=size.y,z=size.z;
            if(id=="spindle_back_chair"||id=="round_stool"||id=="plank_writing_table"||id=="wooden_bench"){
                bool chair=id=="spindle_back_chair";float seat=chair?y*.50f:y*.90f,thick=Mathf.Clamp(y*.10f,.035f,.085f);
                Box(go,new Vector3(0,seat,0),new Vector3(x*.96f,thick,z*.96f),s);
                for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2)Box(go,new Vector3(a*x*.36f,seat*.5f,b*z*.36f),new Vector3(Mathf.Min(.10f,x*.16f),seat,Mathf.Min(.10f,z*.16f)),s);
                if(chair){for(int a=-1;a<=1;a+=2)Box(go,new Vector3(a*x*.36f,(seat+y)*.5f,z*.40f),new Vector3(.045f,y-seat,.05f),s);Box(go,new Vector3(0,y*.87f,z*.40f),new Vector3(x*.84f,.09f,.045f),s);}
            }else if(id=="open_produce_box"){
                float thick=.025f;Box(go,new Vector3(0,thick*.5f,0),new Vector3(x,thick,z),s);
                for(int a=-1;a<=1;a+=2){Box(go,new Vector3(a*(x*.5f-thick*.5f),y*.5f,0),new Vector3(thick,y,z),s);Box(go,new Vector3(0,y*.5f,a*(z*.5f-thick*.5f)),new Vector3(x-2*thick,y,thick),s);}
            }else if(s==Surface.Glass&&y>Mathf.Max(x,z)*1.4f){
                var c=go.AddComponent<CapsuleCollider>();c.center=Vector3.up*y*.5f;c.radius=Mathf.Min(x,z)*.46f;c.height=y*.95f;c.sharedMaterial=materials[s];
            }else if(id=="oak_barrel"||id=="wooden_pail"||id=="ribbed_waste_bin"){
                Box(go,Vector3.up*y*.5f,new Vector3(x*.73f,y*.96f,z*.94f),s);Box(go,Vector3.up*y*.5f,new Vector3(x*.94f,y*.96f,z*.73f),s);
            }else Box(go,Vector3.up*y*.5f,size*.94f,s);
        }
        public void RegisterLoose(GameObject go,string id,Vector3 size,Profile profile,float overrideMass){
            if(!go||go.GetComponent<CampaignPhysicalProp>())return;foreach(var c in go.GetComponentsInChildren<Collider>()){c.enabled=false;DisposeOwned(c);}
            Compound(go,id,size,profile.surface);var body=go.GetComponent<Rigidbody>();if(!body)body=go.AddComponent<Rigidbody>();body.mass=overrideMass>0?overrideMass:profile.mass;
            body.interpolation=RigidbodyInterpolation.Interpolate;body.collisionDetectionMode=body.mass<2?CollisionDetectionMode.ContinuousDynamic:CollisionDetectionMode.ContinuousSpeculative;
            body.maxDepenetrationVelocity=1.7f;body.maxAngularVelocity=16;body.maxLinearVelocity=8;body.linearDamping=.12f;body.angularDamping=.32f;body.sleepThreshold=.018f;body.solverIterations=8;body.solverVelocityIterations=3;
            var prop=go.AddComponent<CampaignPhysicalProp>();prop.Setup(this,body,profile.surface,profile.fracture,profile.curl,false,false,size);props.Add(prop);
        }
        public void RegisterFixture(Rigidbody body,Surface s){
            if(!body||body.GetComponent<CampaignPhysicalProp>())return;var prop=body.gameObject.AddComponent<CampaignPhysicalProp>();prop.Setup(this,body,s,0,.62f,true,false,Vector3.one);props.Add(prop);
            foreach(var c in body.GetComponentsInChildren<Collider>())if(c&&c.attachedRigidbody==body&&!c.sharedMaterial)c.sharedMaterial=materials[s];
        }
        public void RegisterPane(Rigidbody body,Vector3 size){
            var c=body.GetComponent<Collider>();if(c)c.sharedMaterial=materials[Surface.Glass];
            var prop=body.gameObject.AddComponent<CampaignPhysicalProp>();prop.Setup(this,body,Surface.Glass,1.7f,.5f,true,true,size);props.Add(prop);
        }
        public static void HandImpact(Collision c){
            if(!current||!current.isActiveAndEnabled||c.contactCount==0)return;
            var collider=c.collider;if(!collider||collider.gameObject.layer==EuphoriaRig.BodyLayer||collider.gameObject.layer==EuphoriaBodyProxy.Layer)return;string n=collider.name.ToLowerInvariant();
            var surface=n.Contains("brick")||n.Contains("wall")?Surface.Stone:n.Contains("road")||n.Contains("terrain")?Surface.Earth:n.Contains("iron")||n.Contains("metal")?Surface.Metal:Surface.Wood;
            current.PlayContact(surface,c.GetContact(0).point,c.relativeVelocity.magnitude,0);
        }
        public void PlayContact(Surface s,Vector3 point,float strength,int kind){
            if(!isActiveAndEnabled||!Application.isFocused||(kind!=2&&Time.unscaledTime<nextSound)||strength<.25f)return;
            var camera=Camera.main;if(!camera||(camera.transform.position-point).sqrMagnitude>18*18)return;
            nextSound=Time.unscaledTime+.055f;
            var source=voices[voiceIndex++%voices.Length];source.Stop();source.transform.position=point;source.pitch=.90f+(variant++%5)*.05f;
            source.PlayOneShot(sounds[s][Mathf.Clamp(kind,0,2)],Mathf.Clamp(.12f+strength*.095f,.1f,kind==2?.78f:.52f));
        }
        public void Fracture(CampaignPhysicalProp prop,Vector3 point,Vector3 direction,float impact){
            if(!prop||!world)return;PlayContact(prop.Kind,point,impact,2);
            var camera=Camera.main;if(!camera||(camera.transform.position-point).sqrMagnitude>20*20)return;
            int count=PlayerPrefs.GetInt("Euphoria.CampaignGraphics",1)==0?4:prop.Kind==Surface.Glass?7:5;
            Bounds bounds=prop.VisualBounds;Vector3 center=bounds.center;
            for(int i=0;i<count;i++){
                Fragment fragment=null;foreach(var entry in fragments)if(!entry.go.activeSelf){fragment=entry;break;}
                if(fragment==null){if(fragments.Count>=FragmentLimit)break;fragment=NewFragment();fragments.Add(fragment);}
                float seed=i*2.399963f+variant*.77f;Vector3 spread=new Vector3(Mathf.Sin(seed),.35f+(i%3)*.28f,Mathf.Cos(seed));
                bool glass=prop.Kind==Surface.Glass;
                Vector3 size=glass?new Vector3(.025f+(i%3)*.014f,.055f,.008f):new Vector3(.10f,.045f,.23f);
                Vector3 position=center+Vector3.Scale(bounds.extents*.36f,spread);
                if(Physics.CheckSphere(position,.035f,SceneMask,QueryTriggerInteraction.Ignore)){position=point+spread*.10f;if(Physics.CheckSphere(position,.035f,SceneMask,QueryTriggerInteraction.Ignore))continue;}
                fragment.go.transform.localScale=size;fragment.go.transform.SetPositionAndRotation(position,Quaternion.Euler(i*71,i*113,i*39));
                if(glass&&!shardMaterial){shardMaterial=new Material(world.Iron){name="Blue-green fractured glass",color=new Color(.50f,.70f,.73f)};if(shardMaterial.HasProperty("_Glossiness"))shardMaterial.SetFloat("_Glossiness",.94f);}
                fragment.renderer.sharedMaterial=glass?shardMaterial:world.Wood;
                world.ApplyFragmentInk(fragment.renderer);
                fragment.go.GetComponent<MeshFilter>().sharedMesh=glass?ShardMesh():woodFragmentMesh;
                fragment.go.GetComponent<Collider>().sharedMaterial=materials[prop.Kind];
                fragment.body.mass=glass?.035f:.16f;fragment.expires=Time.unscaledTime+5.5f;fragment.go.SetActive(true);fragment.body.position=position;fragment.body.rotation=fragment.go.transform.rotation;
                fragment.body.linearVelocity=Vector3.ClampMagnitude(spread*Mathf.Min(2.4f,impact*.26f)+direction*.65f,3.2f);fragment.body.angularVelocity=spread*5f;
            }
        }
        Fragment NewFragment(){
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name="Pooled environmental fragment";go.transform.SetParent(transform,false);go.SetActive(false);
            var body=go.AddComponent<Rigidbody>();body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;body.maxLinearVelocity=5;body.maxAngularVelocity=10;body.maxDepenetrationVelocity=1;
            var marker=go.AddComponent<CampaignPhysicalProp>();marker.Setup(this,body,Surface.Wood,0,0,false,false,Vector3.one);marker.MarkFragment();
            if(!woodFragmentMesh)woodFragmentMesh=go.GetComponent<MeshFilter>().sharedMesh;
            var renderer=go.GetComponent<Renderer>();renderer.shadowCastingMode=ShadowCastingMode.Off;return new Fragment{go=go,body=body,renderer=renderer};
        }
        Mesh ShardMesh(){
            if(shardMesh)return shardMesh;
            // A small triangular prism; physical box collider is intentionally simpler than the visual shard.
            shardMesh=new Mesh{name="Reusable triangular glass shard"};
            shardMesh.vertices=new[]{new Vector3(-.5f,-.5f,-.5f),new Vector3(.5f,-.38f,-.5f),new Vector3(-.18f,.5f,-.5f),new Vector3(-.5f,-.5f,.5f),new Vector3(.5f,-.38f,.5f),new Vector3(-.18f,.5f,.5f)};
            shardMesh.triangles=new[]{0,2,1,3,4,5,0,1,4,0,4,3,1,2,5,1,5,4,2,0,3,2,3,5};shardMesh.RecalculateNormals();shardMesh.RecalculateBounds();return shardMesh;
        }
        void Update(){
            foreach(var f in fragments)if(f.go.activeSelf&&Time.unscaledTime>=f.expires){f.body.linearVelocity=Vector3.zero;f.body.angularVelocity=Vector3.zero;f.go.SetActive(false);}
            if(Time.unscaledTime<nextScan||props.Count==0)return;nextScan=Time.unscaledTime+.15f;
            var camera=Camera.main;if(!camera)return;int work=Mathf.Min(18,props.Count);
            for(int i=0;i<work;i++){if(scanIndex>=props.Count||scanIndex<0)scanIndex=0;var prop=props[scanIndex++];if(!prop||prop.Broken||prop.Fixture||prop.Held)continue;var body=prop.Body;if(!body)continue;
                Vector3 point=body.position;float distance=(point-camera.transform.position).sqrMagnitude;
                if(prop.DistanceDormant){if(distance<35*35||float.IsNaN(distance)||float.IsInfinity(distance))prop.Wake();else continue;}if(body.isKinematic)continue;
                if(float.IsNaN(point.sqrMagnitude)||float.IsInfinity(point.sqrMagnitude)||point.y<CampaignWorld.FrontierHeight(point.x,point.z)-.65f||!CampaignWorld.FrontierContains(point,2)){
                    Vector3 safe=prop.OriginalPosition;Vector3 extents=prop.OriginalSize*.43f;int n=Physics.OverlapBoxNonAlloc(safe+Vector3.up*prop.OriginalSize.y*.5f,extents,recoveryHits,prop.OriginalRotation,SceneMask,QueryTriggerInteraction.Ignore);
                    if(n==0){body.position=safe;body.rotation=prop.OriginalRotation;body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;body.Sleep();}
                    else prop.RetireLost(); // optional prop only, never a mission item
                }else if(distance>46*46&&body.IsSleeping())prop.SuspendDistant();
            }
        }
        static void DisposeOwned(UnityEngine.Object obj){if(!obj)return;if(Application.isPlaying)Destroy(obj);else DestroyImmediate(obj);}
        void OnDestroy(){if(current==this)current=null;DisposeOwned(shardMesh);DisposeOwned(shardMaterial);foreach(var m in materials.Values)DisposeOwned(m);foreach(var bank in sounds.Values)foreach(var clip in bank)DisposeOwned(clip);}
    }
}
