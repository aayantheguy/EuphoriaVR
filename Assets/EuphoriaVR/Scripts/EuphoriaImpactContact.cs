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
            var hand=c.rigidbody?c.rigidbody.GetComponent<EuphoriaPhysicalHand>():null;
            float impulse=c.impulse.magnitude;
            if(hand&&hand.ConsumePunch(normalSpeed,impulse)){
                Vector3 direction=body.worldCenterOfMass-hand.Body.worldCenterOfMass;
                if(direction.sqrMagnitude>.0001f){
                    var opponent=rig?rig.GetComponent<CampaignOpponent>():null;if(opponent)opponent.EnterPhysics();
                    direction.Normalize();float response=Mathf.Clamp(normalSpeed*.85f+impulse*.18f,1.2f,8f);
                    // Small game-feel assist on verified contact only; the solver already supplies the base impulse.
                    body.AddForceAtPosition(direction*(rig&&rig.Condition.CampaignFight?Mathf.Min(response*.085f,.65f):Mathf.Min(response*.17f,1.25f)),contact.point,ForceMode.Impulse);
                    condition.QueuePunch(body,contact.point,normalSpeed,impulse);
                    if(rig&&rig.Balance)rig.Balance.NotifyImpact(body,contact.point,direction*response);
                    if(opponent)opponent.PlayerPunch(contact.point,response);
                }
                return;
            }
            // Foot planting and low-speed resting impacts should not count as injury.
            if(!hand&&!body.isKinematic&&(!body.name.EndsWith("Foot")||normalSpeed>4.5f))condition.QueueCollision(body,contact.point,normalSpeed,impulse);
            // Non-fist hand contacts can still disturb balance, but do not repeatedly score as punches.
            if(hand&&hand.Available&&!hand.Suspended&&(!hand.Grab||!hand.Grab.Holding)&&normalSpeed>1.8f&&c.impulse.sqrMagnitude>1f&&rig&&rig.Balance){
                Vector3 direction=body.worldCenterOfMass-hand.Body.worldCenterOfMass;if(direction.sqrMagnitude>.0001f){var opponent=rig.GetComponent<CampaignOpponent>();if(opponent&&opponent.Animated)opponent.EnterPhysics();rig.Balance.NotifyImpact(body,contact.point,direction.normalized*Mathf.Min(8f,c.impulse.magnitude));}
            }
        }
    }
}
