using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace EuphoriaVR {
    // Scene-owned, bounded visual effects. No rigidbodies, fluid solver or per-drop physics colliders.
    public sealed class EuphoriaBloodWorld : MonoBehaviour {
        sealed class DropState {public Transform t;public Vector3 velocity;public EuphoriaSurfaceBlood source;public float amount,age;}
        sealed class Mark {public Transform t,parent;public Vector3 normal;public float size,target,aspect,age;public bool pool;public int variant;public Renderer renderer;}
        readonly List<DropState> drops=new();readonly List<Mark> marks=new();
        readonly Stack<Transform> dropPool=new(),markPool=new();
        readonly RaycastHit[] hits=new RaycastHit[24];
        Material dropMaterial;readonly Material[] markMaterials=new Material[4];readonly Texture2D[] masks=new Texture2D[4];
        readonly MaterialPropertyBlock block=new();
        public int Quality=1;
        int DropLimit=>Quality==2?48:24;
        int MarkLimit=>Quality==2?80:40;
        void Awake(){
            var shader=Resources.Load<Shader>("EuphoriaSurface");if(shader){dropMaterial=new Material(shader);dropMaterial.color=new Color(.31f,.025f,.032f);}
            var decal=Resources.Load<Shader>("CampaignDialogue");
            if(decal&&decal.isSupported)for(int i=0;i<masks.Length;i++){
                masks[i]=CreateMask(i);markMaterials[i]=new Material(decal){name="Irregular surface stain "+i,mainTexture=masks[i],renderQueue=3010};
                markMaterials[i].SetFloat("_ZTest",4);
            }
        }
        static Texture2D CreateMask(int variant){
            const int n=96;var data=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float u=(x+.5f)/n*2-1,v=(y+.5f)/n*2-1,r=Mathf.Sqrt(u*u+v*v),a=Mathf.Atan2(v,u);
                float boundary=.73f+.09f*Mathf.Sin(a*5+variant*2.3f)+.055f*Mathf.Sin(a*9-variant)+.026f*Mathf.Sin(a*17+variant);
                float edge=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(boundary-.025f,boundary+.035f,r));
                float rim=Mathf.SmoothStep(0,1,Mathf.InverseLerp(boundary-.16f,boundary-.03f,r));
                float grain=.94f+.06f*Mathf.Sin(x*12.7f+y*8.2f);
                float color=Mathf.Lerp(1,.69f,rim)*grain;
                data[y*n+x]=new Color(color,color,color,edge*.95f);
            }
            var t=new Texture2D(n,n,TextureFormat.RGBA32,true,false){name="Procedural irregular stain "+variant,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
            t.SetPixels32(data);t.Apply(true,true);return t;
        }
        Transform Shape(bool mark,Vector3 pos,int variant=0){
            var pool=mark?markPool:dropPool;Transform t=null;while(pool.Count>0&&!t)t=pool.Pop();
            if(!t){var go=GameObject.CreatePrimitive(mark?PrimitiveType.Quad:PrimitiveType.Sphere);t=go.transform;
                var collider=go.GetComponent<Collider>();if(collider){collider.enabled=false;Destroy(collider);}
                var renderer=go.GetComponent<Renderer>();renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            }
            t.SetParent(transform,false);t.name=mark?"Surface stain":"Falling droplet";t.SetPositionAndRotation(pos,Quaternion.identity);
            var r=t.GetComponent<Renderer>();r.sharedMaterial=mark?markMaterials[variant]:dropMaterial;r.SetPropertyBlock(null);
            t.gameObject.SetActive(true);return t;
        }
        void Recycle(Transform t,bool mark){if(!t)return;t.SetParent(transform,false);t.gameObject.SetActive(false);var pool=mark?markPool:dropPool;if(pool.Count<96)pool.Push(t);else Destroy(t.gameObject);}
        public void Drop(Vector3 pos,EuphoriaSurfaceBlood source,float amount,Vector3 inherited=default){
            if(Quality==0||!dropMaterial||drops.Count>=DropLimit||float.IsNaN(pos.sqrMagnitude)||float.IsInfinity(pos.sqrMagnitude)||float.IsNaN(amount)||float.IsInfinity(amount))return;
            amount=Mathf.Clamp01(amount);var t=Shape(false,pos);float r=Mathf.Lerp(.008f,.016f,amount);
            t.localScale=Vector3.one*r;drops.Add(new DropState{t=t,velocity=Vector3.down*.18f+Vector3.ClampMagnitude(inherited,2f)*.25f,source=source,amount=amount});
        }
        void Land(Vector3 point,Vector3 normal,float amount,Transform parent){
            if(!markMaterials[0])return;bool horizontal=normal.y>.65f;
            foreach(var m in marks)if(m.t&&m.parent==parent&&Vector3.Dot(m.normal,normal)>.85f&&Vector3.Distance(m.t.position,point)<Mathf.Max(.07f,m.size*.45f)){
                float cap=horizontal?.52f:.16f;m.target=Mathf.Min(cap,Mathf.Sqrt(m.target*m.target+.0014f+amount*.004f));m.pool|=horizontal&&m.target>.15f;m.age=Mathf.Min(m.age,5f);return;
            }
            if(marks.Count>=MarkLimit){Recycle(marks[0].t,true);marks.RemoveAt(0);}
            int variant=Random.Range(0,markMaterials.Length);var t=Shape(true,point+normal*.004f,variant);
            t.rotation=Quaternion.FromToRotation(Vector3.back,normal)*Quaternion.Euler(0,0,Random.Range(0f,360f));
            if(parent)t.SetParent(parent,true);
            float size=.020f+amount*.025f;var mark=new Mark{t=t,parent=parent,normal=normal,size=size,target=horizontal?size*2.1f:size*1.5f,aspect=Random.Range(.76f,1.15f),variant=variant,renderer=t.GetComponent<Renderer>()};
            marks.Add(mark);SetMark(mark);
        }
        void SetMark(Mark m){
            if(!m.t)return;float s=m.size;Vector3 scale=m.parent?m.parent.lossyScale:transform.lossyScale;
            // Scale along the actual oriented axes, even when attached to moving props.
            var local=m.t.localRotation;float sx=Vector3.Scale(local*Vector3.right,scale).magnitude,sy=Vector3.Scale(local*Vector3.up,scale).magnitude;
            m.t.localScale=new Vector3(s/Mathf.Max(.01f,sx),s*m.aspect/Mathf.Max(.01f,sy),1);
            Color fresh=new Color(.35f,.035f,.034f,.90f),dry=new Color(.16f,.033f,.025f,.78f);
            var tint=Color.Lerp(fresh,dry,Mathf.Clamp01(m.age/38f));block.Clear();block.SetColor("_Color",tint);if(m.renderer)m.renderer.SetPropertyBlock(block);
        }
        void Update(){
            if(Quality==0){if(drops.Count>0||marks.Count>0)Clear();return;}
            while(drops.Count>DropLimit){Recycle(drops[0].t,false);drops.RemoveAt(0);}
            while(marks.Count>MarkLimit){Recycle(marks[0].t,true);marks.RemoveAt(0);}
            float dt=Mathf.Min(Time.deltaTime,.05f);if(dt<=0)return;
            for(int i=drops.Count-1;i>=0;i--){
                var d=drops[i];if(!d.t){drops.RemoveAt(i);continue;}d.age+=dt;d.velocity+=Physics.gravity*dt;
                Vector3 delta=d.velocity*dt;bool done=false;int nearest=-1;float distance=float.PositiveInfinity;
                if(delta.sqrMagnitude>1e-8f){
                    int n=Physics.RaycastNonAlloc(d.t.position,delta.normalized,hits,delta.magnitude,~(1<<EuphoriaBodyProxy.Layer),QueryTriggerInteraction.Ignore);
                    for(int k=0;k<n;k++){var h=hits[k];if(!h.collider)continue;var rig=h.rigidbody?h.rigidbody.GetComponentInParent<EuphoriaRig>():null;var target=rig?rig.GetComponentInChildren<EuphoriaSurfaceBlood>():null;
                        if(target&&target==d.source&&d.age<.045f)continue;if(h.distance<distance){nearest=k;distance=h.distance;}}
                    if(nearest>=0){var hit=hits[nearest];var rig=hit.rigidbody?hit.rigidbody.GetComponentInParent<EuphoriaRig>():null;
                        if(rig){var target=rig.GetComponentInChildren<EuphoriaSurfaceBlood>();if(target)target.Hit(hit.rigidbody,hit.point,d.amount*.18f,false);}
                        else Land(hit.point,hit.normal,d.amount,hit.rigidbody?hit.rigidbody.transform:null);
                        done=true;}
                }
                if(done||d.age>4f){Recycle(d.t,false);drops.RemoveAt(i);}
                else{d.t.position+=delta;if(d.velocity.sqrMagnitude>.00001f)d.t.rotation=Quaternion.FromToRotation(Vector3.up,d.velocity.normalized);float r=Mathf.Lerp(.008f,.016f,d.amount);d.t.localScale=new Vector3(r,r*(1+Mathf.Min(1.3f,d.velocity.magnitude*.16f)),r);}
            }
            for(int i=marks.Count-1;i>=0;i--){var m=marks[i];if(!m.t){marks.RemoveAt(i);continue;}m.age+=dt;m.size=Mathf.MoveTowards(m.size,m.target,dt*(m.pool?.045f:.028f));SetMark(m);}
        }
        void OnDisable(){Clear();}
        public void Clear(){foreach(var d in drops)Recycle(d.t,false);foreach(var m in marks)Recycle(m.t,true);drops.Clear();marks.Clear();}
        void OnDestroy(){foreach(var d in drops)if(d.t)Destroy(d.t.gameObject);foreach(var m in marks)if(m.t)Destroy(m.t.gameObject);foreach(var t in dropPool)if(t)Destroy(t.gameObject);foreach(var t in markPool)if(t)Destroy(t.gameObject);if(dropMaterial)Destroy(dropMaterial);foreach(var m in markMaterials)if(m)Destroy(m);foreach(var t in masks)if(t)Destroy(t);}
    }
}
