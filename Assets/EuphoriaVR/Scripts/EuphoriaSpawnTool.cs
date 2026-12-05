using UnityEngine;
using UnityEngine.XR;
namespace EuphoriaVR {
    // A physical sandbox placement scanner: no projectiles, no damage.
    public sealed class EuphoriaSpawnTool : MonoBehaviour {
        static readonly Vector3 Home=new Vector3(4.35f,1.12f,-2.65f);
        EuphoriaLab lab; Rigidbody body; EuphoriaGrab owner;
        LineRenderer beam,preview; Material beamMat,previewMat,bodyMat;
        bool triggerArmed;float nextShot;
        readonly RaycastHit[] hits=new RaycastHit[32];
        readonly Vector3[] corners=new Vector3[8];
        readonly int[] wire={0,1,3,2,0,4,5,1,5,7,3,7,6,2,6,4};
        public Vector3 GripPosition=>transform.TransformPoint(new Vector3(0,-.095f,-.045f));
        public bool CanAttach(EuphoriaGrab grab)=>!owner||owner==grab;
        public void Attach(EuphoriaGrab grab){owner=grab;triggerArmed=false;}
        public void Detach(EuphoriaGrab grab){if(owner!=grab)return;owner=null;triggerArmed=false;Hide();}
        public static EuphoriaSpawnTool Create(Transform parent,EuphoriaLab lab){
            var go=new GameObject("NPC Spawn Tool");go.transform.SetParent(parent,false);go.transform.SetPositionAndRotation(Home,Quaternion.identity);
            var tool=go.AddComponent<EuphoriaSpawnTool>();tool.lab=lab;tool.Build();return tool;
        }
        void Build(){
            var shader=Resources.Load<Shader>("EuphoriaSurface");if(!shader)shader=Shader.Find("Unlit/Color");
            if(shader){bodyMat=new Material(shader);beamMat=new Material(shader);previewMat=new Material(shader);}
            Part("Scanner body",new Vector3(0,.015f,.035f),new Vector3(.105f,.12f,.25f),new Color(.15f,.26f,.34f));
            Part("Grip handle",new Vector3(0,-.095f,-.045f),new Vector3(.075f,.15f,.09f),new Color(.20f,.30f,.38f));
            Part("Scanner tip",new Vector3(0,.015f,.177f),new Vector3(.12f,.10f,.035f),new Color(.22f,.88f,.76f));
            Part("Top indicator",new Vector3(0,.086f,.03f),new Vector3(.065f,.022f,.12f),new Color(.95f,.73f,.28f));
            body=gameObject.AddComponent<Rigidbody>();body.mass=.75f;body.interpolation=RigidbodyInterpolation.Interpolate;body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;body.maxDepenetrationVelocity=2f;
            beam=Line("Aim beam",beamMat,2,.008f);preview=Line("Placement clearance",previewMat,wire.Length,.018f);Hide();
        }
        void Part(string label,Vector3 pos,Vector3 scale,Color color){
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=label;go.transform.SetParent(transform,false);go.transform.localPosition=pos;go.transform.localScale=scale;
            var r=go.GetComponent<Renderer>();if(bodyMat)r.sharedMaterial=bodyMat;var b=new MaterialPropertyBlock();b.SetColor("_Color",color);b.SetColor("_BaseColor",color);r.SetPropertyBlock(b);
        }
        LineRenderer Line(string label,Material mat,int count,float width){
            var go=new GameObject(label);go.transform.SetParent(transform,false);var r=go.AddComponent<LineRenderer>();r.useWorldSpace=true;r.positionCount=count;r.startWidth=r.endWidth=width;r.numCapVertices=2;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;if(mat)r.sharedMaterial=mat;return r;
        }
        void Hide(){if(beam)beam.enabled=false;if(preview)preview.enabled=false;}
        public void ReturnToTable(){
            if(owner)owner.CancelUntilRelease();owner=null;triggerArmed=false;Hide();
            if(!body)return;body.position=Home;body.rotation=Quaternion.identity;body.linearVelocity=body.angularVelocity=Vector3.zero;body.WakeUp();
        }
        bool Aim(out Vector3 origin,out Vector3 endpoint,out Vector3 feet,out bool surfaceValid){
            origin=transform.TransformPoint(new Vector3(0,.015f,.205f));Vector3 direction=transform.forward;endpoint=origin+direction*15f;feet=endpoint;surfaceValid=false;
            int n=Physics.RaycastNonAlloc(origin,direction,hits,15f,~(1<<EuphoriaBodyProxy.Layer),QueryTriggerInteraction.Ignore);
            if(n==hits.Length)return false;int best=-1;float dist=float.PositiveInfinity;
            for(int i=0;i<n;i++){var h=hits[i];if(!h.collider||h.rigidbody==body)continue;if(h.distance<dist){dist=h.distance;best=i;}}
            if(best<0)return false;var hit=hits[best];endpoint=hit.point;string label=hit.collider.gameObject.name;
            if(hit.rigidbody)return true;
            bool floor=label=="Foundation"||label=="Wrestling mat"||label=="Ring mat";
            bool wall=label=="Gym wall"||label=="Gym end wall"||label=="Lower wall padding"||label=="Wall impact pad";
            if(floor&&hit.normal.y>.85f){feet=hit.point;feet.y=EuphoriaRig.SpawnOriginY(hit.point.y);surfaceValid=true;}
            else if(wall&&Mathf.Abs(hit.normal.y)<.20f){
                Vector3 inward=Vector3.ProjectOnPlane(hit.normal,Vector3.up).normalized;
                feet=hit.point+inward*.66f;
                // If the aim is low, raise the soles only enough to clear the floor immediately underneath.
                if(Physics.Raycast(feet+Vector3.up*.20f,Vector3.down,out var ground,4.2f,~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer)),QueryTriggerInteraction.Ignore)&&!ground.rigidbody&&ground.normal.y>.85f){
                    string g=ground.collider.gameObject.name;if(g=="Foundation"||g=="Wrestling mat"||g=="Ring mat")feet.y=Mathf.Max(feet.y,EuphoriaRig.SpawnOriginY(ground.point.y));
                }
                surfaceValid=true;
            }
            return true;
        }
        void DrawPreview(Vector3 feet){
            Vector3 center=feet+new Vector3(0,.95f,.045f);Vector3 ext=new Vector3(.48f,.919f,.34f);
            for(int i=0;i<8;i++)corners[i]=center+new Vector3((i&1)==0?-ext.x:ext.x,(i&4)==0?-ext.y:ext.y,(i&2)==0?-ext.z:ext.z);
            for(int i=0;i<wire.Length;i++)preview.SetPosition(i,corners[wire[i]]);
        }
        void Update(){
            if(!lab||!body)return;
            if(!owner||!owner.Holding||owner.HeldBody!=body||!owner.hand||owner.hand.Suspended||!owner.hand.Available||!Application.isFocused){
                owner=null;triggerArmed=false;Hide();
                if(body.position.y<-.8f||Mathf.Abs(body.position.x)>8.2f||body.position.z< -5.2f||body.position.z>11.2f)ReturnToTable();
                return;
            }
            bool hit=Aim(out var origin,out var end,out var feet,out bool surface);bool valid=hit&&surface&&lab.CanSpawnAt(feet);
            Color color=valid?new Color(.22f,1f,.62f):new Color(1f,.22f,.18f);
            if(beamMat)beamMat.color=color;if(previewMat)previewMat.color=color;
            beam.enabled=true;beam.SetPosition(0,origin);beam.SetPosition(1,end);
            preview.enabled=hit&&surface;if(preview.enabled)DrawPreview(feet);
            float trigger=owner.hand.Trigger;if(trigger<.25f)triggerArmed=true;
            if(trigger>.70f&&triggerArmed){triggerArmed=false;if(Time.unscaledTime<nextShot)return;nextShot=Time.unscaledTime+.30f;
                bool success=valid&&lab.SpawnAtAim(feet);
                var device=InputDevices.GetDeviceAtXRNode(owner.node);if(EuphoriaQuestPlayer.HapticsOn&&device.TryGetHapticCapabilities(out var caps)&&caps.supportsImpulse)device.SendHapticImpulse(0,success?.35f:.12f,success?.09f:.035f);
            }
        }
        void OnDisable(){if(owner)owner.CancelUntilRelease();owner=null;Hide();}
        void OnDestroy(){if(bodyMat)Destroy(bodyMat);if(beamMat)Destroy(beamMat);if(previewMat)Destroy(previewMat);}
    }
}
