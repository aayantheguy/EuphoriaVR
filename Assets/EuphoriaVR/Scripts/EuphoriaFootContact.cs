using UnityEngine;
namespace EuphoriaVR {
    [DefaultExecutionOrder(-25)]
    public sealed class EuphoriaFootContact : MonoBehaviour {
        public bool Grounded {get;private set;}
        public Vector3 Normal {get;private set;}=Vector3.up;
        public bool WallSupported {get;private set;}
        public Vector3 WallNormal {get;private set;}
        struct Contact {public Vector3 localNormal,localPoint,bodyPoint;public float seen;}
        readonly System.Collections.Generic.Dictionary<Collider,Contact> support=new(),walls=new();
        readonly System.Collections.Generic.List<Collider> stale=new();
        Rigidbody body;
        void Awake(){body=GetComponent<Rigidbody>();}
        public static bool StableSurface(Collider c)=>c&&c.enabled&&c.gameObject.activeInHierarchy&&!c.isTrigger&&c.gameObject.layer!=EuphoriaRig.BodyLayer&&c.gameObject.layer!=EuphoriaBodyProxy.Layer&&CampaignPhysicalProp.SupportsBrace(c.attachedRigidbody);
        void OnCollisionEnter(Collision c)=>Record(c);
        void OnCollisionStay(Collision c)=>Record(c);
        void OnCollisionExit(Collision c){if(c.collider){support.Remove(c.collider);walls.Remove(c.collider);}Refresh();}
        public void Invalidate(){support.Clear();walls.Clear();Grounded=WallSupported=false;Normal=Vector3.up;WallNormal=Vector3.zero;}
        void OnDisable()=>Invalidate();
        Contact Sample(Collider c,ContactPoint p)=>new Contact{localNormal=c.transform.InverseTransformDirection(p.normal),localPoint=c.transform.InverseTransformPoint(p.point),bodyPoint=body?body.transform.InverseTransformPoint(p.point):p.point,seen=Time.fixedTime};
        void Record(Collision c){
            if(!c.collider)return;support.Remove(c.collider);walls.Remove(c.collider);
            if(StableSurface(c.collider)){
                float floorBest=.55f,wallBest=.35f;
                for(int i=0;i<c.contactCount;i++){
                    var p=c.GetContact(i);if(!EuphoriaRig.Finite(p.normal)||!EuphoriaRig.Finite(p.point))continue;
                    if(p.normal.y>floorBest){floorBest=p.normal.y;support[c.collider]=Sample(c.collider,p);}
                    else if(Mathf.Abs(p.normal.y)<wallBest){wallBest=Mathf.Abs(p.normal.y);walls[c.collider]=Sample(c.collider,p);}
                }
            }
            Refresh();
        }
        bool Valid(Collider c,Contact sample,bool wall,out Vector3 n){
            n=Vector3.zero;if(!StableSurface(c)||!body||body.isKinematic)return false;
            n=c.transform.TransformDirection(sample.localNormal).normalized;
            if(wall?Mathf.Abs(n.y)>=.40f:n.y<=.55f)return false;
            float age=Time.fixedTime-sample.seen;
            if(age<=Mathf.Max(.045f,Time.fixedDeltaTime*2.6f))return true;
            if(!body.IsSleeping())return false;
            // Sleeping bodies may not get Stay; retain support only while contact geometry is still coincident.
            return (c.transform.TransformPoint(sample.localPoint)-body.transform.TransformPoint(sample.bodyPoint)).sqrMagnitude<.0025f;
        }
        void Refresh(){
            Grounded=WallSupported=false;Normal=Vector3.up;WallNormal=Vector3.zero;stale.Clear();float best=-1;
            foreach(var kv in support){
                if(!Valid(kv.Key,kv.Value,false,out var normal)){stale.Add(kv.Key);continue;}
                if(normal.y>best){Grounded=true;Normal=normal;best=normal.y;}
            }
            foreach(var col in stale)support.Remove(col);
            stale.Clear();best=2f;
            foreach(var kv in walls){
                if(!Valid(kv.Key,kv.Value,true,out var normal)){stale.Add(kv.Key);continue;}
                float score=Mathf.Abs(normal.y);if(score<best){WallSupported=true;WallNormal=normal;best=score;}
            }
            foreach(var col in stale)walls.Remove(col);
        }
        void FixedUpdate()=>Refresh();
    }
}
