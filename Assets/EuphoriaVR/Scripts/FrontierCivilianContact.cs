using UnityEngine;
namespace EuphoriaVR {
    // Lightweight contact body follows the animated civilian until a real tracked fist impact.
    public sealed class FrontierCivilianContact:MonoBehaviour {
        CampaignWorld world;int index;bool promoted;
        public void Setup(CampaignWorld owner,int slot){
            world=owner;index=slot;gameObject.layer=EuphoriaRig.BodyLayer;
            var rb=gameObject.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            var torso=gameObject.AddComponent<CapsuleCollider>();torso.center=new Vector3(0,1.19f,0);torso.radius=.22f;torso.height=.77f;
            var head=gameObject.AddComponent<SphereCollider>();head.center=new Vector3(0,1.63f,0);head.radius=.135f;
            var legs=gameObject.AddComponent<CapsuleCollider>();legs.center=new Vector3(0,.49f,0);legs.radius=.19f;legs.height=.88f;
        }
        public Rigidbody PromoteForGrab(Vector3 point){
            if(promoted||!world)return null;var body=world.GrabCivilian(index,point);promoted=body!=null;return body;
        }
        void OnCollisionEnter(Collision c){
            if(promoted||!world||c.contactCount==0||!c.rigidbody)return;
            var hand=c.rigidbody.GetComponent<EuphoriaPhysicalHand>();if(!hand)return;
            var contact=c.GetContact(0);float speed=Mathf.Abs(Vector3.Dot(c.relativeVelocity,contact.normal)),impulse=c.impulse.magnitude;
            if(!hand.ConsumePunch(speed,impulse))return;
            Vector3 direction=contact.point-hand.Body.worldCenterOfMass;
            promoted=world.PromoteCivilian(index,contact.point,direction,speed,impulse);
        }
    }
}
