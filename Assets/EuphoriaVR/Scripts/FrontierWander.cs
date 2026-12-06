using System.Collections.Generic;
using UnityEngine;
namespace EuphoriaVR {
    // Deliberate destinations, pauses, personality-driven idles and safe yielding.
    public sealed class FrontierWander:MonoBehaviour {
        FrontierNavigation navigation;CampaignTownMotion motion;System.Random rng;
        readonly List<Vector3> route=new();int waypoint,destination=-1,variant;float until,blockedTime,lastDistance=float.PositiveInfinity,detourUntil;bool walking;Vector3 detour;
        readonly Collider[] overlap=new Collider[24];readonly RaycastHit[] hits=new RaycastHit[24];
        public void Setup(FrontierNavigation nav,int slot,int style){navigation=nav;variant=style;rng=new System.Random(137+slot*7919);motion=GetComponent<CampaignTownMotion>();motion.Wander=this;until=Time.time+(float)rng.NextDouble()*3f+1;}
        void OnEnable(){walking=false;route.Clear();if(motion)motion.StopPursuit();}
        bool Own(Collider c)=>c&&c.transform.IsChildOf(transform);
        public bool ClearMove(Vector3 delta){
            delta.y=0;if(delta.sqrMagnitude<.000001f)return true;
            Vector3 p=transform.position,dir=delta.normalized;float radius=.32f;
            int count=Physics.CapsuleCastNonAlloc(p+Vector3.up*.37f,p+Vector3.up*1.44f,radius,dir,hits,delta.magnitude+.035f,~0,QueryTriggerInteraction.Ignore);
            if(count==hits.Length)return false;
            for(int i=0;i<count;i++)if(hits[i].collider&&!Own(hits[i].collider)&&hits[i].normal.y<.55f)return false;
            Vector3 q=p+delta;
            count=Physics.OverlapCapsuleNonAlloc(q+Vector3.up*.38f,q+Vector3.up*1.44f,radius,overlap,~0,QueryTriggerInteraction.Ignore);
            if(count==overlap.Length)return false;
            for(int i=0;i<count;i++)if(overlap[i]&&!Own(overlap[i]))return false;
            return Physics.Raycast(q+Vector3.up*.30f,Vector3.down,out var ground,.57f,~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer)),QueryTriggerInteraction.Ignore)&&ground.normal.y>.60f&&!ground.rigidbody;
        }
        public bool ClearGesture(Vector3 shoulder,Vector3 wrist){
            Vector3 d=wrist-shoulder;if(d.sqrMagnitude<.001f)return true;
            int n=Physics.SphereCastNonAlloc(shoulder,.065f,d.normalized,hits,d.magnitude,~0,QueryTriggerInteraction.Ignore);
            if(n==hits.Length)return false;for(int i=0;i<n;i++)if(hits[i].collider&&!Own(hits[i].collider))return false;return true;
        }
        void Rest(float seconds){
            walking=false;route.Clear();detourUntil=0;motion.StopPursuit();until=Time.time+seconds;
            // Beard scratch only on the three bearded variants. All others get varied ordinary idles.
            int choice=rng.Next(variant<3?5:4);if(variant>=3)choice++;
            motion.SetIdleGesture((CampaignTownMotion.IdleGesture)(choice+1),seconds);
        }
        void Update(){
            if(navigation==null||!motion||!Application.isFocused||Time.timeScale<=0)return;
            if(!walking){if(Time.time<until)return;motion.SetIdleGesture(CampaignTownMotion.IdleGesture.None,0);
                if(!navigation.Plan(transform.position,destination,rng,route,out int next)){Rest(2f);return;}
                destination=next;waypoint=0;walking=true;blockedTime=0;detourUntil=0;lastDistance=float.PositiveInfinity;
            }
            while(waypoint<route.Count&&Vector3.ProjectOnPlane(route[waypoint]-transform.position,Vector3.up).magnitude<.28f){waypoint++;lastDistance=float.PositiveInfinity;blockedTime=0;}
            if(waypoint>=route.Count){Rest(3f+(float)rng.NextDouble()*6f);return;}
            Vector3 delta=Vector3.ProjectOnPlane(route[waypoint]-transform.position,Vector3.up);
            float distance=delta.magnitude;
            if(distance<lastDistance-.035f){lastDistance=distance;blockedTime=0;}else blockedTime+=Time.deltaTime;
            if(blockedTime>2.4f){Rest(1.1f+(float)rng.NextDouble()*2f);return;}
            if(Time.time<detourUntil){Vector3 side=Vector3.ProjectOnPlane(detour-transform.position,Vector3.up);if(side.magnitude>.13f&&ClearMove(side.normalized*.16f)){motion.Pursue(detour,.55f,.10f);return;}detourUntil=0;}
            if(!ClearMove(delta.normalized*.16f)){
                Vector3 right=Vector3.Cross(Vector3.up,delta.normalized);float preferred=variant%2==0?1f:-1f;
                for(int i=0;i<2;i++){Vector3 step=right*(i==0?preferred:-preferred)*.55f+delta.normalized*.14f;
                    if(ClearMove(step)){detour=transform.position+step;detourUntil=Time.time+1.35f;motion.Pursue(detour,.55f,.10f);return;}}
                motion.StopPursuit();return;
            }
            motion.Pursue(route[waypoint],variant==0?.77f:variant==2?.73f:variant==4?.98f:.88f,.12f);
        }
    }
}
