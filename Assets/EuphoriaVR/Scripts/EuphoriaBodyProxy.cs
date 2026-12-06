using UnityEngine;
namespace EuphoriaVR {
    public sealed class EuphoriaBodyProxy : MonoBehaviour {
        public const int Layer=9;
        public Transform head;public Transform floorReference;public bool Ready;
        Rigidbody body;CapsuleCollider capsule;bool placed;
        readonly RaycastHit[] hits=new RaycastHit[32];
        public void Setup(Transform h,Transform floor=null){head=h;floorReference=floor;gameObject.layer=Layer;body=gameObject.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            capsule=gameObject.AddComponent<CapsuleCollider>();capsule.radius=.19f;capsule.height=1.1f;capsule.enabled=false;}
        public void ResetPose(){placed=false;if(capsule)capsule.enabled=false;}
        void OnDisable()=>ResetPose();
        void FixedUpdate(){if(!body||!capsule)return;if(!Ready||!head||!Application.isFocused){ResetPose();return;}
            Vector3 target=CenterForHead(head.position);float height=HeightForHead(head.position);
            capsule.height=height;
            if(!placed){body.position=target;placed=true;return;}
            Vector3 diff=target-body.position;if(diff.magnitude>.65f){capsule.enabled=false;placed=false;return;}
            if(!capsule.enabled){if(Physics.CheckCapsule(target-Vector3.up*HalfSegment(height),target+Vector3.up*HalfSegment(height),.19f,~(1<<Layer),QueryTriggerInteraction.Ignore))return;capsule.enabled=true;}
            Vector3 wanted=Vector3.MoveTowards(body.position,target,2.2f*Time.fixedUnscaledDeltaTime);Vector3 horizontal=Vector3.ProjectOnPlane(wanted-body.position,Vector3.up);Vector3 safe=LimitMove(body.position,horizontal,floorReference);wanted=body.position+safe+Vector3.up*(wanted.y-body.position.y);body.MovePosition(wanted);
        }
        float FloorY=>floorReference?floorReference.position.y:0f;
        float HeightForHead(Vector3 p)=>Mathf.Clamp(p.y-FloorY-.27f,.45f,1.36f);
        static float HalfSegment(float h)=>Mathf.Max(0,h*.5f-.19f);
        public Vector3 CenterForHead(Vector3 p){p.y=FloorY+.10f+HeightForHead(p)*.5f;return p;}
        public Vector3 LimitMove(Vector3 center,Vector3 delta,Transform owner){
            // Allow sliding along walls instead of blocking the full diagonal input.
            Vector3 straight=CastMove(center,delta,owner);
            if(straight.sqrMagnitude>=delta.sqrMagnitude*.95f)return straight;
            Vector3 remainder=delta-straight;
            Vector3 x=CastMove(center+straight,new Vector3(remainder.x,0,0),owner);
            Vector3 z=CastMove(center+straight+x,new Vector3(0,0,remainder.z),owner);
            return Vector3.ClampMagnitude(straight+x+z,delta.magnitude);
        }
        Vector3 CastMove(Vector3 center,Vector3 delta,Transform owner){
            if(delta.sqrMagnitude<.000001f)return delta;float half=HalfSegment(head?HeightForHead(head.position):1.1f);int n=Physics.CapsuleCastNonAlloc(center-Vector3.up*half,center+Vector3.up*half,.19f,delta.normalized,hits,delta.magnitude+.025f,~(1<<Layer),QueryTriggerInteraction.Ignore);
            if(n==hits.Length)return Vector3.zero;float allowed=delta.magnitude;
            for(int i=0;i<n;i++)if(hits[i].collider&&(!owner||!hits[i].collider.transform.IsChildOf(owner))&&Vector3.Dot(hits[i].normal,delta.normalized)<-.05f)allowed=Mathf.Min(allowed,Mathf.Max(0,hits[i].distance-.025f));
            return delta.normalized*allowed;
        }
    }
}
