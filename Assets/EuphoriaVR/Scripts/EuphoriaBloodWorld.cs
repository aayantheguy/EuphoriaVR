using System.Collections.Generic;
using UnityEngine;
namespace EuphoriaVR {
    public sealed class EuphoriaBloodWorld : MonoBehaviour {
        sealed class DropState {public Transform t;public Vector3 velocity;public EuphoriaSurfaceBlood source;public float amount,age;}
        sealed class Mark {public Transform t;public float size,target;}
        readonly List<DropState> drops=new();readonly List<Mark> marks=new();
        Material material;
        const int DropLimit=40,MarkLimit=48;
        void Awake(){var shader=Resources.Load<Shader>("EuphoriaSurface");if(shader){material=new Material(shader);material.color=new Color(.39f,.025f,.035f);}}
        Transform Shape(string label,Vector3 pos){
            var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);go.name=label;go.transform.position=pos;
            var collider=go.GetComponent<Collider>();if(collider){collider.enabled=false;Destroy(collider);}
            var renderer=go.GetComponent<Renderer>();if(renderer){renderer.sharedMaterial=material;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;}return go.transform;
        }
        public void Drop(Vector3 pos,EuphoriaSurfaceBlood source,float amount){
            if(!material||drops.Count>=DropLimit)return;
            var t=Shape("Surface drip",pos);t.localScale=Vector3.one*Mathf.Lerp(.014f,.027f,amount);
            drops.Add(new DropState{t=t,velocity=Vector3.down*.15f,source=source,amount=amount});
        }
        void Land(Vector3 point,Vector3 normal,float amount){
            if(normal.y<.35f||!material)return;
            foreach(var m in marks)if(m.t&&Vector3.Distance(m.t.position,point)<.11f){m.target=Mathf.Min(.56f,m.target+.05f+amount*.07f);return;}
            if(marks.Count>=MarkLimit){if(marks[0].t)Destroy(marks[0].t.gameObject);marks.RemoveAt(0);}
            var t=Shape("Spreading floor stain",point+normal*.003f);t.rotation=Quaternion.FromToRotation(Vector3.up,normal);
            t.localScale=new Vector3(.04f,.003f,.04f);marks.Add(new Mark{t=t,size=.04f,target=.12f+amount*.16f});
        }
        void Update(){
            float dt=Mathf.Min(Time.deltaTime,.05f);
            for(int i=drops.Count-1;i>=0;i--){
                var d=drops[i];if(!d.t){drops.RemoveAt(i);continue;}d.age+=dt;d.velocity+=Physics.gravity*dt;
                Vector3 delta=d.velocity*dt;bool done=false;
                if(delta.sqrMagnitude>1e-8f&&Physics.Raycast(d.t.position,delta.normalized,out var hit,delta.magnitude,~(1<<EuphoriaBodyProxy.Layer),QueryTriggerInteraction.Ignore)){
                    if(hit.rigidbody&&hit.rigidbody.GetComponentInParent<EuphoriaRig>()){
                        var target=hit.rigidbody.GetComponentInParent<EuphoriaRig>().GetComponentInChildren<EuphoriaSurfaceBlood>();
                        if(target&&target!=d.source){target.Hit(hit.rigidbody,hit.point,d.amount*.25f,false);done=true;}
                    }else{Land(hit.point,hit.normal,d.amount);done=true;}
                }
                if(done||d.age>3f||d.t.position.y<-1f){Destroy(d.t.gameObject);drops.RemoveAt(i);}
                else d.t.position+=delta;
            }
            foreach(var m in marks)if(m.t){m.size=Mathf.MoveTowards(m.size,m.target,dt*.075f);m.t.localScale=new Vector3(m.size,.003f,m.size*.78f);}
        }
        public void Clear(){foreach(var d in drops)if(d.t)Destroy(d.t.gameObject);foreach(var m in marks)if(m.t)Destroy(m.t.gameObject);drops.Clear();marks.Clear();}
        void OnDestroy(){Clear();if(material)Destroy(material);}
    }
}
