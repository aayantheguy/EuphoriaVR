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
        bool haveTip, drawing, dirty; EuphoriaGrab previousHolder; Rigidbody previousWritingBody; float nextUpload,nextHaptic;
        AudioSource scratch; AudioClip noise;
        readonly System.Collections.Generic.List<Rigidbody> sparePencils=new();
        readonly System.Collections.Generic.List<Vector3> spareRest=new();
        readonly System.Collections.Generic.List<Quaternion> spareRot=new();
        public bool AnyPencilHeld=>Holder()!=null;
        bool IsHeld(Rigidbody b){if(!b||hands==null)return false;foreach(var h in hands)if(h&&h.Holding&&h.HeldBody==b)return true;return false;}
        static bool Lost(Rigidbody b,Vector3 at,float range){if(!b)return false;Vector3 pos=b.position;return float.IsNaN(pos.sqrMagnitude)||float.IsInfinity(pos.sqrMagnitude)||pos.y<.06f||Vector3.Distance(pos,at)>range;}
        void RecoverPencil(Rigidbody b,Vector3 at,Quaternion rot,bool park){
            if(!b||IsHeld(b))return;var precision=b.GetComponent<CampaignPencilGrip>();if(!precision||precision.InteractionLocked)return;
            if(!b.isKinematic)b.linearVelocity=b.angularVelocity=Vector3.zero;
            b.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;b.isKinematic=true;b.interpolation=RigidbodyInterpolation.None;b.position=at;b.rotation=rot;Physics.SyncTransforms();
            if(!park){b.isKinematic=false;b.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;b.interpolation=RigidbodyInterpolation.Interpolate;}
        }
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
            trayRest=new Vector3(rest.x,paperRest.y+.003f,rest.z);pencilTray.position=trayRest+Vector3.forward*.24f;
            var trayCraft=RegistrationCraft.At(pencilTray);trayCraft.Box(pencilTray,"Rounded carved walnut cradle",Vector3.zero,Quaternion.identity,wood,new Vector3(.19f,.014f,.057f),.003f);
            foreach(int side in new[]{-1,1})trayCraft.Box(pencilTray,"Rounded cradle rail",new Vector3(0,.010f,side*.025f),Quaternion.identity,wood,new Vector3(.19f,.010f,.008f),.002f);
            var cup=new GameObject("Engraved hollow pencil cup").transform;cup.SetParent(transform.parent,true);cup.position=new Vector3(.53f,paperRest.y-.004f,4.99f);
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
        EuphoriaGrab Holder(){EuphoriaGrab fallback=null;if(hands!=null)foreach(var h in hands)if(h&&h.Holding&&h.HeldBody&&(h.HeldBody==Pencil||sparePencils.Contains(h.HeldBody))){var precision=h.HeldBody.GetComponent<CampaignPencilGrip>();if(precision&&precision.TipContact)return h;if(!fallback)fallback=h;}return fallback;}
        public static bool TryPaperUV(Vector3 paperPoint,out Vector2 uv){
            uv=new Vector2(paperPoint.x/Width+.5f,paperPoint.z/Height+.5f);
            return uv.x>=.035f&&uv.x<=.965f&&uv.y>=.055f&&uv.y<=.945f;
        }
        void FixedUpdate(){
            if(!Pencil||!Tip)return;if(sealedDocument){StopStroke();return;}if(!Application.isFocused){StopStroke();haveTip=false;return;}
            if(presenting){if(!Application.isFocused)return;presentAge+=Time.fixedUnscaledDeltaTime;float u=Mathf.SmoothStep(0,1,Mathf.Clamp01(presentAge/1.25f));
                transform.position=Vector3.Lerp(paperStart,paperRest,u);if(pencilTray)pencilTray.position=Vector3.Lerp(trayRest+Vector3.forward*.24f,trayRest,u);Pencil.MovePosition(Vector3.Lerp(presentStart,rest,u));
                if(clerk)clerk.GuidePresentation(new Vector3(.18f,1.12f,Mathf.Max(5.25f,transform.position.z+.30f)),0,Mathf.SmoothStep(0,1,Mathf.Min(presentAge/.20f,(1.45f-presentAge)/.25f)));
                if(u>=1){presenting=false;Pencil.position=rest;Pencil.rotation=restRotation;if(cradleCollider)cradleCollider.enabled=true;grip.InteractionLocked=false;foreach(var spare in sparePencils)if(spare){var g=spare.GetComponent<CampaignPencilGrip>();if(g)g.InteractionLocked=false;}Physics.SyncTransforms();}return;}
            var holder=presented?Holder():null;
            if(presented){for(int i=0;i<sparePencils.Count;i++){var sb=sparePencils[i];if(sb&&!IsHeld(sb)&&Lost(sb,spareRest[i],2.5f))RecoverPencil(sb,spareRest[i],spareRot[i],false);}
                if(!IsHeld(Pencil)&&Lost(Pencil,rest,2.2f))RecoverPencil(Pencil,rest,restRotation,true);}
            Rigidbody currentWritingBody=holder?holder.HeldBody:null;
            if(holder!=previousHolder||currentWritingBody!=previousWritingBody){StopStroke();haveTip=false;previousHolder=holder;previousWritingBody=currentWritingBody;}
            if(!holder||!currentWritingBody){StopStroke();haveTip=false;return;}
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
}
