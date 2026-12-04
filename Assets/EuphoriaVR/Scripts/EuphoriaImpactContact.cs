using UnityEngine;
namespace EuphoriaVR {
    // Only new solid environmental contacts; ordinary resting contact is not accumulated.
    public sealed class EuphoriaImpactContact : MonoBehaviour {
        EuphoriaCondition condition;
        Rigidbody body;
        EuphoriaRig rig;
        public void Initialize(EuphoriaCondition owner,Rigidbody limb){condition=owner;body=limb;rig=owner.GetComponent<EuphoriaRig>();}
        void OnCollisionEnter(Collision c){
            if(condition==null || c.contactCount==0 || c.collider.GetComponentInParent<EuphoriaRig>()==rig)return;
            var contact=c.GetContact(0);
            float normalSpeed=Mathf.Abs(Vector3.Dot(c.relativeVelocity,contact.normal));
            condition.QueueCollision(body,contact.point,normalSpeed,c.impulse.magnitude);
        }
    }
}
