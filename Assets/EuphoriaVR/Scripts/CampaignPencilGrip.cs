using UnityEngine;
namespace EuphoriaVR {
    // Small mission props are tracked in the hand, never connected to its force solver.
    public sealed class CampaignPencilGrip:MonoBehaviour {
        public bool Purse;
        public Transform Paper;
        public Transform Mount;
        public Vector3 MountOffset;
        public bool Detached {get;private set;}
        public bool Stowed {get;private set;}
        EuphoriaGrab owner;Rigidbody body; Collider[] colliders;
        readonly RaycastHit[] obstructionHits=new RaycastHit[24];
        public bool Blocked {get;private set;}
        public Vector3 GripPosition=>Purse?transform.position:transform.TransformPoint(new Vector3(0,0,.020f));
        void Ensure(){if(!body)body=GetComponent<Rigidbody>();if(colliders==null)colliders=GetComponents<Collider>();}
        public bool CanAttach(EuphoriaGrab grab)=>!owner||owner==grab;
        public bool IsHeldBy(EuphoriaGrab grab)=>owner==grab&&owner!=null;
        public void MountOn(Transform mount,Vector3 offset){Ensure();if(!body||!mount)return;if(owner)owner.CancelUntilRelease();owner=null;Blocked=false;Mount=mount;MountOffset=offset;Stowed=false;SetKinematic(true);foreach(var c in colliders)if(c)c.enabled=true;FollowMount();}
        public void Stow(Transform mount,Vector3 offset){MountOn(mount,offset);Stowed=true;}
        void SetKinematic(bool value){if(!body)return;if(value){if(!body.isKinematic){body.linearVelocity=body.angularVelocity=Vector3.zero;}body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;body.isKinematic=true;body.interpolation=RigidbodyInterpolation.None;}else{body.isKinematic=false;body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;body.interpolation=RigidbodyInterpolation.Interpolate;}}
        void FollowMount(){if(!Mount||!body)return;body.position=Mount.TransformPoint(MountOffset);body.rotation=Mount.rotation;}
        public void Attach(EuphoriaGrab grab){Ensure();if(!body||!grab||!CanAttach(grab))return;Blocked=false;owner=grab;Mount=null;Stowed=false;Detached=true;SetKinematic(true);foreach(var c in colliders)if(c)c.enabled=false;Track();}
        public void Detach(EuphoriaGrab grab){if(owner!=grab)return;owner=null;Blocked=false;Ensure();if(!body)return;if(!Purse&&Paper){Vector3 p=Paper.InverseTransformPoint(body.position);if(Mathf.Abs(p.x)<.20f&&Mathf.Abs(p.z)<.17f&&p.y>-.10f&&p.y<.12f){p.y=.018f;body.position=Paper.TransformPoint(p);body.rotation=Paper.rotation*Quaternion.Euler(0,18,0);}}SetKinematic(false);foreach(var c in colliders)if(c)c.enabled=true;body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}
        void Track(){
            if(!owner||!owner.hand||!owner.hand.target||!body)return;
            var t=owner.hand.target;
            Vector3 p=t.TransformPoint(new Vector3(0,-.025f,.055f));
            Quaternion q=t.rotation;
            if(!Purse){
                // Keep a predictable writing angle even if the physical palm is blocked by the table.
                Vector3 forward=t.forward-Vector3.up*.65f;
                if(forward.y>-.18f)forward.y=-.18f;
                if(forward.sqrMagnitude<.001f)forward=Vector3.down;
                q=Quaternion.LookRotation(forward.normalized,Mathf.Abs(Vector3.Dot(forward.normalized,Vector3.up))>.95f?t.right:Vector3.up);
                p-=q*Vector3.forward*.020f;
                if(Paper){
                    Vector3 tip=Paper.InverseTransformPoint(p+q*Vector3.forward*.080f);
                    if(Mathf.Abs(tip.x)<.16f&&Mathf.Abs(tip.z)<.115f&&tip.y<.002f&&tip.y>-.12f)p+=Paper.up*(.002f-tip.y);
                }
            }
            // Keep the hand-driven mission object from crossing solid scenery in a tracking jump.
            Vector3 delta=p-body.position;float distance=delta.magnitude;float permitted=distance;
            if(distance>.0005f){
                int mask=~((1<<EuphoriaBodyProxy.Layer)|(1<<EuphoriaRig.BodyLayer));
                int n=Physics.SphereCastNonAlloc(body.position,Purse?.047f:.006f,delta/distance,obstructionHits,distance,mask,QueryTriggerInteraction.Ignore);
                if(n==obstructionHits.Length)permitted=0;
                for(int i=0;i<n;i++){var hit=obstructionHits[i];if(!hit.collider||hit.rigidbody==body||(!Purse&&Paper&&hit.collider.transform.IsChildOf(Paper)))continue;if(Vector3.Dot(hit.normal,delta/distance)<-.05f)permitted=Mathf.Min(permitted,Mathf.Max(0,hit.distance-.004f));}
                p=body.position+delta*(permitted/distance);
            }
            Blocked=distance-permitted>.15f;
            body.position=p;body.rotation=q;
        }
        void FixedUpdate(){if(owner)Track();else if(Mount)FollowMount();}
        void LateUpdate(){if(owner)Track();else if(Mount)FollowMount();}
    }
}
