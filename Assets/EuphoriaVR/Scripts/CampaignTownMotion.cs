using UnityEngine;
namespace EuphoriaVR {
    public sealed class CampaignTownMotion:MonoBehaviour{
        public readonly Transform[] Legs=new Transform[2],Boots=new Transform[2],Arms=new Transform[2],Hands=new Transform[2];
        public Transform Head;public bool Continuous{get;private set;}
        readonly Transform[] upperLeg=new Transform[2],shin=new Transform[2],foot=new Transform[2],upperArm=new Transform[2],forearm=new Transform[2],hand=new Transform[2];
        Transform hips,chest;Vector3 last;float cycle;bool ready;float speedSmooth;
        bool stroll,towardEnd;Vector3 start,end;float waitUntil;float idlePhase;
        public void SetStroll(Vector3 destination){start=transform.position;end=destination;towardEnd=true;stroll=true;waitUntil=Time.unscaledTime+1.4f+Mathf.Abs(start.x)*.25f;idlePhase=Mathf.Abs(start.x*3+start.z);}
        void WalkRoute(float dt){
            if(!stroll||Time.unscaledTime<waitUntil||!Application.isFocused)return;
            Vector3 goal=towardEnd?end:start;Vector3 d=goal-transform.position;d.y=0;
            if(d.sqrMagnitude<.025f){towardEnd=!towardEnd;waitUntil=Time.unscaledTime+2.3f;return;}
            Vector3 direction=d.normalized;float distance=Mathf.Min(d.magnitude,dt*.57f);
            int mask=~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer));
            var camera=Camera.main;if(camera&&Vector3.ProjectOnPlane(camera.transform.position-transform.position,Vector3.up).sqrMagnitude<.65f){waitUntil=Time.unscaledTime+.65f;return;}
            if(!Physics.SphereCast(transform.position+Vector3.up*.65f,.21f,direction,out _,distance+.08f,mask,QueryTriggerInteraction.Ignore)){
                transform.position+=direction*distance;transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(Continuous?direction:-direction),dt*115);
            }else{towardEnd=!towardEnd;waitUntil=Time.unscaledTime+1.6f;}
        }
        Transform Bone(string n,Vector3 a,Vector3 b,bool isFoot=false){
            var t=new GameObject(n).transform;t.SetParent(transform,false);Segment(t,a,b,isFoot);return t;
        }
        static void Segment(Transform t,Vector3 a,Vector3 b,bool isFoot=false){
            t.localPosition=(a+b)*.5f;t.localRotation=Quaternion.FromToRotation(Vector3.up,isFoot?Vector3.forward:(b-a).normalized);
        }
        public bool BuildContinuous(Color jacket,string role="Rider"){
            hips=Bone("Pelvis",new Vector3(0,.89f,0),new Vector3(0,1.11f,0));
            chest=Bone("Chest",new Vector3(0,1.11f,0),new Vector3(0,1.47f,0));
            Head=Bone("Head",new Vector3(0,1.47f,0),new Vector3(0,1.79f,0));
            for(int i=0;i<2;i++){
                float s=i==0?-1:1;string prefix=i==0?"Left ":"Right ";
                Vector3 shoulder=new Vector3(s*.19f,1.43f,0),elbow=new Vector3(s*.33f,1.16f,0),wrist=new Vector3(s*.36f,.91f,.025f);
                Vector3 hip=new Vector3(s*.11f,.96f,0),knee=new Vector3(s*.13f,.53f,.015f),ankle=new Vector3(s*.14f,.10f,0);
                upperArm[i]=Bone(prefix+"Upper Arm",shoulder,elbow);forearm[i]=Bone(prefix+"Forearm",elbow,wrist);hand[i]=Bone(prefix+"Hand",wrist,wrist+new Vector3(0,-.15f,.02f));
                upperLeg[i]=Bone(prefix+"Thigh",hip,knee);shin[i]=Bone(prefix+"Shin",knee,ankle);foot[i]=Bone(prefix+"Foot",ankle,new Vector3(s*.14f,.085f,.19f),true);
            }
            Continuous=EuphoriaSmoothHuman.Attach(transform,transform.position,false,true,role);
            if(Continuous){var skin=GetComponentInChildren<EuphoriaSmoothHuman>();if(skin)skin.SetWesternPalette(false,false,jacket);}
            else {foreach(Transform t in transform)if(t.name!="Soft ambient contact")t.gameObject.SetActive(false);Head=null;}
            return Continuous;
        }
        void LateUpdate(){
            if(!ready){last=transform.position;ready=true;return;}
            float dt=Mathf.Clamp(Time.unscaledDeltaTime,.001f,.05f);WalkRoute(dt);float speed=Vector3.ProjectOnPlane(transform.position-last,Vector3.up).magnitude/dt;last=transform.position;
            speedSmooth=Mathf.Lerp(speedSmooth,speed,1-Mathf.Exp(-dt*10));float amount=Mathf.Clamp01(speedSmooth/1.5f);cycle+=dt*Mathf.Lerp(1.6f,8.5f,amount);
            if(Continuous){
                float bob=Mathf.Sin(cycle*2)*.018f*amount+Mathf.Sin(Time.time*1.9f+idlePhase)*.006f;
                float weightShift=Mathf.Sin(Time.time*.73f+idlePhase)*.014f*(1-amount);
                hips.localPosition=new Vector3(weightShift,1+bob,0);chest.localPosition=new Vector3(weightShift*.65f,1.29f+bob,0);Head.localPosition=Vector3.up*(1.63f+bob);
                for(int i=0;i<2;i++){
                    float s=i==0?-1:1,wave=Mathf.Sin(cycle+i*Mathf.PI),lift=Mathf.Max(0,wave)*.12f*amount;
                    Vector3 h=new Vector3(s*.11f+weightShift,.96f+bob,0),a=new Vector3(s*.14f,.10f+lift,wave*.22f*amount);
                    Vector3 k=(h+a)*.5f+Vector3.forward*(.035f+lift*.75f);
                    Segment(upperLeg[i],h,k);Segment(shin[i],k,a);Segment(foot[i],a,a+new Vector3(0,-.015f,.19f),true);
                    Vector3 shoulder=new Vector3(s*.19f,1.43f+bob,0),elbow=new Vector3(s*.26f,1.16f+bob,-wave*.12f*amount),wrist=new Vector3(s*.28f,.91f+bob,-wave*.24f*amount+.04f);
                    Segment(upperArm[i],shoulder,elbow);Segment(forearm[i],elbow,wrist);Segment(hand[i],wrist,wrist+new Vector3(0,-.13f,.025f));
                }
                return;
            }
            for(int i=0;i<2;i++){if(!Legs[i]||!Boots[i]||!Arms[i]||!Hands[i])continue;float s=i==0?-1:1;float wave=Mathf.Sin(cycle+i*Mathf.PI);
                Legs[i].localRotation=Quaternion.Euler(wave*20*amount,0,0);
                Boots[i].localPosition=new Vector3(s*.105f,.13f+Mathf.Max(0,wave)*.085f*amount,-.035f+wave*.16f*amount);
                Arms[i].localRotation=Quaternion.Euler(-wave*18*amount+Mathf.Sin(cycle)*1.5f,0,s*9);
                Hands[i].localPosition=new Vector3(s*.25f,.84f,-wave*.10f*amount);
            }
        }
    }
}
