using UnityEngine;
namespace EuphoriaVR {
    // Real contact support, rather than a ray alone. Handles loss of contact and sleeping bodies.
    public sealed class EuphoriaFootContact : MonoBehaviour {
        public bool Grounded {get; private set;}
        public Vector3 Normal {get; private set;} = Vector3.up;
        readonly System.Collections.Generic.Dictionary<Collider, Vector3> support = new();
        readonly System.Collections.Generic.List<Collider> stale = new();
        void OnCollisionEnter(Collision c) => Record(c);
        void OnCollisionStay(Collision c) => Record(c);
        void OnCollisionExit(Collision c) {support.Remove(c.collider); Refresh();}
        void OnDisable(){support.Clear(); Grounded=false;}
        void Record(Collision c){
            support.Remove(c.collider);
            if(c.collider.gameObject.layer!=EuphoriaRig.BodyLayer && c.collider.gameObject.layer!=EuphoriaBodyProxy.Layer){
                for(int i=0;i<c.contactCount;i++){
                    var p=c.GetContact(i);
                    if(p.normal.y>.55f){support[c.collider]=p.normal; break;}
                }
            }
            Refresh();
        }
        void Refresh(){
            Grounded=false;Normal=Vector3.up;stale.Clear();float best=-1;
            foreach(var kv in support){
                if(!kv.Key || !kv.Key.enabled || !kv.Key.gameObject.activeInHierarchy){stale.Add(kv.Key);continue;}
                if(kv.Value.y>best){Grounded=true;Normal=kv.Value;best=kv.Value.y;}
            }
            foreach(var c in stale)support.Remove(c);
        }
        void FixedUpdate()=>Refresh();
    }
}
