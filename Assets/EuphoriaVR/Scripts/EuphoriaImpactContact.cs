using UnityEngine;
namespace EuphoriaVR {
    // Only new solid environmental contacts; ordinary resting contact is not accumulated.
    public sealed class EuphoriaImpactContact : MonoBehaviour {
        EuphoriaCondition condition;
        Rigidbody body;
        EuphoriaRig rig;
        public void Initialize(EuphoriaCondition owner,Rigidbody limb){condition=owner;body=limb;rig=owner.GetComponent<EuphoriaRig>();}
        public static float ContactResponse(float normalSpeed,float impulse)=>Mathf.Clamp(Mathf.Max(0,normalSpeed-.55f)*.80f+Mathf.Clamp(impulse,0,30f)*.13f,0,12f);
        // Orient the real contact normal into the receiver. Oblique hits retain a bounded tangential component.
        public static Vector3 ContactDirection(Vector3 normal,Vector3 toward,Vector3 travel=default){
            if(toward.sqrMagnitude<.0001f)return normal.normalized;
            toward.Normalize();if(normal.sqrMagnitude<.0001f)return toward;
            normal.Normalize();if(Vector3.Dot(normal,toward)<0)normal=-normal;
            Vector3 tangent=Vector3.ProjectOnPlane(travel,normal);
            Vector3 oblique=travel.sqrMagnitude>.001f&&Vector3.Dot(travel,normal)>0?Vector3.ClampMagnitude(tangent/travel.magnitude,.65f)*.35f:Vector3.zero;
            return (Vector3.Lerp(normal,toward,.16f)+oblique).normalized;
        }
        public static float TransferImpulse(float measured,float mass)=>Mathf.Clamp(measured,0,Mathf.Min(6f,Mathf.Max(.6f,mass*1.35f)));
        public static void ApplyPunch(EuphoriaRig rig,Rigidbody body,EuphoriaPhysicalHand hand,Vector3 point,float speed,float impulse,bool transferredContact=false,Vector3 contactDirection=default){
            if(!rig||!body||!hand||!hand.Body||!rig.Condition||!EuphoriaRig.Finite(point)||!EuphoriaRig.Finite(speed)||!EuphoriaRig.Finite(impulse)||!EuphoriaRig.Finite(contactDirection)||speed<=0||impulse<0)return;Vector3 direction=body.worldCenterOfMass-hand.Body.worldCenterOfMass;if(direction.sqrMagnitude<.0001f&&contactDirection.sqrMagnitude<.0001f)return;direction=contactDirection.sqrMagnitude>.0001f?contactDirection.normalized:direction.normalized;
            var opponent=rig.GetComponent<CampaignOpponent>();bool blocked=opponent&&opponent.Blocking&&(body.name.EndsWith("Forearm")||body.name.EndsWith("Hand"));bool wasKinematic=body.isKinematic;if(opponent&&opponent.Animated)opponent.EnterPhysics();
            float response=ContactResponse(speed,impulse);
            if((wasKinematic||transferredContact)&&!body.isKinematic)body.AddForceAtPosition(direction*TransferImpulse(impulse,body.mass),point,ForceMode.Impulse);
            rig.Condition.QueuePunch(body,point,speed,impulse,blocked?.35f:1f);if(rig.Balance)rig.Balance.NotifyImpact(body,point,direction*response*(blocked?.35f:1f));hand.PunchFeedback(speed,blocked,impulse);
            if(opponent)opponent.PlayerPunch(point,response,blocked);else{var chapter=rig.GetComponentInParent<CampaignChapter>();if(chapter)chapter.PlayPunchCue(point,response,blocked);}
        }
        void OnCollisionEnter(Collision c){
            if(!condition || !body || !c.collider || c.contactCount==0 || c.collider.GetComponentInParent<EuphoriaRig>()==rig||float.IsNaN(c.relativeVelocity.sqrMagnitude)||float.IsInfinity(c.relativeVelocity.sqrMagnitude)||float.IsNaN(c.impulse.sqrMagnitude)||float.IsInfinity(c.impulse.sqrMagnitude))return;
            var contact=c.GetContact(0);float normalSpeed=Mathf.Abs(Vector3.Dot(c.relativeVelocity,contact.normal));
            for(int i=1;i<c.contactCount;i++){var candidate=c.GetContact(i);float speedAt=Mathf.Abs(Vector3.Dot(c.relativeVelocity,candidate.normal));if(speedAt>normalSpeed){normalSpeed=speedAt;contact=candidate;}}
            var hand=c.rigidbody?c.rigidbody.GetComponent<EuphoriaPhysicalHand>():null;
            float impulse=c.impulse.magnitude;
            if(hand&&hand.Body){
                Vector3 direction=ContactDirection(contact.normal,contact.point-hand.Body.worldCenterOfMass,hand.ImpactTravel);
                if(hand.ConsumePunch(normalSpeed,impulse,direction,out float speed)){
                    ApplyPunch(rig,body,hand,contact.point,speed,impulse,false,direction);return;
                }
            }
            // Disturbance from scenery is not limited to punches. Ordinary planted feet and palms do not count.
            bool support=contact.normal.y>.60f&&(body.name.EndsWith("Foot")||body.name.EndsWith("Hand"));
            if(!hand&&!body.isKinematic&&(!support||normalSpeed>4.5f)){
                condition.QueueCollision(body,contact.point,normalSpeed,impulse);
                if(rig&&rig.Balance&&normalSpeed>2.3f&&impulse>.8f){Vector3 direction=contact.normal;if(c.impulse.sqrMagnitude>.001f){direction=c.impulse.normalized;if(Vector3.Dot(direction,contact.normal)<0)direction=-direction;}rig.Balance.NotifyImpact(body,contact.point,direction*ContactResponse(normalSpeed,impulse)*.65f);}
            }
            // Non-fist hand contacts can still disturb balance, but do not repeatedly score as punches.
            if(hand&&hand.Available&&!hand.Suspended&&!hand.FistIntent&&(!hand.Grab||!hand.Grab.Holding)&&normalSpeed>1.8f&&c.impulse.sqrMagnitude>1f&&rig&&rig.Balance){
                Vector3 direction=body.worldCenterOfMass-hand.Body.worldCenterOfMass;if(direction.sqrMagnitude>.0001f){var opponent=rig.GetComponent<CampaignOpponent>();if(opponent&&opponent.Animated)opponent.EnterPhysics();rig.Balance.NotifyImpact(body,contact.point,direction.normalized*ContactResponse(normalSpeed,impulse)*.70f);}
            }
        }
    }
}
