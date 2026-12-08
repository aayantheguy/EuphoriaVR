using UnityEngine;
namespace EuphoriaVR {
    // Real solver contacts supply displacement; the behavioral layer only supplies bounded joint targets.
    public sealed class EuphoriaImpactContact : MonoBehaviour {
        EuphoriaCondition condition;
        Rigidbody body;
        EuphoriaRig rig;
        public void Initialize(EuphoriaCondition owner,Rigidbody limb){condition=owner;body=limb;rig=owner.GetComponent<EuphoriaRig>();}
        public static float ContactResponse(float normalSpeed,float impulse){
            return Mathf.Clamp(Mathf.Max(0,normalSpeed-.55f)*.80f+Mathf.Clamp(impulse,0,30f)*.13f,0,12f);
        }
        void OnCollisionEnter(Collision c){
            if(!condition||!body||!c.collider||c.contactCount==0||c.collider.GetComponentInParent<EuphoriaRig>()==rig)return;
            var contact=c.GetContact(0);
            float normalSpeed=Mathf.Abs(Vector3.Dot(c.relativeVelocity,contact.normal));
            for(int i=1;i<c.contactCount;i++){
                var p=c.GetContact(i);float speed=Mathf.Abs(Vector3.Dot(c.relativeVelocity,p.normal));
                if(speed>normalSpeed){contact=p;normalSpeed=speed;}
            }
            var hand=c.rigidbody?c.rigidbody.GetComponent<EuphoriaPhysicalHand>():null;
            float impulse=c.impulse.magnitude;
            if(float.IsNaN(impulse)||float.IsInfinity(impulse)||float.IsNaN(normalSpeed)||float.IsInfinity(normalSpeed))return;
            Vector3 direction=c.impulse.sqrMagnitude>.0001f?c.impulse.normalized:contact.normal;
            if(Vector3.Dot(direction,contact.normal)<0)direction=-direction;
            float response=ContactResponse(normalSpeed,impulse);
            var opponent=rig?rig.GetComponent<CampaignOpponent>():null;
            if(hand&&hand.ConsumePunch(normalSpeed,impulse)){
                bool wasKinematic=body.isKinematic;
                if(opponent)opponent.EnterPhysics();
                // Dynamic bodies have already received the solver impulse. Only compensate for a kinematic handoff.
                // No extra knockback on ordinary dynamic contacts.
                if(wasKinematic&&!body.isKinematic)body.AddForceAtPosition(direction*Mathf.Min(impulse,2.5f),contact.point,ForceMode.Impulse);
                condition.QueuePunch(body,contact.point,normalSpeed,impulse);
                if(rig&&rig.Balance)rig.Balance.NotifyImpact(body,contact.point,direction*response);
                if(opponent)opponent.PlayerPunch(contact.point,response);
                return;
            }
            if(hand){
                if(hand.Available&&!hand.Suspended&&(!hand.Grab||!hand.Grab.Holding)&&normalSpeed>1.8f&&impulse>1f&&rig&&rig.Balance){
                    if(opponent&&opponent.Animated)opponent.EnterPhysics();
                    rig.Balance.NotifyImpact(body,contact.point,direction*response*.70f);
                }
                return;
            }
            if(body.isKinematic)return;
            bool planted=body.name.EndsWith("Foot")&&contact.normal.y>.55f&&normalSpeed<4.5f;
            if(!planted)condition.QueueCollision(body,contact.point,normalSpeed,impulse);
            // Ignore routine foot plants and hand bracing; hard environmental contacts may interrupt recovery.
            bool support=contact.normal.y>.55f&&(body.name.EndsWith("Foot")||body.name.EndsWith("Hand"));
            if(!support&&normalSpeed>2.4f&&impulse>2f&&rig&&rig.Balance)
                rig.Balance.NotifyImpact(body,contact.point,direction*response*.65f);
        }
    }
}
