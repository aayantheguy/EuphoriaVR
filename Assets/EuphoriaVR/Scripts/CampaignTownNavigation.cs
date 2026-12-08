using System;
using System.Collections.Generic;
using UnityEngine;
namespace EuphoriaVR {
    // Shared, lazy, collision-sampled grid. A* expansions are bounded across frames rather than one search per actor per update.
    public sealed class CampaignTownNavigation:MonoBehaviour {
        const float Cell=1.35f,Radius=.26f;const int ExpansionBudget=48,MaxExpansions=2400;
        static readonly int Mask=~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer));
        Rect bounds;int width,height;Vector3[] positions;float[] checkedAt;bool[] walkable;
        readonly Dictionary<long,(bool open,float time)> edgeCache=new();
        readonly List<CampaignTownMotion> crowd=new();readonly Queue<RequestData> requests=new();
        CampaignChapter chapter;Job job;
        sealed class RequestData {public CampaignTownMotion owner;public Vector3 from,to;public Action<List<Vector3>> done;}
        sealed class Job {public RequestData request;public int start,goal,expanded;public float[] cost;public int[] parent;public bool[] closed;public SortedSet<(float,int)> open=new();}
        public bool Paused=>chapter&&chapter.GameplayPaused;
        public void Setup(Rect area){bounds=area;width=Mathf.FloorToInt(area.width/Cell)+1;height=Mathf.FloorToInt(area.height/Cell)+1;positions=new Vector3[width*height];checkedAt=new float[positions.Length];walkable=new bool[positions.Length];for(int i=0;i<checkedAt.Length;i++)checkedAt[i]=-100;chapter=GetComponentInParent<CampaignChapter>();}
        public void Register(CampaignTownMotion actor){if(actor&&!crowd.Contains(actor))crowd.Add(actor);}
        static Vector3 Flat(Vector3 v)=>Vector3.ProjectOnPlane(v,Vector3.up);
        float nextAlert;
        // Local witnessed events; bounded by the town population, not by a global search each frame.
        public void WitnessDisturbance(CampaignTownMotion source,Vector3 point,float intensity){
            if(Paused||Time.time<nextAlert||intensity<.18f)return;
            nextAlert=Time.time+.16f;int probes=0;
            foreach(var other in crowd){
                if(!other||other==source||!other.isActiveAndEnabled)continue;
                Vector3 eye=other.Head?other.Head.position:other.transform.position+Vector3.up*1.55f;
                float distance=Vector3.Distance(eye,point);
                if(distance>7f||Mathf.Abs(eye.y-point.y)>2.4f)continue;
                float visibility=Vector3.Dot(other.transform.forward,Flat(point-eye).normalized);
                // Nearby disturbances can be heard without direct sight; distant ones require unobstructed sight.
                float strength=intensity*Mathf.Lerp(1f,.18f,distance/7f);
                if(distance>2.2f){if(visibility<-.15f||probes>=8)continue;probes++;if(Physics.Linecast(eye,point,Mask,QueryTriggerInteraction.Ignore))continue;}
                other.NoticeDisturbance(point,strength);
            }
        }
        public Vector3 NearbyAttention(CampaignTownMotion actor,Vector3 eye,Vector3 forward){
            float best=0;Vector3 result=Vector3.zero;
            foreach(var other in crowd){
                if(!other||other==actor||!other.isActiveAndEnabled)continue;
                Vector3 p=other.Head?other.Head.position:other.transform.position+Vector3.up*1.55f;
                Vector3 delta=p-eye;float distance=delta.magnitude;
                if(distance<.65f||distance>3.5f||Mathf.Abs(delta.y)>1.3f)continue;
                float facing=Vector3.Dot(forward,delta/distance);
                float score=(1-distance/3.5f)*Mathf.Clamp01((facing+.1f)/1.1f);
                if(score>best){best=score;result=p;}
            }
            return best>.08f&&!Physics.Linecast(eye,result,Mask,QueryTriggerInteraction.Ignore)?result:Vector3.zero;
        }
        public Vector3 ConversationFocus(CampaignTownMotion actor){float nearest=4.5f;Vector3 focus=Vector3.zero;foreach(var other in crowd)if(other&&other!=actor&&other.isActiveAndEnabled){float d=Flat(other.transform.position-actor.transform.position).sqrMagnitude;if(d<nearest&&d>.30f){nearest=d;focus=other.Head?other.Head.position:other.transform.position+Vector3.up*1.55f;}}return focus;}
        public bool CrowdClear(CampaignTownMotion owner,Vector3 point){
            foreach(var other in crowd)if(other&&other!=owner&&other.isActiveAndEnabled&&Mathf.Abs(other.transform.position.y-point.y)<1f&&Flat(other.transform.position-point).sqrMagnitude<.58f*.58f){
                if(!owner||Flat(other.transform.position-point).sqrMagnitude<=Flat(other.transform.position-owner.transform.position).sqrMagnitude+.0001f)return false;
            }
            if(chapter&&chapter.Player&&chapter.Player.HeadTransform){
                Vector3 eye=chapter.Player.HeadTransform.position;
                if(Mathf.Abs(eye.y-point.y)<2.3f&&Flat(eye-point).sqrMagnitude<.68f*.68f&&(!owner||Flat(eye-point).sqrMagnitude<=Flat(eye-owner.transform.position).sqrMagnitude+.0001f))return false;
            }return true;
        }
        bool Sample(Vector3 p,out Vector3 floor){floor=p;float baseY=CampaignWorld.FrontierHeight(p.x,p.z);if(!CampaignWorld.FrontierContains(p,-.30f))return false;
            if(!Physics.Raycast(new Vector3(p.x,baseY+.68f,p.z),Vector3.down,out var hit,.90f,Mask,QueryTriggerInteraction.Ignore)||hit.rigidbody||hit.normal.y<.68f||Mathf.Abs(hit.point.y-baseY)>.26f)return false;
            floor=hit.point;return !Physics.CheckCapsule(floor+Vector3.up*.35f,floor+Vector3.up*1.52f,Radius,Mask,QueryTriggerInteraction.Ignore);
        }
        public bool Segment(Vector3 a,Vector3 b){Vector3 d=Flat(b-a);float len=d.magnitude;if(len<.03f)return true;Vector3 dir=d/len;
            if(Mathf.Abs(a.y-b.y)>.29f)return false;
            return !Physics.SphereCast(a+Vector3.up*.39f,Radius,dir,out _,len,Mask,QueryTriggerInteraction.Ignore)&&!Physics.SphereCast(a+Vector3.up*1.20f,Radius,dir,out _,len,Mask,QueryTriggerInteraction.Ignore);
        }
        bool Edge(int a,int b){long key=((long)Mathf.Min(a,b)<<32)|(uint)Mathf.Max(a,b);float now=Time.unscaledTime;if(edgeCache.TryGetValue(key,out var cached)&&now-cached.time<10f)return cached.open;bool open=Segment(positions[a],positions[b]);if(edgeCache.Count>42000)edgeCache.Clear();edgeCache[key]=(open,now);return open;}
        public bool TrySpawn(Vector3 requested,out Vector3 floor){
            for(int ring=0;ring<=4;ring++)for(int i=0;i<(ring==0?1:12);i++){float angle=i*Mathf.PI/6;Vector3 p=requested+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*ring*.45f;if(Sample(p,out floor)&&CrowdClear(null,floor))return true;}
            floor=requested;return false;
        }
        int Index(int x,int z)=>z*width+x;
        Vector3 Point(int i)=>new Vector3(bounds.xMin+i%width*Cell,0,bounds.yMin+i/width*Cell);
        bool Valid(int i){if(i<0||i>=positions.Length)return false;if(Time.unscaledTime-checkedAt[i]>20f){walkable[i]=Sample(Point(i),out positions[i]);checkedAt[i]=Time.unscaledTime;}return walkable[i];}
        int Nearest(Vector3 p,bool fromActor){int x=Mathf.Clamp(Mathf.RoundToInt((p.x-bounds.xMin)/Cell),0,width-1),z=Mathf.Clamp(Mathf.RoundToInt((p.z-bounds.yMin)/Cell),0,height-1);int best=-1;float score=float.PositiveInfinity;
            for(int dz=-2;dz<=2;dz++)for(int dx=-2;dx<=2;dx++){int nx=x+dx,nz=z+dz;if(nx<0||nx>=width||nz<0||nz>=height)continue;int i=Index(nx,nz);float d=Flat(Point(i)-p).sqrMagnitude;if(d>=score||!Valid(i)||fromActor&&!Segment(p,positions[i]))continue;best=i;score=d;}return best;}
        public void Request(CampaignTownMotion actor,Vector3 from,Vector3 to,Action<List<Vector3>> done){if(!actor||requests.Count>=64){done(null);return;}requests.Enqueue(new RequestData{owner=actor,from=from,to=to,done=done});}
        void Complete(List<Vector3> result){var req=job.request;job=null;if(req.owner&&req.owner.isActiveAndEnabled)req.done(result);}
        float Heuristic(int a,int b)=>Vector2.Distance(new Vector2(a%width,a/width),new Vector2(b%width,b/width));
        void Update(){if(Paused||!Application.isFocused||positions==null)return;
            long tick=System.Diagnostics.Stopwatch.GetTimestamp(),limit=Math.Max(1,System.Diagnostics.Stopwatch.Frequency/700);
            if(job==null){if(requests.Count==0)return;var req=requests.Dequeue();if(!req.owner||!req.owner.isActiveAndEnabled)return;req.from=req.owner.transform.position;
                int start=Nearest(req.from,true),goal=Nearest(req.to,false);if(start<0||goal<0){req.done(null);return;}
                job=new Job{request=req,start=start,goal=goal,cost=new float[positions.Length],parent=new int[positions.Length],closed=new bool[positions.Length]};for(int i=0;i<positions.Length;i++){job.cost[i]=float.PositiveInfinity;job.parent[i]=-1;}job.cost[start]=0;job.open.Add((Heuristic(start,goal),start));}
            if(!job.request.owner||!job.request.owner.isActiveAndEnabled){job=null;return;}
            for(int budget=0;budget<ExpansionBudget&&job!=null&&(budget==0||System.Diagnostics.Stopwatch.GetTimestamp()-tick<limit);budget++){
                if(job.open.Count==0||job.expanded>=MaxExpansions){Complete(null);break;}
                var item=job.open.Min;job.open.Remove(item);int here=item.Item2;if(job.closed[here])continue;job.closed[here]=true;job.expanded++;
                if(here==job.goal){var result=new List<Vector3>();for(int i=here;i>=0;i=job.parent[i]){result.Add(positions[i]);if(i==job.start)break;}result.Reverse();if(Sample(job.request.to,out var exact)&&Segment(result[result.Count-1],exact))result.Add(exact);Complete(result);break;}
                int x=here%width,z=here/width;
                for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++){
                    if(dx==0&&dz==0)continue;int nx=x+dx,nz=z+dz;if(nx<0||nx>=width||nz<0||nz>=height)continue;int next=Index(nx,nz);if(job.closed[next]||!Valid(next))continue;
                    if(dx!=0&&dz!=0&&(!Valid(Index(nx,z))||!Valid(Index(x,nz))))continue;
                    if(!Edge(here,next))continue;
                    float cost=job.cost[here]+(dx!=0&&dz!=0?1.414214f:1f);if(cost>=job.cost[next])continue;
                    if(!float.IsPositiveInfinity(job.cost[next]))job.open.Remove((job.cost[next]+Heuristic(next,job.goal),next));job.cost[next]=cost;job.parent[next]=here;job.open.Add((cost+Heuristic(next,job.goal),next));
                }
            }
        }
    }
}
