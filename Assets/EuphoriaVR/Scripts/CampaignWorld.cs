using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace EuphoriaVR {
    // Original procedural fallback art; no third-party asset dependencies.
    public sealed partial class CampaignWorld : MonoBehaviour {
        readonly List<Mesh> combinedMeshes=new();readonly List<Material> mats=new();readonly List<Texture2D> textures=new();
        static readonly Dictionary<int,Texture2D> grainCache=new();
        static readonly Dictionary<int,Texture2D> detailCache=new();
        readonly Dictionary<Material,Material> architectureMaterials=new();
        public Material Wood,Dark,Dirt,Brick,Canvas,Cloth,Leather,Skin,Iron,Gold,EyeWhite,Hair,Sage,Ochre,Shadow;
        Material signInk,softContactMaterial;Font signFont;
        readonly List<Transform> titleFlags=new();readonly List<Transform> titleLanterns=new();
        bool titleScene;Light titleSun;ParticleSystem titleDust;float titleWeatherAt;Material titleDustMaterial;
        readonly List<(Transform target,Transform shade,float width,float depth)> dynamicContacts=new();
        public Transform OfficerHead;
        bool approvedEnvironment;
        public bool CompactCampActive {get;private set;}
        public static Rect CompactCampBounds=>new Rect(-11.5f,-6.5f,23f,23f);
        public Rect PlayableBounds=>CompactCampActive?CompactCampBounds:FrontierBounds;
        public bool ContainsPlayable(Vector3 point,float margin=0){var bounds=PlayableBounds;return point.x>=bounds.xMin-margin&&point.x<=bounds.xMax+margin&&point.z>=bounds.yMin-margin&&point.z<=bounds.yMax+margin;}
        Material sea,foam,frontierSky;
        CampaignEnvironmentPhysics environmentPhysics;
        float fogFloor;
        public GameObject EntryMedal {get;private set;}
        public GameObject EntryBadge {get;private set;}
        Transform entryCase,entryCaseLid;BoxCollider entryCaseBase;bool entryIssuing;
        public bool EntryItemsReady {get;private set;}
        public bool EntryPresentationRunning=>entryIssuing;
        static bool frontierAtmosphere;
        public static void ApplyAtmosphere(int profile,bool alley){
            profile=Mathf.Clamp(profile,0,2);
            float start=frontierAtmosphere?58f:alley?24f:30f, end=frontierAtmosphere?175f:alley?95f:105f;
            const float haze=0f; // No atmospheric scattering or distance haze in any graphics preset.
            const float ao=0f; // No artificial contact shadows.
            Color tint=alley?new Color(.66f,.57f,.44f):frontierAtmosphere?new Color(.78f,.70f,.54f):new Color(.77f,.61f,.42f);
            Shader.SetGlobalVector("_CampaignAtmosphere",new Vector4(start,1f/(end-start),haze,ao));
            Shader.SetGlobalColor("_CampaignHazeColor",tint);
            Shader.SetGlobalFloat("_CampaignFogStrength",0f);
            Shader.SetGlobalFloat("_CampaignDetailQuality",profile==0?.30f:profile==1?.78f:1f);
            Shader.SetGlobalVector("_FrontierVisual",new Vector4(0f,CampaignPerformance.GlowScale,CampaignPerformance.GradeEnabled?.8f:0,profile));
            RenderSettings.fog=false;RenderSettings.fogDensity=0f;
        }
        public readonly List<Transform> Heads=new();
        public void Build(bool alley,bool title=false){var stages=BuildStages(alley,title,null);while(stages.MoveNext()){} }
        public IEnumerator BuildStages(bool alley,bool title,System.Action<float,string> report){
            report?.Invoke(.10f,"Preparing materials and atmosphere");yield return null;
            if(!title){environmentPhysics=GetComponent<CampaignEnvironmentPhysics>();if(!environmentPhysics){environmentPhysics=gameObject.AddComponent<CampaignEnvironmentPhysics>();environmentPhysics.Setup(this);}var blood=GetComponent<EuphoriaBloodWorld>();if(!blood)blood=gameObject.AddComponent<EuphoriaBloodWorld>();blood.Quality=1;}
            Wood=Mat("Honey cedar",new Color(.76f,.50f,.28f),1);Dark=Mat("Ink walnut",new Color(.32f,.18f,.14f),1);
            Dirt=Mat("Painted ochre earth",alley?new Color(.72f,.57f,.34f):new Color(.90f,.78f,.43f),4);
            Brick=Mat("Terracotta",new Color(.72f,.35f,.26f),3);Canvas=Mat("Cream canvas",new Color(.98f,.87f,.66f),2);
            Cloth=Mat("Indigo",new Color(.22f,.30f,.35f),2);Leather=Mat("Vegetable-tanned hide",new Color(.34f,.21f,.13f),5);
            Skin=Mat("Warm skin",new Color(.88f,.65f,.50f),6);Iron=Mat("Indigo ink",new Color(.12f,.13f,.20f),0);Gold=Mat("Brass",new Color(.95f,.70f,.30f),0);
            EyeWhite=Mat("Ivory",new Color(.95f,.91f,.79f),0);Hair=Mat("Espresso",new Color(.24f,.14f,.13f),0);Sage=Mat("Desert sage",new Color(.47f,.61f,.41f),0);Ochre=Mat("Sandstone",new Color(.82f,.49f,.31f),4);Shadow=Mat("Ground contact ink",alley?new Color(.39f,.25f,.24f):new Color(.61f,.43f,.27f),0);
            RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.67f,.75f,.83f);RenderSettings.ambientEquatorColor=new Color(.49f,.48f,.45f);RenderSettings.ambientGroundColor=new Color(.31f,.29f,.24f);
            RenderSettings.fog=false;RenderSettings.fogDensity=0f;
            titleScene=title;frontierAtmosphere=!title;fogFloor=0;Shader.SetGlobalFloat("_FrontierFogFloor",0);Shader.SetGlobalVector("_FrontierRoom",Vector4.zero);Shader.SetGlobalVector("_FrontierRoomAxis",Vector4.zero);Shader.SetGlobalVector("_FrontierRoomLamp",Vector4.zero);CampaignPerformance.SetArea(alley);
            // Contact shadow quads are intentionally not allocated.
            var sun=new GameObject("Sun").AddComponent<Light>();sun.transform.SetParent(transform,false);sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(title?17:alley?34:64,title?-62:alley?-40:-29,0);sun.color=title?new Color(1,.77f,.50f):new Color(1,.95f,.86f);sun.intensity=title?1.20f:alley?1.0f:1.12f;if(title)titleSun=sun;sun.shadows=LightShadows.None;sun.shadowStrength=0f;sun.shadowBias=.035f;sun.shadowNormalBias=.28f;sun.shadowNearPlane=.2f;sun.renderMode=LightRenderMode.ForcePixel;RenderSettings.sun=sun;CampaignPerformance.ApplyEnvironmentShadows(CampaignPerformance.FixedProfile);
            Shader.SetGlobalVector("_CampaignSunDirection",-sun.transform.forward);Shader.SetGlobalColor("_CampaignShadowTint",alley?new Color(.42f,.47f,.56f):new Color(.43f,.49f,.57f));
            var skyShader=Resources.Load<Shader>("CampaignSky");if(skyShader&&skyShader.isSupported){frontierSky=new Material(skyShader);frontierSky.SetFloat("_Dusk",alley?.65f:title?.78f:0);RenderSettings.skybox=frontierSky;mats.Add(frontierSky);}
            var camera=Camera.main;if(camera){camera.farClipPlane=title?90f:175f;camera.clearFlags=frontierSky?CameraClearFlags.Skybox:CameraClearFlags.SolidColor;camera.backgroundColor=alley?new Color(.59f,.69f,.77f):new Color(.53f,.76f,.84f);}
            Shader.SetGlobalVector("_CampaignInterior",title||alley?Vector4.zero:new Vector4(0,5.55f,2.65f,2.32f));
            // Reset on every scene; the compact office configures its own static porch footprint.
            Shader.SetGlobalVector("_CampaignPorch",Vector4.zero);Shader.SetGlobalVector("_CampaignPorchInfo",Vector4.zero);
            report?.Invoke(.21f,"Materials and lighting ready");yield return null;
            if(title){approvedEnvironment=false;TitleVista();report?.Invoke(.34f,"Title landscape ready");yield return null;var titleStages=BuildTitleStreetStages(report);while(titleStages.MoveNext())yield return null;report?.Invoke(.78f,"Title scene assembled");yield return null;}
            else if(alley){approvedEnvironment=false;var stages=BuildFrontierStages(alley,report);while(stages.MoveNext())yield return null;}
            else {var campStages=BuildCompactCamp(report);while(campStages.MoveNext())yield return campStages.Current;}
            report?.Invoke(.86f,"Combining static scenery");yield return null;CombineStaticGeometry();
            // Only converted map geometry participates; all actor, horse and fallback renderers are excluded.
            foreach(var r in GetComponentsInChildren<Renderer>(true)){
                if(!r)continue;var mat=r.sharedMaterial;string shader=mat&&mat.shader?mat.shader.name:"";
                bool actor=r.GetComponentInParent<CampaignTownMotion>()||r.GetComponentInParent<CampaignHorse>()||r.GetComponentInParent<EuphoriaRig>()||r.GetComponentInParent<EuphoriaSmoothHuman>();
                if(CompactCampActive&&(shader=="Euphoria/CampaignClassicCampSurface"||shader=="Euphoria/CampaignGround")){r.receiveShadows=true;}
                else if(actor|| (shader!="Euphoria/CampaignMapSurface"&&shader!="Euphoria/CampaignMapGround")){r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;}
            }
            report?.Invoke(.92f,"Checking collision and scene geometry");yield return null;if(FrontierActive)AuditFrontierRuntime();else if(CompactCampActive)AuditCompactCamp();
        }
        Material Mat(string name,Color color,int grain){
            var shader=Resources.Load<Shader>("CampaignSurface");if(!shader||!shader.isSupported)shader=Shader.Find("Standard");var m=new Material(shader){name=name,color=color,enableInstancing=true};m.SetFloat("_Glossiness",grain==0?.28f:grain==5?.24f:.08f);if(m.HasProperty("_Metallic")){bool brass=name=="Brass",iron=name=="Indigo ink";m.SetFloat("_Metallic",brass?.85f:iron?.65f:0);m.SetFloat("_Reflection",brass?.85f:iron?.55f:grain==5?.18f:.08f);m.SetFloat("_SkinLight",grain==6?.65f:0);}if(m.HasProperty("_ContactAO"))m.SetFloat("_ContactAO",0f);mats.Add(m);
            if(grain!=0){
                m.mainTextureScale=Vector2.one;
                if(!grainCache.TryGetValue(grain,out var albedo)||!albedo){
                    albedo=Resources.Load<Texture2D>("WesternMaterials/Albedo"+grain);
                    var detail=Resources.Load<Texture2D>("WesternMaterials/Detail"+grain);
                    if(!albedo||!detail){var generated=GenerateMaterialTextures(grain,false);albedo=generated.albedo;detail=generated.detail;}
                    // Shared across title, registration and flashback. Fixed eight textures, no repeated scene generation.
                    grainCache[grain]=albedo;detailCache[grain]=detail;
                }
                m.mainTexture=albedo;
                if(m.HasProperty("_SurfaceDetail")){m.SetTexture("_SurfaceDetail",detailCache[grain]);m.SetFloat("_DetailStrength",grain==1?.83f:grain==2?.58f:grain==3?.94f:grain==4?.85f:grain==5?.67f:grain==6?.09f:grain==7?.38f:.45f);}
            }return m;
        }
        public static bool TryMaterialMaps(int grain,out Texture2D albedo,out Texture2D detail){
            grainCache.TryGetValue(grain,out albedo);detailCache.TryGetValue(grain,out detail);
            return albedo&&detail;
        }
        public static (Texture2D albedo,Texture2D detail) GenerateMaterialTextures(int grain,bool readable,int resolution=512){
                    int n=Mathf.Clamp(resolution,256,1024);int count=n*n;var pixels=new Color32[count];var relief=new float[count];var packed=new Color32[count];
                    for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                        float u=x/(float)n,v=y/(float)n;
                        float noise=PeriodicNoise(u,v,32,grain*43),coarse=PeriodicNoise(u,v,8,grain*17),fine=PeriodicNoise(u,v,128,grain*73);
                        float tone=.80f+coarse*.13f+noise*.08f,height=.5f+fine*.05f;
                        if(grain==1){
                            float warp=Mathf.Sin(v*2*Mathf.PI)*.022f+Mathf.Sin(v*6*Mathf.PI)*.009f;
                            float line=Mathf.Sin((u+warp+noise*.006f)*Mathf.PI*2*28);
                            float seam=Mathf.Abs(Mathf.Sin(u*Mathf.PI*4));
                            tone=.76f+line*.065f+coarse*.17f+fine*.04f;height=.48f+line*.075f+noise*.04f;
                            if(seam<.045f){tone*=.56f;height=.18f;}
                            // Uneven earlywood, worn seams and multiple elliptical knots; all samples tile.
                            float knot=Mathf.Sqrt(Mathf.Pow((u-.37f)*3.0f,2)+Mathf.Pow((v-.58f)*.9f,2));
                            float knot2=Mathf.Sqrt(Mathf.Pow((u-.81f)*3.2f,2)+Mathf.Pow((v-.23f)*1.1f,2));
                            float rings=Mathf.Exp(-knot*18)*Mathf.Sin(knot*120)+Mathf.Exp(-knot2*20)*Mathf.Sin(knot2*104);
                            tone-=Mathf.Exp(-knot*24)*.26f+Mathf.Exp(-knot2*26)*.21f;
                            tone+=rings*.10f+(coarse-.5f)*.15f; height+=rings*.045f;
                            float wear=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.035f,.12f,seam)))*noise;
                            tone-=wear*.09f;
                        }else if(grain==2){
                            float weave=Mathf.Sin(u*Mathf.PI*2*96)*Mathf.Sin(v*Mathf.PI*2*96);float nap=PeriodicNoise(u,v,48,217);
                            tone=.80f+coarse*.10f+weave*.065f+noise*.04f+nap*.035f;height=.50f+weave*.045f+nap*.022f;
                        }else if(grain==3){
                            float row=v*8,bx=Mathf.Repeat(u*4+Mathf.Floor(row)*.5f,1),by=Mathf.Repeat(row,1);
                            float edge=Mathf.Min(Mathf.Min(bx,1-bx),Mathf.Min(by,1-by));
                            float chippedEdge=edge-(noise-.5f)*.025f;
                            float brick=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.025f,.063f,chippedEdge));
                            float faceTone=.64f+coarse*.24f+noise*.14f+fine*.065f;
                            tone=Mathf.Lerp(.41f+noise*.10f,faceTone,brick);height=Mathf.Lerp(.14f,.58f+noise*.075f,brick);
                        }else if(grain==5){
                            float pores=PeriodicNoise(u,v,192,515);tone=.76f+coarse*.15f+fine*.06f;height=.49f+pores*.075f+noise*.045f;
                        }else if(grain==6){
                            tone=.91f+coarse*.045f+fine*.025f;height=.50f+fine*.023f;
                        }else if(grain==7){
                            float fur=Mathf.Sin((u+noise*.006f)*Mathf.PI*2*112);tone=.81f+coarse*.11f+fur*.025f;height=.50f+fur*.035f+fine*.02f;
                        }else{
                            tone=.76f+coarse*.17f+noise*.10f+fine*.08f;height=.45f+noise*.12f+fine*.045f;
                            float grit=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.82f,.98f,fine));float wear=PeriodicNoise(u,v,4,413);tone-=grit*.16f+(1-wear)*.08f;height+=grit*.12f;
                        }
                        int k=y*n+x;relief[k]=height;pixels[k]=new Color(tone,tone*(grain==3?.94f:.98f),tone*(grain==4?.90f:.95f),1);
                    }
                    for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                        int k=y*n+x;float dx=relief[y*n+(x+1)%n]-relief[y*n+(x+n-1)%n],dy=relief[((y+1)%n)*n+x]-relief[((y+n-1)%n)*n+x];
                        Vector3 normal=new Vector3(-dx*2.8f,-dy*2.8f,1).normalized;
                        float rough=Mathf.Clamp01((grain==2?.86f:grain==1?.73f:grain==3?.88f:grain==5?.66f:grain==6?.64f:grain==7?.76f:.94f)+(relief[k]-.5f)*.21f);
                        packed[k]=new Color(normal.x*.5f+.5f,normal.y*.5f+.5f,rough,Mathf.Lerp(.60f,1,Mathf.Clamp01(relief[k]*1.6f)));
                    }
                    var albedo=new Texture2D(n,n,TextureFormat.RGBA32,true,false){name="Western albedo "+grain,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=2};
                    albedo.SetPixels32(pixels);albedo.Apply(true,!readable);
                    var detail=new Texture2D(n,n,TextureFormat.RGBA32,true,true){name="Western packed relief "+grain,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=2};
                    detail.SetPixels32(packed);detail.Apply(true,!readable);

            return (albedo,detail);
        }
        // Tileable sand relief: irregular clustered grains at millimetre scale, not broad dirt mottling.
        static Texture2D coastalSandDetail;
        public static Texture2D GenerateCoastalSandDetail(int resolution=512,bool readable=false){
            int n=Mathf.Clamp(Mathf.ClosestPowerOfTwo(resolution),128,512);
            var heights=new float[n*n];var packed=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float u=x/(float)n,v=y/(float)n;
                float grains=PeriodicNoise(u,v,Mathf.Min(128,n/2),173);
                float fine=PeriodicNoise(u,v,Mathf.Min(256,n/2),881);
                float cluster=PeriodicNoise(u,v,32,419);
                heights[y*n+x]=Mathf.Clamp01(.19f+Mathf.Pow(grains,1.5f)*.49f+fine*.19f+cluster*.13f);
            }
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                int k=y*n+x;float dx=heights[y*n+(x+1)%n]-heights[y*n+(x+n-1)%n],dy=heights[((y+1)%n)*n+x]-heights[((y+n-1)%n)*n+x];
                Vector3 normal=new Vector3(-dx*2.2f,-dy*2.2f,1).normalized;
                packed[k]=new Color(normal.x*.5f+.5f,normal.y*.5f+.5f,Mathf.Lerp(.87f,.99f,heights[k]),heights[k]);
            }
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,true,true){name="Coastal quartz sand / normal roughness height",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4};
            tex.SetPixels32(packed);tex.Apply(true,!readable);return tex;
        }
        static Texture2D CoastalSandDetail(){if(!coastalSandDetail)coastalSandDetail=GenerateCoastalSandDetail();return coastalSandDetail;}
        static float PeriodicNoise(float u,float v,int cells,int seed){
            float x=u*cells,y=v*cells;int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y);float a=x-ix,b=y-iy;a=a*a*(3-2*a);b=b*b*(3-2*b);
            float H(int i,int j){unchecked{uint h=(uint)((i%cells)*73856093^(j%cells)*19349663^seed*83492791);h^=h>>13;h*=1274126177u;return (h&65535)/65535f;}}
            return Mathf.Lerp(Mathf.Lerp(H(ix,iy),H(ix+1,iy),a),Mathf.Lerp(H(ix,iy+1),H(ix+1,iy+1),a),b);
        }
        Material Architecture(Material m,Vector3 size){
            if(!m||!m.HasProperty("_WorldTiling")||!m.mainTexture||Mathf.Max(size.x,Mathf.Max(size.y,size.z))<1.2f)return m;
            if(architectureMaterials.TryGetValue(m,out var cached))return cached;
            var copy=new Material(m){name=m.name+" / metre mapped"};copy.SetFloat("_WorldTiling",m==Brick?.5f:m==Dirt?.68f:m==Wood||m==Dark?.65f:1f);
            mats.Add(copy);architectureMaterials.Add(m,copy);return copy;
        }
        public static GameObject Visual(Transform parent,PrimitiveType type,string name,Vector3 p,Vector3 s,Material m,Quaternion q){
            var g=GameObject.CreatePrimitive(type);g.name=name;g.transform.SetParent(parent,false);g.transform.localPosition=p;g.transform.localRotation=q;g.transform.localScale=s;var c=g.GetComponent<Collider>();if(c){c.enabled=false;Destroy(c);}var renderer=g.GetComponent<Renderer>();renderer.sharedMaterial=m;renderer.shadowCastingMode=(type==PrimitiveType.Quad||Mathf.Max(s.x,Mathf.Max(s.y,s.z))<.25f)?ShadowCastingMode.Off:ShadowCastingMode.On;return g;
        }
        GameObject Solid(string name,Vector3 p,Vector3 s,Material m,Transform parent=null){
            var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(parent?parent:transform,false);g.transform.localPosition=p;g.transform.localScale=s;var renderer=g.GetComponent<Renderer>();renderer.sharedMaterial=Architecture(m,s);if(environmentPhysics)environmentPhysics.SetSurface(g.GetComponent<Collider>(),m);if(s.y<.4f&&s.x>10f&&s.z>10f)renderer.shadowCastingMode=ShadowCastingMode.Off;return g;
        }
        GameObject V(string name,Vector3 p,Vector3 s,Material m,PrimitiveType t=PrimitiveType.Cube,Transform parent=null,Quaternion? q=null)=>Visual(parent?parent:transform,t,name,p,s,t==PrimitiveType.Cube?Architecture(m,s):m,q??Quaternion.identity);
        public static TextMesh Text(Transform parent,string value,Vector3 p,float size,Color color,Quaternion q){
            var g=new GameObject("Lettering");g.transform.SetParent(parent,false);g.transform.localPosition=p;g.transform.localRotation=q;var t=g.AddComponent<TextMesh>();t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");if(t.font)g.GetComponent<MeshRenderer>().sharedMaterial=t.font.material;t.text=value;t.characterSize=size;t.fontSize=64;t.anchor=TextAnchor.MiddleCenter;t.alignment=TextAlignment.Center;t.color=color;return t;
        }
        TextMesh SignText(Transform parent,string value,Vector3 p,float size,Color color,Quaternion rotation){
            var label=Text(parent,value,p,size,color,rotation);label.fontStyle=FontStyle.Bold;label.name="Readable world sign / "+value;
            if(!signInk){var shader=Resources.Load<Shader>("CampaignDialogue");signFont=label.font;if(shader&&shader.isSupported&&signFont){signInk=new Material(shader){renderQueue=3102};signInk.SetFloat("_ZTest",4);signInk.mainTexture=signFont.material.mainTexture;mats.Add(signInk);}}
            if(signInk)label.GetComponent<Renderer>().sharedMaterial=signInk;return label;
        }
        Material SoftContactMaterial(){if(softContactMaterial)return softContactMaterial;var shader=Resources.Load<Shader>("CampaignContact");if(!shader||!shader.isSupported)return null;softContactMaterial=new Material(shader){name="Local soft ground contact",color=new Color(.16f,.13f,.11f,.44f)};softContactMaterial.SetFloat("_ContactStrength",1f);mats.Add(softContactMaterial);return softContactMaterial;}
        void ContactShade(Transform parent,Vector3 p,float width,float depth){if(!CompactCampActive||!parent||parent.name=="Western townsman")return;var mat=SoftContactMaterial();if(mat)Visual(parent,PrimitiveType.Quad,"Static soft contact",p,new Vector3(width,depth,1),mat,Quaternion.Euler(90,0,0));}
        public void NotifyTownDisturbance(Vector3 point,float strength){if(townNavigation)townNavigation.WitnessDisturbance(null,point,strength);}
        public void TrackContact(Transform target,float width,float depth){if(!CompactCampActive||!target)return;var mat=SoftContactMaterial();if(!mat)return;var shade=Visual(transform,PrimitiveType.Quad,"Moving soft contact",Vector3.zero,new Vector3(width,depth,1),mat,Quaternion.Euler(90,0,0)).transform;shade.gameObject.SetActive(false);dynamicContacts.Add((target,shade,width,depth));}
        void Facade(Vector3 p,float w,float d,float h,string sign,bool brick,Quaternion q,bool open=false,int style=0){
            var root=new GameObject(sign+" facade").transform;root.SetParent(transform,false);root.localPosition=p;root.localRotation=q;
            Material wall=style==1?Mat("Weathered whitewash",new Color(.69f,.71f,.65f),1):style==2?Mat("Faded green paint",new Color(.35f,.44f,.38f),1):style==3?Mat("Iron-red brick",new Color(.47f,.30f,.25f),3):style==4?Mat("Dove-grey siding",new Color(.47f,.52f,.53f),1):brick?Brick:Wood;
            // Actual shell, recessed entry and windows instead of a single solid cube.
            Solid("Rear wall",new Vector3(0,h/2,d/2-.08f),new Vector3(w,h,.16f),wall,root);
            for(int side=-1;side<=1;side+=2)Solid("Side wall",new Vector3(side*(w/2-.08f),h/2,0),new Vector3(.16f,h,d),wall,root);
            Solid("Interior floor",new Vector3(0,.035f,0),new Vector3(w,.07f,d),Wood,root);
            float front=-d/2+.075f;
            Solid("Door lintel",new Vector3(0,(h+2.05f)*.5f,front),new Vector3(1.06f,h-2.05f,.15f),wall,root);
            for(int side=-1;side<=1;side+=2){
                float wx=side*w*.31f,outer=w/2,inner=.53f;
                float a=Mathf.Abs(wx)-.43f,b=Mathf.Abs(wx)+.43f;
                if(a>inner)Solid("Entry pier",new Vector3(side*(a+inner)*.5f,h*.5f,front),new Vector3(a-inner,h,.15f),wall,root);
                if(outer>b)Solid("Outer pier",new Vector3(side*(outer+b)*.5f,h*.5f,front),new Vector3(outer-b,h,.15f),wall,root);
                Solid("Window sill wall",new Vector3(wx,.58f,front),new Vector3(.86f,1.16f,.15f),wall,root);
                Solid("Window header wall",new Vector3(wx,(h+2.26f)*.5f,front),new Vector3(.86f,h-2.26f,.15f),wall,root);
            }
            // Closed doors and windows physically separate the inaccessible interiors.
            if(!open)Solid("Recessed closed door",new Vector3(0,1.02f,front+.04f),new Vector3(1.03f,2.04f,.10f),Dark,root);
            for(int side=-1;side<=1;side+=2)Solid("Recessed window glass",new Vector3(side*w*.31f,1.71f,front+.05f),new Vector3(.86f,1.10f,.035f),Iron,root);
            ContactShade(root,new Vector3(0,.016f,-d/2-.12f),w+.6f,1.15f);
            if(!brick)for(int i=0;i<Mathf.FloorToInt(w/.28f);i++){float x=-w/2+.14f+i*.28f;if(Mathf.Abs(x)<.60f||Mathf.Abs(Mathf.Abs(x)-w*.31f)<.49f)continue;V("Weathered upright board",new Vector3(x,h/2,-d/2-.018f),new Vector3(.267f,h,.035f),i%7==0?Dark:wall,parent:root);}
            V("Cornice",new Vector3(0,h-.06f,-d/2-.12f),new Vector3(w+.2f,.18f,.25f),Dark,parent:root);
            for(int side=-1;side<=1;side+=2)V("Sloped roof panel",new Vector3(side*(w+.32f)*.25f,h+.30f,0),new Vector3((w+.35f)*.53f,.14f,d+.40f),Dark,parent:root,q:Quaternion.Euler(0,0,-side*12));
            V("Roof ridge",new Vector3(0,h+.61f,0),new Vector3(.17f,.12f,d+.46f),Dark,parent:root);
            for(int side=-1;side<=1;side+=2)V("Roof gutter",new Vector3(side*(w*.5f+.14f),h+.03f,0),new Vector3(.13f,.12f,d+.40f),Iron,parent:root);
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
            if(!open)for(int side=-1;side<=1;side+=2){V("Door stile",new Vector3(side*.43f,1.02f,-d/2-.045f),new Vector3(.085f,2.04f,.085f),Wood,parent:root);V("Door inset",new Vector3(0,.52f+side*.23f,-d/2-.035f),new Vector3(.66f,.32f,.04f),Wood,parent:root);}
            V("Door top trim",new Vector3(0,2.08f,-d/2-.05f),new Vector3(1.12f,.12f,.18f),Wood,parent:root);
            if(!open)V("Handle",new Vector3(.31f,.99f,-d/2-.13f),Vector3.one*.065f,Gold,PrimitiveType.Sphere,root);
            float signY=style==1||style==3?2.67f:h-.42f;
            V("Painted shop sign",new Vector3(0,signY,-d/2-.1f),new Vector3(w*.85f,.42f,.07f),Dark,parent:root);
            if(!string.IsNullOrEmpty(sign))SignText(root,sign,new Vector3(0,signY,-d/2-.155f),.0042f,Canvas.color,Quaternion.identity);
            if(sign=="SHERIFF"||sign=="FEED"){V("Notice board",new Vector3(w*.22f,.95f,-d/2-.14f),new Vector3(.34f,.46f,.024f),Canvas,parent:root);Text(root,sign=="SHERIFF"?"WANTED\nNOTICE":"FEED\n& GRAIN",new Vector3(w*.22f,1.01f,-d/2-.159f),.00145f,Dark.color,Quaternion.identity);}

            if(h>4.1f){
                float topY=h-1.02f;
                for(int j=0;j<3;j++){
                    float x=(j-1)*w*.27f;V("Upper casement",new Vector3(x,topY,-d/2-.10f),new Vector3(.68f,.84f,.07f),Iron,parent:root);
                    for(int k=-1;k<=1;k+=2){V("Casement jamb",new Vector3(x+k*.37f,topY,-d/2-.15f),new Vector3(.065f,.95f,.07f),Canvas,parent:root);V("Casement sill",new Vector3(x,topY+k*.45f,-d/2-.15f),new Vector3(.78f,.065f,.10f),Canvas,parent:root);}
                    V("Casement sash",new Vector3(x,topY,-d/2-.16f),new Vector3(.045f,.80f,.07f),Wood,parent:root);
                }
            }
            if(style==1||style==3){
                // A veranda on the inn, and a brick parapet over the mercantile.
                float fy=-d/2-.48f;
                if(style==1){
                    V("Hotel balcony",new Vector3(0,3.02f,fy),new Vector3(w-.1f,.15f,.93f),Dark,parent:root);
                    for(int j=0;j<=10;j++)V("Balcony spindle",new Vector3(-w*.44f+j*w*.088f,3.48f,fy-.40f),new Vector3(.065f,.82f,.065f),Canvas,parent:root);
                    V("Balcony rail",new Vector3(0,3.90f,fy-.40f),new Vector3(w-.1f,.10f,.12f),Dark,parent:root);
                }else{V("Masonry parapet",new Vector3(0,h+.30f,-d/2),new Vector3(w+.15f,.60f,.25f),wall,parent:root);V("Stone cap",new Vector3(0,h+.63f,-d/2),new Vector3(w+.25f,.10f,.34f),Ochre,parent:root);}
            }
            if(style==2||style==4){
                V("Lean-to awning",new Vector3(0,2.47f,-d/2-.45f),new Vector3(w+.15f,.11f,1.02f),style==2?Canvas:Dark,parent:root,q:Quaternion.Euler(-9,0,0));
                for(int j=-1;j<=1;j+=2)V("Awning bracket",new Vector3(j*w*.43f,2.16f,-d/2-.31f),new Vector3(.075f,.63f,.075f),Dark,parent:root,q:Quaternion.Euler(-42,0,0));
            }
            if(open){
                Solid("Interior ceiling",new Vector3(0,2.80f,0),new Vector3(w,.12f,d),Dark,root);
                for(int j=-1;j<=1;j+=2){
                    Solid("Wall workbench",new Vector3(j*(w/2-.43f),.83f,.30f),new Vector3(.63f,.12f,d*.66f),Wood,root);
                    for(int k=-1;k<=1;k+=2)Solid("Bench support",new Vector3(j*(w/2-.43f),.39f,.30f+k*d*.26f),new Vector3(.10f,.78f,.13f),Dark,root);
                    for(int k=0;k<3;k++)V("Stacked tins",new Vector3(j*(w/2-.43f),.99f,-.25f+k*.32f),new Vector3(.17f,.18f,.17f),k%2==0?Iron:Leather,PrimitiveType.Cylinder,root);
                }
                Notice(root,new Vector3(0,1.60f,d/2-.18f),"WORK ORDERS\nPAY ON COLLECTION",Quaternion.Euler(0,180,0),.48f,.40f);
            }
        }
        public Rigidbody Crate(Vector3 p,float size){
            var root=new GameObject("Crated supplies");root.transform.SetParent(transform,false);root.transform.localPosition=p;
            var c=root.AddComponent<BoxCollider>();c.size=Vector3.one*size;
            V("Case",Vector3.zero,Vector3.one*size,Wood,parent:root.transform);
            for(int s=-1;s<=1;s+=2){V("Edge",new Vector3(0,s*size*.39f,-size*.51f),new Vector3(size,.07f,.035f),Dark,parent:root.transform);V("Brace",new Vector3(s*size*.4f,0,-size*.51f),new Vector3(.06f,size,.035f),Dark,parent:root.transform);}
            CampaignApprovedArt.Dress(root.transform,"cross_braced_crate",Vector3.zero,Vector3.one*size,Quaternion.identity);
            var b=root.AddComponent<Rigidbody>();b.mass=5;b.interpolation=RigidbodyInterpolation.Interpolate;b.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;b.maxDepenetrationVelocity=2;return b;
        }
        void Barrel(Vector3 p){
            ContactShade(transform,p+Vector3.up*.016f,1.0f,1.0f);
            var r=new GameObject("Oak barrel").transform;r.SetParent(transform,false);r.localPosition=p;
            V("Staves",Vector3.up*.40f,new Vector3(.59f,.40f,.59f),Wood,PrimitiveType.Cylinder,r);
            for(int i=0;i<3;i++)V("Iron hoop",Vector3.up*(.12f+i*.28f),new Vector3(.61f,.025f,.61f),Iron,PrimitiveType.Cylinder,r);
            CampaignApprovedArt.Dress(r,"oak_barrel",Vector3.up*.40f,new Vector3(.62f,.80f,.62f),Quaternion.identity);
            var c=r.gameObject.AddComponent<CapsuleCollider>();c.center=Vector3.up*.40f;c.height=.80f;c.radius=.29f;
        }
        public Transform Person(Vector3 p,Color coat,bool hat,string role="Rider"){
            var r=new GameObject("Western townsman").transform;r.SetParent(transform,false);r.localPosition=p;
            if(CompactCampActive)TrackContact(r,.88f,.72f);else ContactShade(r,new Vector3(0,.018f,0),.88f,.72f);
            var motion=r.gameObject.AddComponent<CampaignTownMotion>();
            if(motion.BuildContinuous(coat,role)){
                var cast=r.GetComponentInChildren<EuphoriaSmoothHuman>();if(cast&&cast.IsApprovedCast){Heads.Add(motion.Head);return motion.Head;}
                var h=motion.Head;
                for(int side=-1;side<=1;side+=2){
                    V("Fine eye line",new Vector3(side*.037f,.026f,.105f),new Vector3(.042f,.012f,.011f),Iron,PrimitiveType.Sphere,h);
                    V("Brow",new Vector3(side*.039f,.046f,.103f),new Vector3(.049f,.009f,.012f),Hair,PrimitiveType.Sphere,h,q:Quaternion.Euler(0,0,side*-8));
                }
                if(hat){V("Felt brim",Vector3.up*.105f,new Vector3(.37f,.014f,.31f),Leather,PrimitiveType.Cylinder,h);V("Felt crown",Vector3.up*.16f,new Vector3(.225f,.055f,.21f),Leather,PrimitiveType.Cylinder,h);V("Hatband",Vector3.up*.125f,new Vector3(.233f,.012f,.22f),Dark,PrimitiveType.Cylinder,h);}
                Heads.Add(h);return h;
            }
            var jacket=Mat("Wool coat",coat,2);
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
            ContactShade(transform,p+Vector3.up*.016f,1.5f,2.9f);
            var r=new GameObject("Saddled bay horse");r.transform.SetParent(transform,false);r.transform.localPosition=p;r.transform.localRotation=Quaternion.Euler(0,yaw,0);
            var coat=Mat("Bay coat / fine hair",Color.white,7);coat.SetFloat("_VertexTint",1);
            r.AddComponent<CampaignHorse>().Build(coat,Leather,Dark,Iron,Gold,Canvas,EyeWhite);
        }
        void Wagon(Vector3 p){
            ContactShade(transform,p+Vector3.up*.016f,2.4f,3.5f);
            var r=new GameObject("Freight wagon").transform;r.SetParent(transform,false);r.localPosition=p;
            Solid("Bed",new Vector3(0,.78f,0),new Vector3(1.55f,.16f,2.5f),Dark,r);
            for(int s=-1;s<=1;s+=2){V("Rail",new Vector3(s*.76f,1.10f,0),new Vector3(.10f,.50f,2.5f),Wood,parent:r);
                for(int e=-1;e<=1;e+=2){float z=e*.83f;var wheel=new GameObject("Spoked wheel").transform;wheel.SetParent(r,false);wheel.localPosition=new Vector3(s*.90f,.47f,z);wheel.localRotation=Quaternion.Euler(0,90,0);
                    for(int j=0;j<24;j++){float a0=j*Mathf.PI*2/24,a1=(j+1)*Mathf.PI*2/24;Vector3 a=new Vector3(Mathf.Cos(a0)*.45f,Mathf.Sin(a0)*.45f,0),b=new Vector3(Mathf.Cos(a1)*.45f,Mathf.Sin(a1)*.45f,0);Vector3 d=b-a;V("Iron tyre and wooden felloe",(a+b)*.5f,new Vector3(.07f,d.magnitude+.015f,.09f),Dark,parent:wheel,q:Quaternion.FromToRotation(Vector3.up,d));}
                    for(int i=0;i<8;i++){float a=i*Mathf.PI/4;V("Spoke",new Vector3(Mathf.Sin(a)*.22f,Mathf.Cos(a)*.22f,-.045f),new Vector3(.035f,.44f,.032f),Wood,parent:wheel,q:Quaternion.Euler(0,0,-i*45));}
                    V("Hub",new Vector3(0,0,-.07f),new Vector3(.16f,.16f,.10f),Gold,PrimitiveType.Sphere,wheel);
                }
            }
            V("Driver seat",new Vector3(0,1.35f,.83f),new Vector3(1.42f,.13f,.38f),Dark,parent:r);
            CampaignApprovedArt.Dress(r,"freight_wagon",new Vector3(0,.85f,.15f),new Vector3(2.04f,1.70f,3.35f),Quaternion.identity);
        }
        // San Diego race camp: indoor entry office, sandy grounds, stables and Pacific horizon.
        void TitleVista(){
            var sky=Camera.main;if(sky)sky.backgroundColor=new Color(.73f,.50f,.34f);
            Material sand=Mat("Title sandstone",new Color(.79f,.53f,.31f),4);
            Material seaTitle=Mat("Distant Pacific",new Color(.22f,.46f,.52f),4);
            Material goldSky=Mat("Sun disc",new Color(1f,.78f,.40f),0);
            // A deliberately composed, walk-scale title set; not a flat backdrop or secondary render camera.
            Solid("Title town ground",new Vector3(0,-.17f,14),new Vector3(50,.34f,60),sand);
            V("Distant Pacific",new Vector3(-35,-.16f,25),new Vector3(28,.1f,80),seaTitle);
            for(int i=0;i<8;i++)V("Distant sandstone ridge",new Vector3(-30+i*8,-1.1f,42+i%3*5),new Vector3(13,5+i%3*2,11),Ochre,PrimitiveType.Sphere);
            // The opening sightline is down the central street, with room-scale motion preserved.
            FStrip("Title wheel road",new Vector2(0,-6),new Vector2(0,36),5.2f,.008f,Dirt);
            for(int side=-1;side<=1;side+=2){
                Solid("Raised boardwalk",new Vector3(side*4.4f,.075f,15),new Vector3(1.6f,.15f,25),Wood);
                for(int i=0;i<3;i++){float z=7+i*9;var flag=new GameObject("Wind-pulled pennant").transform;flag.SetParent(transform,false);flag.localPosition=new Vector3(side*5.3f,3.25f,z);titleFlags.Add(flag);
                    V("Brass pennant hanger",Vector3.zero,new Vector3(.1f,.1f,.36f),Iron,parent:flag);
                    V("Faded race pennant",new Vector3(.38f,-.30f,0),new Vector3(.76f,.60f,.028f),Brick,parent:flag);
                    V("Woven hem",new Vector3(.38f,-.57f,-.018f),new Vector3(.76f,.035f,.018f),Gold,parent:flag);
                }
            }
            Horse(new Vector3(3.6f,0,17.5f),-28);Wagon(new Vector3(-3.5f,0,24));
            Tent(new Vector3(-9.2f,0,30),1);Tent(new Vector3(-12.5f,0,31.7f),-1);
        }
        IEnumerator BuildTitleStreetStages(System.Action<float,string> report){
            // Original architectural set dressing, reusing the detailed shell and approved prop meshes.
            var roof=FMat("Title weathered roof",new Color(.28f,.23f,.19f),1);
            string[] left={"PACIFIC TRADING","THE GAZETTE","STATION HOUSE"},right={"SADDLE & CO.","THE GOLDEN HOUR","RAILWAY HOTEL"};
            for(int i=0;i<3;i++){
                float z=9+i*9;
                Facade(new Vector3(-9.0f,0,z),7.2f,5.8f,3.8f+i*.35f,left[i],i==1,Quaternion.Euler(0,-90,0),false,i+1);
                Facade(new Vector3(9.0f,0,z),7.2f,5.8f,4.05f+i*.35f,right[i],i==1,Quaternion.Euler(0,90,0),false,i==1?3:1);
                for(int side=-1;side<=1;side+=2){
                    var awning=V("Boardwalk shade canopy",new Vector3(side*5.7f,2.82f,z),new Vector3(1.55f,.12f,5.6f),roof,q:Quaternion.Euler(0,0,-side*5));
                    for(int j=-1;j<=1;j+=2)Solid("Awning upright",new Vector3(side*4.92f,1.40f,z+j*2.55f),new Vector3(.13f,2.80f,.13f),Dark);
                    var lantern=new GameObject("Swaying porch lantern").transform;lantern.SetParent(transform,false);lantern.localPosition=new Vector3(side*4.99f,2.52f,z-1.8f);titleLanterns.Add(lantern);
                    CampaignApprovedArt.Dress(lantern,"oil_lantern",Vector3.down*.19f,new Vector3(.19f,.40f,.19f),Quaternion.identity);
                    var amber=FMat("Title lamp amber",new Color(1,.68f,.28f),0);
                    V("Lantern flame core",Vector3.down*.19f,new Vector3(.065f,.115f,.065f),amber,PrimitiveType.Sphere,lantern);
                    // Emissive-looking mesh + local warm color; single sun remains the only realtime shadow light.
                    var cratePos=new Vector3(side*5.4f,0,z+1.9f);
                    CampaignApprovedArt.Place(transform,"cross_braced_crate",cratePos,new Vector3(.72f,.65f,.66f),side*8,true,0);
                }
            }
            report?.Invoke(.60f,"Storefronts and boardwalks ready");yield return null;
            Telegraph(new Vector3(-3.7f,0,10),10);Telegraph(new Vector3(-3.7f,0,20),10);Telegraph(new Vector3(-3.7f,0,30),0);
            for(int i=0;i<4;i++){
                float x=i%2==0?3.7f:-3.7f,z=10+i*4.5f;var head=Person(new Vector3(x,.15f,z),new Color(.31f+i*.10f,.38f,.36f),true,i==2?"Clerk":i==3?"Stranger":"Rider");
                if(!head)continue;var actor=head.parent.GetComponent<CampaignTownMotion>();if(!actor)continue;
                actor.SetActivity(i==0?CampaignTownMotion.Activity.Read:i==1?CampaignTownMotion.Activity.Talk:i==2?CampaignTownMotion.Activity.Stable:CampaignTownMotion.Activity.Idle);
                head.parent.rotation=Quaternion.Euler(0,i%2==0?-25:155,0);
                if(i==0||i==3)actor.SetStroll(new Vector3(x,.15f,z+2.4f));
            }
            report?.Invoke(.72f,"Living title scene ready");yield return null;
            var ps=new GameObject("Title wind / bounded drifting dust").AddComponent<ParticleSystem>();ps.transform.SetParent(transform,false);ps.transform.localPosition=new Vector3(0,1.5f,12);ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.loop=true;main.maxParticles=48;main.startLifetime=9f;main.startSpeed=.12f;main.startSize=new ParticleSystem.MinMaxCurve(.018f,.055f);main.startColor=new Color(.92f,.70f,.43f,.32f);main.simulationSpace=ParticleSystemSimulationSpace.World;
            var emission=ps.emission;emission.rateOverTime=5;var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(11,2.4f,20);var vel=ps.velocityOverLifetime;vel.enabled=true;vel.space=ParticleSystemSimulationSpace.World;vel.x=new ParticleSystem.MinMaxCurve(.10f,.22f);vel.y=new ParticleSystem.MinMaxCurve(.005f,.035f);vel.z=new ParticleSystem.MinMaxCurve(.04f,.10f);
            var particleShader=Shader.Find("Particles/Standard Unlit");if(particleShader){titleDustMaterial=new Material(particleShader);mats.Add(titleDustMaterial);ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=titleDustMaterial;ps.Play();}else ps.GetComponent<ParticleSystemRenderer>().enabled=false;titleDust=ps;
        }
        IEnumerator BuildCompactCamp(System.Action<float,string> report){
            CompactCampActive=true;FrontierActive=false;
            // Original December 6 compact registration archive, retained byte-for-byte in WesternEnvironments.zip.
            approvedEnvironment=CampaignApprovedArt.Environment(transform,"env_race_camp");
            if(!approvedEnvironment)Debug.LogWarning("Original camp archive not loaded; using the retained compact Square geometry.");
            // Independent opaque stereo-safe ground with collision. Slightly above the archived floor to avoid coplanar flicker.
            var floor=Solid("Beach camp ground",new Vector3(0,-.144f,5),new Vector3(24,.3f,24),Dirt);
            var floorRenderer=floor.GetComponent<MeshRenderer>();floorRenderer.sharedMaterial=GroundMaterial(Dirt);floorRenderer.sharedMaterial.color=new Color(.91f,.875f,.79f);floorRenderer.sharedMaterial.SetFloat("_ClassicCampSand",1f);if(floorRenderer.sharedMaterial.HasProperty("_GroundRelief"))floorRenderer.sharedMaterial.SetFloat("_GroundRelief",.78f);if(floorRenderer.sharedMaterial.HasProperty("_SandGrain"))floorRenderer.sharedMaterial.SetTexture("_SandGrain",CoastalSandDetail());floorRenderer.shadowCastingMode=ShadowCastingMode.Off;floorRenderer.receiveShadows=true;
            // Use one shared world-space sand material across the original beach and the independent floor.
            // The archived sand mesh has shallow height variation above y=0. Preserve its silhouette outside the camp.
            if(approvedEnvironment){
                foreach(var renderer in GetComponentsInChildren<MeshRenderer>(true)){
                    if(!renderer||!renderer.sharedMaterial||renderer.sharedMaterial.name!="Approved / aenv8e6ff710d522d74f")continue;
                    var filter=renderer.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;
                    var mesh=Instantiate(filter.sharedMesh);mesh.name="Original beach terrain / camp leveling";var vertices=mesh.vertices;
                    for(int i=0;i<vertices.Length;i++){
                        var p=vertices[i];float edge=Mathf.Max(Mathf.Abs(p.x)-12f,Mathf.Abs(p.z-5f)-12f);
                        float blend=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(edge/.8f));
                        p.y=Mathf.Lerp(p.y,Mathf.Min(p.y,-.018f),blend);vertices[i]=p;
                    }
                    mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();combinedMeshes.Add(mesh);filter.sharedMesh=mesh;
                    renderer.sharedMaterial=floorRenderer.sharedMaterial;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=true;
                }
            }
            report?.Invoke(.35f,"Restoring original registration camp");yield return null;
            Square();
            ConfigureCampPorchLighting();
            if(!approvedEnvironment){ // Real plank relief on the original office floor.
                for(int i=0;i<12;i++)Visual(transform,PrimitiveType.Cube,"Office plank relief",new Vector3(-2.53f+i*.46f,.033f,5.55f),new Vector3(.452f,.006f,4.72f),Wood,Quaternion.identity);
            }
            var camera=Camera.main;if(camera){camera.farClipPlane=65f;camera.clearFlags=frontierSky?CameraClearFlags.Skybox:CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.58f,.76f,.84f);}
            // Reuse the earlier material response only for the camp. New actor skin, blood and hand shaders remain intact.
            var shader=Resources.Load<Shader>("CampaignClassicCampSurface");
            if(shader&&shader.isSupported){
                var bank=new Dictionary<Material,Material>();
                foreach(var renderer in GetComponentsInChildren<MeshRenderer>(true)){
                    if(!renderer||!renderer.enabled||renderer.GetComponentInParent<CampaignTownMotion>()||renderer.GetComponentInParent<CampaignHorse>()||renderer.GetComponentInParent<CampaignPencilGrip>()||renderer.GetComponentInParent<EuphoriaRig>()||renderer.GetComponentInParent<EuphoriaSmoothHuman>())continue;
                    var material=renderer.sharedMaterial;if(!material||!material.shader||material.shader.name!="Euphoria/CampaignSurface")continue;
                    if(!bank.TryGetValue(material,out var classic)){classic=new Material(material){name=material.name+" / classic camp",shader=shader};ConfigureCampMaterialRelief(material,classic);bank.Add(material,classic);mats.Add(classic);}
                    renderer.sharedMaterial=classic;renderer.shadowCastingMode=renderer.bounds.size.sqrMagnitude>.10f?ShadowCastingMode.On:ShadowCastingMode.Off;renderer.receiveShadows=true;
                }
            }
            Physics.SyncTransforms();report?.Invoke(.81f,"Original camp and independent floor ready");yield return null;
        }
        // Shared material tiers, not per-object material instances. Preserve all authored albedo, UVs and meshes.
        // Opaque archived materials use their original packed normal/roughness/cavity maps.
        public static Vector4 CampMaterialRelief(string label,float metallic,bool hasDetail){
            string n=(label??"").ToLowerInvariant();
            if(n.Contains("pacific")||n.Contains("sea foam")||n.Contains("ground contact")||n.Contains("sun disc")||n.Contains("glass"))return new Vector4(1,0,0,0);
            if(metallic>.12f||n.Contains("brass")||n.Contains("iron")||n.Contains("bronze")||n.Contains("metal"))return new Vector4(1.20f,0,.13f,.12f);
            if(n.Contains("canvas")||n.Contains("velvet")||n.Contains("cloth")||n.Contains("indigo")||n.Contains("hide")||n.Contains("leather"))return new Vector4(1.42f,.0018f,.23f,.28f);
            if(n.Contains("cedar")||n.Contains("walnut")||n.Contains("wood")||n.Contains("siding")||n.Contains("whitewash")||n.Contains("brick")||n.Contains("terracotta")||n.Contains("sandstone"))return new Vector4(1.65f,.008f,.48f,.52f);
            return hasDetail?new Vector4(1.60f,.0055f,.37f,.44f):new Vector4(1.18f,0,.12f,.15f);
        }
        static Texture2D campPlainDetail;
        static Texture2D CampPlainDetail(){
            if(campPlainDetail)return campPlainDetail;
            const int n=256;var height=new float[n*n];var packed=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float u=x/(float)n,v=y/(float)n;
                height[y*n+x]=.5f+PeriodicNoise(u,v,64,887)*.14f+PeriodicNoise(u,v,16,311)*.10f+Mathf.Sin((u+PeriodicNoise(u,v,8,122)*.006f)*Mathf.PI*2*48)*.023f;
            }
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                int k=y*n+x;float dx=height[y*n+(x+1)%n]-height[y*n+(x+n-1)%n],dy=height[((y+1)%n)*n+x]-height[((y+n-1)%n)*n+x];
                var normal=new Vector3(-dx*1.65f,-dy*1.65f,1).normalized;
                packed[k]=new Color(normal.x*.5f+.5f,normal.y*.5f+.5f,Mathf.Clamp01(.48f+(height[k]-.5f)*.30f),Mathf.Lerp(.79f,1,Mathf.Clamp01(height[k])));
            }
            campPlainDetail=new Texture2D(n,n,TextureFormat.RGBA32,true,true){name="Shared subtle tool and metal relief",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=2};
            campPlainDetail.SetPixels32(packed);campPlainDetail.Apply(true,true);return campPlainDetail;
        }
        static void ConfigureCampMaterialRelief(Material source,Material target){
            float existing=source.HasProperty("_DetailStrength")?source.GetFloat("_DetailStrength"):0;
            float metal=source.HasProperty("_Metallic")?source.GetFloat("_Metallic"):0;
            var profile=CampMaterialRelief(source.name,metal,existing>.001f);
            target.SetVector("_CampRelief",profile);
            if(profile.z<=0){target.SetFloat("_DetailStrength",existing);return;}
            if(existing>.001f){target.SetFloat("_DetailStrength",Mathf.Clamp01(existing*1.26f));return;}
            target.SetTexture("_SurfaceDetail",CampPlainDetail());target.SetFloat("_CampDetailOnly",2);
            target.SetFloat("_DetailStrength",metal>.12f?.46f:.27f);
        }
        public static readonly Vector4 CampPorchFootprint=new Vector4(0,2.55f,2.94f,.83f);
        public static readonly Vector4 CampPorchLighting=new Vector4(2.58f,1f,3.10f,.72f);
        void ConfigureCampPorchLighting(){
            // Matches the existing registration facade and the overhead timber canopy; no extra light or mesh.
            Shader.SetGlobalVector("_CampaignPorch",CampPorchFootprint);Shader.SetGlobalVector("_CampaignPorchInfo",CampPorchLighting);
            foreach(float x in new[]{-2.70f,2.70f})ContactShade(transform,new Vector3(x,.022f,2.04f),.55f,.62f);
        }
        // A compact-camp audit samples the real loaded collision, not just hardcoded coordinates.
        void AuditCompactCamp(){
            int mask=~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer));int checkedCount=0,issues=0;
            var hits=new RaycastHit[24];
            void Ground(Vector3 p,float min,float max,string label){
                int n=Physics.RaycastNonAlloc(p,Vector3.down,hits,2.2f,mask,QueryTriggerInteraction.Ignore);float height=float.NegativeInfinity;
                for(int i=0;i<n;i++){var hit=hits[i];if(!hit.collider||hit.rigidbody||hit.normal.y<.65f)continue;float y=hit.point.y;if(y<=max+.30f&&y>height)height=y;}
                checkedCount++;if(height<min||height>max||n==hits.Length){issues++;Debug.LogWarning("Camp layout audit / "+label+" unexpected support at "+p+" : "+height);}
            }
            for(int z=-3;z<=2;z++)for(int x=-2;x<=2;x++)Ground(new Vector3(x*.7f,.85f,z),-.035f,.10f,"approach");
            for(int z=0;z<3;z++)Ground(new Vector3(.46f,.90f,3.3f+z*.4f),-.035f,.13f,"entry floor");
            foreach(float x in new[]{-.45f,-.10f,.24f,.53f})Ground(new Vector3(x,1.55f,4.86f),1.0f,1.09f,"registration counter");
            Debug.Log("Compact camp support audit: "+checkedCount+" samples; "+issues+" require review. Actual headset traversal remains required.");
        }
        void Square(){
            sea=Mat("Pacific blue",new Color(.12f,.47f,.66f),4);foam=Mat("Sea foam",new Color(.90f,.95f,.88f),0);
            if(!approvedEnvironment){
            V("Pacific ocean horizon",new Vector3(-34,-.13f,4),new Vector3(43,.12f,85),sea);
            for(int i=0;i<7;i++)V("Thin coastal wave",new Vector3(-12.1f-i*.45f,-.056f+i*.001f,4),new Vector3(.055f,.008f,36-i*.9f),foam);
            V("Beach shoreline",new Vector3(-14,-.018f,4),new Vector3(5,.015f,40),Canvas);
            }
            Office();
            Notice(transform,new Vector3(-1.9f,1.72f,3.055f),"STEEL BALL RUN\nENTRIES OPEN\nSEPTEMBER 1890",Quaternion.identity,.70f,.85f);
            Notice(transform,new Vector3(1.82f,1.72f,3.055f),"REGISTER HERE\nPLEASE HAVE\nYOUR FEE READY",Quaternion.identity,.62f,.76f);
            for(int side=-1;side<=1;side+=2){
                for(int i=0;i<3;i++)Tent(new Vector3(side*(6.2f+i*.42f),0,-.8f+i*4.7f),side);
                Horse(new Vector3(side*4.55f,0,8.0f),side*20);
                Barrel(new Vector3(side*3.0f,0,8.4f));
                for(int i=0;i<2;i++){var h=Person(new Vector3(side*(3.8f+i*.9f),0,.5f+i*6.2f),new Color(.32f+i*.13f,.28f,.21f),true);h.parent.rotation=Quaternion.Euler(0,side*45,0);var motion=h.parent.GetComponent<CampaignTownMotion>();if(i==0){motion.SetActivity(CampaignTownMotion.Activity.Idle);motion.SetStroll(h.parent.position+new Vector3(0,0,1.7f));}else motion.SetActivity(side<0?CampaignTownMotion.Activity.Stable:CampaignTownMotion.Activity.Read);h.parent.gameObject.AddComponent<CampaignCivilianContact>().Setup(this,motion,"Rider",new Color(.32f+i*.13f,.28f,.21f),false);}
            }
            if(!approvedEnvironment)Facade(new Vector3(5.2f,0,13.1f),4.6f,3,3.0f,"SHERIFF",false,Quaternion.identity,false,2);
            Facade(new Vector3(-8.65f,0,12.9f),4.05f,3.5f,3.4f,"CAMP SUPPLY",false,Quaternion.identity,true,4);
            Wagon(new Vector3(-5.1f,0,12.0f));
            if(!CampaignApprovedArt.Place(transform,"open_horse_trough",new Vector3(4.5f,0,10.1f),new Vector3(1.605f,.615f,.645f),0))
                CampaignApprovedFurniture.Spawn(CampaignApprovedFurniture.Kind.Trough,transform,new Vector3(4.5f,0,10.1f),Quaternion.identity,Vector3.one,new[]{Wood,Ochre,Dark,sea});
            if(!CampaignApprovedArt.Place(transform,"wooden_bench",new Vector3(3.05f,0,12f),new Vector3(1.25f,.46f,.38f),90))CampaignApprovedFurniture.Spawn(CampaignApprovedFurniture.Kind.Bench,transform,new Vector3(3.05f,0,12.0f),Quaternion.Euler(0,90,0),Vector3.one,new[]{Wood,Ochre,Dark,sea});
            for(int i=0;i<3;i++){float z=10.8f+i*1.0f;Solid("Stable rail",new Vector3(-3.7f,.95f,z),new Vector3(.10f,.11f,.95f),Wood);Solid("Stable post",new Vector3(-3.7f,.56f,z),new Vector3(.11f,1.12f,.11f),Dark);}
            V("Stable canopy",new Vector3(-4.85f,2.35f,12.0f),new Vector3(2.6f,.10f,3.5f),Canvas,q:Quaternion.Euler(0,0,9));
            // Both eaves have posts at the actual sloped roof height, not a floating unsupported edge.
            for(int side=-1;side<=1;side+=2){float x=-4.85f+side*1.20f,top=2.35f+side*1.20f*Mathf.Tan(9*Mathf.Deg2Rad)-.04f;
                for(int i=0;i<2;i++){float z=10.45f+i*3.10f;Solid("Stable eave support",new Vector3(x,top*.5f,z),new Vector3(.105f,top,.105f),Wood);}
                V("Stable eave beam",new Vector3(x,top-.04f,12),new Vector3(.11f,.11f,3.3f),Dark);}

            if(!approvedEnvironment)for(int i=0;i<4;i++){float z=-1+i*4.1f;V("Beach grass",new Vector3(-9.7f,.16f,z),new Vector3(.36f,.26f,.46f),Sage,PrimitiveType.Sphere);}
            // Authored camp work areas: stable supplies, travel gear and registration furniture.
            Art("bound_hay_bale",5.95f,0,10.2f,.77f,.49f,.48f,18);
            Art("tied_feed_sack",5.85f,0,10.9f,.46f,.59f,.46f,0);
            // Saddle used to be suspended in midair; a dedicated timber rack supports its center.
            var rack=new GameObject("Saddle resting rack").transform;rack.SetParent(transform,false);rack.localPosition=new Vector3(6.7f,.006f,10.5f);rack.localRotation=Quaternion.Euler(0,12,0);
            foreach(int s in new[]{-1,1}){Solid("Saddle rack upright",new Vector3(0,.225f,s*.23f),new Vector3(.08f,.45f,.08f),Dark,rack);Solid("Saddle rack broad foot",new Vector3(0,.035f,s*.23f),new Vector3(.42f,.07f,.10f),Wood,rack);}
            Solid("Saddle rack saddle beam",new Vector3(0,.453f,0),new Vector3(.16f,.08f,.58f),Wood,rack);
            Art("western_saddle",6.7f,.499f,10.5f,.64f,.49f,.62f,12,false);
            Art("leather_travel_trunk",-6.3f,0,2.65f,.68f,.50f,.50f,20);
            Art("strapped_bedroll",-6.3f,.506f,2.65f,.47f,.30f,.30f,-12,false);
            Art("handcart",-8.1f,0,10.5f,1.53f,.82f,1.8f,12);
            Art("open_produce_box",-8.0f,0,9.0f,.64f,.29f,.57f,-8);
            Art("coiled_lariat",-3.65f,.03f,10.0f,.44f,.10f,.30f,35,false);
            Art("hitching_rail",6.9f,0,11.85f,1.84f,1.175f,.20f,90);
            Art("three_rail_fence",8.4f,0,12.6f,1.82f,1.305f,.17f,90);
            Art("draped_race_banner",-2.0f,0,2.65f,.90f,2.6f,.13f,0,false);
            Art("notice_and_poster_board",3.35f,0,2.55f,1f,1.28f,.13f,0);
            Art("cast_iron_water_pump",-3.65f,0,2.9f,.455f,.91f,.41f,30);
            Art("wooden_pail",-3.25f,0,3.0f,.304f,.415f,.304f,0,true,.6f);
            Art("twelve_spoke_wheel",-6.25f,0,12.3f,.94f,.94f,.244f,25);
            // A distant race lane, without simulating a full starting grid in Chapter I.
            for(int i=0;i<7;i++){float x=-8+i*.62f;Solid("Race lane stake",new Vector3(x,.5f,15.1f),new Vector3(.055f,1,.055f),Wood);if(i<6)V("Race lane rope",new Vector3(x+.31f,.73f,15.1f),new Vector3(.62f,.016f,.016f),Leather);}
        }
        void Art(string name,float x,float y,float z,float w,float h,float d,float yaw=0,bool solid=true,float mass=0){if(environmentPhysics&&CampaignEnvironmentPhysics.ProfileFor(name,out _))FProp(transform,name,x,y,z,w,h,d,yaw,solid,mass);else CampaignApprovedArt.Place(transform,name,new Vector3(x,y,z),new Vector3(w,h,d),yaw,solid,mass);}
        public static readonly Vector3 EntryMedalRest=new Vector3(-.45f,1.077f,4.88f);
        public void IssueEntryItems(){
            if(entryIssuing||EntryItemsReady||!entryCase||!entryCaseLid||!entryCaseBase||!EntryMedal)return;
            entryIssuing=true;StartCoroutine(PresentEntryCase());
        }
        Vector3 CasePath(float age){
            Vector3 a=new Vector3(-.45f,.86f,5.60f),b=OnRegistrationDesk(-.45f,5.59f,.14f),c=OnRegistrationDesk(-.45f,5.17f,.14f),d=OnRegistrationDesk(-.45f,5.17f),e=OnRegistrationDesk(-.45f,4.88f);
            if(age<.50f)return a;
            if(age<1.15f)return Vector3.Lerp(a,b,Mathf.SmoothStep(0,1,(age-.50f)/.65f));
            if(age<1.70f)return Vector3.Lerp(b,c,Mathf.SmoothStep(0,1,(age-1.15f)/.55f));
            if(age<2.04f)return Vector3.Lerp(c,d,Mathf.SmoothStep(0,1,(age-1.70f)/.34f));
            if(age<2.72f)return d;
            return Vector3.Lerp(d,e,Mathf.SmoothStep(0,1,Mathf.Clamp01((age-2.72f)/.65f)));
        }
        IEnumerator PresentEntryCase(){
            var grip=EntryMedal.GetComponent<CampaignPencilGrip>();var body=EntryMedal.GetComponent<Rigidbody>();
            if(!grip||!body){entryIssuing=false;yield break;}
            grip.InteractionLocked=true;body.isKinematic=true;body.position=entryCase.position+Vector3.up*.046f;body.rotation=Quaternion.identity;EntryMedal.SetActive(true);
            if(EntryBadge)EntryBadge.SetActive(true);
            var clerk=OfficerHead?OfficerHead.parent.GetComponent<CampaignTownMotion>():null;
            float age=0;bool touchedDesk=false,openedLid=false;var sound=entryCase.GetComponent<RegistrationCraft>();
            Vector3 initialCase=entryCase.position;Vector3 pathOffset=initialCase-CasePath(0);
            while(age<3.38f){
                if(!entryCase||!entryCaseLid||!entryCaseBase||!body||!grip){entryIssuing=false;yield break;}
                if(Application.isFocused)age+=Mathf.Min(Time.unscaledDeltaTime,.04f);
                Vector3 at=CasePath(age)+pathOffset*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01(age/1.70f)));entryCase.position=at;body.position=at+Vector3.up*.046f;body.rotation=Quaternion.identity;
                float open=Mathf.SmoothStep(0,1,Mathf.Clamp01((age-2.10f)/.56f));entryCaseLid.localRotation=Quaternion.Euler(open*108,0,0);
                if(!touchedDesk&&age>=2.04f){touchedDesk=true;if(sound)sound.Tap(.19f);}if(!openedLid&&age>=2.68f){openedLid=true;if(sound)sound.Tap(.12f);}
                if(clerk){Vector3 target=at+new Vector3(.115f,.045f,.085f);float weight=Mathf.SmoothStep(0,1,Mathf.Min(age/.35f,Mathf.Clamp01((3.38f-age)/.50f)));float dip=.19f*Mathf.SmoothStep(0,1,Mathf.Min(age/.38f,Mathf.Clamp01((1.52f-age)/.65f)));if(age>=2.04f&&age<2.72f){target=entryCaseLid.TransformPoint(new Vector3(.08f,.006f,-.18f));}clerk.GuidePresentation(target,dip,weight);}
                yield return null;
            }
            entryCase.position=OnRegistrationDesk(-.45f,4.88f);body.position=entryCase.position+Vector3.up*.046f;body.rotation=Quaternion.identity;
            entryCaseLid.localRotation=Quaternion.Euler(108,0,0);entryCaseBase.enabled=true;var medalCollider=EntryMedal.GetComponent<BoxCollider>();if(medalCollider)medalCollider.enabled=true;grip.InteractionLocked=false;EntryItemsReady=true;entryIssuing=false;
            // Enable the player-operated hinge only once clerk animation relinquishes it.
            var lidBody=entryCaseLid.GetComponent<Rigidbody>();if(!lidBody)lidBody=entryCaseLid.gameObject.AddComponent<Rigidbody>();lidBody.mass=.19f;lidBody.useGravity=true;lidBody.angularDamping=3.5f;lidBody.linearDamping=1.5f;lidBody.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;lidBody.interpolation=RigidbodyInterpolation.Interpolate;
            var lidCol=entryCaseLid.GetComponent<BoxCollider>();if(!lidCol)lidCol=entryCaseLid.gameObject.AddComponent<BoxCollider>();lidCol.center=new Vector3(0,0,-.10f);lidCol.size=new Vector3(.337f,.018f,.196f);
            var hinge=entryCaseLid.GetComponent<HingeJoint>();if(!hinge)hinge=entryCaseLid.gameObject.AddComponent<HingeJoint>();hinge.connectedBody=entryCase.GetComponent<Rigidbody>();hinge.anchor=Vector3.zero;hinge.axis=Vector3.right;hinge.autoConfigureConnectedAnchor=false;hinge.connectedAnchor=new Vector3(0,.074f,.10f);hinge.useLimits=true;hinge.limits=new JointLimits{min=-108f,max=1f,bounciness=0,contactDistance=2};hinge.useSpring=true;hinge.spring=new JointSpring{spring=.65f,damper=.28f,targetPosition=0};hinge.enableCollision=false;
            Physics.SyncTransforms();
        }
        void BuildEntryCase(){
            var root=new GameObject("Clerk's brass-trimmed walnut medal case");entryCase=root.transform;entryCase.SetParent(transform,false);entryCase.position=CasePath(0);
            var fixture=root.AddComponent<Rigidbody>();fixture.isKinematic=true;fixture.useGravity=false;fixture.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            var craft=RegistrationCraft.At(entryCase);craft.SetupSound(true);
            var walnut=craft.Tint(Wood,"Oiled walnut case",new Color(.40f,.21f,.11f));
            var velvet=craft.Tint(Cloth,"Deep wine fitted velvet",new Color(.26f,.075f,.09f));
            var brass=craft.Tint(Gold,"Antique case brass",new Color(.86f,.60f,.24f),.83f);
            void Piece(Transform parent,string name,Vector3 pos,Vector3 size,Material material,float bevel=.003f)=>craft.Box(parent,name,pos,Quaternion.identity,material,size,bevel);
            Piece(entryCase,"Beveled solid walnut base",new Vector3(0,.012f,0),new Vector3(.34f,.024f,.20f),walnut,.008f);
            Piece(entryCase,"Padded velvet floor",new Vector3(0,.030f,0),new Vector3(.311f,.013f,.174f),velvet,.004f);
            foreach(int s in new[]{-1,1}){
                Piece(entryCase,"Walnut side wall",new Vector3(s*.161f,.042f,0),new Vector3(.018f,.060f,.20f),walnut,.004f);
                Piece(entryCase,"Walnut end wall",new Vector3(0,.042f,s*.091f),new Vector3(.305f,.060f,.018f),walnut,.004f);
                Piece(entryCase,"Brass inlaid side",new Vector3(s*.171f,.055f,0),new Vector3(.0025f,.006f,.185f),brass,.001f);
                Piece(entryCase,"Brass inlaid end",new Vector3(0,.055f,s*.101f),new Vector3(.32f,.006f,.0025f),brass,.001f);
            }
            craft.Ring(entryCase,"Fitted velvet medal recess",new Vector3(0,.037f,.018f),Quaternion.identity,velvet,.042f,.0025f);
            entryCaseBase=root.AddComponent<BoxCollider>();entryCaseBase.center=new Vector3(0,.0185f,0);entryCaseBase.size=new Vector3(.34f,.037f,.20f);entryCaseBase.enabled=false;
            entryCaseLid=new GameObject("Hinged glass display lid").transform;entryCaseLid.SetParent(entryCase,false);entryCaseLid.localPosition=new Vector3(0,.074f,.10f);
            foreach(int s in new[]{-1,1}){
                Piece(entryCaseLid,"Rounded walnut lid side",new Vector3(s*.162f,0,-.10f),new Vector3(.016f,.018f,.20f),walnut,.004f);
                Piece(entryCaseLid,"Rounded walnut lid end",new Vector3(0,0,s<0?-.192f:-.008f),new Vector3(.316f,.018f,.016f),walnut,.004f);
                Piece(entryCaseLid,"Fine brass lid inlay",new Vector3(s*.162f,.010f,-.10f),new Vector3(.004f,.002f,.184f),brass,.0005f);
            }
            var glassShader=Resources.Load<Shader>("CampaignWindowGlass");
            if(glassShader&&glassShader.isSupported){var glass=new Material(glassShader){name="Medal case glass",color=new Color(.62f,.76f,.78f,.12f)};mats.Add(glass);Piece(entryCaseLid,"Beveled transparent glass pane",new Vector3(0,0,-.10f),new Vector3(.307f,.003f,.172f),glass,.001f);}
            Piece(entryCaseLid,"Cast brass clasp",new Vector3(0,-.006f,-.201f),new Vector3(.035f,.021f,.010f),brass,.003f);
            foreach(int s in new[]{-1,1}){
                Vector3 h=new Vector3(s*.106f,.074f,.103f);craft.Disk(entryCase,"Rounded brass hinge barrel",h,Quaternion.Euler(0,0,90),brass,.006f,.037f,24);
                Piece(entryCase,"Hinge mounting plate",h+new Vector3(0,-.013f,-.003f),new Vector3(.039f,.024f,.004f),brass,.001f);
                foreach(int j in new[]{-1,1})craft.Disk(entryCase,"Slotted brass hinge pin",h+new Vector3(j*.012f,-.014f,.001f),Quaternion.Euler(90,0,0),Gold,.0028f,.002f,16);
            }
            EntryBadge.transform.SetParent(entryCase,false);EntryBadge.transform.localPosition=new Vector3(.105f,.042f,0);
        }
        void Tent(Vector3 p,int side){
            var t=new GameObject("Rider canvas tent / complete fabric shell").transform;t.SetParent(transform,false);t.localPosition=p;
            t.localRotation=Quaternion.Euler(0,side*8f,0);
            // Two thick sewn canvas panels with real curvature, closed back, open front flaps.
            // No dependency on the archived tent's one-sided material or missing triangles.
            const int along=12,across=8;
            var fabric=new Material(Canvas){name="Heavy unbleached tent canvas",color=new Color(.82f,.78f,.65f)};mats.Add(fabric);
            var v=new List<Vector3>();var uv=new List<Vector2>();var tri=new List<int>();
            for(int s=-1;s<=1;s+=2){
                int start=v.Count;
                for(int z=0;z<=along;z++)for(int x=0;x<=across;x++){
                    float u=x/(float)across,k=z/(float)along;
                    float fold=Mathf.Sin(k*Mathf.PI*6f)*.021f*Mathf.Sin(u*Mathf.PI);
                    v.Add(new Vector3(s*(1.28f*u+fold),1.96f*(1-u)+.075f*u-.07f*Mathf.Sin(u*Mathf.PI)+fold,-1.37f+2.74f*k));uv.Add(new Vector2(u*1.8f,k*2.5f));
                }
                for(int z=0;z<along;z++)for(int x=0;x<across;x++){
                    int a=start+z*(across+1)+x,b=a+1,c=a+across+2,d=a+across+1;
                    if(s>0)tri.AddRange(new[]{a,d,c,a,c,b});else tri.AddRange(new[]{a,b,c,a,c,d});
                }
            }
            void Face(Vector3 a,Vector3 b,Vector3 c){int i=v.Count;v.Add(a);v.Add(b);v.Add(c);uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(Vector2.up);tri.AddRange(new[]{i,i+1,i+2});}
            Face(new Vector3(-1.28f,.075f,1.37f),new Vector3(0,1.96f,1.37f),new Vector3(1.28f,.075f,1.37f));
            foreach(int s in new[]{-1,1})Face(new Vector3(s*1.28f,.075f,-1.37f),new Vector3(s*.62f,.075f,-1.40f),new Vector3(0,1.96f,-1.37f));
            // Duplicate opposite faces with separate normals and a small thickness offset.
            int original=v.Count,indices=tri.Count;for(int k=0;k<original;k++){v.Add(v[k]+Vector3.down*.009f);uv.Add(uv[k]);}
            for(int k=0;k<indices;k+=3)tri.AddRange(new[]{tri[k]+original,tri[k+2]+original,tri[k+1]+original});
            var mesh=new Mesh{name="Full double-faced sewn tent canvas"};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(tri,0);mesh.RecalculateNormals();mesh.RecalculateBounds();combinedMeshes.Add(mesh);
            var cloth=new GameObject("Complete canvas roof and flaps");cloth.transform.SetParent(t,false);cloth.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=cloth.AddComponent<MeshRenderer>();renderer.sharedMaterial=fabric;
            void Rod(string label,Vector3 a,Vector3 b,float radius,Material material){var d=b-a;V(label,(a+b)*.5f,new Vector3(radius*2,d.magnitude*.5f,radius*2),material,PrimitiveType.Cylinder,t,Quaternion.FromToRotation(Vector3.up,d));}
            foreach(int s in new[]{-1,1}){
                Solid("Tent pole",new Vector3(0,.98f,s*1.32f),new Vector3(.065f,1.96f,.065f),Dark,t);
                Rod("Canvas stitched lower hem",new Vector3(s*1.28f,.075f,-1.37f),new Vector3(s*1.28f,.075f,1.37f),.012f,Dark);
                for(int z=-1;z<=1;z+=2){Vector3 stake=new Vector3(s*1.72f,.08f,z*1.50f);Rod("Tensioned guy rope",new Vector3(s*.95f,.56f,z*1.27f),stake,.009f,Leather);Rod("Driven wooden stake",stake-Vector3.up*.08f,stake+Vector3.up*.10f+Vector3.right*s*.05f,.025f,Wood);}
            }
            Rod("Covered ridgepole",new Vector3(0,1.94f,-1.40f),new Vector3(0,1.94f,1.40f),.035f,Dark);
            V("Tent groundcloth",new Vector3(0,.019f,0),new Vector3(2.47f,.018f,2.55f),Leather,parent:t);
        }
        Rigidbody Fixture(string label,Vector3 position,float mass){
            var go=new GameObject(label);go.transform.SetParent(transform,false);go.transform.localPosition=position;
            var b=go.AddComponent<Rigidbody>();b.mass=mass;b.useGravity=false;b.interpolation=RigidbodyInterpolation.Interpolate;b.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;b.maxDepenetrationVelocity=1f;b.maxAngularVelocity=5f;b.solverIterations=12;return b;
        }
        void OfficeDoor(){
            // Full-width paired hinged leaves use the existing two-metre clear archive opening.
            const float hingeX=.96f,width=.925f,height=2.15f;
            foreach(int side in new[]{-1,1}){
                var body=Fixture(side<0?"Left physical registration door":"Right physical registration door",new Vector3(side*hingeX,1.12f,3.07f),5.5f);
                // Both leaves park inward against the jambs. Local +X always runs from hinge to latch.
                body.rotation=Quaternion.Euler(0,90f,0);
                var craft=RegistrationCraft.At(body.transform);
                float sign=side<0?1f:-1f;
                body.rotation=Quaternion.Euler(0,side<0?-90f:90f,0);
                // +X maps into +Z for the left leaf; -X maps into +Z for the right leaf.
                float span=sign*width;
                var oak=craft.Tint(Wood,"Oiled door cedar",new Color(.61f,.43f,.27f));var trim=craft.Tint(Dark,"Raised walnut door trim",new Color(.48f,.32f,.21f));var brass=craft.Tint(Gold,"Aged brass door hardware",new Color(.78f,.59f,.32f),.72f);
                var col=body.gameObject.AddComponent<BoxCollider>();col.center=new Vector3(span*.5f,0,0);col.size=new Vector3(width,height,.072f);
                craft.Box(body.transform,"Beveled solid door panel",col.center,Quaternion.identity,oak,col.size,.012f);
                foreach(int edge in new[]{0,1})craft.Box(body.transform,"Full height door stile",new Vector3(sign*(.045f+edge*(width-.09f)),0,0),Quaternion.identity,trim,new Vector3(.09f,height,.095f),.007f);
                foreach(float y in new[]{-.99f,-.32f,.32f,.99f})craft.Box(body.transform,"Raised cross rail",new Vector3(span*.5f,y,0),Quaternion.identity,trim,new Vector3(width-.11f,.105f,.096f),.006f);
                foreach(int face in new[]{-1,1}){
                    foreach(float y in new[]{-.66f,0f,.66f})craft.Box(body.transform,"Recessed raised timber panel",new Vector3(span*.5f,y,face*.042f),Quaternion.identity,oak,new Vector3(width-.22f,.49f,.017f),.006f);
                    Vector3 knob=new Vector3(sign*(width-.115f),-.065f,face*.067f);
                    craft.Disk(body.transform,"Brass escutcheon",knob,Quaternion.Euler(90,0,0),brass,.045f,.014f,24);
                    craft.Turn(body.transform,"Rounded brass door knob",knob+Vector3.forward*face*.035f,Quaternion.Euler(face*90,0,0),brass,24,new Vector2(0,-.030f),new Vector2(.018f,-.025f),new Vector2(.032f,0),new Vector2(.025f,.026f),new Vector2(0,.033f));
                    var grip=body.gameObject.AddComponent<BoxCollider>();grip.center=knob+Vector3.forward*face*.034f;grip.size=new Vector3(.075f,.075f,.09f);
                }
                foreach(float y in new[]{-.78f,.78f})craft.Disk(body.transform,"Iron hinge barrel",new Vector3(0,y,0),Quaternion.identity,brass,.018f,.13f,16);
                var joint=body.gameObject.AddComponent<HingeJoint>();joint.axis=Vector3.up;joint.autoConfigureConnectedAnchor=false;joint.anchor=Vector3.zero;joint.connectedAnchor=body.position;joint.useLimits=true;
                joint.limits=side<0?new JointLimits{min=-4,max=90,bounciness=0,contactDistance=2}:new JointLimits{min=-90,max=4,bounciness=0,contactDistance=2};
                body.angularDamping=2.2f;body.maxAngularVelocity=3.5f;if(environmentPhysics)environmentPhysics.RegisterFixture(body,CampaignEnvironmentPhysics.Surface.Wood);
            }
        }
        void RecordCabinet(){
            const float x=-1.70f,z=7.55f;
            for(int side=-1;side<=1;side+=2)Solid("Cabinet side",new Vector3(x+side*.625f,.66f,z),new Vector3(.05f,1.32f,.42f),Dark);
            Solid("Cabinet back",new Vector3(x,.66f,z+.19f),new Vector3(1.20f,1.32f,.04f),Dark);
            foreach(float y in new[]{.08f,.465f,.835f,1.25f})Solid("Cabinet rail",new Vector3(x,y,z),new Vector3(1.20f,.045f,.38f),Dark);
            for(int i=0;i<3;i++){
                float y=.28f+i*.37f;var body=Fixture("Sliding record drawer",new Vector3(x,y,z-.18f),2f);
                Solid("Drawer front",Vector3.back*.04f,new Vector3(1.16f,.30f,.05f),Wood,body.transform);
                Solid("Drawer pull",new Vector3(0,0,-.11f),new Vector3(.18f,.045f,.095f),Gold,body.transform);
                Solid("Drawer base",new Vector3(0,-.115f,.105f),new Vector3(1.12f,.035f,.28f),Dark,body.transform);
                var joint=body.gameObject.AddComponent<ConfigurableJoint>();joint.axis=Vector3.forward;joint.secondaryAxis=Vector3.up;joint.autoConfigureConnectedAnchor=false;joint.anchor=Vector3.zero;joint.connectedAnchor=body.position+Vector3.back*.135f;
                joint.xMotion=ConfigurableJointMotion.Limited;joint.yMotion=joint.zMotion=ConfigurableJointMotion.Locked;joint.angularXMotion=joint.angularYMotion=joint.angularZMotion=ConfigurableJointMotion.Locked;
                joint.linearLimit=new SoftJointLimit{limit=.135f,contactDistance=.006f};joint.xDrive=new JointDrive{positionSpring=0,positionDamper=12f,maximumForce=40f};if(environmentPhysics)environmentPhysics.RegisterFixture(body,CampaignEnvironmentPhysics.Surface.Wood);
            }
        }
        public float RegistrationSurfaceY {get;private set;}=1.03f;
        public Vector3 OnRegistrationDesk(float x,float z,float clearance=0)=>new Vector3(x,RegistrationSurfaceY+clearance,z);
        float ProbeDesk(float x,float z,float fallback){
            var hits=new RaycastHit[24];int count=Physics.RaycastNonAlloc(new Vector3(x,1.40f,z),Vector3.down,hits,.65f,~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer)),QueryTriggerInteraction.Ignore);float best=float.NegativeInfinity;
            for(int i=0;i<count;i++){var h=hits[i];if(!h.collider||h.rigidbody||h.normal.y<.8f||h.point.y<.76f||h.point.y>1.25f)continue;best=Mathf.Max(best,h.point.y);}
            return float.IsNegativeInfinity(best)?fallback:best;
        }
        void Office(){
            // Main doorway remains clear, no collision slab across it.
            if(!approvedEnvironment){
            Solid("Office plank floor",new Vector3(0,.015f,5.55f),new Vector3(5.6f,.03f,4.85f),Wood);
            Solid("Office rear wall",new Vector3(0,1.48f,7.95f),new Vector3(5.6f,2.96f,.17f),Wood);
            for(int side=-1;side<=1;side+=2){
                Solid("Office side wall front pier",new Vector3(side*2.75f,1.48f,4.1475f),new Vector3(.16f,2.96f,2.045f),Wood);
                Solid("Office side wall rear pier",new Vector3(side*2.75f,1.48f,7.1225f),new Vector3(.16f,2.96f,1.705f),Wood);
                Solid("Office window lower wall",new Vector3(side*2.75f,.62f,5.72f),new Vector3(.16f,1.24f,1.10f),Wood);
                Solid("Office window header",new Vector3(side*2.75f,2.60f,5.72f),new Vector3(.16f,.72f,1.10f),Wood);
                Solid("Office window glazing",new Vector3(side*2.75f,1.74f,5.72f),new Vector3(.026f,1.0f,1.10f),frontierGlass?frontierGlass:Iron);
                Solid("Office entrance wing",new Vector3(side*1.91f,1.48f,3.17f),new Vector3(1.72f,2.96f,.18f),Wood);
                V("Doorframe",new Vector3(side*1.02f,1.14f,3.10f),new Vector3(.14f,2.28f,.22f),Dark);
                V("Office window sash",new Vector3(side*2.65f,1.72f,5.72f),new Vector3(.06f,.055f,1.10f),Wood);
                V("Interior window trim",new Vector3(side*2.62f,1.25f,5.72f),new Vector3(.07f,.07f,1.25f),Canvas);
                for(int i=0;i<6;i++)V("Interior floorboard",new Vector3(side*(.23f+i*.45f),.032f,5.55f),new Vector3(.012f,.004f,4.7f),Dark);
            }
            Solid("Office header",new Vector3(0,2.63f,3.17f),new Vector3(2.25f,.66f,.18f),Wood);
            Solid("Office ceiling",new Vector3(0,3.02f,5.55f),new Vector3(5.9f,.14f,5.12f),Dark);
            for(int i=-1;i<=1;i+=2)V("Pitched roof",new Vector3(i*1.49f,3.42f,5.55f),new Vector3(3.27f,.14f,5.45f),Dark,q:Quaternion.Euler(0,0,-i*16));
            V("Race office sign",new Vector3(0,2.65f,3.04f),new Vector3(2.5f,.38f,.07f),Dark);
            SignText(transform,"RACE ENTRY OFFICE",new Vector3(0,2.65f,2.975f),.0055f,new Color(.98f,.91f,.73f),Quaternion.identity);
            Solid("Registration counter",new Vector3(0,.98f,5),new Vector3(2.25f,.10f,.85f),Dark);
            Solid("Counter front",new Vector3(0,.47f,5.29f),new Vector3(2.12f,.92f,.12f),Wood);
            for(int side=-1;side<=1;side+=2){
                Solid("Counter end",new Vector3(side*1.05f,.47f,5),new Vector3(.13f,.92f,.75f),Wood);
                V("Counter inset",new Vector3(side*.53f,.50f,4.60f),new Vector3(.86f,.56f,.035f),Wood);
            }
            }
            Physics.SyncTransforms();RegistrationSurfaceY=ProbeDesk(-.10f,4.86f,1.03f);
            if(!CampaignApprovedArt.Place(transform,"open_ruled_ledger",OnRegistrationDesk(-.76f,5.12f),new Vector3(.32f,.071f,.24f),0,false)){V("Ledger",new Vector3(-.76f,1.06f,5.12f),new Vector3(.32f,.055f,.24f),Leather);
            V("Ledger pages",new Vector3(-.76f,1.09f,5.12f),new Vector3(.30f,.015f,.22f),Canvas);}
            if(!CampaignApprovedArt.Place(transform,"ink_bottle",OnRegistrationDesk(.69f,5.08f),new Vector3(.084f,.12f,.084f),0,true,.08f))V("Ink pot",new Vector3(.69f,1.075f,5.08f),new Vector3(.07f,.045f,.07f),Iron,PrimitiveType.Cylinder);
            if(!CampaignApprovedArt.Place(transform,"brass_desk_lamp",OnRegistrationDesk(.91f,5.17f),new Vector3(.22f,.47f,.22f),0,false)){V("Brass lamp",new Vector3(.91f,1.16f,5.17f),new Vector3(.10f,.14f,.10f),Gold,PrimitiveType.Cylinder);
            V("Lamp shade",new Vector3(.91f,1.32f,5.17f),new Vector3(.18f,.07f,.18f),Canvas,PrimitiveType.Cylinder);}
            RecordCabinet();
            Art("hand_seal_stamp",.47f,RegistrationSurfaceY,5.16f,.11f,.14f,.075f,0,true,.10f);
            Art("tin_camp_mug",1.64f,.887f,7.12f,.17f,.106f,.12f,0,true,.12f);
            Art("ribbed_waste_bin",-2.2f,.03f,6.6f,.31f,.4f,.31f,0,true,.8f);
            Art("round_stool",2.22f,.03f,6.95f,.42f,.515f,.43f,0);
            Art("corked_glass_bottle",-2.13f,.03f,7.1f,.10f,.342f,.10f,0,true,.20f);
            Solid("Record shelf",new Vector3(-1.70f,1.53f,7.64f),new Vector3(1.40f,.09f,.35f),Wood);
            for(int i=0;i<8;i++)V("Bound race record",new Vector3(-2.23f+i*.15f,1.575f+(.29f+i%3*.04f)*.5f,7.61f),new Vector3(.12f,.29f+i%3*.04f,.22f),i%2==0?Leather:Cloth);
            var desk=CampaignApprovedFurniture.Spawn(CampaignApprovedFurniture.Kind.WritingTable,transform,new Vector3(1.62f,.03f,7.18f),Quaternion.identity,new Vector3(.70f,1f,.82f),new[]{Wood,Ochre,Dark,Canvas});CampaignApprovedArt.Dress(desk,"plank_writing_table",new Vector3(0,.4416f,0),new Vector3(1.5f,.8568f,.746f),Quaternion.identity);
            var chair=CampaignApprovedFurniture.Spawn(CampaignApprovedFurniture.Kind.Chair,transform,new Vector3(1.58f,.03f,6.45f),Quaternion.identity,Vector3.one,new[]{Wood,Ochre,Dark,Canvas});CampaignApprovedArt.Dress(chair,"spindle_back_chair",new Vector3(0,.492f,-.022f),new Vector3(.47f,.956f,.48f),Quaternion.identity);
            if(environmentPhysics&&CampaignEnvironmentPhysics.ProfileFor("spindle_back_chair",out var chairProfile))environmentPhysics.RegisterLoose(chair.gameObject,"spindle_back_chair",new Vector3(.47f,.956f,.48f),chairProfile,0);
            V("Folded route map",new Vector3(1.56f,.8933f,7.17f),new Vector3(.36f,.013f,.26f),Canvas);
            V("Coat rack",new Vector3(2.36f,1.28f,6.63f),new Vector3(.06f,1.28f,.06f),Wood,PrimitiveType.Cylinder);
            for(int i=0;i<3;i++)V("Coat hook",new Vector3(2.33f,1.82f,6.56f+i*.07f),new Vector3(.15f,.035f,.035f),Iron);
            if(!approvedEnvironment)for(int side=-1;side<=1;side+=2){V("Window casing upright",new Vector3(side*2.61f,1.72f,5.18f),new Vector3(.09f,1.02f,.08f),Dark);V("Window casing upright",new Vector3(side*2.61f,1.72f,6.26f),new Vector3(.09f,1.02f,.08f),Dark);V("Window casing head",new Vector3(side*2.61f,2.20f,5.72f),new Vector3(.09f,.08f,1.18f),Dark);V("Window horizontal bar",new Vector3(side*2.60f,1.72f,5.72f),new Vector3(.06f,.045f,1.12f),Wood);}
            ContactShade(transform,new Vector3(0,.039f,5.20f),2.6f,1.2f);
            OfficeDoor();
            Solid("Bench",new Vector3(1.98f,.43f,4.3f),new Vector3(.48f,.10f,1.1f),Wood);
            for(int i=-1;i<=1;i+=2)Solid("Bench foot",new Vector3(1.98f,.20f,4.3f+i*.4f),new Vector3(.34f,.4f,.10f),Dark);
            EntryMedal=new GameObject("Commemorative entry medal");EntryMedal.transform.SetParent(transform,false);EntryMedal.transform.localPosition=EntryMedalRest;
            var medal=EntryMedal.transform;
            RegistrationCraft.At(medal).MedalModel(medal,Gold,Dark,Cloth);
            EntryBadge=new GameObject("Assigned rider badge");EntryBadge.transform.SetParent(transform,false);EntryBadge.transform.localPosition=new Vector3(.48f,1.052f,4.88f);
            Visual(EntryBadge.transform,PrimitiveType.Cube,"Badge plate",Vector3.zero,new Vector3(.105f,.009f,.067f),Canvas,Quaternion.identity);
            Text(EntryBadge.transform,"369",new Vector3(0,.006f,0),.0014f,Dark.color,Quaternion.Euler(90,0,0));
            // The original satchel fit and one physical grip remain unchanged.
            var medalBody=EntryMedal.AddComponent<Rigidbody>();medalBody.mass=.065f;medalBody.linearDamping=.25f;medalBody.angularDamping=.8f;medalBody.solverIterations=12;medalBody.solverVelocityIterations=5;medalBody.isKinematic=true;medalBody.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;medalBody.maxDepenetrationVelocity=2;
            var medalCollider=EntryMedal.AddComponent<BoxCollider>();medalCollider.size=new Vector3(.079f,.016f,.124f);medalCollider.center=new Vector3(0,0,-.004f);
            var medalGrip=EntryMedal.AddComponent<CampaignPencilGrip>();medalGrip.Purse=true;medalGrip.Medal=true;medalGrip.InteractionLocked=true;
            BuildEntryCase();medalBody.position=entryCase.position+Vector3.up*.046f;medalCollider.enabled=false; // Case is stocked before the player arrives.
            OfficerHead=Person(new Vector3(0,.03f,5.85f),new Color(.21f,.29f,.30f),false,"Clerk");
            OfficerHead.parent.GetComponent<CampaignTownMotion>().SetActivity(CampaignTownMotion.Activity.Clerk);
            OfficerHead.parent.gameObject.AddComponent<CampaignCivilianContact>().Setup(this,OfficerHead.parent.GetComponent<CampaignTownMotion>(),"Clerk",new Color(.21f,.29f,.30f),true);
            if(OfficerHead.parent.GetComponent<CampaignTownMotion>().Continuous)OfficerHead.parent.rotation=Quaternion.Euler(0,180,0);
        }
        void Alley(){
            if(!approvedEnvironment)Solid("Continuous town ground",new Vector3(0,-.15f,9),new Vector3(25,.3f,30),Dirt);
            ContactShade(transform,new Vector3(-1.95f,.009f,7),2.3f,16.4f);
            ContactShade(transform,new Vector3(0,.010f,-3.55f),5.2f,1.05f);
            if(!approvedEnvironment){
            Facade(new Vector3(-4.65f,0,1.6f),4.65f,3.8f,3.35f,"LIVERY & FEED",false,Quaternion.Euler(0,-90,0),false,2);
            Facade(new Vector3(4.85f,0,2.0f),5.45f,4.2f,5.45f,"PACIFIC HOTEL",false,Quaternion.Euler(0,90,0),false,1);
            Facade(new Vector3(-4.95f,0,7.3f),4.9f,4.3f,4.75f,"H. MILLER / MERCANTILE",true,Quaternion.Euler(0,-90,0),false,3);
            Facade(new Vector3(4.8f,0,8.1f),4.4f,3.9f,3.2f,"SADDLERY",false,Quaternion.Euler(0,90,0),true,4);
            Facade(new Vector3(-4.75f,0,13.7f),4.8f,4.0f,3.6f,"FREIGHT OFFICE",false,Quaternion.Euler(0,-90,0),false,4);
            Facade(new Vector3(5.05f,0,14.15f),5.6f,4.4f,4.0f,"BLACKSMITH",true,Quaternion.Euler(0,90,0),false,0);
            }
            Notice(transform,new Vector3(-2.69f,1.37f,2.2f),"SAN DIEGO\nRACE ENTRY\nSEPT. 1890",Quaternion.Euler(0,-90,0),.43f,.57f);
            Notice(transform,new Vector3(2.71f,1.26f,6.5f),"ROOMS\n25 CENTS",Quaternion.Euler(0,90,0),.35f,.45f);
            Notice(transform,new Vector3(-2.73f,1.42f,9.2f),"WANTED\nBY THE SHERIFF",Quaternion.Euler(0,-90,0),.34f,.46f);
            for(int i=0;i<3;i++)Telegraph(new Vector3(2.64f,0,-.8f+i*7.1f),i<2?7.1f:0);
            for(int i=0;i<5;i++){float z=1.0f+i*2.6f;V("Discarded broadsheet",new Vector3((i%2==0?-1:1)*(1.70f+i*.025f),.014f,z),new Vector3(.23f,.008f,.33f),Canvas,q:Quaternion.Euler(0,i*37,0));}
            for(int i=0;i<2;i++){V("Staked hitching beam",new Vector3(-2.66f,.83f,5.50f+i*.56f),new Vector3(.15f,.12f,.74f),Dark);V("Hitching post",new Vector3(-2.66f,.42f,5.2f+i*1.04f),new Vector3(.12f,.84f,.12f),Dark);}

            for(int s=-1;s<=1;s+=2){float curb=approvedEnvironment?.10f:0;Barrel(new Vector3(s*2.22f,curb,4.4f));Crate(new Vector3(s*2.1f,.29f+curb,8.6f),.55f);Crate(new Vector3(s*2.12f,.24f+curb,12),.45f);}
            Solid("Rear fence",new Vector3(0,1,-4.0f),new Vector3(5.4f,2,.15f),Wood);
            for(int i=0;i<9;i++)V("Fence slat",new Vector3(-2.4f+i*.6f,1,-3.9f),new Vector3(.49f,2,.09f),i%3==0?Dark:Wood);
            for(int i=0;i<14;i++){float z=-1f+i*1.05f;V("Scuffed earth",new Vector3(Mathf.Sin(i*1.7f)*.55f,.003f,z),new Vector3(.11f,.008f,.23f),Dark,PrimitiveType.Sphere,q:Quaternion.Euler(0,i*27,0));}
            for(int side=-1;side<=1;side+=2){
                if(!approvedEnvironment)Solid("Alley boardwalk",new Vector3(side*2.37f,.04f,7.4f),new Vector3(.55f,.08f,17.2f),Wood);
                for(int i=0;i<5;i++){float z=-.1f+i*3.2f;V("Drain pipe",new Vector3(side*2.64f,1.3f,z),new Vector3(.07f,1.28f,.07f),Iron,PrimitiveType.Cylinder);V("Wall lantern",new Vector3(side*2.60f,2.32f,z+.3f),new Vector3(.14f,.19f,.14f),Gold,PrimitiveType.Cylinder);}
            }
            // Main street uses the same continuous terrain, avoiding overlapping floor colliders.
            for(int side=-1;side<=1;side+=2){
                if(!approvedEnvironment)for(int i=0;i<16;i++){float z=-.7f+i*.92f;V("Weathered boardwalk joint",new Vector3(side*2.37f,.081f,z),new Vector3(.54f,.004f,.012f),Dark);}
                if(!approvedEnvironment)for(int i=0;i<9;i++){float z=.5f+i*1.6f;V("Dry roadside tuft",new Vector3(side*(1.94f+.11f*Mathf.Sin(i*3)),.055f,z),new Vector3(.11f,.11f,.14f),Sage,PrimitiveType.Capsule,q:Quaternion.Euler(0,i*23,side*17));}
                if(!approvedEnvironment)V("Wheel rut",new Vector3(side*.71f,.004f,8.0f),new Vector3(.10f,.005f,15.8f),Dark);
            }
            var ladder=CampaignApprovedFurniture.Spawn(CampaignApprovedFurniture.Kind.Ladder,transform,new Vector3(-3.1f,.08f,12.9f),Quaternion.Euler(0,-90,0),Vector3.one,new[]{Wood,Ochre,Dark,Canvas});CampaignApprovedArt.Dress(ladder,"timber_ladder",new Vector3(0,.91f,-.19f),new Vector3(.663f,1.839f,.461f),Quaternion.identity);
            Art("hanging_shop_sign",2.75f,1.95f,7.15f,.98f,1.35f,.15f,90,false);
            Art("wall_drain_pipe",2.72f,.08f,12.6f,.27f,1.98f,.10f,90,false);
            Art("oil_lantern",-2.68f,2.03f,7.0f,.176f,.407f,.176f,0,false);
            Art("record_cabinet",6.0f,0,8.1f,.965f,1.478f,.46f,-90);
            if(approvedEnvironment){Art("plank_writing_table",5.95f,0,6.0f,1.3f,.87f,.65f,90);Art("western_saddle",5.95f,.87f,6.0f,.64f,.49f,.62f,90,false);Art("coiled_lariat",6.3f,.87f,6.0f,.30f,.10f,.30f,90,false);Art("strapped_bedroll",5.6f,0,9.3f,.52f,.34f,.32f,0);}

            Wagon(new Vector3(-5.6f,0,21.0f));
            for(int i=0;i<24;i++)V("Railroad sleeper",new Vector3(-11.5f+i,.035f,22.8f),new Vector3(.23f,.07f,1.76f),Dark);
            foreach(int side in new[]{-1,1})V("Steel railway rail",new Vector3(0,.10f,22.8f+side*.72f),new Vector3(24,.09f,.055f),Iron);
            if(!approvedEnvironment)Facade(new Vector3(-7.9f,0,19.2f),4.8f,4,3.8f,"WESTERN UNION",true,Quaternion.Euler(0,0,0),false,3);
            if(!approvedEnvironment)Facade(new Vector3(7.9f,0,19.2f),4.8f,4,4.7f,"RAILWAY HOTEL",false,Quaternion.Euler(0,0,0),false,1);
        }

        void Notice(Transform parent,Vector3 p,string value,Quaternion q,float w,float h){
            var g=new GameObject("Printed notice").transform;g.SetParent(parent,false);g.localPosition=p;g.localRotation=q;
            V("Weathered board",Vector3.zero,new Vector3(w+.055f,h+.055f,.025f),Dark,parent:g);
            V("Paper",new Vector3(0,0,-.016f),new Vector3(w,h,.008f),Canvas,parent:g);
            SignText(g,value,new Vector3(0,0,-.029f),.0016f,Dark.color,Quaternion.identity);
            if(parent==transform&&FrontierActive&&p.y>1f&&(value.StartsWith("PACIFIC")||value.StartsWith("RACE OFFICE")||value.StartsWith("RAIL ROAD"))){float floor=FrontierHeight(p.x,p.z);float height=p.y-h*.5f-floor;if(height>.2f){var post=new Vector3(p.x,floor+height*.5f,p.z+.035f);Solid("Freestanding notice support",post,new Vector3(.09f,height,.09f),Dark);}}
            foreach(int x in new[]{-1,1})foreach(int y in new[]{-1,1})V("Tack",new Vector3(x*w*.45f,y*h*.44f,-.023f),Vector3.one*.012f,Iron,PrimitiveType.Sphere,g);
        }
        void Telegraph(Vector3 p,float span){
            V("Cedar utility pole",p+Vector3.up*2.1f,new Vector3(.15f,4.2f,.15f),Dark);
            V("Crossarm",p+Vector3.up*3.89f,new Vector3(.83f,.10f,.12f),Wood);
            for(int i=-1;i<=1;i+=2){Vector3 a=p+new Vector3(i*.30f,4.00f,0);V("Porcelain insulator",a,new Vector3(.075f,.10f,.075f),Canvas,PrimitiveType.Cylinder);
                if(span>0){Vector3 b=a+Vector3.forward*span*.5f-Vector3.up*.17f,c=a+Vector3.forward*span;LineProp("Sagging telegraph wire",a,b,.012f,Iron);LineProp("Sagging telegraph wire",b,c,.012f,Iron);}}
        }
        void LineProp(string label,Vector3 a,Vector3 b,float diameter,Material m){
            Vector3 d=b-a;if(d.sqrMagnitude<.00001f)return;
            V(label,(a+b)*.5f,new Vector3(diameter,d.magnitude*.5f,diameter),m,PrimitiveType.Cylinder,q:Quaternion.FromToRotation(Vector3.up,d));
        }
        void Horizon(bool alley){
            // Silhouette layers outside the navigable space; no colliders or extra lights.
            for(int i=0;i<12;i++){float a=i*Mathf.PI/6;Vector3 p=new Vector3(Mathf.Cos(a)*33,-1,5+Mathf.Sin(a)*33);V("Distant mesa",p+Vector3.up*(2+i%3),new Vector3(11+i%4,5+i%3*2,8),Ochre,PrimitiveType.Cylinder,q:Quaternion.Euler(0,i*29,0));}
            if(!alley)for(int s=-1;s<=1;s+=2)for(int i=0;i<4;i++){Vector3 p=new Vector3(s*(10.1f+i*.35f),0,-3+i*1.6f);V("Saguaro trunk",p+Vector3.up*.67f,new Vector3(.17f,.67f,.17f),Sage,PrimitiveType.Capsule);V("Saguaro branch",p+new Vector3(s*.19f,.70f,0),new Vector3(.13f,.32f,.13f),Sage,PrimitiveType.Capsule,q:Quaternion.Euler(0,0,-s*28));}
        }
        bool IsTitleMoving(Transform item){for(var node=item;node&&node!=transform;node=node.parent)if(titleFlags.Contains(node)||titleLanterns.Contains(node))return true;return false;}
        void CombineStaticGeometry(){
            // Keep original collision objects. Combine render meshes by material and spatial cell.
            var buckets=new Dictionary<(Material,int,int,ShadowCastingMode,bool),List<MeshRenderer>>();
            foreach(var r in GetComponentsInChildren<MeshRenderer>()){
                if(r.GetComponentInParent<LODGroup>()||IsFrontierWindFixture(r.transform)||r.name.StartsWith("Craft detail / ")||(r.sharedMaterial&&r.sharedMaterial.shader&&r.sharedMaterial.shader.name=="Euphoria/CampaignWindowGlass")||r.name.StartsWith("Terrain sector ")||groundMaterials.ContainsValue(r.sharedMaterial)||IsMapGroundMaterial(r.sharedMaterial)||r.name=="Moving soft contact"||IsTitleMoving(r.transform)||!r.enabled||r.GetComponentInParent<Rigidbody>()||r.GetComponentInParent<CampaignTownMotion>()||r.GetComponentInParent<CampaignHorse>()||!r.sharedMaterial)continue;
                var filter=r.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh||filter.sharedMesh.subMeshCount!=1||r.sharedMaterials.Length!=1)continue;
                Vector3 p=r.bounds.center;var key=(r.sharedMaterial,Mathf.FloorToInt(p.x/(FrontierActive?12f:6f)),Mathf.FloorToInt(p.z/(FrontierActive?12f:6f)),r.shadowCastingMode,r.receiveShadows);
                if(!buckets.TryGetValue(key,out var list)){list=new List<MeshRenderer>();buckets.Add(key,list);}list.Add(r);
            }
            foreach(var pair in buckets){var list=pair.Value;if(list.Count<4)continue;
                var parts=new CombineInstance[list.Count];for(int i=0;i<list.Count;i++){var r=list[i];parts[i]=new CombineInstance{mesh=r.GetComponent<MeshFilter>().sharedMesh,transform=transform.worldToLocalMatrix*r.localToWorldMatrix};}
                var mesh=new Mesh{name="Western static sector",indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(parts,true,true);mesh.RecalculateBounds();combinedMeshes.Add(mesh);
                var g=new GameObject("Combined static scenery");g.transform.SetParent(transform,false);g.AddComponent<MeshFilter>().sharedMesh=mesh;var combined=g.AddComponent<MeshRenderer>();combined.sharedMaterial=pair.Key.Item1;combined.shadowCastingMode=pair.Key.Item4;combined.receiveShadows=pair.Key.Item5;
                foreach(var r in list)r.enabled=false;
            }
        }
        void LateUpdate(){
            for(int i=0;i<titleFlags.Count;i++)if(titleFlags[i])titleFlags[i].localRotation=Quaternion.Euler(0,Mathf.Sin(Time.unscaledTime*1.7f+i)*15f,Mathf.Sin(Time.unscaledTime*2.1f+i)*3f);
            if(titleScene){float time=Time.unscaledTime;for(int i=0;i<titleLanterns.Count;i++)if(titleLanterns[i])titleLanterns[i].localRotation=Quaternion.Euler(Mathf.Sin(time*.76f+i)*3,0,Mathf.Sin(time*.93f+i)*4);if(Time.unscaledTime>=titleWeatherAt){titleWeatherAt=Time.unscaledTime+.25f;float dusk=.76f+Mathf.Sin(time*.045f)*.055f;if(frontierSky)frontierSky.SetFloat("_Dusk",dusk);if(titleSun)titleSun.intensity=1.12f+Mathf.Sin(time*.045f)*.07f;}}
            var cam=Camera.main;if(!cam)return;
            if(signInk&&signFont&&signInk.mainTexture!=signFont.material.mainTexture)signInk.mainTexture=signFont.material.mainTexture;
            FrontierTick(cam);UpdateFrontierLighting(cam);if(FrontierActive)TickFrontierWind(cam);
            float floor=FrontierActive?FrontierHeight(cam.transform.position.x,cam.transform.position.z):0;
            fogFloor=Mathf.MoveTowards(fogFloor,floor,Time.unscaledDeltaTime*2);Shader.SetGlobalFloat("_FrontierFogFloor",fogFloor);
            for(int i=0;i<dynamicContacts.Count;i++){
                var c=dynamicContacts[i];if(!c.shade)continue;
                if(!c.target){Destroy(c.shade.gameObject);dynamicContacts.RemoveAt(i--);continue;}
                bool visible=(c.target.position-cam.transform.position).sqrMagnitude<100;
                if(visible&&Physics.Raycast(c.target.position+Vector3.up*.12f,Vector3.down,out var ground,2.8f,~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer)),QueryTriggerInteraction.Ignore)){
                    c.shade.gameObject.SetActive(true);c.shade.position=ground.point+ground.normal*.012f;c.shade.rotation=Quaternion.FromToRotation(Vector3.back,ground.normal);
                    float expand=1+Mathf.Clamp01(ground.distance*.3f)*.2f;c.shade.localScale=new Vector3(c.width*expand,c.depth*expand,1);
                }else c.shade.gameObject.SetActive(false);
            }
            foreach(var h in Heads){if(!h)continue;Vector3 d=cam.transform.position-h.position;if(d.sqrMagnitude>36||d.sqrMagnitude<.1f)continue;var local=h.parent.InverseTransformDirection(d.normalized);bool continuous=h.parent.GetComponent<CampaignTownMotion>()?.Continuous??false;if(continuous)continue;float yaw=Mathf.Clamp(Mathf.Atan2(continuous?local.x:-local.x,continuous?local.z:-local.z)*Mathf.Rad2Deg,-52,52);h.localRotation=Quaternion.Slerp(h.localRotation,Quaternion.Euler(0,yaw,0),Time.deltaTime*2);}
        }
        void OnDestroy(){if(frontierSky&&RenderSettings.skybox==frontierSky)RenderSettings.skybox=null;foreach(var mesh in combinedMeshes)if(mesh)Destroy(mesh);foreach(var m in mats)if(m)Destroy(m);foreach(var t in textures)if(t)Destroy(t);}
    }

}
