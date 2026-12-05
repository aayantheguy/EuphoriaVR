using UnityEngine;
namespace EuphoriaVR {
    public sealed class EuphoriaFootContact : MonoBehaviour {
        public bool Grounded {get;private set;}
        public Vector3 Normal {get;private set;}=Vector3.up;
        struct Contact {public Vector3 normal;public float seen;}
        readonly System.Collections.Generic.Dictionary<Collider,Contact> support=new();
        readonly System.Collections.Generic.List<Collider> stale=new();
        Rigidbody body;
        void Awake(){body=GetComponent<Rigidbody>();}
        void OnCollisionEnter(Collision c)=>Record(c);
        void OnCollisionStay(Collision c)=>Record(c);
        void OnCollisionExit(Collision c){if(c.collider)support.Remove(c.collider);Refresh();}
        void OnDisable(){support.Clear();Grounded=false;Normal=Vector3.up;}
        void Record(Collision c){
            if(!c.collider)return;support.Remove(c.collider);
            if(c.collider.gameObject.layer!=EuphoriaRig.BodyLayer&&c.collider.gameObject.layer!=EuphoriaBodyProxy.Layer)
                for(int i=0;i<c.contactCount;i++){var p=c.GetContact(i);if(p.normal.y>.55f){support[c.collider]=new Contact{normal=p.normal,seen=Time.fixedTime};break;}}
            Refresh();
        }
        void Refresh(){
            Grounded=false;Normal=Vector3.up;stale.Clear();float best=-1;
            foreach(var kv in support){
                if(!kv.Key||!kv.Key.enabled||!kv.Key.gameObject.activeInHierarchy||((!body||!body.IsSleeping())&&Time.fixedTime-kv.Value.seen>Mathf.Max(.045f,Time.fixedDeltaTime*3.1f))){stale.Add(kv.Key);continue;}
                if(kv.Value.normal.y>best){Grounded=true;Normal=kv.Value.normal;best=kv.Value.normal.y;}
            }
            foreach(var c in stale)support.Remove(c);
        }
        void FixedUpdate()=>Refresh();
    }
}
