using UnityEngine;
namespace EuphoriaVR {
    public sealed class EuphoriaBodyProxy : MonoBehaviour {
        public const int Layer=9;
        public Transform head;public bool Ready;
        Rigidbody body;CapsuleCollider capsule;bool placed;
        readonly RaycastHit[] hits=new RaycastHit[32];
        public void Setup(Transform h){head=h;gameObject.layer=Layer;body=gameObject.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            capsule=gameObject.AddComponent<CapsuleCollider>();capsule.radius=.19f;capsule.height=1.1f;capsule.enabled=false;}
        public void ResetPose(){placed=false;if(capsule)capsule.enabled=false;}
        void OnDisable()=>ResetPose();
        void FixedUpdate(){if(!body||!capsule)return;if(!Ready||!head||!Application.isFocused){ResetPose();return;}
            Vector3 target=head.position-Vector3.up*.65f;target.y=Mathf.Max(.68f,target.y);
            if(!placed){body.position=target;placed=true;return;}
            Vector3 diff=target-body.position;if(diff.magnitude>.65f){capsule.enabled=false;placed=false;return;}
            if(!capsule.enabled){if(Physics.CheckCapsule(target-Vector3.up*.36f,target+Vector3.up*.36f,.19f,~(1<<Layer),QueryTriggerInteraction.Ignore))return;capsule.enabled=true;}
            body.MovePosition(Vector3.MoveTowards(body.position,target,2.2f*Time.fixedUnscaledDeltaTime));
        }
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
            if(delta.sqrMagnitude<.000001f)return delta;int n=Physics.CapsuleCastNonAlloc(center-Vector3.up*.36f,center+Vector3.up*.36f,.19f,delta.normalized,hits,delta.magnitude+.025f,~(1<<Layer),QueryTriggerInteraction.Ignore);
            if(n==hits.Length)return Vector3.zero;float allowed=delta.magnitude;
            for(int i=0;i<n;i++)if(hits[i].collider&&!hits[i].collider.transform.IsChildOf(owner)&&Vector3.Dot(hits[i].normal,delta.normalized)<-.05f)allowed=Mathf.Min(allowed,Mathf.Max(0,hits[i].distance-.025f));
            return delta.normalized*allowed;
        }
    }
}
