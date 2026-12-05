using UnityEngine;
namespace EuphoriaVR {
    // Only new solid environmental contacts; ordinary resting contact is not accumulated.
    public sealed class EuphoriaImpactContact : MonoBehaviour {
        EuphoriaCondition condition;
        Rigidbody body;
        EuphoriaRig rig;
        public void Initialize(EuphoriaCondition owner,Rigidbody limb){condition=owner;body=limb;rig=owner.GetComponent<EuphoriaRig>();}
        void OnCollisionEnter(Collision c){
            if(!condition || !body || !c.collider || c.contactCount==0 || c.collider.GetComponentInParent<EuphoriaRig>()==rig)return;
            var contact=c.GetContact(0);
            float normalSpeed=Mathf.Abs(Vector3.Dot(c.relativeVelocity,contact.normal));
            // Foot planting and low-speed resting impacts should not count as injury.
            if(!body.name.EndsWith("Foot")||normalSpeed>4.5f)condition.QueueCollision(body,contact.point,normalSpeed,c.impulse.magnitude);
            // The physics engine already applied the contact impulse. Only notify the active balance controller.
            var hand=c.rigidbody?c.rigidbody.GetComponent<EuphoriaPhysicalHand>():null;
            if(hand&&hand.Available&&!hand.Suspended&&(!hand.Grab||!hand.Grab.Holding)&&normalSpeed>1.8f&&c.impulse.sqrMagnitude>1f&&rig&&rig.Balance){
                Vector3 direction=body.worldCenterOfMass-hand.Body.worldCenterOfMass;if(direction.sqrMagnitude>.0001f)rig.Balance.NotifyImpact(body,contact.point,direction.normalized*Mathf.Min(12f,c.impulse.magnitude));
            }
        }
    }
}
