using System.Collections.Generic;
using UnityEngine;
namespace EuphoriaVR {
    // A bounded vertex-wetting simulation on the actual skinned surface, not world-space body decals.
    public sealed class EuphoriaSurfaceBlood : MonoBehaviour {
        public EuphoriaBloodWorld World {get;set;}
        public int Quality=1;
        SkinnedMeshRenderer skin;Mesh mesh,baked;
        Color32[] colors,baseColors;List<int>[] edges;
        Vector2[] injury;float[] bruiseTarget;readonly List<int> wetVertices=new();readonly List<int> developingBruises=new();bool[] wetListed,bruiseListed;
        readonly List<Vector3> positions=new();
        sealed class Seed { public Transform bone;public Vector3 local;public float amount;public bool drip;public bool bruise; }
        sealed class Flow { public int v,previous=-1;public float life,dropAt,amount;public bool drip; }
        readonly List<Seed> seeds=new();
        readonly List<Flow> flows=new();
        float nextTick,lastTick;
        const int MaxFlows=10;
        public void Setup(SkinnedMeshRenderer renderer,Mesh source){
            if(!renderer||!source||source.vertexCount==0)return;
            skin=renderer;mesh=source;baked=new Mesh{name="Blood surface sample"};baked.MarkDynamic();
            baseColors=mesh.colors32;if(baseColors.Length!=mesh.vertexCount){baseColors=new Color32[mesh.vertexCount];for(int i=0;i<baseColors.Length;i++)baseColors[i]=new Color32(255,255,255,0);}for(int i=0;i<baseColors.Length;i++)baseColors[i].a=0;colors=(Color32[])baseColors.Clone();
            mesh.colors32=colors;injury=new Vector2[colors.Length];bruiseTarget=new float[colors.Length];wetListed=new bool[colors.Length];bruiseListed=new bool[colors.Length];mesh.uv3=injury;edges=new List<int>[colors.Length];
            for(int i=0;i<edges.Length;i++)edges[i]=new List<int>(6);
            int subCount=mesh.name.StartsWith("Ink cast")?1:mesh.subMeshCount;
            for(int s=0;s<subCount;s++){var triangles=mesh.GetTriangles(s);for(int i=0;i<triangles.Length;i+=3){Link(triangles[i],triangles[i+1]);Link(triangles[i+1],triangles[i+2]);Link(triangles[i+2],triangles[i]);}}
            // Weld only coincident rest vertices with similar normals and bone influence, not arbitrary nearby cloth layers.
            var rest=mesh.vertices;var normals=mesh.normals;var weights=mesh.boneWeights;var seams=new Dictionary<Vector3Int,int>();
            for(int i=0;i<rest.Length;i++){if(edges[i].Count==0)continue;var p=rest[i];var key=new Vector3Int(Mathf.RoundToInt(p.x*10000),Mathf.RoundToInt(p.y*10000),Mathf.RoundToInt(p.z*10000));
                if(seams.TryGetValue(key,out int other)){if(weights.Length==rest.Length&&weights[i].boneIndex0==weights[other].boneIndex0&&normals.Length==rest.Length&&Vector3.Dot(normals[i],normals[other])>.85f)Link(i,other);}else seams.Add(key,i);
            }
        }
        void Link(int a,int b){if(a==b)return;if(!edges[a].Contains(b))edges[a].Add(b);if(!edges[b].Contains(a))edges[b].Add(a);}
        public void Hit(Rigidbody body,Vector3 point,float amount,bool drip=true){Queue(body,point,amount,drip,false);}
        public void Bruise(Rigidbody body,Vector3 point,float amount){Queue(body,point,amount,false,true);}
        void Queue(Rigidbody body,Vector3 point,float amount,bool drip,bool bruise){
            if(Quality==0||!mesh||edges==null||!body||seeds.Count>=8||float.IsNaN(amount)||float.IsInfinity(amount)||amount<=0||float.IsNaN(point.sqrMagnitude)||float.IsInfinity(point.sqrMagnitude))return;
            seeds.Add(new Seed{bone=body.transform,local=body.transform.InverseTransformPoint(point),amount=Mathf.Clamp01(amount*3f),drip=drip,bruise=bruise});
        }
        void Wet(int i,float amount){var c=colors[i];c.a=(byte)Mathf.Clamp(Mathf.Max(c.a,Mathf.RoundToInt(amount*255)),0,255);colors[i]=c;injury[i].y=Mathf.Max(injury[i].y,amount);if(!wetListed[i]){wetListed[i]=true;wetVertices.Add(i);}}
        void Discolor(int i,float amount){bruiseTarget[i]=Mathf.Clamp01(Mathf.Max(bruiseTarget[i],amount)+amount*.22f);if(!bruiseListed[i]){bruiseListed[i]=true;developingBruises.Add(i);}}
        public bool HasStains{get{if(colors==null)return false;for(int i=0;i<colors.Length;i++)if(colors[i].a>0||bruiseTarget[i]>.01f)return true;return false;}}
        public void Clear(){seeds.Clear();flows.Clear();nextTick=lastTick=0;if(!mesh||colors==null)return;System.Array.Copy(baseColors,colors,colors.Length);mesh.colors32=colors;System.Array.Clear(injury,0,injury.Length);System.Array.Clear(wetListed,0,wetListed.Length);System.Array.Clear(bruiseListed,0,bruiseListed.Length);wetVertices.Clear();developingBruises.Clear();System.Array.Clear(bruiseTarget,0,bruiseTarget.Length);mesh.uv3=injury;}
        void Spread(int i,float amount){Wet(i,amount);foreach(int n in edges[i]){Wet(n,amount*.77f);foreach(int k in edges[n])Wet(k,amount*.40f);}}
        void LateUpdate(){
            if(Quality==0||!skin||!mesh||edges==null||!baked||(seeds.Count==0&&flows.Count==0&&wetVertices.Count==0&&developingBruises.Count==0)||Time.time<nextTick)return;
            while(flows.Count>(Quality==2?MaxFlows:6))flows.RemoveAt(0);
            float interval=Quality==2?.10f:.20f;float tick=Mathf.Clamp(Time.time-lastTick,interval,.35f);lastTick=Time.time;nextTick=Time.time+interval;
            for(int i=wetVertices.Count-1;i>=0;i--){int v=wetVertices[i];injury[v].y=Mathf.MoveTowards(injury[v].y,0,tick*.025f);if(injury[v].y<=0){wetListed[v]=false;wetVertices.RemoveAt(i);}}
            for(int i=developingBruises.Count-1;i>=0;i--){int v=developingBruises[i];injury[v].x=Mathf.MoveTowards(injury[v].x,bruiseTarget[v],tick*.34f);if(injury[v].x>=bruiseTarget[v]-.001f){bruiseListed[v]=false;developingBruises.RemoveAt(i);}}
            if(seeds.Count==0&&flows.Count==0){mesh.uv3=injury;return;}
            var cam=Camera.main;if(cam&&(cam.transform.position-transform.position).sqrMagnitude>24f*24f){mesh.uv3=injury;seeds.Clear();for(int i=flows.Count-1;i>=0;i--){flows[i].life-=tick;if(flows[i].life<=0)flows.RemoveAt(i);}return;}
            skin.BakeMesh(baked);baked.GetVertices(positions);if(positions.Count!=colors.Length){seeds.Clear();flows.Clear();return;}
            foreach(var seed in seeds){
                if(!seed.bone)continue;Vector3 target=transform.InverseTransformPoint(seed.bone.TransformPoint(seed.local));
                int nearest=0;float best=float.PositiveInfinity;
                for(int i=0;i<positions.Count;i++){if(edges[i].Count==0)continue;float d=(positions[i]-target).sqrMagnitude;if(d<best){best=d;nearest=i;}}
                if(float.IsPositiveInfinity(best))continue;
                if(seed.bruise){float radiusBruise=Mathf.Lerp(.045f,.10f,seed.amount);float rBruise2=radiusBruise*radiusBruise;
                    for(int v=0;v<positions.Count;v++){if(edges[v].Count==0)continue;float d=(positions[v]-positions[nearest]).sqrMagnitude;if(d<rBruise2)Discolor(v,(1f-Mathf.Sqrt(d)/radiusBruise)*Mathf.Lerp(.28f,.72f,seed.amount));}continue;}
                Spread(nearest,Mathf.Lerp(.30f,.85f,seed.amount));
                float radius=Mathf.Lerp(.020f,.072f,seed.amount);float r2=radius*radius;for(int v=0;v<positions.Count;v++){if(edges[v].Count==0)continue;float d=(positions[v]-positions[nearest]).sqrMagnitude;if(d<r2)Wet(v,(1f-Mathf.Sqrt(d)/radius)*.85f);}
                if(seed.drip&&flows.Count>=(Quality==2?MaxFlows:6))flows.RemoveAt(0);
                if(seed.drip)flows.Add(new Flow{v=nearest,life=5f+seed.amount*4f,amount=seed.amount,drip=true,dropAt=.18f});
            }
            seeds.Clear();
            Vector3 down=transform.InverseTransformDirection(Vector3.down);
            for(int i=flows.Count-1;i>=0;i--){
                var flow=flows[i];flow.life-=tick;flow.dropAt-=tick;
                if(flow.life<=0){flows.RemoveAt(i);continue;}
                // Pick downhill neighbors in the currently deformed mesh, so changing pose redirects flow.
                int next=-1;float best=.05f;
                foreach(int n in edges[flow.v]){
                    if(n==flow.previous)continue;
                    Vector3 delta=positions[n]-positions[flow.v];if(delta.sqrMagnitude<1e-10f)continue;
                    float score=Vector3.Dot(delta.normalized,down)-colors[n].a/255f*.12f;
                    if(score>best){best=score;next=n;}
                }
                Spread(flow.v,Mathf.Lerp(.32f,.82f,flow.amount));
                if(next>=0){flow.previous=flow.v;flow.v=next;Spread(next,Mathf.Lerp(.30f,.78f,flow.amount));if(Quality==2){foreach(int n in edges[next])if(n!=flow.previous)Wet(n,.55f*flow.amount);}}
                if(flow.drip&&World&&flow.dropAt<=0){
                    Vector3 point=transform.TransformPoint(positions[flow.v]);World.Drop(point+Vector3.down*.022f,this,flow.amount);
                    flow.dropAt=Quality==2?.42f:.78f;
                }
            }
            mesh.colors32=colors;mesh.uv3=injury;
        }
        void OnDestroy(){if(baked)Destroy(baked);}
    }
}
