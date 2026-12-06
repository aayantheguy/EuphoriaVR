using System.Collections.Generic;
using UnityEngine;
namespace EuphoriaVR {
    // Pose owner for non-physical civilians: grounded step targets, stable limb frames, upper-body activity layers.
    public sealed class CampaignTownMotion:MonoBehaviour {
        public enum Activity { Idle,Talk,Read,Clerk,Stable,Seated }
        public enum IdleGesture { None,BeardScratch,CrossArms,Belt,Stretch,Hat }
        public FrontierWander Wander{get;set;}
        IdleGesture idleGesture;float idleStarted,idleEnds;
        public void SetIdleGesture(IdleGesture value,float seconds){idleGesture=value;idleStarted=Time.time;idleEnds=Time.time+Mathf.Max(0,seconds);}
        public float IdleGestureWeight=>idleGesture==IdleGesture.None?0:Mathf.SmoothStep(0,1,Mathf.Min(Mathf.Clamp01((Time.time-idleStarted)/.50f),Mathf.Clamp01((idleEnds-Time.time)/.55f)));
        public IdleGesture CurrentGesture=>idleGesture;
        public readonly Transform[] Legs=new Transform[2],Boots=new Transform[2],Arms=new Transform[2],Hands=new Transform[2];
        public Transform Head;public bool Continuous{get;private set;}
        readonly Transform[] upperLeg=new Transform[2],shin=new Transform[2],foot=new Transform[2],upperArm=new Transform[2],forearm=new Transform[2],hand=new Transform[2];
        readonly Vector3[] planted=new Vector3[2];readonly Quaternion[] plantRotation=new Quaternion[2];
        readonly Dictionary<Transform,Quaternion> corrections=new();
        Transform hips,chest;EuphoriaSmoothHuman skin;Camera viewer;CampaignApprovedActor.MotionLayer motionLayer;float speechUntil;
        Vector3 start,end,velocity,lastPosition,stepStart,stepEnd,gesturePoint,activityFocus;
        Quaternion stepStartRotation,stepEndRotation;Activity activity;
        float waitUntil,idlePhase,stepAge,stepDuration,gestureUntil,gestureStarted,smoothHeadYaw,smoothHeadPitch,activityWeight,elapsedFar;
        bool ready,stroll,towardEnd,externalDrive;float driveSpeed,driveStop=1.6f;Vector3 driveGoal;int stepping=-1,lastStep=1;
        static readonly int TerrainMask=~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer));
        public void SpeakFor(float seconds){speechUntil=Time.time+Mathf.Max(0,seconds);}
        public void SetActivity(Activity value,Vector3 focus=default){activity=value;activityFocus=focus;}
        public Transform GripHand(int i)=>i>=0&&i<2?(Continuous?hand[i]:Hands[i]):null;
        public void PresentAt(Vector3 point){gesturePoint=point;gestureStarted=Time.time;gestureUntil=Time.time+1.6f;}
        public void Pursue(Vector3 goal,float speed,float stop=1.6f){externalDrive=true;stroll=false;driveGoal=goal;driveSpeed=Mathf.Clamp(speed,0,2.1f);driveStop=Mathf.Clamp(stop,.10f,2f);}
        public void StopPursuit(){externalDrive=false;driveSpeed=0;velocity=Vector3.zero;}
        public void SetStroll(Vector3 destination){
            externalDrive=false;
            start=transform.position;end=destination;towardEnd=true;stroll=true;
            waitUntil=Time.time+1.2f+Mathf.Abs(start.x)*.18f;
        }
        static Vector3 Flat(Vector3 v)=>Vector3.ProjectOnPlane(v,Vector3.up);
        static Quaternion Frame(Vector3 direction,Vector3 reference){
            Vector3 y=direction.normalized;if(y.sqrMagnitude<.001f)return Quaternion.identity;
            Vector3 z=Vector3.ProjectOnPlane(reference,y);
            if(z.sqrMagnitude<.001f)z=Vector3.ProjectOnPlane(Mathf.Abs(y.x)<.8f?Vector3.right:Vector3.forward,y);
            return Quaternion.LookRotation(z.normalized,y);
        }
        Transform Bone(string name,Vector3 a,Vector3 b,bool isFoot=false){
            var t=new GameObject(name).transform;t.SetParent(transform,false);
            Vector3 dir=isFoot?Vector3.forward:b-a;
            t.localPosition=(a+b)*.5f;t.localRotation=Quaternion.FromToRotation(Vector3.up,dir);
            Vector3 reference=name.EndsWith("Thigh")||name.EndsWith("Shin")||isFoot?Vector3.right:Vector3.forward;
            corrections[t]=Quaternion.Inverse(Frame(dir,reference))*t.localRotation;return t;
        }
        void Segment(Transform t,Vector3 a,Vector3 b,Vector3 reference){
            Vector3 dir=b-a;t.localPosition=(a+b)*.5f;t.localRotation=Frame(dir,reference)*corrections[t];
        }
        static Vector3 Bend(Vector3 root,ref Vector3 end,float a,float b,Vector3 pole){
            Vector3 delta=end-root;Vector3 axis=delta.sqrMagnitude>.00001f?delta.normalized:Vector3.down;
            float d=Mathf.Clamp(delta.magnitude,Mathf.Abs(a-b)+.015f,a+b-.004f);end=root+axis*d;
            float x=(a*a-b*b+d*d)/(2*d),y=Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
            Vector3 n=Vector3.ProjectOnPlane(pole,axis);if(n.sqrMagnitude<.001f)n=Vector3.ProjectOnPlane(Vector3.right,axis);
            if(n.sqrMagnitude<.001f)n=Vector3.ProjectOnPlane(Vector3.forward,axis);
            return root+axis*x+n.normalized*y;
        }
        public bool BuildContinuous(Color jacket,string role="Rider"){
            hips=Bone("Pelvis",new Vector3(0,.89f,0),new Vector3(0,1.11f,0));
            chest=Bone("Chest",new Vector3(0,1.11f,0),new Vector3(0,1.47f,0));
            Head=Bone("Head",new Vector3(0,1.47f,0),new Vector3(0,1.79f,0));
            for(int i=0;i<2;i++){
                float s=i==0?-1:1;string p=i==0?"Left ":"Right ";
                Vector3 shoulder=new Vector3(s*.19f,1.43f,0),elbow=new Vector3(s*.33f,1.16f,0),wrist=new Vector3(s*.36f,.91f,.025f);
                Vector3 hip=new Vector3(s*.11f,.96f,0),knee=new Vector3(s*.13f,.53f,.015f),ankle=new Vector3(s*.14f,.10f,0);
                upperArm[i]=Bone(p+"Upper Arm",shoulder,elbow);forearm[i]=Bone(p+"Forearm",elbow,wrist);hand[i]=Bone(p+"Hand",wrist,wrist+new Vector3(0,-.15f,.02f));
                upperLeg[i]=Bone(p+"Thigh",hip,knee);shin[i]=Bone(p+"Shin",knee,ankle);foot[i]=Bone(p+"Foot",ankle,ankle+new Vector3(0,-.015f,.19f),true);
            }
            var bank=CampaignApprovedActor.LoadMotion(FrontierCastSkin.RoleId(role)>=0&&role!="Clerk"?"Rider":role);if(bank!=null)motionLayer=new CampaignApprovedActor.MotionLayer(bank);
            Continuous=EuphoriaSmoothHuman.Attach(transform,transform.position,false,true,role);
            if(Continuous){skin=GetComponentInChildren<EuphoriaSmoothHuman>();if(skin)skin.SetWesternPalette(false,false,jacket);}
            else{foreach(Transform t in transform)if(t.name!="Soft ambient contact")t.gameObject.SetActive(false);Head=null;}
            idlePhase=Mathf.Abs(transform.position.x*3.7f+transform.position.z*2.1f);
            return Continuous;
        }
        bool TryFootGoal(int i,out Vector3 p){
            float s=i==0?-1:1;p=transform.TransformPoint(new Vector3(s*.14f,.10f,0))+Vector3.ClampMagnitude(velocity*.15f,.28f);
            if(!Physics.Raycast(p+Vector3.up*.30f,Vector3.down,out var hit,.65f,TerrainMask,QueryTriggerInteraction.Ignore)||hit.rigidbody||hit.normal.y<=.6f)return false;
            p.y=hit.point.y+.10f;return true;
        }
        Vector3 FootGoal(int i){TryFootGoal(i,out var p);return p;}
        // Yaw is released by lifting a foot, rather than letting a stationary actor spin on both soles.
        void TurnTowards(Vector3 direction,float maxAngle){
            Quaternion candidate=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(direction),maxAngle);
            if(Continuous&&ready){
                for(int i=0;i<2;i++){
                    if(i==stepping)continue;
                    float before=Quaternion.Angle(plantRotation[i],transform.rotation),after=Quaternion.Angle(plantRotation[i],candidate);
                    if(after>52f&&after>before)return;
                }
            }
            transform.rotation=candidate;
        }
        Vector3 MotionOffset(int bone,int relative,float limit){
            if(motionLayer==null||!motionLayer.Pose(bone,out var p,out _)||!motionLayer.Pose(relative,out var origin,out _))return Vector3.zero;
            return Vector3.ClampMagnitude(p-origin,limit);
        }
        Quaternion MotionRotation(int bone,float limit){
            return motionLayer!=null&&motionLayer.Pose(bone,out _,out var q)?Quaternion.RotateTowards(Quaternion.identity,q,limit):Quaternion.identity;
        }
        void PlantAll(){
            for(int i=0;i<2;i++){planted[i]=FootGoal(i);plantRotation[i]=transform.rotation;}stepping=-1;lastPosition=transform.position;ready=true;
        }
        void Route(float dt){
            Vector3 desired=Vector3.zero;
            if(externalDrive){
                Vector3 d=Flat(driveGoal-transform.position);if(d.sqrMagnitude>.0025f){Vector3 dir=d.normalized;TurnTowards(Continuous?dir:-dir,dt*145f);
                    if(Vector3.Angle(Continuous?transform.forward:-transform.forward,dir)<38f)desired=dir*Mathf.Min(driveSpeed,Mathf.Max(0,d.magnitude-driveStop)*2.1f);}
            }else if(stroll&&Time.time>=waitUntil&&Application.isFocused){
                Vector3 goal=towardEnd?end:start;Vector3 d=Flat(goal-transform.position);
                if(d.magnitude<.14f){towardEnd=!towardEnd;waitUntil=Time.time+2.2f+Mathf.Sin(idlePhase)*.5f;}
                else {
                    Vector3 dir=d.normalized;
                    float yaw=Vector3.Angle(transform.forward,dir);
                    TurnTowards(dir,dt*105f);
                    if(yaw<38f){
                        bool occupied=viewer&&Flat(viewer.transform.position-transform.position).sqrMagnitude<.75f;
                        bool blocked=Physics.SphereCast(transform.position+Vector3.up*.62f,.21f,dir,out _,.34f,TerrainMask,QueryTriggerInteraction.Ignore);
                        if(!occupied&&!blocked)desired=dir*Mathf.Min(.78f,d.magnitude*1.7f);
                        else{waitUntil=Time.time+.65f;if(blocked){towardEnd=!towardEnd;waitUntil=Time.time+1.4f;}}
                    }
                }
            }
            velocity=Vector3.MoveTowards(velocity,desired,dt*(desired.sqrMagnitude>velocity.sqrMagnitude?1.55f:2.65f));
            Vector3 delta=velocity*dt;
            // A blocked step must not leave its supporting leg behind as the root continues its route.
            if(Continuous&&ready&&delta.sqrMagnitude>.000001f){
                for(int i=0;i<2;i++){
                    if(i==stepping)continue;
                    Vector3 hip=transform.TransformPoint(new Vector3(i==0?-.11f:.11f,0,0));
                    float before=Flat(hip-planted[i]).magnitude,after=Flat(hip+delta-planted[i]).magnitude;
                    if(after>.38f&&after>before){delta=Vector3.zero;velocity=Vector3.zero;break;}
                }
            }
            if(delta.sqrMagnitude>.000001f&&(Wander?Wander.ClearMove(delta):!Physics.SphereCast(transform.position+Vector3.up*.62f,.21f,delta.normalized,out _,delta.magnitude+.05f,TerrainMask,QueryTriggerInteraction.Ignore)))transform.position+=delta;
            else if(delta.sqrMagnitude>.000001f)velocity=Vector3.zero;
        }
        void Feet(float dt){
            if(stepping>=0){
                stepAge+=dt;float t=Mathf.Clamp01(stepAge/stepDuration);float ease=t*t*(3-2*t);
                planted[stepping]=Vector3.Lerp(stepStart,stepEnd,ease)+Vector3.up*Mathf.Sin(t*Mathf.PI)*Mathf.Lerp(.045f,.105f,Mathf.Clamp01(velocity.magnitude));
                plantRotation[stepping]=Quaternion.Slerp(stepStartRotation,stepEndRotation,ease);
                if(t>=1){planted[stepping]=stepEnd;plantRotation[stepping]=stepEndRotation;lastStep=stepping;stepping=-1;}
            }
            if(stepping>=0)return;
            int chosen=-1;float error=.105f;Vector3 chosenGoal=Vector3.zero;
            for(int i=0;i<2;i++){
                if(!TryFootGoal(i,out var g))continue;
                Vector3 travel=Flat(g-planted[i]);
                if(Mathf.Abs(g.y-planted[i].y)>.22f||travel.magnitude>.55f)continue;
                if(travel.sqrMagnitude>.0025f&&Physics.SphereCast(planted[i]+Vector3.up*.12f,.055f,travel.normalized,out _,travel.magnitude,TerrainMask,QueryTriggerInteraction.Ignore))continue;
                float e=travel.magnitude+Mathf.Min(.16f,Quaternion.Angle(plantRotation[i],transform.rotation)*.004f);
                if(i!=lastStep)e+=.012f;if(e>error){error=e;chosen=i;chosenGoal=g;}
            }
            if(chosen>=0){stepping=chosen;stepAge=0;stepDuration=Mathf.Lerp(.38f,.19f,Mathf.Clamp01(velocity.magnitude/1.8f));stepStart=planted[chosen];stepEnd=chosenGoal;stepStartRotation=plantRotation[chosen];stepEndRotation=Quaternion.RotateTowards(stepStartRotation,transform.rotation,48f);}
        }
        void LateUpdate(){
            if(!Application.isFocused||Time.deltaTime<=0f)return;
            if(!viewer)viewer=Camera.main;if(!ready){PlantAll();return;}
            float dt=Mathf.Min(Time.deltaTime,.05f);float dist=viewer?(viewer.transform.position-transform.position).sqrMagnitude:0;
            if(dist>225f&&activity!=Activity.Clerk){elapsedFar+=dt;if(elapsedFar<.10f)return;dt=Mathf.Min(elapsedFar,.14f);elapsedFar=0;}else elapsedFar=0;
            if(!Application.isFocused)return;
            if(Flat(transform.position-lastPosition).sqrMagnitude>.7f)PlantAll();
            Route(dt);Feet(dt);lastPosition=transform.position;
            float speed=velocity.magnitude,t=Time.time+idlePhase,walk=Mathf.Clamp01(speed/.78f);
            bool speaking=Time.time<speechUntil||activity==Activity.Talk;
            string clip=speed>1.1f?"Run":speed>.11f||stepping>=0?"Walk":speaking?(activity==Activity.Clerk?"Talk_Explain":"Talk_Calm"):activity==Activity.Stable?"Idle_Alert":activity==Activity.Read?"Idle_Weight_Shift":"Idle_Relaxed";
            if(motionLayer!=null)motionLayer.Tick(clip,dt,speed>.11f?Mathf.Clamp(speed/.78f,.55f,1.45f):1f);
            float desiredActivity=speed<.1f?1f:0f;activityWeight=Mathf.MoveTowards(activityWeight,desiredActivity,dt*2f);
            float present=Time.time<gestureUntil?Mathf.SmoothStep(0,1,Mathf.Min(Mathf.Clamp01((Time.time-gestureStarted)/.28f),Mathf.Clamp01((gestureUntil-Time.time)/.4f))):0;
            float seated=activity==Activity.Seated?activityWeight:0;
            float shift=Mathf.Sin(t*.73f)*.012f*(1-walk);float bob=Mathf.Sin(t*2.1f)*.005f+(stepping>=0?Mathf.Sin(Mathf.Clamp01(stepAge/Mathf.Max(stepDuration,.1f))*Mathf.PI):0)*.013f*walk;
            if(Continuous){
                float stride=stepping>=0?Mathf.Sin(Mathf.Clamp01(stepAge/stepDuration)*Mathf.PI)*(stepping==0?-1f:1f):0;
                float idle=IdleGestureWeight*(1-walk)*(1-present),gestureTime=Time.time-idleStarted;
                float bodyMotion=(1-seated)*(1-present*.6f)*(1-idle*.65f);
                Vector3 sourceHip=Vector3.zero;
                if(motionLayer!=null&&motionLayer.Pose(0,out var hp,out _))sourceHip=Vector3.ClampMagnitude(hp,.035f)*(.42f*bodyMotion);
                Vector3 hipOffset=new Vector3(shift+stride*.014f*walk,1+bob-.43f*seated,0)+sourceHip;
                hips.localPosition=hipOffset;
                hips.localRotation=Quaternion.Euler(0,stride*5f*walk,-stride*3f*walk)*Quaternion.Slerp(Quaternion.identity,MotionRotation(0,9f),bodyMotion*.55f);
                Vector3 upperOffset=hipOffset+new Vector3(-shift*.4f,.29f,present*.13f)+MotionOffset(1,0,.035f)*bodyMotion*.4f;
                chest.localPosition=upperOffset;
                chest.localRotation=Quaternion.Euler(present*12f+Mathf.Sin(t*1.8f)*1.1f,-stride*6f*walk+Mathf.Sin(t*.87f)*2.2f,shift*75f+stride*2f*walk)
                    *Quaternion.Slerp(Quaternion.identity,MotionRotation(1,18f),.55f*bodyMotion);
                Head.localPosition=upperOffset+chest.localRotation*new Vector3(0,.34f,present*.02f)+MotionOffset(2,1,.025f)*bodyMotion*.3f;
                Vector3 focus=activityFocus;
                if(viewer&&dist<13f)focus=viewer.transform.position;
                if(focus==Vector3.zero)focus=transform.position+transform.forward*3f+Vector3.up*1.5f;
                Vector3 local=transform.InverseTransformDirection(focus-Head.position);
                float yaw=Mathf.Clamp(Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg,-48,48),pitch=Mathf.Clamp(-Mathf.Atan2(local.y,Mathf.Max(.12f,new Vector2(local.x,local.z).magnitude))*Mathf.Rad2Deg,-15,17);
                smoothHeadYaw=Mathf.Lerp(smoothHeadYaw,yaw,1-Mathf.Exp(-dt*3));smoothHeadPitch=Mathf.Lerp(smoothHeadPitch,pitch,1-Mathf.Exp(-dt*3));
                Head.localRotation=Quaternion.Euler(smoothHeadPitch+(idleGesture==IdleGesture.Hat?7f*idle:0),smoothHeadYaw,Mathf.Sin(t*.66f)*1.2f+(idleGesture==IdleGesture.BeardScratch?4f*idle:0));
                Head.localRotation=Head.localRotation*Quaternion.Slerp(Quaternion.identity,MotionRotation(2,12f),.35f*bodyMotion);
                for(int i=0;i<2;i++){
                    float s=i==0?-1:1;
                    Vector3 h=hips.localPosition+hips.localRotation*new Vector3(s*.11f,-.04f,0),a=transform.InverseTransformPoint(planted[i]);
                    if(seated>.01f)a=Vector3.Lerp(a,new Vector3(s*.14f,.10f,.37f),seated);
                    Vector3 kneePole=Vector3.forward;if(stepping==i&&seated<.01f){int thigh=i==0?6:12;kneePole+=MotionOffset(thigh+1,thigh,.075f)*2f;}
                    Vector3 knee=Bend(h,ref a,.431f,.430f,kneePole);
                    Segment(upperLeg[i],h,knee,Vector3.right);Segment(shin[i],knee,a,Vector3.right);
                    Vector3 toe=transform.InverseTransformDirection(plantRotation[i]*Vector3.forward);
                    if(toe.sqrMagnitude<.01f)toe=Vector3.forward;
                    foot[i].localPosition=a+toe*.095f-Vector3.up*.0075f;foot[i].localRotation=Frame(toe,Vector3.right)*corrections[foot[i]];
                    float phase=stepping<0?0:Mathf.Sin(stepAge/Mathf.Max(stepDuration,.1f)*Mathf.PI)*(stepping==i?-1:1);
                    Vector3 shoulder=chest.localPosition+chest.localRotation*new Vector3(s*.19f,.14f,0);
                    Vector3 wrist=new Vector3(s*.30f,.92f+bob-.32f*seated,.04f+phase*.20f*walk);
                    if(activity==Activity.Read)wrist=Vector3.Lerp(wrist,new Vector3(s*.15f,1.20f,.31f),activityWeight);
                    if(activity==Activity.Talk||activity==Activity.Clerk)wrist+=activityWeight*new Vector3(s*.035f,.08f*Mathf.Max(0,Mathf.Sin(t*2.0f+i)),.12f*Mathf.Max(0,Mathf.Sin(t*1.7f+i)));
                    if(activity==Activity.Stable)wrist=Vector3.Lerp(wrist,new Vector3(s*.25f,1.19f,.27f+Mathf.Sin(t*1.6f)*.05f),activityWeight);
                    if(activity==Activity.Seated)wrist=Vector3.Lerp(wrist,new Vector3(s*.17f,.66f,.32f),seated);
                    bool sourceArms=activity!=Activity.Read&&activity!=Activity.Stable&&activity!=Activity.Seated;
                    int upper=i==0?3:9;
                    if(sourceArms)wrist+=MotionOffset(upper+2,upper,.19f)*.6f*(1-present)*(1-idle);
                    Vector3 gestureWrist=wrist;
                    if(idleGesture==IdleGesture.BeardScratch&&i==1)gestureWrist=Head.localPosition+new Vector3(.045f,-.095f,.13f+Mathf.Sin(gestureTime*8f)*.015f)+Vector3.up*Mathf.Sin(gestureTime*10f)*.014f;
                    else if(idleGesture==IdleGesture.CrossArms)gestureWrist=new Vector3(-s*.145f,1.23f+(i==0?.025f:-.025f),.245f+(i==0?.045f:0));
                    else if(idleGesture==IdleGesture.Belt)gestureWrist=new Vector3(s*.16f,1.005f,.145f);
                    else if(idleGesture==IdleGesture.Stretch)gestureWrist=new Vector3(s*.29f,1.69f+.07f*Mathf.Sin(gestureTime*1.7f),.04f);
                    else if(idleGesture==IdleGesture.Hat&&i==1)gestureWrist=Head.localPosition+new Vector3(.13f,.14f,.10f);
                    if(Wander&&idle>.01f&&!Wander.ClearGesture(transform.TransformPoint(shoulder),transform.TransformPoint(gestureWrist)))gestureWrist=wrist;
                    wrist=Vector3.Lerp(wrist,gestureWrist,idle);
                    if(i==1&&present>.01f)wrist=Vector3.Lerp(wrist,transform.InverseTransformPoint(gesturePoint),present);
                    Vector3 elbowPole=new Vector3(s*.6f,-.8f,.08f)+(sourceArms?MotionOffset(upper+1,upper,.10f)*2f*(1-present)*(1-idle):Vector3.zero);
                    if(idleGesture==IdleGesture.CrossArms||idleGesture==IdleGesture.Hat||idleGesture==IdleGesture.Stretch)elbowPole=Vector3.Lerp(elbowPole,new Vector3(s*.9f,-.18f,.22f),idle);
                    Vector3 elbow=Bend(shoulder,ref wrist,.304f,.253f,elbowPole);
                    Segment(upperArm[i],shoulder,elbow,Vector3.forward);Segment(forearm[i],elbow,wrist,Vector3.forward);
                    Vector3 handDirection=(wrist-elbow).normalized;Segment(hand[i],wrist,wrist+handDirection*.145f,Vector3.forward);
                }
                if(skin)skin.SetFace(activity==Activity.Talk||activity==Activity.Clerk?.24f:0,speaking?(.40f+.25f*Mathf.Sin(t*5.8f)):0,smoothHeadYaw/48f);
                return;
            }
            for(int i=0;i<2;i++){if(!Legs[i]||!Boots[i]||!Arms[i]||!Hands[i])continue;float s=i==0?-1:1;
                Vector3 p=transform.InverseTransformPoint(planted[i]);Legs[i].localRotation=Quaternion.Euler(p.z*50f,0,0);Boots[i].localPosition=new Vector3(s*.105f,p.y,-p.z);Arms[i].localRotation=Quaternion.Euler(-p.z*40f,0,s*9);Hands[i].localPosition=new Vector3(s*.25f,.84f,p.z*.3f);}
        }
    }
}
