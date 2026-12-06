using UnityEngine;
using UnityEngine.XR;
namespace EuphoriaVR {
    // Precision grip: one physics sample owns the pen pose and the exact graphite tip contact.
    [DefaultExecutionOrder(-25)]
    public sealed class CampaignPencilGrip:MonoBehaviour {
        public bool Purse,InteractionLocked;
        public Transform Paper,Mount;
        public Vector3 MountOffset;
        public bool Detached{get;private set;}
        public bool Stowed{get;private set;}
        public bool Blocked{get;private set;}
        public bool TipContact{get;private set;}
        public Vector3 VisualCorrection{get;private set;}
        EuphoriaGrab owner;Rigidbody body;Collider[] colliders;
        readonly RaycastHit[] obstructionHits=new RaycastHit[24];
        Vector3 releaseVelocity,lastPosition;Quaternion lastRotation;bool sampled;
        public Vector3 GripPosition=>Purse?transform.position:transform.TransformPoint(Vector3.forward*.02f);
        public Vector3 GripPointNear(Vector3 point){if(Purse)return transform.position;Vector3 p=transform.InverseTransformPoint(point);return transform.TransformPoint(0,0,Mathf.Clamp(p.z,-.038f,.045f));}
        void Ensure(){if(!body)body=GetComponent<Rigidbody>();if(colliders==null)colliders=GetComponents<Collider>();}
        public bool CanAttach(EuphoriaGrab grab)=>!InteractionLocked&&(!owner||owner==grab);
        public bool IsHeldBy(EuphoriaGrab grab)=>owner==grab&&owner!=null;
        void ClearTracking(){sampled=false;releaseVelocity=Vector3.zero;VisualCorrection=Vector3.zero;Blocked=false;TipContact=false;}
        public void MountOn(Transform mount,Vector3 offset){
            Ensure();if(!body||!mount)return;if(owner)owner.CancelUntilRelease();owner=null;ClearTracking();
            Mount=mount;MountOffset=offset;Stowed=false;SetKinematic(true);foreach(var c in colliders)if(c)c.enabled=true;FollowMount();
        }
        public void Stow(Transform mount,Vector3 offset){if(!mount)return;MountOn(mount,offset);Stowed=true;}
        void SetKinematic(bool value){
            if(!body)return;
            if(value){if(!body.isKinematic)body.linearVelocity=body.angularVelocity=Vector3.zero;body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;body.isKinematic=true;body.interpolation=RigidbodyInterpolation.None;}
            else{body.isKinematic=false;body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;body.interpolation=RigidbodyInterpolation.Interpolate;}
        }
        void FollowMount(){if(!Mount||!body)return;body.position=Mount.TransformPoint(MountOffset);body.rotation=Mount.rotation;}
        public void Attach(EuphoriaGrab grab){
            Ensure();if(!body||!grab||!CanAttach(grab))return;ClearTracking();owner=grab;Mount=null;Stowed=false;Detached=true;SetKinematic(true);
            foreach(var c in colliders)if(c)c.enabled=false;Track();
        }
        public void Detach(EuphoriaGrab grab,bool throwProp=true){
            if(owner!=grab)return;owner=null;Ensure();if(!body)return;
            bool onDesk=false;
            if(!Purse&&Paper){
                Vector3 p=Paper.InverseTransformPoint(body.position);
                if(Mathf.Abs(p.x)<.21f&&Mathf.Abs(p.z)<.20f&&p.y>-.08f&&p.y<.14f){
                    p.y=.018f;body.position=Paper.TransformPoint(p);body.rotation=Paper.rotation*Quaternion.Euler(0,90,0);onDesk=true;
                }
            }
            SetKinematic(false);foreach(var c in colliders)if(c)c.enabled=true;
            body.linearVelocity=throwProp&&!onDesk&&sampled?Vector3.ClampMagnitude(releaseVelocity,Purse?3.0f:1.5f):Vector3.zero;
            body.angularVelocity=Vector3.zero;ClearTracking();
        }
        public static Vector3 PrecisionPoint(Transform t,XRNode node){
            float side=node==XRNode.LeftHand?-1f:1f;
            return t.TransformPoint(new Vector3(-side*.022f,-.018f,.057f));
        }
        void Track(){
            if(!owner||!owner.hand||!owner.hand.target||!body)return;
            var t=owner.hand.target;
            Vector3 pinch=Purse?t.TransformPoint(new Vector3(0,-.025f,.055f)):PrecisionPoint(t,owner.node);
            Quaternion q=t.rotation;
            Vector3 p=pinch;
            if(!Purse){
                Vector3 axis=(t.forward*.84f-t.up*.54f).normalized;
                if(axis.sqrMagnitude<.1f)axis=t.forward;
                Vector3 up=Vector3.ProjectOnPlane(t.up,axis);
                if(up.sqrMagnitude<.001f)up=Vector3.ProjectOnPlane(t.right,axis);
                q=Quaternion.LookRotation(axis,up.normalized);
                p=pinch-axis*.020f;
            }
            Vector3 raw=p;
            if(!Purse&&Paper){
                Vector3 tip=Paper.InverseTransformPoint(p+q*Vector3.forward*.080f);
                bool over=CampaignWriting.TryPaperUV(tip,out _);
                if(over&&tip.y<.002f&&tip.y>-.085f&&Vector3.Dot(q*Vector3.forward,Paper.up)<-.10f)p+=Paper.up*(.002f-tip.y);
            }
            Vector3 delta=p-body.position;float distance=delta.magnitude;float permitted=distance;
            if(distance>.42f){Blocked=true;TipContact=false;sampled=false;return;}
            if(distance>.0005f){
                int mask=~((1<<EuphoriaBodyProxy.Layer)|(1<<EuphoriaRig.BodyLayer));
                int n=Physics.SphereCastNonAlloc(body.position,Purse?.047f:.005f,delta/distance,obstructionHits,distance,mask,QueryTriggerInteraction.Ignore);
                if(n==obstructionHits.Length)permitted=0;
                for(int i=0;i<n;i++){
                    var hit=obstructionHits[i];if(!hit.collider||hit.rigidbody==body||(!Purse&&Paper&&hit.collider.transform.IsChildOf(Paper)))continue;
                    if(Vector3.Dot(hit.normal,delta/distance)<-.05f)permitted=Mathf.Min(permitted,Mathf.Max(0,hit.distance-.002f));
                }
                p=body.position+delta*(permitted/distance);
            }
            Blocked=distance-permitted>.15f;
            body.position=p;body.rotation=q;VisualCorrection=Vector3.ClampMagnitude(p-raw,.085f);
            TipContact=false;
            if(!Purse&&Paper){
                Vector3 tip=Paper.InverseTransformPoint(p+q*Vector3.forward*.080f);
                TipContact=!Blocked&&tip.y>=-.003f&&tip.y<=.006f&&CampaignWriting.TryPaperUV(tip,out _)&&Vector3.Dot(q*Vector3.forward,Paper.up)<-.10f;
            }
            if(sampled){Vector3 velocity=(p-lastPosition)/Mathf.Max(.001f,Time.fixedUnscaledDeltaTime);releaseVelocity=Vector3.Lerp(releaseVelocity,Vector3.ClampMagnitude(velocity,4f),.45f);}
            lastPosition=p;lastRotation=q;sampled=true;
        }
        void FixedUpdate(){if(owner)Track();else if(Mount)FollowMount();}
        void OnDisable(){if(owner)owner.CancelUntilRelease();ClearTracking();}
    }
}
