using UnityEngine;
using UnityEngine.XR;

namespace EuphoriaVR {
    // Pencil marks are in paper-local coordinates, never in headset/world coordinates.

    [DefaultExecutionOrder(10)]
    public sealed class CampaignWriting : MonoBehaviour {
        public const float Width=.30f, Height=.21f;
        const int W=384,H=268;
        public Rigidbody Pencil {get;private set;}
        public Transform Tip {get;private set;}
        public float DrawnLength {get;private set;}
        public int StrokeCount {get;private set;}
        public float LastMark {get;private set;}=-100f;
        public bool Signed => signatureLength>=.035f && signatureMax-signatureMin>=.018f;
        float signatureLength,signatureMin=1f,signatureMax;bool sealedDocument;CampaignPencilGrip grip;
        bool presenting,presented;float presentAge;Vector3 presentStart,paperStart,paperRest;Transform pencilTray;Vector3 trayRest;CampaignTownMotion clerk;
        Texture2D sheet; Material paperMaterial,paperEdgeMaterial; Mesh mesh; BoxCollider cradleCollider;
        EuphoriaGrab[] hands; Vector3 previousTip; Vector2 previousUV;
        bool haveTip, drawing, dirty; EuphoriaGrab previousHolder; float nextUpload,nextHaptic;
        AudioSource scratch; AudioClip noise;
        readonly System.Collections.Generic.List<Rigidbody> sparePencils=new();
        readonly System.Collections.Generic.List<Vector3> spareRest=new();
        readonly System.Collections.Generic.List<Quaternion> spareRot=new();
        public bool AnyPencilHeld=>Holder()!=null;
        Vector3 rest; Quaternion restRotation;
        public void Build(EuphoriaGrab[] grabbers, Vector3 pencilRest, Material wood, Material graphite) {
            hands=grabbers;paperRest=transform.position;paperStart=paperRest+Vector3.forward*.24f;transform.position=paperStart;
            sheet=new Texture2D(W,H,TextureFormat.RGBA32,false);
            sheet.wrapMode=TextureWrapMode.Clamp; sheet.filterMode=FilterMode.Bilinear;
            var pixels=new Color32[W*H];
            for(int y=0;y<H;y++)for(int x=0;x<W;x++){
                int n=(x*17+y*37)%7;
                bool border=(x==25||x==W-26)&&y>24&&y<H-24 || (y==25||y==H-26)&&x>24&&x<W-24;
                bool line=y==56&&x>25&&x<W-25;
                pixels[y*W+x]=border||line?new Color32(143,110,77,255):new Color32((byte)(240+n),(byte)(226+n),(byte)(194+n),255);
            }
            sheet.SetPixels32(pixels);sheet.Apply();
            var shader=Resources.Load<Shader>("CampaignSurface");if(!shader||!shader.isSupported)shader=Shader.Find("Standard");paperMaterial=new Material(shader);paperMaterial.mainTexture=sheet;paperMaterial.SetFloat("_Glossiness",0);
            mesh=new Mesh{name="Registration sheet"};
            mesh.vertices=new[]{new Vector3(-Width/2,0,-Height/2),new Vector3(-Width/2,0,Height/2),new Vector3(Width/2,0,Height/2),new Vector3(Width/2,0,-Height/2)};
            mesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateNormals();mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;gameObject.AddComponent<MeshRenderer>().sharedMaterial=paperMaterial;
            var c=gameObject.AddComponent<BoxCollider>();c.size=new Vector3(Width,.004f,Height);c.center=Vector3.down*.002f;
            var p=new GameObject("Physical graphite pencil");grip=p.AddComponent<CampaignPencilGrip>();grip.Paper=transform;p.transform.SetPositionAndRotation(pencilRest+Vector3.forward*.24f,Quaternion.Euler(0,90,0));p.transform.SetParent(transform.parent,true);
            Pencil=p.AddComponent<Rigidbody>();Pencil.mass=.012f;Pencil.interpolation=RigidbodyInterpolation.Interpolate;Pencil.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;Pencil.maxDepenetrationVelocity=1.5f;Pencil.maxAngularVelocity=20;Pencil.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;Pencil.isKinematic=true;grip.InteractionLocked=true;
            var col=p.AddComponent<CapsuleCollider>();col.direction=2;col.radius=.0051f;col.height=.148f;col.center=Vector3.back*.004f;
            RegistrationCraft.At(p.transform).PencilModel(p.transform,wood,graphite);
            RegistrationCraft.At(p.transform).SetupSound(false);
            Pencil.linearDamping=.30f;Pencil.angularDamping=2.0f;Pencil.sleepThreshold=.007f;Pencil.solverIterations=12;Pencil.solverVelocityIterations=5;
            var tip=new GameObject("Writing tip");tip.transform.SetParent(p.transform,false);tip.transform.localPosition=Vector3.forward*.080f;Tip=tip.transform;
            var tc=p.AddComponent<SphereCollider>();tc.radius=.002f;tc.center=Tip.localPosition;
            rest=pencilRest;restRotation=p.transform.rotation;
            // A shallow walnut pen rest keeps the graphite from rolling before pickup.
            pencilTray=new GameObject("Walnut pencil cradle").transform;pencilTray.SetParent(transform.parent,true);
            trayRest=new Vector3(rest.x,rest.y-.018f,rest.z);pencilTray.position=trayRest+Vector3.forward*.24f;
            var trayCraft=RegistrationCraft.At(pencilTray);trayCraft.Box(pencilTray,"Rounded carved walnut cradle",Vector3.zero,Quaternion.identity,wood,new Vector3(.19f,.014f,.057f),.003f);
            foreach(int side in new[]{-1,1})trayCraft.Box(pencilTray,"Rounded cradle rail",new Vector3(0,.010f,side*.025f),Quaternion.identity,wood,new Vector3(.19f,.010f,.008f),.002f);
            var cup=new GameObject("Engraved hollow pencil cup").transform;cup.SetParent(transform.parent,true);cup.position=new Vector3(.53f,1.031f,4.99f);
            var cupCraft=RegistrationCraft.At(cup);cupCraft.CupModel(cup,wood,wood,graphite);
            // Three individually simulated, spaced cedar pencils, usable on the same document.
            for(int i=0;i<3;i++){
                float a=i*Mathf.PI*2/3;Vector3 radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var spare=new GameObject("Physical spare pencil "+(i+1));spare.transform.SetParent(transform.parent,true);
                spare.transform.SetPositionAndRotation(cup.position+radial*.017f+Vector3.up*.095f,Quaternion.LookRotation((Vector3.down-radial*.10f).normalized,Vector3.forward));
                var sb=spare.AddComponent<Rigidbody>();sb.mass=.012f;sb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;sb.interpolation=RigidbodyInterpolation.Interpolate;sb.linearDamping=.32f;sb.angularDamping=2.1f;sb.maxDepenetrationVelocity=1f;sb.maxAngularVelocity=14f;sb.solverIterations=12;sb.solverVelocityIterations=5;sb.sleepThreshold=.008f;
                var sc=spare.AddComponent<CapsuleCollider>();sc.direction=2;sc.radius=.0051f;sc.height=.148f;sc.center=Vector3.back*.004f;var st=spare.AddComponent<SphereCollider>();st.radius=.0015f;st.center=Vector3.forward*.0785f;
                var sg=spare.AddComponent<CampaignPencilGrip>();sg.Paper=transform;sg.InteractionLocked=true;RegistrationCraft.At(spare.transform).PencilModel(spare.transform,wood,graphite);RegistrationCraft.At(spare.transform).SetupSound(false);
                sparePencils.Add(sb);spareRest.Add(sb.position);spareRot.Add(sb.rotation);
            }
            cradleCollider=pencilTray.gameObject.AddComponent<BoxCollider>();cradleCollider.size=new Vector3(.19f,.014f,.057f);cradleCollider.enabled=false;
            // A warm paper edge, not a wooden sheet; no second writing collider.
            paperEdgeMaterial=new Material(shader){color=new Color(.92f,.83f,.66f)};
            CampaignWorld.Visual(transform,PrimitiveType.Cube,"Registration paper stock",Vector3.down*.0018f,new Vector3(Width,.003f,Height),paperEdgeMaterial,Quaternion.identity);
            CampaignWorld.Text(transform,"STEEL BALL RUN",new Vector3(0,.0015f,.066f),.00057f,new Color(.23f,.15f,.09f),Quaternion.Euler(90,0,0));
            CampaignWorld.Text(transform,"ENTRY REGISTER  /  1890",new Vector3(0,.0015f,.039f),.00036f,new Color(.23f,.15f,.09f),Quaternion.Euler(90,0,0));
            CampaignWorld.Text(transform,"SAN DIEGO  /  SEPTEMBER 23",new Vector3(0,.0015f,.010f),.00030f,new Color(.30f,.20f,.12f),Quaternion.Euler(90,0,0));
            CampaignWorld.Text(transform,"RIDER SIGNATURE",new Vector3(0,.0015f,-.037f),.00027f,new Color(.35f,.21f,.12f),Quaternion.Euler(90,0,0));
            CampaignWorld.Text(transform,"SIGN HERE",new Vector3(0,.0015f,-.080f),.00035f,new Color(.35f,.21f,.12f),Quaternion.Euler(90,0,0));
            var scratchRoot=new GameObject("Localized graphite sound");scratchRoot.transform.SetParent(transform,false);scratch=scratchRoot.AddComponent<AudioSource>();scratch.spatialBlend=1;scratch.loop=true;scratch.volume=.10f;scratch.minDistance=.15f;scratch.maxDistance=2;
            noise=AudioClip.Create("Original pencil scratch",2205,1,22050,false);var wave=new float[2205];uint seed=7631;float old=0;
            for(int i=0;i<wave.Length;i++){seed=1664525u*seed+1013904223u;float v=((seed>>8)/16777215f)*2-1;wave[i]=(v-old)*.12f;old=v;}noise.SetData(wave,0);scratch.clip=noise;
        }
        // Clerk presentation is a short tabletop slide; the object becomes freely grabbable at the end.
        public void SetClerk(CampaignTownMotion actor){clerk=actor;}
        public void Present(){if(presented||!Pencil)return;presented=true;presenting=true;presentAge=0;grip.InteractionLocked=true;
            if(!Pencil.isKinematic)Pencil.linearVelocity=Pencil.angularVelocity=Vector3.zero;Pencil.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;Pencil.isKinematic=true;
            presentStart=Pencil.position;Pencil.rotation=restRotation;}
        // A deliberate gentle release near the rest parks the pencil without rolling or duplicating it.
        public bool TryParkPencil(Rigidbody body){
            if(!body||body!=Pencil||!presented||presenting||!pencilTray)return false;
            Vector3 local=pencilTray.InverseTransformPoint(body.position);
            if(Mathf.Abs(local.x)>.095f||Mathf.Abs(local.z)>.042f||local.y<.008f||local.y>.085f)return false;
            if(!body.isKinematic)body.linearVelocity=body.angularVelocity=Vector3.zero;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;body.isKinematic=true;body.interpolation=RigidbodyInterpolation.None;body.position=rest;body.rotation=restRotation;return true;
        }
        EuphoriaGrab Holder(){if(hands!=null)foreach(var h in hands)if(h&&h.Holding&&h.HeldBody&&(h.HeldBody==Pencil||sparePencils.Contains(h.HeldBody)))return h;return null;}
        public static bool TryPaperUV(Vector3 paperPoint,out Vector2 uv){
            uv=new Vector2(paperPoint.x/Width+.5f,paperPoint.z/Height+.5f);
            return uv.x>=.035f&&uv.x<=.965f&&uv.y>=.055f&&uv.y<=.945f;
        }
        void FixedUpdate(){
            if(!Pencil||!Tip)return;if(sealedDocument){StopStroke();return;}
            if(presenting){if(!Application.isFocused)return;presentAge+=Time.fixedUnscaledDeltaTime;float u=Mathf.SmoothStep(0,1,Mathf.Clamp01(presentAge/1.25f));
                transform.position=Vector3.Lerp(paperStart,paperRest,u);if(pencilTray)pencilTray.position=Vector3.Lerp(trayRest+Vector3.forward*.24f,trayRest,u);Pencil.MovePosition(Vector3.Lerp(presentStart,rest,u));
                if(clerk)clerk.GuidePresentation(new Vector3(.18f,1.12f,Mathf.Max(5.25f,transform.position.z+.30f)),0,Mathf.SmoothStep(0,1,Mathf.Min(presentAge/.20f,(1.45f-presentAge)/.25f)));
                if(u>=1){presenting=false;Pencil.position=rest;Pencil.rotation=restRotation;if(cradleCollider)cradleCollider.enabled=true;grip.InteractionLocked=false;foreach(var spare in sparePencils)if(spare){var g=spare.GetComponent<CampaignPencilGrip>();if(g)g.InteractionLocked=false;}Physics.SyncTransforms();}return;}
            var holder=presented?Holder():null;
            for(int i=0;i<sparePencils.Count;i++){var sb=sparePencils[i];if(!sb||holder&&holder.HeldBody==sb)continue;bool held=false;if(hands!=null)foreach(var h in hands)if(h&&h.Holding&&h.HeldBody==sb)held=true;if(held)continue;if(float.IsNaN(sb.position.sqrMagnitude)||float.IsInfinity(sb.position.sqrMagnitude)||sb.position.y<.06f||Vector3.Distance(sb.position,spareRest[i])>2.5f){if(!sb.isKinematic){sb.linearVelocity=Vector3.zero;sb.angularVelocity=Vector3.zero;}sb.position=spareRest[i];sb.rotation=spareRot[i];}}
            if(holder!=previousHolder){StopStroke();haveTip=false;previousHolder=holder;}
            if(!holder){StopStroke();haveTip=false;if(!presented)return;if(float.IsNaN(Pencil.position.sqrMagnitude)||float.IsInfinity(Pencil.position.sqrMagnitude)||Pencil.position.y<.06f||Vector3.Distance(Pencil.position,rest)>2.2f){if(!Pencil.isKinematic)Pencil.linearVelocity=Pencil.angularVelocity=Vector3.zero;Pencil.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;Pencil.isKinematic=true;Pencil.position=rest;Pencil.rotation=restRotation;}return;}
            var activeGrip=holder.HeldBody.GetComponent<CampaignPencilGrip>();
            Transform activePencil=holder.HeldBody.transform;
            Vector3 p=transform.InverseTransformPoint(activePencil.TransformPoint(Vector3.forward*.080f));
            if(!haveTip){previousTip=p;haveTip=true;return;}
            Vector3 old=previousTip;previousTip=p;
            if((p-old).sqrMagnitude>.0100f){StopStroke();return;}
            // Only genuine contact with the upper surface, or a short sweep crossing it.
            if(!activeGrip||!activeGrip.TipContact||p.y<-.003f||p.y>.006f||Vector3.Dot(activePencil.forward,transform.up)>-.10f){StopStroke();return;}
            Vector3 contact=p;
            if(old.y>.002f&&p.y<=.002f&&old.y-p.y>.00001f)contact=Vector3.Lerp(old,p,(old.y-.002f)/(old.y-p.y));
            if(!TryPaperUV(contact,out Vector2 uv)){StopStroke();return;}
            if(!drawing){drawing=true;StrokeCount++;previousUV=uv;Dot(uv,1);return;}
            float distance=Vector2.Scale(uv-previousUV,new Vector2(Width,Height)).magnitude;
            if(distance>.075f){StopStroke();return;}
            if(distance<.00012f)return;
            int steps=Mathf.Clamp(Mathf.CeilToInt(distance*1600),1,180);
            int radius=1;
            for(int i=1;i<=steps;i++)Dot(Vector2.Lerp(previousUV,uv,i/(float)steps),radius);
            DrawnLength+=distance;
            if(uv.y<=.40f&&previousUV.y<=.40f){signatureLength+=distance;signatureMin=Mathf.Min(signatureMin,Mathf.Min(uv.x,previousUV.x));signatureMax=Mathf.Max(signatureMax,Mathf.Max(uv.x,previousUV.x));}
            previousUV=uv;LastMark=Time.unscaledTime;
            if(scratch){scratch.transform.position=activePencil.TransformPoint(Vector3.forward*.080f);if(!scratch.isPlaying)scratch.Play();}
            if(scratch)scratch.pitch=Mathf.Lerp(.75f,1.2f,Mathf.Clamp01(distance*100));
            if(Time.unscaledTime>=nextHaptic&&EuphoriaQuestPlayer.HapticsOn){nextHaptic=Time.unscaledTime+.12f;var d=InputDevices.GetDeviceAtXRNode(holder.node);if(d.TryGetHapticCapabilities(out var cap)&&cap.supportsImpulse)d.SendHapticImpulse(0,.07f,.025f);}
        }
        void Dot(Vector2 uv,int radius){
            int cx=Mathf.RoundToInt(uv.x*(W-1)),cy=Mathf.RoundToInt(uv.y*(H-1));
            for(int y=-radius;y<=radius;y++)for(int x=-radius;x<=radius;x++){
                if(x*x+y*y>radius*radius+1)continue;int px=cx+x,py=cy+y;if(px>=0&&px<W&&py>=0&&py<H)sheet.SetPixel(px,py,new Color(.20f,.17f,.13f,1));
            }dirty=true;
        }
        void StopStroke(){drawing=false;if(scratch&&scratch.isPlaying)scratch.Stop();}
        void LateUpdate(){if(dirty&&Time.unscaledTime>=nextUpload){sheet.Apply(false);dirty=false;nextUpload=Time.unscaledTime+.05f;}if(scratch&&scratch.isPlaying&&Time.unscaledTime-LastMark>.12f)scratch.Stop();}
        public void Stamp(){if(sealedDocument||!sheet)return;sealedDocument=true;StopStroke();for(int y=0;y<28;y++)for(int x=0;x<50;x++){float d=Mathf.Sqrt(Mathf.Pow((x-25)/25f,2)+Mathf.Pow((y-14)/14f,2));if(d>.75f&&d<.98f)sheet.SetPixel(W-73+x,H-50+y,new Color(.5f,.10f,.06f));}sheet.Apply(false);}
        void OnDisable(){StopStroke();haveTip=false;}
        void OnDestroy(){if(sheet)Destroy(sheet);if(mesh)Destroy(mesh);if(paperMaterial)Destroy(paperMaterial);if(paperEdgeMaterial)Destroy(paperEdgeMaterial);if(noise)Destroy(noise);}
    }
    // Registration-only modeled profiles. Visual meshes never double as dynamic collision meshes.
    // All generated mesh/material/audio resources are owned by their prop and released with the scene.
    public sealed class RegistrationCraft : MonoBehaviour {
        readonly System.Collections.Generic.List<Mesh> meshes=new();
        readonly System.Collections.Generic.List<Material> materials=new();
        AudioSource contact;AudioClip click;float lastContact;
        public static RegistrationCraft At(Transform root){var c=root.GetComponent<RegistrationCraft>();return c?c:root.gameObject.AddComponent<RegistrationCraft>();}
        public Material Tint(Material source,string label,Color tint,float metal=0){
            var m=new Material(source){name=label,color=tint};
            if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",metal);
            if(m.HasProperty("_Reflection"))m.SetFloat("_Reflection",metal*.65f+.06f);
            if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",metal>.5f?.55f:.12f);
            if(m.HasProperty("_ContactAO"))m.SetFloat("_ContactAO",0);
            materials.Add(m);return m;
        }
        void Add(Transform parent,string label,Vector3 pos,Quaternion rot,Material mat,Vector3[] vertices,Vector2[] uv,int[] tris){
            var mesh=new Mesh{name=label};mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=tris;mesh.RecalculateNormals();mesh.RecalculateBounds();meshes.Add(mesh);
            var g=new GameObject("Craft detail / "+label);g.transform.SetParent(parent,false);g.transform.localPosition=pos;g.transform.localRotation=rot;
            g.AddComponent<MeshFilter>().sharedMesh=mesh;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
        }
        // An axial cross section: radius, height. Closed profiles give real wall thickness and bevels.
        public void Turn(Transform parent,string name,Vector3 pos,Quaternion rot,Material m,int sides,params Vector2[] profile){
            int stride=sides+1;var v=new Vector3[profile.Length*stride];var uv=new Vector2[v.Length];var tri=new int[(profile.Length-1)*sides*6];int k=0;
            for(int j=0;j<profile.Length;j++)for(int i=0;i<=sides;i++){
                float a=2*Mathf.PI*i/sides;int n=j*stride+i;v[n]=new Vector3(Mathf.Cos(a)*profile[j].x,profile[j].y,Mathf.Sin(a)*profile[j].x);uv[n]=new Vector2(i/(float)sides,j/(float)(profile.Length-1));
                if(j<profile.Length-1&&i<sides){tri[k++]=n;tri[k++]=n+stride;tri[k++]=n+stride+1;tri[k++]=n;tri[k++]=n+stride+1;tri[k++]=n+1;}
            }
            Add(parent,name,pos,rot,m,v,uv,tri);
        }
        static Vector2 P(float radius,float height)=>new Vector2(radius,height);
        public void Disk(Transform parent,string name,Vector3 at,Quaternion q,Material m,float r,float h,int sides=64){
            float b=Mathf.Min(h*.28f,r*.10f);
            Turn(parent,name,at,q,m,sides,P(0,-h/2),P(r-b,-h/2),P(r,-h/2+b),P(r,h/2-b),P(r-b,h/2),P(0,h/2));
        }
        public void Ring(Transform parent,string name,Vector3 at,Quaternion q,Material m,float r,float tube,int sides=64){
            var profile=new Vector2[9];for(int i=0;i<=8;i++){float a=Mathf.PI*2*i/8;profile[i]=P(r+tube*Mathf.Cos(a),tube*Mathf.Sin(a));}
            Turn(parent,name,at,q,m,sides,profile);
        }
        public void Box(Transform parent,string label,Vector3 pos,Quaternion rot,Material m,Vector3 size,float bevel){
            float x=size.x*.5f,z=size.z*.5f,y=size.y*.5f;float b=Mathf.Clamp(bevel,.00005f,Mathf.Min(x,Mathf.Min(y,z))*.48f);
            // Four rounded corners, five samples per corner, plus a UV seam.
            const int n=20, stride=n+1;float[] heights={-y,-y+b,y-b,y};float[] insets={b,0,0,b};
            var v=new Vector3[4*stride+2];var uv=new Vector2[v.Length];var t=new int[3*n*6+2*n*3];int k=0;
            for(int j=0;j<4;j++)for(int i=0;i<=n;i++){int a=i%n,corner=a/5;float angle=(corner*90+(a%5)*22.5f)*Mathf.Deg2Rad;float xx=x-insets[j],zz=z-insets[j];float rr=Mathf.Min(b,Mathf.Min(xx,zz)*.8f);
                int id=j*stride+i;float sx=corner==0||corner==3?1:-1,sz=corner<2?1:-1;
                v[id]=new Vector3(sx*(xx-rr)+Mathf.Cos(angle)*rr,heights[j],sz*(zz-rr)+Mathf.Sin(angle)*rr);uv[id]=new Vector2(i/(float)n,j/3f);
                if(j<3&&i<n){t[k++]=id;t[k++]=id+stride;t[k++]=id+stride+1;t[k++]=id;t[k++]=id+stride+1;t[k++]=id+1;}}
            int lo=4*stride,hi=lo+1;v[lo]=Vector3.down*y;v[hi]=Vector3.up*y;uv[lo]=uv[hi]=new Vector2(.5f,.5f);
            for(int i=0;i<n;i++){t[k++]=lo;t[k++]=i;t[k++]=i+1;t[k++]=hi;t[k++]=3*stride+i+1;t[k++]=3*stride+i;}
            Add(parent,label,pos,rot,m,v,uv,t);
        }
        // A single raised relief mesh per face, rather than a TextMesh or dozens of tiny draw calls.
        public void Relief(Transform parent,string name,Material m,float y,System.Collections.Generic.List<Vector4> lines,float width,float depth){
            var v=new System.Collections.Generic.List<Vector3>();var uv=new System.Collections.Generic.List<Vector2>();var t=new System.Collections.Generic.List<int>();
            foreach(var line in lines){Vector2 a=new Vector2(line.x,line.y),b=new Vector2(line.z,line.w),d=b-a;if(d.sqrMagnitude<1e-10f)continue;Vector2 n=new Vector2(-d.y,d.x).normalized*width*.5f;int o=v.Count;
                Vector2[] p={a+n,a-n,b-n,b+n};for(int j=0;j<2;j++)for(int i=0;i<4;i++){v.Add(new Vector3(p[i].x,y+j*depth,p[i].y));uv.Add(new Vector2(i%2,j));}
                int[] idx={4,6,5,4,7,6,0,1,2,0,2,3,0,5,1,0,4,5,1,6,2,1,5,6,2,7,3,2,6,7,3,4,0,3,7,4};foreach(int i in idx)t.Add(o+i);
            }
            if(v.Count>0)Add(parent,name,Vector3.zero,Quaternion.identity,m,v.ToArray(),uv.ToArray(),t.ToArray());
        }
        static void Segment(System.Collections.Generic.List<Vector4> l,float ax,float az,float bx,float bz)=>l.Add(new Vector4(ax,az,bx,bz));
        static readonly string[] Digits={"abcdef","bc","abged","abgcd","fgbc","afgcd","afgecd","abc","abcdefg","abfgcd"};
        static void Number(System.Collections.Generic.List<Vector4> l,string number,float x,float z,float w,float h){
            Vector4[] segments={new Vector4(0,1,1,1),new Vector4(1,1,1,.5f),new Vector4(1,.5f,1,0),new Vector4(1,0,0,0),new Vector4(0,0,0,.5f),new Vector4(0,.5f,0,1),new Vector4(0,.5f,1,.5f)};
            foreach(char c in number){string set=c>='0'&&c<='9'?Digits[c-'0']:c=='B'?"fegcd":c=='-'?"g":"";
                foreach(char a in set){var s=segments[a-'a'];Segment(l,x+s.x*w,z+s.y*h,x+s.z*w,z+s.w*h);}x+=w*1.43f;}
        }
        public void PencilModel(Transform p,Material wood,Material graphite){
            var lacquer=Tint(wood,"Honey cedar lacquer",new Color(.72f,.37f,.12f));var cedar=Tint(wood,"Exposed pale cedar",new Color(.93f,.73f,.44f));var stamp=Tint(graphite,"Pencil gilt stamp",new Color(.68f,.45f,.20f),.25f);
            var q=Quaternion.Euler(90,0,0); // +Y maps to +Z, exact tip at +.080m.
            Turn(p,"Six-sided cedar shaft",Vector3.zero,q,lacquer,6,P(0,-.079f),P(.0045f,-.079f),P(.0051f,-.077f),P(.0051f,.049f),P(.0048f,.052f),P(0,.052f));
            Turn(p,"Sharpened cedar",Vector3.zero,q,cedar,12,P(.0048f,.050f),P(.0042f,.058f),P(.0024f,.068f),P(.00145f,.073f),P(0,.073f));
            Turn(p,"Exposed graphite",Vector3.zero,q,graphite,16,P(.00165f,.069f),P(.00140f,.073f),P(.00025f,.080f),P(0,.080f));
            Ring(p,"Rear dark ink band",Vector3.back*.073f,q,graphite,.0047f,.00035f,12);
            var label=CampaignWorld.Text(p,"CEDAR  •  No. 2",new Vector3(0,.0045f,-.018f),.000105f,stamp.color,Quaternion.Euler(90,0,90));label.fontStyle=FontStyle.Bold;
        }
        public void MedalModel(Transform p,Material gold,Material dark,Material cloth){
            var rim=Tint(gold,"Burnished gold rim",new Color(.90f,.62f,.23f),.86f);
            var field=Tint(gold,"Antique gold field",new Color(.62f,.38f,.12f),.70f);
            var bright=Tint(gold,"Polished raised gold",new Color(1f,.79f,.39f),.90f);
            Vector3 center=Vector3.forward*.018f;
            Disk(p,"Beveled die-struck medal",center,Quaternion.identity,rim,.039f,.012f,96);
            foreach(int side in new[]{-1,1}){
                float sign=side;var q=side>0?Quaternion.identity:Quaternion.Euler(180,0,0);
                var face=new GameObject(side>0?"Obverse die":"Reverse die").transform;face.SetParent(p,false);face.localPosition=center;face.localRotation=q;
                Disk(face,"Recessed patinated field",Vector3.up*.0061f,Quaternion.identity,field,.032f,.0014f);
                Ring(face,"Ink border",Vector3.up*.0069f,Quaternion.identity,dark,.0345f,.0011f,96);
                Ring(face,"Polished outer bead",Vector3.up*.0068f,Quaternion.identity,bright,.0366f,.00065f,96);
                Ring(face,"Inner engraved ring",Vector3.up*.0070f,Quaternion.identity,rim,.026f,.00055f);
                var strokes=new System.Collections.Generic.List<Vector4>();
                for(int i=0;i<24;i++){float a=i*Mathf.PI/12;float x=Mathf.Cos(a),z=Mathf.Sin(a);Segment(strokes,x*.029f,z*.029f,x*.0316f,z*.0316f);}
                if(side>0){
                    // Original winged steel-ball motif; mirrored feathers surround a central orb.
                    for(int i=0;i<28;i++){float a=i*Mathf.PI*2/28,b=(i+1)*Mathf.PI*2/28;Segment(strokes,.008f*Mathf.Cos(a),.007f+.008f*Mathf.Sin(a),.008f*Mathf.Cos(b),.007f+.008f*Mathf.Sin(b));}
                    foreach(int s in new[]{-1,1})for(int i=0;i<4;i++){float z=.010f-i*.0032f;Segment(strokes,s*.008f,z,s*(.022f-i*.002f),z+.006f);Segment(strokes,s*(.022f-i*.002f),z+.006f,s*.012f,z-.003f);}
                    Number(strokes,"B-637",-.019f,-.019f,.0053f,.008f);
                }else{
                    // Compass rose on reverse, registration year below.
                    for(int i=0;i<8;i++){float a=i*Mathf.PI/4,b=a+.22f;float r=i%2==0?.020f:.013f;Segment(strokes,Mathf.Cos(a)*r,.006f+Mathf.Sin(a)*r,Mathf.Cos(b)*.005f,.006f+Mathf.Sin(b)*.005f);Segment(strokes,Mathf.Cos(a)*r,.006f+Mathf.Sin(a)*r,Mathf.Cos(a-.22f)*.005f,.006f+Mathf.Sin(a-.22f)*.005f);}
                    Number(strokes,"1890",-.015f,-.023f,.0054f,.008f);
                }
                Relief(face,"Dark engraved relief keyline",dark,.0072f,strokes,.00135f,.00055f);
                Relief(face,"Raised polished die lettering and emblem",bright,.00775f,strokes,.00076f,.00072f);
            }
            // One mesh, 96 actual raised edge reeds (no extra GameObjects or texture decals).
            const int count=384;var edgeV=new Vector3[(count+1)*2];var edgeUV=new Vector2[edgeV.Length];var edgeT=new int[count*6];int k=0;
            for(int i=0;i<=count;i++){float a=i*Mathf.PI*2/count;float r=i%4==0||i%4==3?.03915f:.03965f;for(int j=0;j<2;j++){int id=i*2+j;edgeV[id]=new Vector3(Mathf.Cos(a)*r,j==0?-.0025f:.0025f,Mathf.Sin(a)*r);edgeUV[id]=new Vector2(i/(float)count,j);}if(i<count){int o=i*2;edgeT[k++]=o;edgeT[k++]=o+1;edgeT[k++]=o+3;edgeT[k++]=o;edgeT[k++]=o+3;edgeT[k++]=o+2;}}
            Add(p,"Ninety-six dimensional edge reeds",center,Quaternion.identity,field,edgeV,edgeUV,edgeT);
            Ring(p,"Ribbon eye",new Vector3(0,0,-.024f),Quaternion.identity,rim,.009f,.0021f,32);
            Box(p,"Folded indigo grosgrain ribbon",new Vector3(0,0,-.046f),Quaternion.identity,cloth,new Vector3(.039f,.005f,.038f),.002f);
            foreach(int s in new[]{-1,1})Box(p,"Woven gold ribbon stripe",new Vector3(s*.013f,.003f,-.046f),Quaternion.identity,bright,new Vector3(.0025f,.001f,.035f),.0003f);
            SetupSound(true);
        }
        public void CupModel(Transform p,Material wood,Material metal,Material dark){
            var bronze=Tint(metal,"Aged engraved bronze",new Color(.64f,.40f,.19f),.67f);
            var gilt=Tint(metal,"Polished cup binding",new Color(.88f,.65f,.30f),.81f);
            Turn(p,"Hollow spun brass cup",Vector3.zero,Quaternion.identity,bronze,64,P(0,0),P(.043f,0),P(.048f,.004f),P(.047f,.011f),P(.043f,.017f),P(.044f,.087f),P(.047f,.093f),P(.047f,.099f),P(.040f,.100f),P(.038f,.094f),P(.038f,.012f),P(0,.012f));
            Ring(p,"Rolled lip",Vector3.up*.096f,Quaternion.identity,gilt,.044f,.0028f);
            Ring(p,"Dark upper engraving",Vector3.up*.082f,Quaternion.identity,dark,.044f,.0008f);
            Ring(p,"Lower rolled foot",Vector3.up*.009f,Quaternion.identity,gilt,.046f,.0017f);
            Ring(p,"Lower engraved band",Vector3.up*.025f,Quaternion.identity,dark,.044f,.0009f);
            for(int i=0;i<12;i++){float a=i*30f;Vector3 radial=Quaternion.Euler(0,a,0)*Vector3.forward;Box(p,"Embossed fluted brass rib",radial*.0436f+Vector3.up*.053f,Quaternion.Euler(0,a,0),gilt,new Vector3(.003f,.046f,.0018f),.0007f);}
            var baseCol=p.gameObject.AddComponent<BoxCollider>();baseCol.center=Vector3.up*.006f;baseCol.size=new Vector3(.073f,.012f,.073f);
            for(int i=0;i<12;i++){float a=i*30;var g=new GameObject("Cup wall collision");g.transform.SetParent(p,false);g.transform.localRotation=Quaternion.Euler(0,a,0);g.transform.localPosition=g.transform.localRotation*new Vector3(0,.054f,.043f);var c=g.AddComponent<BoxCollider>();c.size=new Vector3(.0225f,.086f,.008f);}
        }
        public void SetupSound(bool metal){
            if(contact)return;contact=gameObject.AddComponent<AudioSource>();contact.playOnAwake=false;contact.spatialBlend=1;contact.minDistance=.12f;contact.maxDistance=2.8f;
            const int rate=22050;int n=metal?3000:1800;var samples=new float[n];uint seed=1837;
            for(int i=0;i<n;i++){float t=i/(float)rate;seed=1664525u*seed+1013904223u;float noise=((seed>>8)/16777215f)*2-1;float f=metal?1850:340;samples[i]=(Mathf.Sin(t*f*6.28318f)*.26f+Mathf.Sin(t*f*1.63f*6.28318f)*.12f+noise*.13f)*Mathf.Exp(-t*(metal?42:70));}
            click=AudioClip.Create(metal?"Handcrafted brass contact":"Cedar contact",n,1,rate,false);click.SetData(samples,0);
        }
        public void Tap(float volume=.20f){if(!contact||!click||Time.unscaledTime-lastContact<.10f)return;lastContact=Time.unscaledTime;contact.PlayOneShot(click,Mathf.Clamp01(volume));}
        void OnCollisionEnter(Collision c){if(c.relativeVelocity.magnitude>.12f)Tap(Mathf.Clamp(c.relativeVelocity.magnitude*.14f,.04f,.42f));}
        void OnDestroy(){foreach(var m in meshes)if(m)Destroy(m);foreach(var m in materials)if(m)Destroy(m);if(click)Destroy(click);}
    }

}
