using UnityEngine;
using UnityEngine.XR;

namespace EuphoriaVR {
    // Pencil marks are in paper-local coordinates, never in headset/world coordinates.
    public sealed class CampaignPencilGrip:MonoBehaviour {
        EuphoriaGrab owner;
        public Vector3 GripPosition=>transform.TransformPoint(new Vector3(0,0,.020f));
        public bool CanAttach(EuphoriaGrab grab)=>!owner||owner==grab;
        public void Attach(EuphoriaGrab grab)=>owner=grab;
        public void Detach(EuphoriaGrab grab){if(owner==grab)owner=null;}
    }
    public sealed class CampaignWriting : MonoBehaviour {
        public const float Width=.30f, Height=.21f;
        const int W=768,H=536;
        public Rigidbody Pencil {get;private set;}
        public Transform Tip {get;private set;}
        public float DrawnLength {get;private set;}
        public int StrokeCount {get;private set;}
        public float LastMark {get;private set;}=-100f;
        public bool Signed => DrawnLength>=.045f && StrokeCount>0;
        Texture2D sheet; Material paperMaterial; Mesh mesh;
        EuphoriaGrab[] hands; Vector3 previousTip; Vector2 previousUV;
        bool haveTip, drawing, dirty; float nextUpload,nextHaptic;
        AudioSource scratch; AudioClip noise;
        Vector3 rest; Quaternion restRotation;
        public void Build(EuphoriaGrab[] grabbers, Vector3 pencilRest, Material wood, Material graphite) {
            hands=grabbers;
            sheet=new Texture2D(W,H,TextureFormat.RGBA32,false);
            sheet.wrapMode=TextureWrapMode.Clamp; sheet.filterMode=FilterMode.Bilinear;
            var pixels=new Color32[W*H];
            for(int y=0;y<H;y++)for(int x=0;x<W;x++){
                int n=(x*17+y*37)%7;
                bool border=(x==25||x==W-26)&&y>24&&y<H-24 || (y==25||y==H-26)&&x>24&&x<W-24;
                bool line=y==112&&x>50&&x<W-50;
                pixels[y*W+x]=border||line?new Color32(143,110,77,255):new Color32((byte)(240+n),(byte)(226+n),(byte)(194+n),255);
            }
            sheet.SetPixels32(pixels);sheet.Apply();
            var shader=Shader.Find("Standard");if(!shader)shader=Resources.Load<Shader>("CampaignSurface");paperMaterial=new Material(shader);paperMaterial.mainTexture=sheet;paperMaterial.SetFloat("_Glossiness",0);
            mesh=new Mesh{name="Registration sheet"};
            mesh.vertices=new[]{new Vector3(-Width/2,0,-Height/2),new Vector3(-Width/2,0,Height/2),new Vector3(Width/2,0,Height/2),new Vector3(Width/2,0,-Height/2)};
            mesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateNormals();mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;gameObject.AddComponent<MeshRenderer>().sharedMaterial=paperMaterial;
            var c=gameObject.AddComponent<BoxCollider>();c.size=new Vector3(Width,.004f,Height);c.center=Vector3.down*.002f;
            var p=new GameObject("Physical graphite pencil");p.AddComponent<CampaignPencilGrip>();p.transform.SetPositionAndRotation(pencilRest,Quaternion.Euler(0,20,0));p.transform.SetParent(transform.parent,true);
            Pencil=p.AddComponent<Rigidbody>();Pencil.mass=.025f;Pencil.interpolation=RigidbodyInterpolation.Interpolate;Pencil.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;Pencil.maxDepenetrationVelocity=1.5f;Pencil.maxAngularVelocity=20;
            var col=p.AddComponent<CapsuleCollider>();col.direction=2;col.radius=.006f;col.height=.158f;col.center=Vector3.back*.006f;
            CampaignWorld.Visual(p.transform,PrimitiveType.Cylinder,"Cedar barrel",Vector3.back*.009f,new Vector3(.011f,.069f,.011f),wood,Quaternion.Euler(90,0,0));
            CampaignWorld.Visual(p.transform,PrimitiveType.Sphere,"Graphite point",Vector3.forward*.072f,new Vector3(.005f,.005f,.018f),graphite,Quaternion.identity);
            var tip=new GameObject("Writing tip");tip.transform.SetParent(p.transform,false);tip.transform.localPosition=Vector3.forward*.080f;Tip=tip.transform;
            var tc=p.AddComponent<SphereCollider>();tc.radius=.002f;tc.center=Tip.localPosition;
            rest=pencilRest;restRotation=p.transform.rotation;
            scratch=p.AddComponent<AudioSource>();scratch.spatialBlend=1;scratch.loop=true;scratch.volume=.10f;scratch.minDistance=.15f;scratch.maxDistance=2;
            noise=AudioClip.Create("Original pencil scratch",2205,1,22050,false);var wave=new float[2205];uint seed=7631;float old=0;
            for(int i=0;i<wave.Length;i++){seed=1664525u*seed+1013904223u;float v=((seed>>8)/16777215f)*2-1;wave[i]=(v-old)*.12f;old=v;}noise.SetData(wave,0);scratch.clip=noise;
        }
        EuphoriaGrab Holder(){if(hands!=null)foreach(var h in hands)if(h&&h.HeldBody==Pencil)return h;return null;}
        public static bool TryPaperUV(Vector3 paperPoint,out Vector2 uv){
            uv=new Vector2(paperPoint.x/Width+.5f,paperPoint.z/Height+.5f);
            return uv.x>=.035f&&uv.x<=.965f&&uv.y>=.055f&&uv.y<=.945f;
        }
        void FixedUpdate(){
            if(!Pencil||!Tip)return;
            var holder=Holder();
            if(!holder){StopStroke();haveTip=false;if(Pencil.position.y<-.25f||Vector3.Distance(Pencil.position,rest)>3f){Pencil.position=rest;Pencil.rotation=restRotation;Pencil.linearVelocity=Pencil.angularVelocity=Vector3.zero;}return;}
            Vector3 p=transform.InverseTransformPoint(Tip.position);
            if(!haveTip){previousTip=p;haveTip=true;return;}
            Vector3 old=previousTip;previousTip=p;
            if((p-old).sqrMagnitude>.0036f){StopStroke();return;}
            // Only genuine contact with the upper surface, or a short sweep crossing it.
            if(p.y<-.009f||p.y>.0045f||Vector3.Dot(Tip.forward,transform.up)>-.05f){StopStroke();return;}
            Vector3 contact=p;
            if(old.y>.002f&&p.y<=.002f&&old.y-p.y>.00001f)contact=Vector3.Lerp(old,p,(old.y-.002f)/(old.y-p.y));
            if(!TryPaperUV(contact,out Vector2 uv)){StopStroke();return;}
            if(!drawing){drawing=true;StrokeCount++;previousUV=uv;Dot(uv,1);return;}
            float distance=Vector2.Scale(uv-previousUV,new Vector2(Width,Height)).magnitude;
            if(distance>.045f){StopStroke();return;}
            if(distance<.00012f)return;
            int steps=Mathf.Clamp(Mathf.CeilToInt(distance*3500),1,180);
            int radius=p.y<.0005f?2:1;
            for(int i=1;i<=steps;i++)Dot(Vector2.Lerp(previousUV,uv,i/(float)steps),radius);
            DrawnLength+=distance;previousUV=uv;LastMark=Time.unscaledTime;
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
        public void Stamp(){for(int y=0;y<56;y++)for(int x=0;x<100;x++){float d=Mathf.Sqrt(Mathf.Pow((x-50)/50f,2)+Mathf.Pow((y-28)/28f,2));if(d>.75f&&d<.98f)sheet.SetPixel(W-145+x,H-100+y,new Color(.5f,.10f,.06f));}sheet.Apply(false);}
        void OnDisable(){StopStroke();haveTip=false;}
        void OnDestroy(){if(sheet)Destroy(sheet);if(mesh)Destroy(mesh);if(paperMaterial)Destroy(paperMaterial);if(noise)Destroy(noise);}
    }
}
