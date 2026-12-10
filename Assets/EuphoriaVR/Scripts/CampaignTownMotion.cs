using System.Collections.Generic;
using UnityEngine;
namespace EuphoriaVR {
    // Pose owner for non-physical civilians: grounded step targets, stable limb frames, upper-body activity layers.
    [DefaultExecutionOrder(-15)]
    public sealed class CampaignTownMotion:MonoBehaviour {
        public struct BonePose { public Vector3 position,linear,angular;public Quaternion rotation;public bool valid; }
        public sealed class PhysicalPose {
            public readonly BonePose[] bones=new BonePose[15];
            public Vector3 velocity;
        }
        readonly Transform[] poseBones=new Transform[15];
        readonly BonePose[] sampledPose=new BonePose[15];
        float poseAt=-100f;
        public EuphoriaSmoothHuman VisualSkin=>skin;
        void SamplePhysicalPose(){
            float now=Time.time,dt=now-poseAt;
            bool valid=dt>.0001f&&dt<=.25f;
            for(int i=0;i<poseBones.Length;i++){
                Transform bone=poseBones[i];if(!bone)continue;
                var old=sampledPose[i];Vector3 p=bone.position;Quaternion q=bone.rotation;
                Vector3 linear=valid&&old.valid?Vector3.ClampMagnitude((p-old.position)/dt,3.2f):velocity;
                Vector3 angular=valid&&old.valid?CampaignApprovedActor.AngularVelocity(old.rotation,q,dt,4.5f):Vector3.zero;
                sampledPose[i]=new BonePose{position=p,rotation=q,linear=linear,angular=angular,valid=true};
            }
            poseAt=now;
        }
        public PhysicalPose CapturePhysicalPose(){
            if(!Continuous)return null;
            var result=new PhysicalPose{velocity=Vector3.ClampMagnitude(velocity,2.1f)};
            bool fresh=Time.time-poseAt<=.22f&&Time.time-poseAt>=0;
            for(int i=0;i<poseBones.Length;i++){
                Transform bone=poseBones[i];if(!bone)continue;
                var sample=sampledPose[i];
                result.bones[i]=new BonePose{position=bone.position,rotation=bone.rotation,linear=fresh&&sample.valid?sample.linear:result.velocity,angular=fresh&&sample.valid?sample.angular:Vector3.zero,valid=true};
            }
            return result;
        }
        // Individual temperament, attention and autonomic responses. No independent skeleton writer.
        float alert,alertMemory,alertHold,nextAttention,attentionUntil,attentionWeight,breathPhase,breathRate=1f;
        float caution=.5f,curiosity=.5f,strideScale=1f,footLiftScale=1f,restSway=1f,accelerationLean,sideLean;
        Vector3 alertPoint,attentionPoint,lastGaitVelocity,protectPoint,protectSource;
        float protectAt=-100,protectUntil,protectStrength,protectBlend;
        int protectiveArm;bool protectiveHead;
        public float Temperament=>caution;
        public float Alertness=>alert;
        public static float NoticeStrength(float strength,float caution)=>Mathf.Clamp01(Mathf.Clamp01(strength)*Mathf.Lerp(.72f,1.28f,Mathf.Clamp01(caution)));
        public static float AvoidanceWeight(float distance,float caution)=>Mathf.Clamp01(1f-distance/Mathf.Lerp(.85f,1.45f,Mathf.Clamp01(caution)));
        public void NoticeDisturbance(Vector3 point,float strength){
            strength=NoticeStrength(strength,caution);if(strength<.08f)return;
            if(Time.time<alertHold&&strength<alertMemory*.65f)return;
            alertPoint=point;alertMemory=Mathf.Max(alertMemory,strength);alertHold=Time.time+Mathf.Lerp(.65f,2.8f,strength);
        }
        public void ReportDisturbance(Vector3 point,float intensity){if(navigation)navigation.WitnessDisturbance(this,point,intensity);}
        public void NoticeIncoming(Vector3 point,Vector3 incoming,float lead){
            if(!Continuous||!Head||Time.time<protectUntil||incoming.sqrMagnitude<2.25f||lead<.11f)return;
            float front=Vector3.Dot(transform.forward,-incoming.normalized);
            if(front<.18f)return;
            float reaction=Mathf.Lerp(.19f,.12f,caution);
            if(lead<reaction||Random.value>Mathf.Lerp(.28f,.68f,caution))return;
            SetProtectiveResponse(point,-incoming,Mathf.Clamp01(incoming.magnitude/6f),reaction,false);
        }
        void SetProtectiveResponse(Vector3 point,Vector3 source,float strength,float latency,bool contacted){
            protectPoint=transform.InverseTransformPoint(point);protectSource=transform.InverseTransformDirection(source.normalized);
            protectiveHead=protectPoint.y>1.43f;protectiveArm=protectPoint.x+protectSource.x*.12f<0?0:1;
            protectStrength=Mathf.Clamp01(strength);protectAt=Time.time+latency;protectUntil=protectAt+Mathf.Lerp(.32f,.78f,protectStrength)+(contacted?.10f:0);
            NoticeDisturbance(point,Mathf.Max(.28f,strength));
        }
        void TickAwareness(float dt,float dist){
            alertMemory=Mathf.MoveTowards(alertMemory,0,dt*(Time.time<alertHold?.045f:.38f));
            alert=CampaignApprovedActor.Damp(alert,alertMemory,alertMemory>alert?6f:2.3f,dt);
            float target=Time.time>=protectAt&&Time.time<protectUntil?protectStrength:0;
            protectBlend=CampaignApprovedActor.Damp(protectBlend,target,target>protectBlend?12f:4.5f,dt);
            if(Time.time>=nextAttention){
                nextAttention=Time.time+(dist<225f?.26f:.75f)+Mathf.Repeat(idlePhase,.17f);
                Vector3 eye=Head?Head.position:transform.position+Vector3.up*1.55f;
                Vector3 point=Vector3.zero;
                if(alert>.12f)point=alertPoint;
                else if(navigation&&curiosity>.28f)point=navigation.NearbyAttention(this,eye,transform.forward);
                if(point!=Vector3.zero){attentionPoint=point;attentionUntil=Time.time+Mathf.Lerp(.45f,1.5f,curiosity);}
            }
            attentionWeight=CampaignApprovedActor.Damp(attentionWeight,Time.time<attentionUntil?Mathf.Lerp(.25f,.75f,curiosity):0,4f,dt);
            breathRate=CampaignApprovedActor.Damp(breathRate,1f+velocity.magnitude*.25f+alert*.75f,2.4f,dt);
            breathPhase=Mathf.Repeat(breathPhase+dt*2.2f*persona*breathRate,Mathf.PI*2f);
        }
        public enum Activity { Idle,Talk,Read,Clerk,Stable,Seated }
        public readonly Transform[] Legs=new Transform[2],Boots=new Transform[2],Arms=new Transform[2],Hands=new Transform[2];
        public Transform Head;public bool Continuous{get;private set;}
        readonly Transform[] upperLeg=new Transform[2],shin=new Transform[2],foot=new Transform[2],upperArm=new Transform[2],forearm=new Transform[2],hand=new Transform[2];
        readonly Vector3[] planted=new Vector3[2],kneePlane=new Vector3[2],elbowPlane=new Vector3[2];readonly Quaternion[] plantRotation=new Quaternion[2];readonly Vector3[] plantNormal={Vector3.up,Vector3.up};Vector3 stepStartNormal,stepEndNormal;
        readonly Dictionary<Transform,Quaternion> corrections=new();
        Transform hips,chest;EuphoriaSmoothHuman skin;Camera viewer;CampaignApprovedActor.MotionLayer motionLayer,talkLayer;float speechUntil,talkWeight,seatBlend,readBlend,stableBlend,gaitBlend,persona=1f,faceSpeech,faceMood;
        Vector3 start,end,velocity,lastPosition,stepStart,stepEnd,gesturePoint,activityFocus;
        Quaternion stepStartRotation,stepEndRotation;Activity activity;
        float waitUntil,idlePhase,stepAge,stepDuration,gestureUntil,gestureStarted,smoothHeadYaw,smoothHeadPitch,activityWeight,elapsedFar;
        float flinchAt=-100;Vector3 flinchDirection;
        public void ReactToHit(Vector3 direction){ReactToContact(transform.position+Vector3.up*1.3f,direction,.65f);}
        public void ReactToContact(Vector3 point,Vector3 direction,float intensity){flinchAt=Time.time;flinchDirection=transform.InverseTransformDirection(direction.normalized)*Mathf.Clamp01(intensity);SetProtectiveResponse(point,-direction,intensity,.045f,true);}
        float turnDemand,weightShift,weightDip,idleAt,idleDuration,idleAmount,lookUntil,nextLook; int idleGesture; bool glanceAtViewer;
        bool ready,stroll,towardEnd,externalDrive;float driveSpeed;Vector3 driveGoal;int stepping=-1,lastStep=1;
        CampaignTownNavigation navigation;CampaignWorld.RoutineStop[] routine;List<Vector3> route;int routeIndex,stopIndex,routeSerial;float decisionAt,blockedSince,routineSpeed=.78f;bool waitingForRoute;Vector3 progressPosition;
        public void ConfigureRoutine(CampaignTownNavigation owner,CampaignWorld.RoutineStop[] stops,int personality){navigation=owner;routine=stops;stopIndex=1%stops.Length;stroll=false;externalDrive=false;routineSpeed=.72f+(personality%5)*.075f;decisionAt=Time.time+Mathf.Clamp(stops[0].dwell,3,22)+personality*.3f;progressPosition=transform.position;}
        void OnDisable(){routeSerial++;waitingForRoute=false;route=null;velocity=Vector3.zero;ready=false;}
        void RequestRoutinePath(){if(waitingForRoute||!navigation||routine==null||routine.Length==0)return;waitingForRoute=true;int serial=++routeSerial;var destination=routine[stopIndex];navigation.Request(this,transform.position,new Vector3(destination.x,CampaignWorld.FrontierHeight(destination.x,destination.z),destination.z),result=>{if(!this||serial!=routeSerial||!isActiveAndEnabled)return;waitingForRoute=false;route=result;routeIndex=0;blockedSince=0;progressPosition=transform.position;decisionAt=Time.time+(route==null?2.5f:0);if(route==null)stopIndex=(stopIndex+1)%routine.Length;});}
        Vector3 RoutineMotion(float dt){if(!navigation||routine==null||routine.Length==0)return Vector3.zero;if(navigation.Paused)return Vector3.zero;
            if(route==null){if(Time.time>=decisionAt)RequestRoutinePath();return Vector3.zero;}
            while(routeIndex<route.Count&&Flat(route[routeIndex]-transform.position).magnitude<.28f)routeIndex++;
            if(routeIndex>=route.Count){var stop=routine[stopIndex];if(System.Enum.TryParse<Activity>(stop.activity,out var next))SetActivity(next);stopIndex=(stopIndex+1)%routine.Length;route=null;decisionAt=Time.time+Mathf.Clamp(stop.dwell,3f,22f);return Vector3.zero;}
            if(activity==Activity.Seated)SetActivity(Activity.Idle);
            if(seatBlend>.06f)return Vector3.zero;
            Vector3 d=Flat(route[routeIndex]-transform.position),dir=d.normalized;Vector3 facing=Continuous?dir:-dir;TurnTowards(facing,dt*135f);
            bool open=ClearStride(dir)&&navigation.CrowdClear(this,transform.position+dir*.42f);
            // Give oncoming walkers a consistent right-side passing preference; check both the peer spacing and physical obstacle.
            if(!open){for(int i=0;i<2;i++){Vector3 side=Quaternion.AngleAxis(i==0?48f:-48f,Vector3.up)*dir;if(ClearStride(side)&&navigation.CrowdClear(this,transform.position+side*.42f)){dir=side;facing=Continuous?dir:-dir;TurnTowards(facing,dt*135f);open=true;break;}}}
            bool moved=Flat(transform.position-progressPosition).sqrMagnitude>.09f;if(moved){progressPosition=transform.position;blockedSince=0;}else if(blockedSince==0)blockedSince=Time.time;
            if(blockedSince>0&&Time.time-blockedSince>3.2f){route=null;blockedSince=0;decisionAt=Time.time+.4f;return Vector3.zero;}
            if(!open||Vector3.Angle(Continuous?transform.forward:-transform.forward,dir)>38f)return Vector3.zero;
            return dir*Mathf.Min(routineSpeed*strideScale,d.magnitude*2.2f);
        }
        static readonly int TerrainMask=~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer));
        public void SpeakFor(float seconds){speechUntil=Time.time+Mathf.Max(0,seconds);}
        public void SetActivity(Activity value,Vector3 focus=default){activity=value;activityFocus=focus;}
        public Transform GripHand(int i)=>i>=0&&i<2?(Continuous?hand[i]:Hands[i]):null;
        float guidedUntil,guidedDip,guidedWeight;
        public void GuidePresentation(Vector3 point,float dip,float weight){gesturePoint=point;guidedDip=Mathf.Clamp(dip,0,.20f);guidedWeight=Mathf.Clamp01(weight);guidedUntil=Time.time+.12f;}
        public void PresentAt(Vector3 point){gesturePoint=point;gestureStarted=Time.time;gestureUntil=Time.time+1.6f;}
        public void Pursue(Vector3 goal,float speed){externalDrive=true;stroll=false;driveGoal=goal;driveSpeed=Mathf.Clamp(speed,0,2.1f);}
        public void StopPursuit(){externalDrive=false;driveSpeed=0;}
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
            Vector3 dir=b-a;t.localPosition=(a+b)*.5f;
            if(dir.sqrMagnitude<.00001f)return;
            Vector3 axis=dir.normalized,goal=Vector3.ProjectOnPlane(reference,axis);
            Quaternion previous=t.localRotation*Quaternion.Inverse(corrections[t]);
            Vector3 old=Vector3.ProjectOnPlane(previous*Vector3.forward,axis);
            if(goal.sqrMagnitude<.01f&&old.sqrMagnitude>.001f)goal=old;
            if(goal.sqrMagnitude<.001f){t.localRotation=Frame(dir,reference)*corrections[t];return;}
            goal.Normalize();
            if(old.sqrMagnitude>.001f){old.Normalize();float angle=Vector3.SignedAngle(old,goal,axis);goal=Quaternion.AngleAxis(Mathf.Clamp(angle,-poseStep*720f,poseStep*720f),axis)*old;}
            t.localRotation=Quaternion.LookRotation(goal,axis)*corrections[t];
        }
        float poseStep=.014f;
        static Vector3 Bend(Vector3 root,ref Vector3 end,float a,float b,Vector3 pole,ref Vector3 previous,float dt){
            Vector3 delta=end-root;Vector3 axis=delta.sqrMagnitude>.00001f?delta.normalized:Vector3.down;
            float d=Mathf.Clamp(delta.magnitude,Mathf.Abs(a-b)+.015f,a+b-.004f);end=root+axis*d;
            float x=(a*a-b*b+d*d)/(2*d),y=Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
            Vector3 n=Vector3.ProjectOnPlane(pole,axis),old=Vector3.ProjectOnPlane(previous,axis);
            if(n.sqrMagnitude<.0025f)n=old;
            if(n.sqrMagnitude<.001f)n=Vector3.ProjectOnPlane(Vector3.right,axis);
            if(n.sqrMagnitude<.001f)n=Vector3.ProjectOnPlane(Vector3.forward,axis);
            n.Normalize();
            if(old.sqrMagnitude>.001f){old.Normalize();float turn=Vector3.SignedAngle(old,n,axis);n=Quaternion.AngleAxis(Mathf.Clamp(turn,-dt*540f,dt*540f),axis)*old;}
            previous=n;return root+axis*x+n*y;
        }
        public static Vector3 ConnectedChest(Vector3 hip,Quaternion hipRotation,Quaternion chestRotation,Vector3 desired){
            // Same waist joint anchors as the active physical rig: maintain overlap while allowing a small animated offset.
            Vector3 connected=hip+hipRotation*Vector3.up*.11f+chestRotation*Vector3.up*.18f;
            return connected+Vector3.ClampMagnitude(desired-connected,.025f);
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
            var bank=CampaignApprovedActor.LoadMotion(role);if(bank!=null){motionLayer=new CampaignApprovedActor.MotionLayer(bank);talkLayer=new CampaignApprovedActor.MotionLayer(bank);}
            Continuous=EuphoriaSmoothHuman.Attach(transform,transform.position,false,true,role);
            if(Continuous){skin=GetComponentInChildren<EuphoriaSmoothHuman>();if(skin)skin.SetWesternPalette(false,false,jacket);for(int i=0;i<poseBones.Length;i++)poseBones[i]=transform.Find(CampaignApprovedActor.BoneNames[i]);SamplePhysicalPose();}
            else{foreach(Transform t in transform)if(t.name!="Soft ambient contact")t.gameObject.SetActive(false);Head=null;}
            idlePhase=Mathf.Abs(transform.position.x*3.7f+transform.position.z*2.1f);idleAt=Time.time+4f+idlePhase%7f;persona=Random.Range(.78f,1.22f);caution=Random.Range(.22f,.88f);curiosity=Random.Range(.2f,.9f);strideScale=Random.Range(.89f,1.12f);footLiftScale=Random.Range(.85f,1.15f);restSway=Random.Range(.72f,1.28f);breathPhase=Mathf.Repeat(idlePhase,Mathf.PI*2);
            return Continuous;
        }
        bool TryFootGoal(int i,out Vector3 p){
            float s=i==0?-1:1;
            Quaternion heading=Quaternion.AngleAxis(Mathf.Clamp(turnDemand,-42f,42f),Vector3.up)*transform.rotation;
            p=transform.position+heading*new Vector3(s*.14f*strideScale,.10f,0)+Vector3.ClampMagnitude(velocity*.15f*strideScale,.28f);
            if(!Physics.Raycast(p+Vector3.up*.30f,Vector3.down,out var hit,.65f,TerrainMask,QueryTriggerInteraction.Ignore)||hit.rigidbody||hit.normal.y<=.6f)return false;
            p.y=hit.point.y+.10f;return true;
        }
        Vector3 FootGoal(int i){TryFootGoal(i,out var p);return p;}
        Vector3 FloorNormal(Vector3 ankle){return Physics.Raycast(ankle+Vector3.up*.16f,Vector3.down,out var hit,.50f,TerrainMask,QueryTriggerInteraction.Ignore)&&!hit.rigidbody&&hit.normal.y>.60f?hit.normal:Vector3.up;}
        // Yaw is released by lifting a foot, rather than letting a stationary actor spin on both soles.
        void TurnTowards(Vector3 direction,float maxAngle){
            turnDemand=Vector3.SignedAngle(transform.forward,direction,Vector3.up);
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
            if(!TryFootGoal(0,out var left)||!TryFootGoal(1,out var right)){ready=false;velocity=Vector3.zero;return;}
            planted[0]=left;planted[1]=right;for(int i=0;i<2;i++){plantRotation[i]=transform.rotation;plantNormal[i]=FloorNormal(planted[i]);}
            stepping=-1;lastPosition=transform.position;poseAt=-100f;ready=true;
        }
        bool ClearStride(Vector3 dir){
            if(dir.sqrMagnitude<.01f)return false;
            Vector3 pos=transform.position;
            if(Physics.SphereCast(pos+Vector3.up*.24f,.15f,dir,out _,.48f,TerrainMask,QueryTriggerInteraction.Ignore)||Physics.SphereCast(pos+Vector3.up*.72f,.22f,dir,out _,.48f,TerrainMask,QueryTriggerInteraction.Ignore))return false;
            return Physics.Raycast(pos+dir*.42f+Vector3.up*.30f,Vector3.down,out var floor,.65f,TerrainMask,QueryTriggerInteraction.Ignore)&&!floor.rigidbody&&floor.normal.y>.65f;
        }
        Vector3 Detour(Vector3 dir){
            if(ClearStride(dir))return dir;
            for(int i=0;i<4;i++){float angle=(i<2?40f:65f)*(i%2==0?1:-1);Vector3 side=Quaternion.AngleAxis(angle,Vector3.up)*dir;if(ClearStride(side))return side;}
            return Vector3.zero;
        }
        void Route(float dt){
            Vector3 desired=Vector3.zero;turnDemand=0;
            if(externalDrive){
                Vector3 d=Flat(driveGoal-transform.position);if(d.sqrMagnitude>.0025f){Vector3 dir=d.normalized;TurnTowards(Continuous?dir:-dir,dt*145f);
                    if(Vector3.Angle(Continuous?transform.forward:-transform.forward,dir)<38f)desired=dir*Mathf.Min(driveSpeed,Mathf.Max(0,d.magnitude-1.6f)*2.1f);}
            }else if(navigation&&routine!=null){desired=RoutineMotion(dt);
            }else if(stroll&&Time.time>=waitUntil&&Application.isFocused){
                Vector3 goal=towardEnd?end:start;Vector3 d=Flat(goal-transform.position);
                if(d.magnitude<.14f){towardEnd=!towardEnd;waitUntil=Time.time+2.2f+Mathf.Sin(idlePhase)*.5f;}
                else {
                    Vector3 dir=d.normalized;
                    float yaw=Vector3.Angle(transform.forward,dir);
                    TurnTowards(dir,dt*105f);
                    if(yaw<38f){
                        bool occupied=viewer&&Flat(viewer.transform.position-transform.position).sqrMagnitude<.75f;
                        Vector3 safe=occupied?Vector3.zero:Detour(dir);
                        if(safe.sqrMagnitude>.01f){TurnTowards(safe,dt*105f);if(Vector3.Angle(transform.forward,safe)<42f)desired=safe*Mathf.Min(.78f,d.magnitude*1.7f);}
                        else{waitUntil=Time.time+.65f;}
                    }
                }
            }
            if(externalDrive&&desired.sqrMagnitude>.001f){float speed=desired.magnitude;Vector3 safe=Detour(desired.normalized);if(safe.sqrMagnitude>.01f){TurnTowards(Continuous?safe:-safe,dt*145f);desired=Vector3.Angle(Continuous?transform.forward:-transform.forward,safe)<42f?safe*speed:Vector3.zero;}else desired=Vector3.zero;}
            // Yield to a witnessed disturbance without replacing the long-lived route or mission activity.
            if(!externalDrive&&activity!=Activity.Clerk&&activity!=Activity.Seated&&alert>.20f&&Time.time<alertHold){
                Vector3 away=Flat(transform.position-alertPoint);float distance=away.magnitude;
                float yield=AvoidanceWeight(distance,caution)*alert;
                if(distance>.05f&&yield>.12f&&navigation&&ClearStride(away/distance)&&navigation.CrowdClear(this,transform.position+away.normalized*.42f)){
                    Vector3 dir=away.normalized;TurnTowards(Continuous?dir:-dir,dt*105f);desired=Vector3.Angle(Continuous?transform.forward:-transform.forward,dir)<42f?dir*Mathf.Lerp(.35f,.85f,yield):Vector3.zero;
                }else desired*=Mathf.Lerp(1f,.24f,alert);
            }
            velocity=Vector3.MoveTowards(velocity,desired,dt*(desired.sqrMagnitude>velocity.sqrMagnitude?1.55f*strideScale:2.65f));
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
            if(delta.sqrMagnitude>.000001f&&(!navigation||navigation.CrowdClear(this,transform.position+delta))&&!Physics.SphereCast(transform.position+Vector3.up*.62f,.21f,delta.normalized,out _,delta.magnitude+.05f,TerrainMask,QueryTriggerInteraction.Ignore)){
                Vector3 next=transform.position+delta;
                if(Physics.Raycast(next+Vector3.up*.27f,Vector3.down,out var floorHit,.60f,TerrainMask,QueryTriggerInteraction.Ignore)&&!floorHit.rigidbody&&floorHit.normal.y>.65f){next.y=floorHit.point.y;transform.position=next;}else velocity=Vector3.zero;
            }
            else if(delta.sqrMagnitude>.000001f)velocity=Vector3.zero;
        }
        void Feet(float dt){
            if(stepping>=0){
                stepAge+=dt;float t=Mathf.Clamp01(stepAge/stepDuration);float ease=CampaignApprovedActor.Ease(t);
                planted[stepping]=Vector3.Lerp(stepStart,stepEnd,ease)+Vector3.up*CampaignApprovedActor.StepLift(t)*Mathf.Lerp(Mathf.Abs(turnDemand)>25f?.065f:.045f,.105f,Mathf.Clamp01(velocity.magnitude))*footLiftScale;
                plantRotation[stepping]=Quaternion.Slerp(stepStartRotation,stepEndRotation,ease);plantNormal[stepping]=Vector3.Slerp(stepStartNormal,stepEndNormal,ease);
                if(t>=1){planted[stepping]=stepEnd;plantRotation[stepping]=stepEndRotation;plantNormal[stepping]=stepEndNormal;lastStep=stepping;CampaignChapter.FootPlanted(stepEnd,.10f,Mathf.Max(velocity.magnitude,Flat(stepEnd-stepStart).magnitude/Mathf.Max(.12f,stepDuration)),false);stepping=-1;}
            }
            if(stepping>=0)return;
            int chosen=-1;float error=.105f;Vector3 chosenGoal=Vector3.zero;
            for(int i=0;i<2;i++){
                if(!TryFootGoal(i,out var g))continue;
                Vector3 travel=Flat(g-planted[i]);
                if(Mathf.Abs(g.y-planted[i].y)>.22f||travel.magnitude>.55f)continue;
                if(travel.sqrMagnitude>.0025f&&Physics.SphereCast(planted[i]+Vector3.up*.12f,.055f,travel.normalized,out _,travel.magnitude,TerrainMask,QueryTriggerInteraction.Ignore))continue;
                Quaternion desiredRotation=Quaternion.AngleAxis(Mathf.Clamp(turnDemand,-42f,42f),Vector3.up)*transform.rotation;
                float e=travel.magnitude+Mathf.Min(.20f,Quaternion.Angle(plantRotation[i],desiredRotation)*.004f);
                // During an in-place turn, prefer the foot on the turning side, then alternate.
                if(Mathf.Abs(turnDemand)>25f&&i==(turnDemand>0?1:0)&&i!=lastStep)e+=.035f;
                if(i!=lastStep)e+=.012f;if(e>error){error=e;chosen=i;chosenGoal=g;}
            }
            if(chosen>=0){stepping=chosen;stepAge=0;stepDuration=Mathf.Clamp(Mathf.Lerp(.38f,.19f,Mathf.Clamp01(velocity.magnitude/1.8f))*strideScale,.18f,.43f);stepStart=planted[chosen];stepEnd=chosenGoal;stepStartRotation=plantRotation[chosen];stepStartNormal=plantNormal[chosen];stepEndNormal=FloorNormal(chosenGoal);stepEndRotation=Quaternion.RotateTowards(stepStartRotation,Quaternion.AngleAxis(Mathf.Clamp(turnDemand,-42f,42f),Vector3.up)*transform.rotation,55f);}
        }
        void LateUpdate(){
            if(!Application.isFocused||Time.deltaTime<=0f||navigation&&navigation.Paused)return;
            if(!viewer)viewer=Camera.main;if(!ready){PlantAll();return;}
            float dt=Mathf.Min(Time.deltaTime,.10f);float dist=viewer?(viewer.transform.position-transform.position).sqrMagnitude:0;
            if(dist>225f&&activity!=Activity.Clerk){elapsedFar+=dt;if(elapsedFar<.075f)return;dt=Mathf.Min(elapsedFar,.15f);elapsedFar=0;}else{dt=Mathf.Min(dt+elapsedFar,.15f);elapsedFar=0;}
            poseStep=dt;
            if(!Application.isFocused)return;
            if(Flat(transform.position-lastPosition).sqrMagnitude>.7f){PlantAll();if(!ready)return;}
            int substeps=Mathf.Clamp(Mathf.CeilToInt(dt/.055f),1,3);float subDt=dt/substeps;
            for(int step=0;step<substeps;step++){Route(subDt);Feet(subDt);}
            lastPosition=transform.position;
            TickAwareness(dt,dist);
            Vector3 accel=transform.InverseTransformDirection(Vector3.ClampMagnitude((velocity-lastGaitVelocity)/Mathf.Max(.01f,dt),3f));lastGaitVelocity=velocity;
            accelerationLean=CampaignApprovedActor.Damp(accelerationLean,accel.z*2.1f,6f,dt);sideLean=CampaignApprovedActor.Damp(sideLean,-accel.x*2f,6f,dt);
            float speed=velocity.magnitude,t=Time.time+idlePhase;gaitBlend=CampaignApprovedActor.Damp(gaitBlend,Mathf.Clamp01(speed/.78f),8f,dt);float walk=gaitBlend;
            bool speaking=Time.time<speechUntil||activity==Activity.Talk&&speed<.12f;
            string clip=speed>1.1f?"Run":speed>.11f||stepping>=0?"Walk":activity==Activity.Stable?"Idle_Alert":activity==Activity.Read?"Idle_Weight_Shift":"Idle_Relaxed";
            if(motionLayer!=null)motionLayer.Tick(clip,dt,speed>.11f?Mathf.Clamp(speed/.78f,.55f,1.45f):1f);
            float desiredActivity=speed<.1f?1f:0f;activityWeight=Mathf.MoveTowards(activityWeight,desiredActivity,dt*2f);
            talkWeight=CampaignApprovedActor.Damp(talkWeight,speaking?1f:0f,4.5f,dt);
            seatBlend=Mathf.MoveTowards(seatBlend,activity==Activity.Seated&&speed<.1f?1f:0f,dt*(activity==Activity.Seated?1.25f:1.6f));
            readBlend=CampaignApprovedActor.Damp(readBlend,activity==Activity.Read?activityWeight:0,4f,dt);
            stableBlend=CampaignApprovedActor.Damp(stableBlend,activity==Activity.Stable?activityWeight:0,4f,dt);
            if(talkLayer!=null&&talkWeight>.001f)talkLayer.Tick(activity==Activity.Clerk?"Talk_Explain":"Talk_Calm",dt,persona,.34f);
            float speech=CampaignApprovedActor.SpeechEnvelope(t,persona*3f);
            float present=Time.time<gestureUntil?Mathf.SmoothStep(0,1,Mathf.Min(Mathf.Clamp01((Time.time-gestureStarted)/.28f),Mathf.Clamp01((gestureUntil-Time.time)/.4f))):0;
            bool guiding=Time.time<guidedUntil;
            if(guiding)present=guidedWeight;
            float dip=guiding?guidedDip*present:0;
            float seated=CampaignApprovedActor.Ease(seatBlend);
            bool turning=Mathf.Abs(turnDemand)>20f;
            float support=stepping==0?1f:stepping==1?-1f:0f;
            float swing=stepping>=0?Mathf.Sin(Mathf.Clamp01(stepAge/Mathf.Max(.1f,stepDuration))*Mathf.PI):0;
            weightShift=Mathf.MoveTowards(weightShift,support*.045f*swing,dt*.24f);
            weightDip=Mathf.MoveTowards(weightDip,-.020f*swing,dt*.15f);
            if(speed>.10f||speaking||present>.01f||stepping>=0||alert>.18f||protectBlend>.05f||activity!=Activity.Idle){idleGesture=0;idleAt=Mathf.Max(idleAt,Time.time+2f);}
            else if(Time.time>=idleAt&&idleAmount<.01f){idleGesture=1+Mathf.FloorToInt(Mathf.Repeat(idlePhase+Time.time*.31f,4f));idleDuration=idleGesture==3?3.4f:2.4f;idleAt=Time.time+idleDuration+5f+Mathf.Repeat(idlePhase,5f);}
            float gestureAge=idleDuration-(idleAt-Time.time-5f-Mathf.Repeat(idlePhase,5f));
            float idleTarget=idleGesture>0&&gestureAge>=0&&gestureAge<idleDuration?Mathf.SmoothStep(0,1,Mathf.Min(gestureAge/.45f,(idleDuration-gestureAge)/.45f)):0;
            idleAmount=Mathf.MoveTowards(idleAmount,idleTarget,dt*4f);if(idleAmount<=.001f&&idleTarget==0&&gestureAge>=idleDuration)idleGesture=0;
            float shift=(Mathf.Sin(t*.73f*persona)+.25f*Mathf.Sin(t*.31f))*.012f*(1-walk)*restSway;float bob=Mathf.Sin(breathPhase)*.005f+(stepping>=0?Mathf.Sin(Mathf.Clamp01(stepAge/Mathf.Max(stepDuration,.1f))*Mathf.PI):0)*.013f*walk;
            if(Continuous){
                float stride=stepping>=0?Mathf.Sin(Mathf.Clamp01(stepAge/stepDuration)*Mathf.PI)*(stepping==0?-1f:1f):0;
                float bodyMotion=(1-seated)*(1-present*.6f);
                Vector3 sourceHip=Vector3.zero;
                if(motionLayer!=null&&motionLayer.Pose(0,out var hp,out _))sourceHip=Vector3.ClampMagnitude(hp,.035f)*(.42f*bodyMotion);
                Vector3 hipOffset=new Vector3(shift+weightShift+stride*.014f*walk,1+bob+weightDip-.43f*seated-dip,0)+sourceHip;
                hips.localPosition=hipOffset;
                hips.localRotation=Quaternion.Euler(0,stride*5f*walk+Mathf.Clamp(turnDemand*.09f,-8f,8f),-stride*3f*walk-weightShift*70f)*Quaternion.Slerp(Quaternion.identity,MotionRotation(0,9f),bodyMotion*.55f);
                float flinch=Time.time-flinchAt<.48f?Mathf.Sin(Mathf.PI*Mathf.Clamp01((Time.time-flinchAt)/.48f))*flinchDirection.magnitude:0;Vector3 upperOffset=hipOffset+new Vector3(-shift*.4f,.29f,present*.13f)+MotionOffset(1,0,.035f)*bodyMotion*.4f+Vector3.ClampMagnitude(flinchDirection*.095f*flinch,.095f);
                chest.localRotation=Quaternion.Euler(present*12f+Mathf.Sin(breathPhase)*1.4f+accelerationLean-protectBlend*5f,-stride*6f*walk+Mathf.Sin(t*.87f)*2.2f+protectSource.x*protectBlend*9f,shift*75f+stride*2f*walk+sideLean)
                    *Quaternion.Slerp(Quaternion.identity,MotionRotation(1,18f),.55f*bodyMotion);
                if(talkLayer!=null&&talkWeight>.001f&&talkLayer.Pose(1,out _,out var talkChest))chest.localRotation*=Quaternion.Slerp(Quaternion.identity,Quaternion.RotateTowards(Quaternion.identity,talkChest,12f),talkWeight*.42f);
                upperOffset=ConnectedChest(hipOffset,hips.localRotation,chest.localRotation,upperOffset);chest.localPosition=upperOffset;
                Head.localPosition=upperOffset+chest.localRotation*new Vector3(0,.34f,present*.02f)+MotionOffset(2,1,.025f)*bodyMotion*.3f;
                Vector3 focus=activityFocus;if(navigation&&activity==Activity.Talk&&speed<.12f){Vector3 partner=navigation.ConversationFocus(this);if(partner!=Vector3.zero)focus=partner;}
                if(Time.time>=nextLook){glanceAtViewer=viewer&&dist<16f&&Vector3.Dot(transform.forward,Flat(viewer.transform.position-transform.position).normalized)>.10f&&!Physics.Linecast(Head.position,viewer.transform.position,TerrainMask,QueryTriggerInteraction.Ignore);lookUntil=Time.time+1.2f+Mathf.Repeat(idlePhase,1.6f);nextLook=lookUntil+1.5f+Mathf.Repeat(idlePhase,2f);}
                if(viewer&&dist<16f&&(activity==Activity.Clerk||focus==Vector3.zero&&(speaking||glanceAtViewer&&Time.time<lookUntil)))focus=viewer.transform.position;
                if(focus==Vector3.zero)focus=Vector3.Lerp(transform.position+transform.forward*3f+Vector3.up*1.5f,attentionPoint,attentionWeight);
                if(guiding&&present>.1f)focus=Vector3.Lerp(focus,gesturePoint,.85f*present);
                if(alert>.18f&&activity!=Activity.Clerk&&present<.1f)focus=Vector3.Lerp(focus,alertPoint,alert*.8f);
                Vector3 local=transform.InverseTransformDirection(focus-Head.position);
                float yaw=Mathf.Clamp(Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg,-48,48),pitch=Mathf.Clamp(-Mathf.Atan2(local.y,Mathf.Max(.12f,new Vector2(local.x,local.z).magnitude))*Mathf.Rad2Deg,-15,17);
                smoothHeadYaw=Mathf.Lerp(smoothHeadYaw,yaw,1-Mathf.Exp(-dt*3));smoothHeadPitch=Mathf.Lerp(smoothHeadPitch,pitch,1-Mathf.Exp(-dt*3));
                Head.localRotation=Quaternion.Euler(smoothHeadPitch+protectBlend*(protectiveHead?7f:2f),smoothHeadYaw-protectSource.x*protectBlend*9f,Mathf.Sin(t*.66f)*1.2f+protectSource.x*protectBlend*5f);
                Head.localRotation=Head.localRotation*Quaternion.Slerp(Quaternion.identity,MotionRotation(2,12f),.35f*bodyMotion);
                for(int i=0;i<2;i++){
                    float s=i==0?-1:1;
                    Vector3 h=hips.localPosition+hips.localRotation*new Vector3(s*.11f,-.04f,0),a=transform.InverseTransformPoint(planted[i]);
                    if(seated>.01f)a=Vector3.Lerp(a,new Vector3(s*.14f,.10f,.37f),seated);
                    Vector3 kneePole=Vector3.forward;if(stepping==i&&seated<.01f){int thigh=i==0?6:12;kneePole+=MotionOffset(thigh+1,thigh,.075f)*2f;}
                    Vector3 knee=Bend(h,ref a,.431f,.430f,kneePole,ref kneePlane[i],dt);
                    Segment(upperLeg[i],h,knee,Vector3.right);Segment(shin[i],knee,a,Vector3.right);
                    Vector3 soleNormal=transform.InverseTransformDirection(plantNormal[i]);Vector3 toe=Vector3.ProjectOnPlane(transform.InverseTransformDirection(plantRotation[i]*Vector3.forward),soleNormal).normalized;
                    if(toe.sqrMagnitude<.01f)toe=Vector3.forward;
                    float roll=0;if(stepping==i&&seated<.01f){float u=Mathf.Clamp01(stepAge/Mathf.Max(.1f,stepDuration));roll=12f*CampaignApprovedActor.StepLift(u)*Mathf.Cos(u*Mathf.PI);}
                    Vector3 soleRight=Vector3.Cross(soleNormal,toe).normalized;if(soleRight.sqrMagnitude<.001f)soleRight=Vector3.right;
                    Quaternion footRoll=Quaternion.AngleAxis(roll,soleRight);Vector3 rolledToe=footRoll*toe;
                    foot[i].localPosition=a+rolledToe*.095f-footRoll*soleNormal*.0075f;foot[i].localRotation=Frame(rolledToe,soleRight)*corrections[foot[i]];
                    float phase=stepping<0?0:Mathf.Sin(stepAge/Mathf.Max(stepDuration,.1f)*Mathf.PI)*(stepping==i?-1:1);
                    Vector3 shoulder=chest.localPosition+chest.localRotation*new Vector3(s*.19f,.14f,0);
                    Vector3 wrist=new Vector3(s*.30f,.92f+bob-.32f*seated,.04f+phase*.20f*walk);
                    wrist=Vector3.Lerp(wrist,new Vector3(s*.15f,1.20f,.31f),readBlend);
                    float speechHand=talkWeight*(i==((idlePhase%2f)<1f?0:1)?1f:.45f)*(1-readBlend);wrist+=speechHand*new Vector3(s*.04f,.10f*speech,.12f*speech);
                    wrist=Vector3.Lerp(wrist,new Vector3(s*.25f,1.19f,.27f+Mathf.Sin(t*1.6f)*.05f),stableBlend);
                    wrist=Vector3.Lerp(wrist,new Vector3(s*.17f,.66f,.32f),seated);
                    wrist=Vector3.Lerp(wrist,new Vector3(s*.14f,1.57f,.20f),flinch*.25f);
                    // Contextual upper-body idle gestures are solved through the same fixed-length IK.
                    if(idleAmount>.001f&&activity==Activity.Idle){
                        Vector3 idleWrist=wrist;
                        if(idleGesture==1)idleWrist=new Vector3(s*.23f,1.03f,.13f); // belt rest
                        else if(idleGesture==2&&i==1)idleWrist=new Vector3(.08f,1.55f,.12f+Mathf.Sin(t*7f)*.014f); // chin rub
                        else if(idleGesture==3)idleWrist=new Vector3(-s*.12f,1.28f,.22f); // arms crossed
                        else if(idleGesture==4&&i==1)idleWrist=new Vector3(.15f,1.65f,.12f); // hat adjustment
                        wrist=Vector3.Lerp(wrist,idleWrist,idleAmount);
                    }
                    bool sourceArms=activity!=Activity.Read&&activity!=Activity.Stable&&activity!=Activity.Seated;
                    int upper=i==0?3:9;
                    if(sourceArms)wrist+=MotionOffset(upper+2,upper,.19f)*.6f*(1-present)*(1-idleAmount);
                    if(talkLayer!=null&&speechHand>.001f&&talkLayer.Pose(upper+2,out var tw,out _)&&talkLayer.Pose(upper,out var ts,out _))wrist+=Vector3.ClampMagnitude(tw-ts,.13f)*speechHand*.6f*(1-present)*(1-flinch);
                    if(i==1&&present>.01f)wrist=Vector3.Lerp(wrist,transform.InverseTransformPoint(gesturePoint),present);
                    if(protectBlend>.001f&&activity!=Activity.Clerk){float weight=protectBlend*(i==protectiveArm?1f:protectiveHead?.65f:.24f);Vector3 target=new Vector3(s*.145f,protectiveHead?1.59f:Mathf.Clamp(protectPoint.y,1.02f,1.42f),.24f);target.x+=Mathf.Clamp(protectSource.x*.06f,-.05f,.05f);wrist=Vector3.Lerp(wrist,target,weight*(1-present));}
                    Vector3 elbowPole=new Vector3(s*.6f,-.8f,.08f)+(sourceArms?MotionOffset(upper+1,upper,.10f)*2f*(1-present):Vector3.zero);
                    Vector3 elbow=Bend(shoulder,ref wrist,.304f,.253f,elbowPole,ref elbowPlane[i],dt);
                    Segment(upperArm[i],shoulder,elbow,Vector3.forward);Segment(forearm[i],elbow,wrist,Vector3.forward);
                    Vector3 handDirection=(wrist-elbow).normalized;Segment(hand[i],wrist,wrist+handDirection*.145f,Vector3.forward);
                }
                faceMood=CampaignApprovedActor.Damp(faceMood,talkWeight*.24f-idleAmount*(idleGesture==2?.12f:0)-alert*.48f-protectBlend*.2f,3f,dt);faceSpeech=CampaignApprovedActor.Damp(faceSpeech,speaking?speech*.8f:0,12f,dt);
                if(skin){float eyeYaw=Mathf.Clamp((yaw-smoothHeadYaw)/20f,-1,1);skin.SetFace(faceMood,faceSpeech,eyeYaw);}
                SamplePhysicalPose();
                return;
            }
            for(int i=0;i<2;i++){if(!Legs[i]||!Boots[i]||!Arms[i]||!Hands[i])continue;float s=i==0?-1:1;
                Vector3 p=transform.InverseTransformPoint(planted[i]);Legs[i].localRotation=Quaternion.Euler(p.z*50f,0,0);Boots[i].localPosition=new Vector3(s*.105f,p.y,-p.z);Arms[i].localRotation=Quaternion.Euler(-p.z*40f,0,s*9);Hands[i].localPosition=new Vector3(s*.25f,.84f,p.z*.3f);}
        }
    }
}
