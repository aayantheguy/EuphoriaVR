using System.Collections.Generic;
using UnityEngine;
namespace EuphoriaVR {
    public sealed class EuphoriaBloodWorld : MonoBehaviour {
        sealed class DropState {public Transform t;public Vector3 velocity;public EuphoriaSurfaceBlood source;public float amount,age;}
        sealed class Mark {public Transform t,parent;public float size,target;}
        readonly List<DropState> drops=new();readonly List<Mark> marks=new();
        readonly Stack<Transform> pool=new();
        readonly RaycastHit[] hits=new RaycastHit[16];
        Material material;
        public int Quality=1;
        int DropLimit=>Quality==2?48:22;
        int MarkLimit=>Quality==2?64:32;
        void Awake(){var shader=Resources.Load<Shader>("EuphoriaSurface");if(shader){material=new Material(shader);material.color=new Color(.39f,.025f,.035f);}}
        Transform Shape(string label,Vector3 pos){
            Transform t=null;while(pool.Count>0&&!t)t=pool.Pop();
            if(!t){var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);t=go.transform;var collider=go.GetComponent<Collider>();if(collider){collider.enabled=false;Destroy(collider);}var renderer=go.GetComponent<Renderer>();if(renderer){renderer.sharedMaterial=material;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;}}
            t.SetParent(null,false);t.name=label;t.SetPositionAndRotation(pos,Quaternion.identity);t.gameObject.SetActive(true);return t;
        }
        void Recycle(Transform t){if(!t)return;t.SetParent(null,false);t.gameObject.SetActive(false);if(pool.Count<112)pool.Push(t);else Destroy(t.gameObject);}
        public void Drop(Vector3 pos,EuphoriaSurfaceBlood source,float amount){
            if(Quality==0||!material||drops.Count>=DropLimit)return;
            var t=Shape("Surface drip",pos);t.localScale=Vector3.one*Mathf.Lerp(.014f,.027f,amount);
            drops.Add(new DropState{t=t,velocity=Vector3.down*.15f,source=source,amount=amount});
        }
        void Land(Vector3 point,Vector3 normal,float amount,Transform parent){
            if(!material)return;
            foreach(var m in marks)if(m.t&&m.parent==parent&&Vector3.Distance(m.t.position,point)<.13f){m.target=Mathf.Min(.56f,Mathf.Sqrt(m.target*m.target+.016f+amount*.025f));return;}
            if(marks.Count>=MarkLimit){Recycle(marks[0].t);marks.RemoveAt(0);}
            var t=Shape("Spreading surface stain",point+normal*.003f);t.rotation=Quaternion.FromToRotation(Vector3.up,normal);
            t.localScale=new Vector3(.045f,.003f,.039f);if(parent)t.SetParent(parent,true);
            marks.Add(new Mark{t=t,parent=parent,size=.045f,target=.12f+amount*.16f});
        }
        void Update(){
            if(Quality==0)return;
            while(drops.Count>DropLimit){Recycle(drops[0].t);drops.RemoveAt(0);}
            while(marks.Count>MarkLimit){Recycle(marks[0].t);marks.RemoveAt(0);}
            float dt=Mathf.Min(Time.deltaTime,.05f);
            for(int i=drops.Count-1;i>=0;i--){
                var d=drops[i];if(!d.t){drops.RemoveAt(i);continue;}d.age+=dt;d.velocity+=Physics.gravity*dt;
                Vector3 delta=d.velocity*dt;bool done=false;int nearest=-1;float distance=float.PositiveInfinity;
                if(delta.sqrMagnitude>1e-8f){
                    int n=Physics.RaycastNonAlloc(d.t.position,delta.normalized,hits,delta.magnitude,~(1<<EuphoriaBodyProxy.Layer),QueryTriggerInteraction.Ignore);
                    for(int k=0;k<n;k++){var h=hits[k];if(!h.collider)continue;var rig=h.rigidbody?h.rigidbody.GetComponentInParent<EuphoriaRig>():null;var target=rig?rig.GetComponentInChildren<EuphoriaSurfaceBlood>():null;
                        if(target&&target==d.source&&d.age<.09f)continue;if(h.distance<distance){nearest=k;distance=h.distance;}}
                    if(nearest>=0){var hit=hits[nearest];var rig=hit.rigidbody?hit.rigidbody.GetComponentInParent<EuphoriaRig>():null;
                        if(rig){var target=rig.GetComponentInChildren<EuphoriaSurfaceBlood>();if(target)target.Hit(hit.rigidbody,hit.point,d.amount*.20f,false);}
                        else Land(hit.point,hit.normal,d.amount,hit.rigidbody?hit.rigidbody.transform:null);
                        done=true;}
                }
                if(done||d.age>3f||d.t.position.y<-1f){Recycle(d.t);drops.RemoveAt(i);}
                else {d.t.position+=delta;d.t.rotation=Quaternion.FromToRotation(Vector3.up,d.velocity.normalized);float r=Mathf.Lerp(.014f,.027f,d.amount);d.t.localScale=new Vector3(r,r*(1+Mathf.Min(1.5f,d.velocity.magnitude*.18f)),r);}
            }
            for(int i=marks.Count-1;i>=0;i--){var m=marks[i];if(!m.t){marks.RemoveAt(i);continue;}m.size=Mathf.MoveTowards(m.size,m.target,dt*.09f);if(!m.parent)m.t.localScale=new Vector3(m.size,.003f,m.size*.78f);else{var scale=m.parent.lossyScale;m.t.localScale=new Vector3(m.size/Mathf.Max(.01f,Mathf.Abs(scale.x)),.003f/Mathf.Max(.01f,Mathf.Abs(scale.y)),m.size*.78f/Mathf.Max(.01f,Mathf.Abs(scale.z)));}}
        }
        public void Clear(){foreach(var d in drops)Recycle(d.t);foreach(var m in marks)Recycle(m.t);drops.Clear();marks.Clear();}
        void OnDestroy(){Clear();foreach(var t in pool)if(t)Destroy(t.gameObject);pool.Clear();if(material)Destroy(material);}
    }
}
