using UnityEngine;
namespace EuphoriaVR {
    // Only new solid environmental contacts; ordinary resting contact is not accumulated.
    public sealed class EuphoriaImpactContact : MonoBehaviour {
        EuphoriaCondition condition;
        Rigidbody body;
        EuphoriaRig rig;
        public void Initialize(EuphoriaCondition owner,Rigidbody limb){condition=owner;body=limb;rig=owner.GetComponent<EuphoriaRig>();}
        public static void ApplyPunch(EuphoriaRig rig,Rigidbody body,EuphoriaPhysicalHand hand,Vector3 point,float speed,float impulse){
            if(!rig||!body||!hand||!hand.Body||!rig.Condition)return;Vector3 direction=body.worldCenterOfMass-hand.Body.worldCenterOfMass;if(direction.sqrMagnitude<.0001f)return;direction.Normalize();
            var opponent=rig.GetComponent<CampaignOpponent>();bool blocked=opponent&&opponent.Blocking&&(body.name.EndsWith("Forearm")||body.name.EndsWith("Hand"));if(opponent&&opponent.Animated)opponent.EnterPhysics();
            float response=Mathf.Clamp(speed*1.15f+impulse*.18f,1.2f,10f),assist=Mathf.Clamp((speed-1.1f)*.48f+Mathf.Min(impulse,8f)*.12f,.18f,3.4f)*(blocked?.45f:1f);
            // Verified contact only, limited local recoil plus a small coupled torso impulse; no teleport or fake damage.
            body.AddForceAtPosition(direction*assist*.72f,point,ForceMode.Impulse);if(rig.pelvis&&rig.pelvis!=body)rig.pelvis.AddForce(direction*assist*.28f,ForceMode.Impulse);
            rig.Condition.QueuePunch(body,point,speed,impulse,blocked?.35f:1f);if(rig.Balance)rig.Balance.NotifyImpact(body,point,direction*response*(blocked?.35f:1f));hand.PunchFeedback(speed,blocked);
            if(opponent)opponent.PlayerPunch(point,response,blocked);else{var chapter=rig.GetComponentInParent<CampaignChapter>();if(chapter)chapter.PlayPunchCue(point,response,blocked);}
        }
        void OnCollisionEnter(Collision c){
            if(!condition || !body || !c.collider || c.contactCount==0 || c.collider.GetComponentInParent<EuphoriaRig>()==rig)return;
            var contact=c.GetContact(0);
            float normalSpeed=Mathf.Abs(Vector3.Dot(c.relativeVelocity,contact.normal));
            var hand=c.rigidbody?c.rigidbody.GetComponent<EuphoriaPhysicalHand>():null;
            float impulse=c.impulse.magnitude;
            if(hand&&hand.Body&&hand.ConsumePunch(normalSpeed,impulse,body.worldCenterOfMass-hand.Body.worldCenterOfMass,out float speed)){
                ApplyPunch(rig,body,hand,contact.point,speed,impulse);return;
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
