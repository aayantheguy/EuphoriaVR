using UnityEngine;
namespace EuphoriaVR {
    public sealed class CampaignPhysicalProp:MonoBehaviour {
        CampaignEnvironmentPhysics owner;Rigidbody body;CampaignEnvironmentPhysics.Surface surface;float threshold,curl,nextImpact,nextScrape,fractureReady;
        bool fixture,pane,fragment,broken,dormant;CollisionDetectionMode activeCollision;EuphoriaGrab first,second;Renderer[] renderers;Collider[] colliders;Bounds breakBounds;
        public Rigidbody Body=>body;public CampaignEnvironmentPhysics.Surface Kind=>surface;public bool Fixture=>fixture;public bool Broken=>broken;
        public bool DistanceDormant=>dormant;
        public Vector3 OriginalSize{get;private set;}
        public bool StableBrace=>!broken&&!fragment&&!fixture&&body&&body.mass>=12&&!Held&&(dormant||body.linearVelocity.sqrMagnitude<.06f&&body.angularVelocity.sqrMagnitude<.15f);
        public static bool SupportsBrace(Rigidbody rb){if(!rb)return true;var prop=rb.GetComponent<CampaignPhysicalProp>();return prop&&prop.StableBrace;}
        public bool Held=>first||second;public bool CanGrab=>!broken&&!pane&&!fragment;public float GripCurl=>curl;
        public Vector3 OriginalPosition{get;private set;}public Quaternion OriginalRotation{get;private set;}public Bounds VisualBounds=>breakBounds;
        public void Setup(CampaignEnvironmentPhysics manager,Rigidbody rb,CampaignEnvironmentPhysics.Surface type,float fracture,float grip,bool constrained,bool glassPane,Vector3 size){
            owner=manager;body=rb;surface=type;threshold=fracture;curl=grip;fixture=constrained;pane=glassPane;OriginalPosition=rb.position;OriginalRotation=rb.rotation;OriginalSize=size;activeCollision=rb.collisionDetectionMode;fractureReady=Time.unscaledTime+.65f;
            renderers=GetComponentsInChildren<Renderer>();colliders=GetComponentsInChildren<Collider>();breakBounds=new Bounds(rb.position+Vector3.up*size.y*.5f,size);
        }
        public void MarkFragment(){fragment=true;}
        public void SuspendDistant(){if(fixture||fragment||broken||Held||!body||body.isKinematic||!body.IsSleeping())return;activeCollision=body.collisionDetectionMode;body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;body.interpolation=RigidbodyInterpolation.None;body.isKinematic=true;dormant=true;}
        public void Wake(){if(!dormant||!body)return;dormant=false;fractureReady=Time.unscaledTime+.15f;body.isKinematic=false;body.collisionDetectionMode=activeCollision;body.interpolation=RigidbodyInterpolation.Interpolate;body.WakeUp();}
        public void BeginHold(EuphoriaGrab grab){if(!CanGrab||!grab)return;Wake();fractureReady=Time.unscaledTime;if(!first)first=grab;else if(first!=grab&&!second)second=grab;if(body&&!body.isKinematic)body.WakeUp();}
        public void EndHold(EuphoriaGrab grab){if(first==grab)first=null;if(second==grab)second=null;}
        void OnCollisionEnter(Collision c){
            if(fragment||broken||!owner||c.contactCount==0||!Application.isFocused)return;
            float speed=c.relativeVelocity.magnitude,impulse=c.impulse.magnitude;var hit=c.GetContact(0);
            if(dormant){if(c.rigidbody&&!c.rigidbody.isKinematic&&speed>.35f)Wake();return;}
            if(Time.unscaledTime>=fractureReady&&threshold>0&&speed>(surface==CampaignEnvironmentPhysics.Surface.Glass?1.7f:2.35f)&&impulse>=threshold){Break(hit.point,c.relativeVelocity.normalized,speed);return;}
            if(Time.unscaledTime>=nextImpact&&speed>.35f){nextImpact=Time.unscaledTime+.13f;owner.PlayContact(surface,hit.point,Mathf.Min(speed+impulse*.045f,8f),0);}
            // Fracture takes priority over the regular impact cue.
        }
        void OnCollisionStay(Collision c){
            if(fragment||broken||!owner||!Held||Time.unscaledTime<nextScrape||c.contactCount==0)return;
            var hit=c.GetContact(0);float tangential=Vector3.ProjectOnPlane(c.relativeVelocity,hit.normal).magnitude;
            if(tangential>.42f&&c.impulse.magnitude>.07f){nextScrape=Time.unscaledTime+.26f;owner.PlayContact(surface,hit.point,tangential,1);}
        }
        void Break(Vector3 point,Vector3 direction,float speed){
            if(broken)return;broken=true;
            bool any=false;foreach(var r in renderers)if(r&&r.enabled){if(!any){breakBounds=r.bounds;any=true;}else breakBounds.Encapsulate(r.bounds);}
            ReleaseHolders();foreach(var c in colliders)if(c)c.enabled=false;foreach(var r in renderers)if(r)r.enabled=false;
            if(body){if(!body.isKinematic){body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;body.isKinematic=true;body.detectCollisions=false;}
            owner.Fracture(this,point,direction,speed);gameObject.SetActive(false);
        }
        void ReleaseHolders(){var a=first;var b=second;first=second=null;if(a)a.CancelUntilRelease();if(b&&b!=a)b.CancelUntilRelease();}
        public void RetireLost(){if(fixture||fragment||Held)return;broken=true;gameObject.SetActive(false);}
        void OnDisable(){ReleaseHolders();}
    }
}
