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
        enum DeskPhase { Waiting, Presenting, Writing, Reviewing, Approved }
        DeskPhase phase;float phaseAge;Vector3 paperRest,paperStart,paperReview,presentStart;CampaignTownMotion clerk;Transform stamp;Rigidbody stampBody;Vector3 stampRest;Quaternion stampRotation;bool stampMoved,stampContact;Collider[] stampColliders;PhysicsMaterial penFriction;AudioSource deskAudio;AudioClip rustle,tap;
        public bool ReadyToWrite=>phase==DeskPhase.Writing;
        public bool Approved=>phase==DeskPhase.Approved;
        public bool Suspended {get;set;}
        public void BindClerk(CampaignTownMotion actor,Transform seal){clerk=actor;stamp=seal;if(stamp){stampBody=stamp.GetComponent<Rigidbody>();stampRest=stamp.position;stampRotation=stamp.rotation;stampColliders=stamp.GetComponentsInChildren<Collider>();}}
        Texture2D sheet; Material paperMaterial; Mesh mesh;
        EuphoriaGrab[] hands; Vector3 previousTip; Vector2 previousUV;
        bool haveTip, drawing, dirty; EuphoriaGrab previousHolder; float nextUpload,nextHaptic;
        AudioSource scratch; AudioClip noise;
        Vector3 rest; Quaternion restRotation;
        public void Build(EuphoriaGrab[] grabbers, Vector3 pencilRest, Material wood, Material graphite) {
            hands=grabbers;paperRest=transform.position;paperStart=paperRest+Vector3.forward*.27f;paperReview=paperRest+Vector3.forward*.22f;transform.position=paperStart;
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
            var p=new GameObject("Physical graphite pencil");grip=p.AddComponent<CampaignPencilGrip>();grip.Paper=transform;p.transform.SetPositionAndRotation(pencilRest+Vector3.forward*.27f,Quaternion.Euler(0,90,0));p.transform.SetParent(transform.parent,true);
            Pencil=p.AddComponent<Rigidbody>();Pencil.mass=.012f;Pencil.interpolation=RigidbodyInterpolation.Interpolate;Pencil.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;Pencil.maxDepenetrationVelocity=1.5f;Pencil.maxAngularVelocity=20;Pencil.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;Pencil.isKinematic=true;grip.InteractionLocked=true;
            var col=p.AddComponent<CapsuleCollider>();col.direction=2;col.radius=.006f;col.height=.158f;col.center=Vector3.back*.006f;
            CampaignWorld.Visual(p.transform,PrimitiveType.Cylinder,"Cedar barrel",Vector3.back*.009f,new Vector3(.011f,.069f,.011f),wood,Quaternion.Euler(90,0,0));
            CampaignWorld.Visual(p.transform,PrimitiveType.Sphere,"Graphite point",Vector3.forward*.072f,new Vector3(.005f,.005f,.018f),graphite,Quaternion.identity);
            CampaignApprovedArt.Dress(p.transform,"registration_pencil",Vector3.forward*.005f,new Vector3(.009f,.009f,.15f),Quaternion.Euler(-90,0,0));
            var tip=new GameObject("Writing tip");tip.transform.SetParent(p.transform,false);tip.transform.localPosition=Vector3.forward*.080f;Tip=tip.transform;
            var tc=p.AddComponent<SphereCollider>();tc.radius=.002f;tc.center=Tip.localPosition;
            penFriction=new PhysicsMaterial("Cedar / desk friction"){dynamicFriction=.68f,staticFriction=.85f,bounciness=0,frictionCombine=PhysicsMaterialCombine.Maximum,bounceCombine=PhysicsMaterialCombine.Minimum};col.sharedMaterial=penFriction;tc.sharedMaterial=penFriction;Pencil.linearDamping=1.2f;Pencil.angularDamping=4f;
            rest=pencilRest;restRotation=p.transform.rotation;
            CampaignWorld.Text(transform,"STEEL BALL RUN",new Vector3(0,.0015f,.066f),.00057f,new Color(.23f,.15f,.09f),Quaternion.Euler(90,0,0));
            CampaignWorld.Text(transform,"ENTRY REGISTER  /  1890",new Vector3(0,.0015f,.039f),.00036f,new Color(.23f,.15f,.09f),Quaternion.Euler(90,0,0));
            CampaignWorld.Text(transform,"SIGN HERE",new Vector3(0,.0015f,-.080f),.00035f,new Color(.35f,.21f,.12f),Quaternion.Euler(90,0,0));
            scratch=p.AddComponent<AudioSource>();scratch.spatialBlend=1;scratch.loop=true;scratch.volume=.10f;scratch.minDistance=.15f;scratch.maxDistance=2;
            noise=AudioClip.Create("Original pencil scratch",2205,1,22050,false);var wave=new float[2205];uint seed=7631;float old=0;
            for(int i=0;i<wave.Length;i++){seed=1664525u*seed+1013904223u;float v=((seed>>8)/16777215f)*2-1;wave[i]=(v-old)*.12f;old=v;}noise.SetData(wave,0);scratch.clip=noise;
            deskAudio=gameObject.AddComponent<AudioSource>();deskAudio.spatialBlend=1;deskAudio.minDistance=.25f;deskAudio.maxDistance=3f;deskAudio.playOnAwake=false;rustle=DeskClip("Paper rustle",.52f,false);tap=DeskClip("Wooden seal tap",.17f,true);
        }
        // Guided planar contact: paper is constrained to the writing surface; the pencil becomes dynamic after release.
        static float Ease(float t){t=Mathf.Clamp01(t);return t*t*t*(t*(6*t-15)+10);}
        static float Slide(float t){t=Mathf.Clamp01(t);return t<.28f?t*t/.28f:1-(1-t)*(1-t)/.72f;}
        AudioClip DeskClip(string label,float seconds,bool impact){int count=Mathf.CeilToInt(seconds*22050);var clip=AudioClip.Create(label,count,1,22050,false);var data=new float[count];uint seed=1777;float old=0;for(int i=0;i<count;i++){float t=i/22050f;seed=seed*1664525u+1013904223u;float n=((seed>>8)/16777215f)*2-1;float envelope=impact?Mathf.Exp(-t*32f):Mathf.Sin(Mathf.PI*i/(count-1));data[i]=envelope*(impact?(.45f*Mathf.Sin(t*2*Mathf.PI*155f)+n*.12f):(n-old)*.15f);old=n;}clip.SetData(data,0);return clip;}
        void DeskSound(AudioClip clip,float volume){if(deskAudio&&clip)deskAudio.PlayOneShot(clip,volume);}
        void Pose(Vector3 focus,Vector3 left,float lw,Vector3 right,float rw,float lean,float nod=0){if(clerk)clerk.SetDeskPose(focus,left,lw,right,rw,lean,nod);}
        Vector3 PaperHand=>transform.position+new Vector3(.06f,.035f,.085f);
        Vector3 PenHand=>Pencil.position+Vector3.up*.025f;
        public void Present(){if(phase!=DeskPhase.Waiting||!Pencil||Holder())return;phase=DeskPhase.Presenting;phaseAge=0;grip.InteractionLocked=true;
            if(!Pencil.isKinematic){Pencil.linearVelocity=Vector3.zero;Pencil.angularVelocity=Vector3.zero;}Pencil.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;Pencil.isKinematic=true;presentStart=Pencil.position;}
        public void BeginReview(){if(phase!=DeskPhase.Writing||!Signed||Holder())return;phase=DeskPhase.Reviewing;phaseAge=0;StopStroke();grip.InteractionLocked=true;}
        void DeskTick(float dt){
            float before=phaseAge;phaseAge+=dt;float t=phaseAge;
            if(phase==DeskPhase.Presenting){
                float paperMove=Slide((t-.32f)/.78f);transform.position=Vector3.Lerp(paperStart,paperRest,paperMove);
                if(before<.32f&&t>=.32f)DeskSound(rustle,.35f);
                float penMove=Slide((t-1.20f)/.66f);if(Pencil.isKinematic)Pencil.MovePosition(Vector3.Lerp(presentStart,rest,penMove));
                float paperWeight=Ease(t/.32f)*(1-Ease((t-1.10f)/.30f)),penWeight=Ease((t-.91f)/.29f)*(1-Ease((t-1.86f)/.28f));
                Pose(Vector3.Lerp(transform.position,Pencil.position,penWeight),PenHand,penWeight,PaperHand,paperWeight,Mathf.Max(paperWeight,penWeight)*.9f);
                if(t>=1.90f&&Pencil.isKinematic){Pencil.isKinematic=false;Pencil.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;Pencil.linearVelocity=Vector3.back*.035f;}
                if(t>=2.14f){Physics.SyncTransforms();phase=DeskPhase.Writing;phaseAge=0;grip.InteractionLocked=false;if(clerk)clerk.ClearDeskPose();}
                return;
            }
            if(phase!=DeskPhase.Reviewing)return;
            float pull=Slide((t-.25f)/.65f);transform.position=Vector3.Lerp(paperRest,paperReview,pull);
            if(before<.25f&&t>=.25f)DeskSound(rustle,.32f);
            float contact=Ease(t/.25f)*(1-Ease((t-.90f)/.30f));
            Vector3 readFocus=transform.position+new Vector3(Mathf.Lerp(-.08f,.06f,Ease((t-.95f)/.95f)),0,-.045f);
            float lift=Ease((t-1.80f)/.28f),strike=Ease((t-2.22f)/.18f),returning=Ease((t-2.62f)/.43f);
            Vector3 sealPoint=transform.TransformPoint(new Vector3(.1125f,.001f,.077f));
            if(stamp&&t>=1.80f&&!stampMoved){stampMoved=true;stampRest=stamp.position;stampRotation=stamp.rotation;if(stampBody){if(!stampBody.isKinematic){stampBody.linearVelocity=Vector3.zero;stampBody.angularVelocity=Vector3.zero;}stampBody.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;stampBody.isKinematic=true;}if(stampColliders!=null)foreach(var c in stampColliders)if(c)c.enabled=false;}
            float stampWeight=stamp?Ease((t-1.49f)/.31f)*(1-Ease((t-3.05f)/.25f)):0;
            if(stamp&&stampMoved){Vector3 raised=sealPoint+Vector3.up*.12f;Vector3 path=Vector3.Lerp(stampRest,raised,lift);path=Vector3.Lerp(path,sealPoint,strike);path=Vector3.Lerp(path,sealPoint+Vector3.up*.11f,Ease((t-2.40f)/.22f));path=Vector3.Lerp(path,stampRest,returning);if(stampBody)stampBody.MovePosition(path);else stamp.position=path;}
            if(t>=2.40f&&!stampContact){stampContact=true;Stamp();DeskSound(tap,stamp ? .5f : .20f);}
            float nod=Mathf.Sin(Mathf.PI*Ease((t-2.70f)/.50f))*10f;
            Pose(Vector3.Lerp(readFocus,clerk?clerk.transform.position+clerk.transform.forward*1.1f+Vector3.up*1.55f:readFocus,Ease((t-2.7f)/.5f)),stamp?stamp.position+Vector3.up*.10f:PaperHand,stampWeight,PaperHand,contact,.82f*(1-Ease((t-2.65f)/.6f)),nod);
            if(t>=3.30f){Physics.SyncTransforms();if(stamp&&stampMoved){if(stampBody){stampBody.position=stampRest;stampBody.rotation=stampRotation;}else stamp.SetPositionAndRotation(stampRest,stampRotation);if(stampColliders!=null)foreach(var c in stampColliders)if(c)c.enabled=true;}phase=DeskPhase.Approved;if(clerk)clerk.ClearDeskPose();}
        }
        EuphoriaGrab Holder(){if(hands!=null)foreach(var h in hands)if(h&&h.HeldBody==Pencil)return h;return null;}
        public static bool TryPaperUV(Vector3 paperPoint,out Vector2 uv){
            uv=new Vector2(paperPoint.x/Width+.5f,paperPoint.z/Height+.5f);
            return uv.x>=.035f&&uv.x<=.965f&&uv.y>=.055f&&uv.y<=.945f;
        }
        void FixedUpdate(){
            if(!Pencil||!Tip)return;if(Suspended||!Application.isFocused){StopStroke();haveTip=false;return;}
            if(phase==DeskPhase.Presenting||phase==DeskPhase.Reviewing){DeskTick(Time.fixedUnscaledDeltaTime);return;}
            if(phase!=DeskPhase.Writing||sealedDocument){StopStroke();return;}
            var holder=Holder();
            if(holder!=previousHolder){StopStroke();haveTip=false;previousHolder=holder;}
            if(!holder){StopStroke();haveTip=false;if(!ReadyToWrite)return;if(Pencil.position.y<.06f||Vector3.Distance(Pencil.position,rest)>2.2f){if(Pencil.isKinematic)return;Pencil.linearVelocity=Vector3.zero;Pencil.angularVelocity=Vector3.zero;Pencil.position=rest;Pencil.rotation=restRotation;Pencil.WakeUp();}return;}
            Vector3 p=transform.InverseTransformPoint(Tip.position);
            if(!haveTip){previousTip=p;haveTip=true;return;}
            Vector3 old=previousTip;previousTip=p;
            if((p-old).sqrMagnitude>.0100f){StopStroke();return;}
            // Only genuine contact with the upper surface, or a short sweep crossing it.
            if(!grip||!grip.TipContact||p.y<-.003f||p.y>.006f||Vector3.Dot(Tip.forward,transform.up)>-.10f){StopStroke();return;}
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
            if(scratch&&!scratch.isPlaying)scratch.Play();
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
        void OnDestroy(){if(sheet)Destroy(sheet);if(mesh)Destroy(mesh);if(paperMaterial)Destroy(paperMaterial);if(noise)Destroy(noise);if(rustle)Destroy(rustle);if(tap)Destroy(tap);if(penFriction)Destroy(penFriction);}
    }
}
