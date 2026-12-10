using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
namespace EuphoriaVR {
    // Quiet performance before the confrontation; one physical pose owner from the first combat contact onward.
    [DefaultExecutionOrder(-10)]
    public sealed class CampaignOpponent:MonoBehaviour {
        public bool Hostile;bool freeRoam;float townCaution=.5f,townThreatUntil,townContactAt=-100,releaseAt=-100;bool wasGrabbed;CampaignWorld townWorld;
        public void ConfigureTownResponse(float caution,bool hostile,CampaignWorld world){townWorld=world;townCaution=Mathf.Clamp01(caution);Hostile=hostile;townThreatUntil=hostile?Time.time+8f:0;personality=townCaution>.72f?FighterPersonality.Defensive:townCaution<.34f?FighterPersonality.Brawler:FighterPersonality.Novice;}
        public bool Striking{get;private set;}
        public bool Animated{get;private set;}
        CampaignChapter chapter;EuphoriaRig rig;Rigidbody[] bones;
        Vector3[] local,idlePositions,idleChildAnchor,idleParentAnchor;Quaternion[] rotations,idleRotations;Quaternion heading;
        int[] idleParent;bool[] idleResolved;
        Vector3 center,attackTarget;EuphoriaSmoothHuman skin;CampaignApprovedActor.MotionBank motionBank;CampaignApprovedActor.MotionLayer performance;string attackClip="Left_Jab";float speechUntil;float nextAttack,attackAt=-100,orbitSign=1f;
        int arm=1,style,comboLeft,sequence;bool spent;float nextOrbit;
        public enum FighterPersonality { Brawler, Defensive, Novice, Exhausted, Skilled }
        public enum Defense { None, DodgeLeft, DodgeRight, Block }
        public enum BoxingAction { Ready, LeftPunch, RightPunch, LeftDodge, RightDodge, Block }
        public BoxingAction CurrentAction=>CurrentDefense==Defense.DodgeLeft?BoxingAction.LeftDodge:CurrentDefense==Defense.DodgeRight?BoxingAction.RightDodge:CurrentDefense==Defense.Block?BoxingAction.Block:attackAt>-90?(arm==0?BoxingAction.LeftPunch:BoxingAction.RightPunch):BoxingAction.Ready;
        public bool Blocking=>CurrentDefense==Defense.Block;
        [SerializeField] FighterPersonality personality=FighterPersonality.Brawler;
        public FighterPersonality Personality=>personality;
        public Defense CurrentDefense{get;private set;}
        public void SetPersonality(FighterPersonality value){personality=value;}
        float attackDuration=.9f,windup=.22f,peak=.43f,follow=.52f,attackPower=1f,attackReach=.9f;
        float defenseStart=-100,defenseUntil,defenseReady,nextDefenseAt,counterUntil,threatSide,threatHeight,defenseSign;
        bool threatQueued,feint,hitLanded;float lastThreat=-100,pressure,contactAt,contactExtension,liveExtension;
        Vector3 lastEye,eyeVelocity,commitOrigin;bool eyeReady;
        Rigidbody chestBody,headBody;readonly Rigidbody[] strikeHands=new Rigidbody[2],strikeForearms=new Rigidbody[2];
        public Rigidbody FocusHand=>strikeHands[arm];
        public Rigidbody FocusForearm=>strikeForearms[arm];
        readonly Mesh[] focusHandMeshes=new Mesh[2];
        public Mesh FocusHandMesh {get{if(!focusHandMeshes[arm]&&skin)focusHandMeshes[arm]=skin.CreateFocusHandMesh(arm);return focusHandMeshes[arm];}}
        float focusRecoveryBonus,nextPriorityAt;bool nearPriority=true;
        int reunionAct;float actAge,actBlend,faceEmotion,lookYaw,lookPitch;bool preparingReunion;
        public void SetReunionAct(int act){if(reunionAct==act)return;reunionAct=act;actAge=0;}
        public void PrepareReunionStance(){preparingReunion=true;if(Animated)EnterPhysics();}
        public Vector3 FocusTarget=>attackTarget;
        public int FocusSequence=>sequence;
        public bool FocusCommitted=>Hostile&&attackAt>-90&&!feint&&!spent&&Time.time-attackAt>=windup&&Time.time-attackAt<=follow;
        public bool FocusMajor=>attackPower>=.95f&&style!=0;
        public bool FocusPastPeak=>attackAt>-90&&Time.time-attackAt>=peak;
        public void RewardFocusEscape(){focusRecoveryBonus=Mathf.Max(focusRecoveryBonus,.42f);nextAttack=Mathf.Max(nextAttack,Time.time+.42f);comboLeft=0;}
        static readonly int SceneryMask=~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer));
        float Skill=>personality==FighterPersonality.Skilled?.83f:personality==FighterPersonality.Defensive?.68f:personality==FighterPersonality.Novice?.24f:personality==FighterPersonality.Exhausted?.32f:.53f;
        float Aggression=>personality==FighterPersonality.Brawler?.86f:personality==FighterPersonality.Defensive?.28f:personality==FighterPersonality.Skilled?.62f:personality==FighterPersonality.Exhausted?.25f:.47f;
        float Energy=>rig.Condition.Endurance*(personality==FighterPersonality.Exhausted?.58f:1f);
        float Noise(int salt)=>Mathf.Repeat(Mathf.Sin((sequence+1)*17.71f+salt*13.97f+center.x*3.1f)*4375.17f,1f);
        Vector3[] previousPosePosition;Quaternion[] previousPoseRotation;float previousPoseAt=-100;bool poseSampleReady;
        public void Setup(CampaignChapter owner,EuphoriaRig body,bool roaming=false){
            chapter=owner;rig=body;freeRoam=roaming;motionBank=CampaignApprovedActor.LoadMotion("Stranger");if(motionBank!=null)performance=new CampaignApprovedActor.MotionLayer(motionBank);rig.Balance.SetMotionReference(motionBank);skin=rig.GetComponentInChildren<EuphoriaSmoothHuman>();bones=rig.GetComponentsInChildren<Rigidbody>();
            local=new Vector3[bones.Length];rotations=new Quaternion[bones.Length];
            idlePositions=new Vector3[bones.Length];idleRotations=new Quaternion[bones.Length];
            previousPosePosition=new Vector3[bones.Length];previousPoseRotation=new Quaternion[bones.Length];
            idleChildAnchor=new Vector3[bones.Length];idleParentAnchor=new Vector3[bones.Length];
            idleParent=new int[bones.Length];idleResolved=new bool[bones.Length];
            var index=new Dictionary<Rigidbody,int>();
            for(int i=0;i<bones.Length;i++)index.Add(bones[i],i);
            for(int i=0;i<bones.Length;i++){
                idleParent[i]=-1;var joint=bones[i].GetComponent<ConfigurableJoint>();
                if(joint&&joint.connectedBody&&index.TryGetValue(joint.connectedBody,out var parent)){
                    idleParent[i]=parent;idleChildAnchor[i]=joint.anchor;idleParentAnchor[i]=joint.connectedAnchor;
                }
            }
            center=rig.pelvis.position-Vector3.up;Vector3 facing=Flat(rig.pelvis.transform.forward);heading=freeRoam&&facing.sqrMagnitude>.01f?Quaternion.LookRotation(facing):Quaternion.Euler(0,135,0);
            for(int i=0;i<bones.Length;i++){
                var b=bones[i];local[i]=Quaternion.Inverse(heading)*(b.position-center);rotations[i]=Quaternion.Inverse(heading)*b.rotation;
                if(b.name=="Chest")chestBody=b;else if(b.name=="Head")headBody=b;
                if(b.name.EndsWith("Hand")){strikeHands[b.name.StartsWith("Left ")?0:1]=b;b.gameObject.AddComponent<CampaignOpponentContact>().Owner=this;}
                if(b.name.EndsWith("Forearm"))strikeForearms[b.name.StartsWith("Left ")?0:1]=b;
                if(!roaming){if(!b.isKinematic){b.linearVelocity=Vector3.zero;b.angularVelocity=Vector3.zero;}b.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;b.isKinematic=true;}
            }
            rig.Balance.enabled=roaming;Animated=!roaming;nextAttack=Time.time+1.4f;
        }
        public void EnterPhysics(){
            if(Animated){
                Animated=false;float sampleAge=Time.fixedTime-previousPoseAt,sampleDt=Mathf.Max(Time.fixedDeltaTime,sampleAge);bool fresh=poseSampleReady&&sampleAge>=0&&sampleDt>.0001f&&sampleDt<=Time.fixedDeltaTime*1.6f;
                for(int i=0;i<bones.Length;i++){var b=bones[i];Vector3 linear=Vector3.zero,angular=Vector3.zero;
                    // Only measured, recent kinematic motion transfers; no teleport or injected strike impulse.
                    if(fresh){linear=Vector3.ClampMagnitude((b.position-previousPosePosition[i])/sampleDt,.65f);Quaternion dq=b.rotation*Quaternion.Inverse(previousPoseRotation[i]);if(dq.w<0)dq=new Quaternion(-dq.x,-dq.y,-dq.z,-dq.w);dq.ToAngleAxis(out float angle,out Vector3 axis);if(angle>.01f&&axis.sqrMagnitude>.5f)angular=Vector3.ClampMagnitude(axis*(angle*Mathf.Deg2Rad/sampleDt),2.2f);}
                    b.isKinematic=false;b.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;b.linearVelocity=linear;b.angularVelocity=angular;b.WakeUp();
                }
                rig.Balance.enabled=true;rig.BeginPoseHandoff();rig.Balance.AutoGetUp=true;
            }
            CancelAttack(.60f);
        }
        public void SpeakFor(float seconds){speechUntil=Time.time+Mathf.Max(0,seconds);}
        public void PlayerPunch(Vector3 point,float strength,bool blocked=false){if(freeRoam){Hostile=true;townContactAt=Time.time;townThreatUntil=Time.time+Mathf.Lerp(12f,6f,townCaution);if(townWorld)townWorld.NotifyTownDisturbance(point,Mathf.Clamp01(strength*.16f));}if(Animated)EnterPhysics();else CancelAttack(blocked?.18f:.40f);pressure=Mathf.Clamp01(pressure+(blocked?.08f:.24f));if(!blocked)ClearDefense();if(chapter)chapter.PlayPunchCue(point,strength,blocked);}
        public static float StrikePose(float t)=>t<0||t>.90f?0:t<.22f?-.35f*Mathf.SmoothStep(0,1,t/.22f):t<.43f?Mathf.Lerp(-.35f,1f,Mathf.SmoothStep(0,1,(t-.22f)/.21f)):t<.52f?1f:Mathf.Lerp(1,0,Mathf.SmoothStep(0,1,(t-.52f)/.38f));
        // Independent attack envelopes; the original StrikePose remains as a regression baseline.
        public static float ProceduralStrike(float age,float wind,float extension,float followThrough,float duration,bool feinting){
            if(age<0||age>=duration)return 0;
            if(age<wind)return -.35f*Mathf.SmoothStep(0,1,age/Mathf.Max(.01f,wind));
            if(feinting)return Mathf.Lerp(-.35f,0,Mathf.SmoothStep(0,1,(age-wind)/Mathf.Max(.01f,duration-wind)));
            if(age<extension)return Mathf.Lerp(-.35f,1,Mathf.SmoothStep(0,1,(age-wind)/Mathf.Max(.01f,extension-wind)));
            if(age<followThrough)return 1;
            return Mathf.SmoothStep(1,0,(age-followThrough)/Mathf.Max(.01f,duration-followThrough));
        }
        // Nearest approach in the short game-physics prediction window. No contact or damage is fabricated.
        public static bool PredictThreat(Vector3 relativePosition,Vector3 relativeVelocity,float horizon,float radius,out float arrival){
            arrival=0;float speed2=relativeVelocity.sqrMagnitude;if(speed2<1.44f||Vector3.Dot(relativePosition,relativeVelocity)>=0)return false;
            arrival=-Vector3.Dot(relativePosition,relativeVelocity)/speed2;
            return arrival>.025f&&arrival<horizon&&(relativePosition+relativeVelocity*arrival).sqrMagnitude<radius*radius;
        }
        static Vector3 Flat(Vector3 p)=>Vector3.ProjectOnPlane(p,Vector3.up);
        void CancelAttack(float cooldown){if(chapter&&chapter.StrikeFocus)chapter.StrikeFocus.Interrupted(this);Striking=false;spent=true;attackAt=-100;comboLeft=0;liveExtension=0;if(rig&&rig.Balance)rig.Balance.SetStrikeDrive(0);nextAttack=Mathf.Max(nextAttack,Time.time+cooldown);}
        public static int ChooseAttackArm(int previous,bool leftBusy,bool rightBusy){
            if(leftBusy&&rightBusy)return -1;
            if(leftBusy)return 1;if(rightBusy)return 0;
            return previous==0?1:0;
        }
        void ClearDefense(){CurrentDefense=Defense.None;threatQueued=false;defenseUntil=0;counterUntil=0;if(rig&&rig.Balance)rig.Balance.SetDefenseIntent(Vector3.zero,0,0,0);}
        bool ClearTravel(Vector3 direction,float distance=.35f){
            if(direction.sqrMagnitude<.001f)return true;
            Vector3 dir=direction.normalized;
            return !Physics.SphereCast(rig.pelvis.position,.23f,dir,out _,distance,SceneryMask,QueryTriggerInteraction.Ignore)
                && (!chestBody||!Physics.SphereCast(chestBody.position,.18f,dir,out _,distance,SceneryMask,QueryTriggerInteraction.Ignore));
        }
        void ObserveThreat(Vector3 right,Vector3 front,bool stable,float dt){
            pressure=Mathf.MoveTowards(pressure,0,dt*.13f);
            if(!stable||Energy<.16f){threatQueued=false;CurrentDefense=Defense.None;return;}
            float now=Time.time;
            if(CurrentDefense!=Defense.None){if(now<defenseUntil)return;CurrentDefense=Defense.None;counterUntil=now+.30f+Skill*.20f;}
            if(threatQueued){
                if(now<defenseReady)return;
                threatQueued=false;
                if(now-lastThreat>.30f)return;
                CancelAttack(.15f);
                float roll=Noise(11+(int)(now*10));defenseSign=threatSide>=0?-1:1;
                CurrentDefense=roll>Mathf.Lerp(.48f,.76f,Skill)?Defense.Block:defenseSign<0?Defense.DodgeLeft:Defense.DodgeRight;
                if(CurrentDefense!=Defense.Block&&!ClearTravel(right*defenseSign,.24f))CurrentDefense=Defense.Block;
                defenseStart=now;defenseUntil=now+Mathf.Lerp(.48f,.65f,1-Energy);
                nextDefenseAt=defenseUntil+Mathf.Lerp(.85f,.32f,Skill)+rig.Condition.Fatigue*.25f;
                rig.Condition.Exert(CurrentDefense==Defense.Block?.008f:.023f);
                return;
            }
            if(now<nextDefenseAt||!chestBody||!headBody)return;
            for(int side=0;side<2;side++){
                var hand=chapter.Player.CombatHand(side);
                if(!hand||!hand.Available||hand.Suspended||!hand.FistIntent||!hand.Body)continue;
                Vector3 offset=hand.Body.position-chestBody.position;
                if(offset.sqrMagnitude>1.5f||Vector3.Dot(front,Flat(offset))<.05f)continue;
                Vector3 relativeVelocity=hand.Body.linearVelocity-chestBody.linearVelocity;
                float arrival;bool upper=PredictThreat(hand.Body.position-headBody.position,relativeVelocity,.34f,.23f,out arrival);
                if(!upper&&!PredictThreat(offset,relativeVelocity,.34f,.29f,out arrival))continue;
                // Awareness is probabilistic and time-limited; the attacker may land before a response begins.
                if(Noise(29+side+(int)(now*12))>Mathf.Lerp(.45f,.88f,Skill)*Mathf.Lerp(.55f,1,Energy)){nextDefenseAt=now+.18f;return;}
                threatSide=Vector3.Dot(offset,right);threatHeight=upper?.25f:0;
                lastThreat=now;defenseReady=now+Mathf.Lerp(.27f,.14f,Skill)+rig.Condition.Fatigue*.09f;
                threatQueued=true;return;
            }
        }
        public static float BoxingDefenseEnvelope(float u){
            u=Mathf.Clamp01(u);
            return u<.28f?Mathf.SmoothStep(0,1,u/.28f):u<.52f?1f:Mathf.SmoothStep(1,0,(u-.52f)/.48f);
        }
        Vector3 DefenseIntent(Vector3 front,Vector3 right,out float crouch,out float guard,out float parry,out Vector3 lean){
            crouch=guard=parry=0;lean=Vector3.zero;if(CurrentDefense==Defense.None)return Vector3.zero;
            float u=Mathf.Clamp01((Time.time-defenseStart)/Mathf.Max(.05f,defenseUntil-defenseStart)),envelope=BoxingDefenseEnvelope(u);
            if(CurrentDefense==Defense.Block){guard=envelope;crouch=.035f*envelope;return Vector3.zero;}
            float side=CurrentDefense==Defense.DodgeLeft?-1f:1f;
            lean=right*side*.22f*envelope;crouch=.065f*envelope;return right*side*.18f*envelope;
        }
        void StartAttack(Vector3 eye){
            int chosen=ChooseAttackArm(arm,rig.Balance.IsArmCovering(0),rig.Balance.IsArmCovering(1));
            if(chosen<0)return;arm=chosen;sequence++;
            // Only alternating left and right straight punches remain selectable.
            style=arm==0?0:1;feint=false;
            if(comboLeft<=0)comboLeft=Energy>.45f&&Noise(4)<Aggression*.65f?2:1;
            attackClip=arm==0?"Left_Jab":"Right_Cross";
            float speed=Mathf.Lerp(1.22f,.90f,Energy)*Mathf.Lerp(1.08f,.94f,Skill);
            windup=(arm==0?.11f:.15f)*speed;peak=windup+(arm==0?.14f:.17f)*speed;follow=peak+.045f*speed;
            attackDuration=follow+(arm==0?.25f:.30f)*speed;attackPower=arm==0?.82f:1f;attackReach=1.03f;
            focusRecoveryBonus=0;attackAt=Time.time;attackTarget=AimPoint(eye);commitOrigin=attackTarget;spent=false;hitLanded=false;rig.Condition.Exert(feint?.016f:.035f+attackPower*.018f);
        }
        Vector3 AimPoint(Vector3 eye){
            // VR target height comes from the tracked avatar, not a fixed world position.
            return eye-Vector3.up*.16f;
        }
        // Solve kinematic performance against the exact same connected anchors used by the active ragdoll.
        // Independent translation offsets can stretch the joints and introduce a violent correction at handoff.
        public static Vector3 AttachedPosition(Vector3 parentPosition,Quaternion parentRotation,Vector3 connectedAnchor,Quaternion childRotation,Vector3 childAnchor){
            return parentPosition+parentRotation*connectedAnchor-childRotation*childAnchor;
        }
        Vector3 ResolveIdlePosition(int i){
            if(idleResolved[i])return idlePositions[i];
            int parent=idleParent[i];
            if(parent>=0)idlePositions[i]=AttachedPosition(ResolveIdlePosition(parent),idleRotations[parent],idleParentAnchor[i],idleRotations[i],idleChildAnchor[i]);
            idleResolved[i]=true;return idlePositions[i];
        }
        void IdlePerformance(){
            // Feet stay planted before combat. Head and torso perform separately; no rigid whole-body spin.
            Vector3 toward=Flat(chapter.Player.HeadTransform.position-center);
            float yaw=toward.sqrMagnitude>.04f?Mathf.Clamp(Vector3.SignedAngle(heading*Vector3.forward,toward,Vector3.up),-48,48):0;
            float dt=Time.fixedDeltaTime;actAge+=dt;actBlend=Mathf.MoveTowards(actBlend,reunionAct>=4?1:0,dt*1.2f);
            float attention=reunionAct==0?0:Mathf.SmoothStep(0,1,actAge/.85f);lookYaw=Mathf.MoveTowards(lookYaw,yaw*attention,dt*65f);
            float distance=toward.magnitude;float pitch=Vector3.SignedAngle(Vector3.ProjectOnPlane(chapter.Player.HeadTransform.position-headBody.position,Vector3.up),chapter.Player.HeadTransform.position-headBody.position,heading*Vector3.right);
            lookPitch=Mathf.MoveTowards(lookPitch,Mathf.Clamp(pitch,-12,12)*attention,dt*30f);
            float t=Time.time;bool talking=Time.time<speechUntil;bool argument=chapter.State==CampaignChapter.Phase.Argument;
            if(performance!=null)performance.Tick(talking&&reunionAct>=4?"Talk_Angry":argument||reunionAct>0?"Idle_Alert":"Idle_Relaxed",dt);
            float emotion=reunionAct==2?.35f:reunionAct==3?.14f:reunionAct==4?-.42f:reunionAct>=5?-.72f:0;
            if(distance<.75f)emotion=Mathf.Min(emotion,-.30f);
            faceEmotion=Mathf.MoveTowards(faceEmotion,emotion,dt*1.1f);
            if(skin)skin.SetFace(faceEmotion,talking?Mathf.Max(0,Mathf.Sin(t*5.7f))*.55f:0,Mathf.Clamp((yaw-lookYaw)/22f,-1,1)*attention);
            for(int i=0;i<bones.Length;i++){
                var b=bones[i];Vector3 p=center+heading*local[i];Quaternion q=heading*rotations[i];string n=b.name;
                if(n=="Chest"||n=="Head"||n.EndsWith("Arm")||n.EndsWith("Forearm")||n.EndsWith("Hand")){
                    float breath=Mathf.Sin(t*2.1f)*1.2f;
                    if(n=="Chest")q=Quaternion.AngleAxis(breath,heading*Vector3.right)*q;
                    float turn=n=="Head"?lookYaw:lookYaw*(n=="Chest"?.30f:.20f);q=Quaternion.AngleAxis(turn,Vector3.up)*q;
                    if(n=="Head")q=Quaternion.AngleAxis(lookPitch,heading*Vector3.right)*q;
                    if(n.EndsWith("Forearm")||n.EndsWith("Hand")){
                        float side=n.StartsWith("Left ")?-1:1;float envelope=Mathf.Sin(Mathf.PI*Mathf.Clamp01(actAge/2.8f));
                        float gesture=talking&&side>0?(reunionAct<=3?16f:26f)*envelope+Mathf.Sin(t*2.2f)*5f:0;
                        q=Quaternion.AngleAxis(gesture+actBlend*22f,heading*Vector3.right)*q;
                    }
                }
                int bone=CampaignApprovedActor.BoneIndex(n);if(performance!=null&&bone>=0&&(bone==1||bone==2||bone>=3&&bone<=5||bone>=9&&bone<=11)&&performance.Pose(bone,out _,out var delta)){
                    q=Quaternion.Slerp(q,heading*delta*rotations[i],Mathf.Lerp(.18f,.30f,actBlend));
                }
                idlePositions[i]=p;idleRotations[i]=q;idleResolved[i]=false;
            }
            for(int i=0;i<bones.Length;i++){
                previousPosePosition[i]=bones[i].position;previousPoseRotation[i]=bones[i].rotation;
                bones[i].MovePosition(ResolveIdlePosition(i));bones[i].MoveRotation(idleRotations[i]);
            }
            previousPoseAt=Time.fixedTime;poseSampleReady=true;
        }
        void FixedUpdate(){
            if(!rig||!chapter||!chapter.Player)return;
            if(freeRoam&&Time.unscaledTime>=nextPriorityAt&&chapter.Player.HeadTransform){
                nextPriorityAt=Time.unscaledTime+.65f;float distance=(chapter.Player.HeadTransform.position-rig.pelvis.position).sqrMagnitude;
                bool urgent=rig.GrabCount>0||rig.Balance.Recovering||rig.Condition.Incapacitated||Striking||rig.Balance.Guarding;
                nearPriority=urgent||distance<(nearPriority?100f:64f);rig.SetSimulationPriority(nearPriority);
            }
            if(rig.Condition.Incapacitated){if(Animated)EnterPhysics();ClearDefense();CancelAttack(.5f);rig.Balance.SetCampaignCombat(Vector3.zero,-1,0,false);rig.Balance.AutoGetUp=false;if(!rig.fallen)rig.Fall();return;}
            if(Animated&&chapter.DialogueActive&&!chapter.Player.MenuOpen&&chapter.Player.HeadReady&&Application.isFocused){IdlePerformance();return;}
            if(chapter.Player.MenuOpen||chapter.Player.CampaignLocked||!chapter.Player.HeadReady||!Application.isFocused){eyeReady=false;ClearDefense();CancelAttack(.45f);if(!Animated)rig.Balance.SetCampaignCombat(Vector3.zero,-1,0,false);return;}
            if(freeRoam){
                rig.Balance.AutoGetUp=true;
                bool grabbed=rig.GrabCount>0;if(wasGrabbed&&!grabbed)releaseAt=Time.time;wasGrabbed=grabbed;
                float distance=(chapter.Player.HeadTransform.position-rig.pelvis.position).sqrMagnitude;
                if(Hostile&&!grabbed&&Time.time>townThreatUntil&&(distance>4f||Time.time-townContactAt>15f)){Hostile=false;ClearDefense();CancelAttack(.5f);}
                if(grabbed||Time.time-releaseAt<.8f)rig.Balance.SetAwareness(chapter.Player.HeadTransform.position,grabbed?.85f:.45f);
                else rig.Balance.SetAwareness(chapter.Player.HeadTransform.position,Mathf.Clamp01(1f-Mathf.Sqrt(distance)/5f)*(Hostile?1f:.55f));
            }
            bool fighting=Hostile&&(freeRoam?!chapter.GameplayPaused:chapter.State==CampaignChapter.Phase.Fight);if(fighting){preparingReunion=false;rig.Balance.SetReunionPerformance(false,0,0);}
            if(Animated){if(!fighting){IdlePerformance();return;}EnterPhysics();}
            if(!fighting){ClearDefense();CancelAttack(.45f);
                if(preparingReunion&&chapter.State==CampaignChapter.Phase.Argument){
                    float beatDt=Time.fixedDeltaTime;actAge+=beatDt;
                    Vector3 reunionEye=chapter.Player.HeadTransform.position;Vector3 reunionDelta=Flat(reunionEye-rig.pelvis.position);float reunionDist=reunionDelta.magnitude;Vector3 dir=reunionDist>.05f?reunionDelta/reunionDist:Vector3.zero;
                    float guardTarget=reunionAct>=6?1f:reunionAct==5?.72f:reunionAct==4?.38f:.06f;
                    actBlend=Mathf.MoveTowards(actBlend,guardTarget,beatDt*.85f);
                    Vector3 step=reunionDist<.85f?-dir*.25f:reunionAct>=6&&reunionDist>1.4f&&reunionDist<2.5f?dir*.23f:Vector3.zero;
                    if(!ClearTravel(step,.25f))step=Vector3.zero;
                    rig.Balance.SetCombatIntent(reunionEye-Vector3.up*.26f,-1,0,true,step,0,0);rig.Balance.SetCombatMotion(null,0);
                    bool speaking=Time.time<speechUntil;
                    float wave=speaking?Mathf.Sin(Mathf.PI*Mathf.Clamp01(actAge/3.0f))*(reunionAct>=4?.85f:.48f):0;
                    rig.Balance.SetReunionPerformance(true,actBlend,wave);
                    float emotion=reunionAct==2?.35f:reunionAct==3?.14f:reunionAct==4?-.42f:reunionAct>=5?-.72f:0;
                    if(reunionDist<.75f)emotion=Mathf.Min(emotion,-.30f);
                    faceEmotion=Mathf.MoveTowards(faceEmotion,emotion,beatDt*1.1f);
                    float gaze=chestBody&&dir.sqrMagnitude>.01f?Mathf.Clamp(Vector3.SignedAngle(Flat(chestBody.transform.forward),dir,Vector3.up)/45f,-1,1):0;
                    if(skin)skin.SetFace(faceEmotion,speaking?Mathf.Max(0,Mathf.Sin(Time.time*5.7f))*.55f:0,gaze);return;
                }
                if(freeRoam&&skin)skin.SetFace(-Mathf.Clamp01(rig.Condition.Severity+rig.Condition.Fatigue*.35f+(rig.GrabCount>0?.35f:0)),0,0);
                rig.Balance.SetCampaignCombat(Vector3.zero,-1,0,false);return;}
            float dt=Time.fixedDeltaTime;
            Vector3 eye=chapter.Player.HeadTransform.position;
            if(eyeReady)eyeVelocity=Vector3.Lerp(eyeVelocity,Vector3.ClampMagnitude((eye-lastEye)/Mathf.Max(.001f,dt),2.2f),1-Mathf.Exp(-dt*9));else eyeVelocity=Vector3.zero;
            lastEye=eye;eyeReady=true;
            Vector3 delta=Flat(eye-rig.pelvis.position);float dist=delta.magnitude;
            Vector3 front=dist>.04f?delta/dist:Flat(rig.pelvis.transform.forward).normalized;
            if(front.sqrMagnitude<.01f)front=Vector3.forward;
            Vector3 right=Vector3.Cross(Vector3.up,front);
            Vector3 target=AimPoint(eye);
            bool stable=rig.Balance.StableForCombat&&rig.GrabCount==0&&!rig.Balance.Guarding&&rig.Balance.CoveringHands<2;
            Vector3 facing=Flat(rig.pelvis.transform.forward);
            bool aligned=facing.sqrMagnitude>.01f&&Vector3.Angle(facing,front)<58f;
            ObserveThreat(right,front,stable,dt);
            bool defending=CurrentDefense!=Defense.None;
            bool allowed=stable&&Energy>.16f&&aligned&&!defending;
            if((!allowed||rig.Balance.IsArmCovering(arm))&&attackAt>-90)CancelAttack(.55f);
            if(Time.time>=nextOrbit){orbitSign=-orbitSign;nextOrbit=Time.time+2.0f+(sequence%3)*.3f;}
            float age=Time.time-attackAt;
            if(attackAt>-90&&age>attackDuration){
                attackAt=-100;comboLeft=Mathf.Max(0,comboLeft-1);float recovery=hitLanded||feint?0:.22f;
                nextAttack=Time.time+(comboLeft>0&&dist<1.15f?.17f:Mathf.Lerp(1.15f,.55f,Aggression)+rig.Condition.Fatigue*.65f)+recovery+focusRecoveryBonus;focusRecoveryBonus=0;if(dist>1.15f)comboLeft=0;
            }
            if(allowed&&attackAt<-90&&(Time.time>=nextAttack||Time.time<counterUntil)&&dist>.38f&&dist<1.08f){StartAttack(eye);counterUntil=0;}
            target=AimPoint(eye);
            age=Time.time-attackAt;
            float ext=allowed?ProceduralStrike(age,windup,peak,follow,attackDuration,feint):0;
            if(hitLanded&&attackAt>-90)ext=Mathf.Max(0,contactExtension)*Mathf.SmoothStep(1,0,(Time.time-contactAt)/.19f);
            liveExtension=ext;
            bool attacking=attackAt>-90;
            // The live target is sampled during anticipation, then committed; the player can evade.
            if(attacking&&age<windup){Vector3 lead=Vector3.ClampMagnitude(eyeVelocity*.065f,.09f);Vector3 desired=commitOrigin+Vector3.ClampMagnitude(target+lead-commitOrigin,.17f);attackTarget=Vector3.MoveTowards(attackTarget,desired,dt*1.5f);}
            Striking=allowed&&!feint&&!spent&&age>=Mathf.Lerp(windup,peak,.35f)&&age<=follow;
            if(!freeRoam&&allowed&&FocusCommitted&&FocusMajor&&chapter.StrikeFocus)chapter.StrikeFocus.TryBegin(this);
            Vector3 move=Vector3.zero,defensiveLean=Vector3.zero;float crouch=0,guard=0,parry=0;
            if(stable){
                float distanceGoal=Mathf.Lerp(1.05f,.76f,Aggression)+pressure*.17f+(1-Energy)*.10f;
                if(dist>distanceGoal+.10f)move=front*Mathf.Clamp((dist-distanceGoal)*1.35f,.12f,.82f);
                else if(dist<distanceGoal-.25f||pressure>.65f&&!attacking)move=-front*(.30f+pressure*.20f);
                else if(!attacking&&!defending)move=right*orbitSign*Mathf.Lerp(.08f,.20f,Skill);
                if(attacking){move=front*(ext>0&&!feint&&!spent?.18f+.45f*ext*attackPower:0);if(dist<.46f||dist>attackReach+.45f)move=Vector3.zero;}
                if(defending)move=DefenseIntent(front,right,out crouch,out guard,out parry,out defensiveLean);
                if(!ClearTravel(move,.30f))move=Vector3.zero;
                if(move.sqrMagnitude>.08f)rig.Condition.Exert(dt*.006f);
            }
            rig.Balance.SetDefenseIntent(defensiveLean,crouch,guard,parry);
            float twist=8f+(attacking?(arm==0?1f:-1f)*ext*22f:0f);
            if(defending&&CurrentDefense!=Defense.Block)twist+=defenseSign*BoxingDefenseEnvelope(Mathf.Clamp01((Time.time-defenseStart)/Mathf.Max(.05f,defenseUntil-defenseStart)))*8f;
            if(skin)skin.SetFace(-Mathf.Clamp01(.24f+pressure*.25f+rig.Condition.Fatigue*.30f+rig.Condition.Severity*.22f),Time.time<speechUntil?.45f:0,0);
            rig.Balance.SetCombatIntent(attacking?attackTarget:target,arm,ext,true,move,twist,style);
            rig.Balance.SetStrikeDrive(Striking?attackPower:0);
            rig.Balance.SetCombatMotion(attacking?attackClip:null,attacking?Mathf.Clamp01(age/Mathf.Max(.01f,attackDuration)):0);
            if(hitLanded&&attacking)rig.Balance.SetCombatMotion(null,0);
        }
        void OnDestroy(){for(int i=0;i<focusHandMeshes.Length;i++)if(focusHandMeshes[i])Destroy(focusHandMeshes[i]);}
        public void Contact(Collision c,int contactArm){
            if(!Striking||spent||contactArm!=arm||rig.Balance.IsArmCovering(contactArm)||c==null||c.contactCount==0)return;
            if(c.rigidbody&&c.rigidbody.GetComponentInParent<EuphoriaRig>()==rig)return;
            var playerHand=c.rigidbody?c.rigidbody.GetComponent<EuphoriaPhysicalHand>():null;
            var torso=c.rigidbody?c.rigidbody.GetComponent<EuphoriaBodyProxy>():null;
            if(!playerHand&&!torso){if(c.relativeVelocity.sqrMagnitude>.36f){CancelAttack(.35f);rig.Balance.SetStrikeDrive(0);}return;}
            float speed=Mathf.Abs(Vector3.Dot(c.relativeVelocity,c.GetContact(0).normal));
            if(speed<.60f)return;
            if(chapter.StrikeFocus)chapter.StrikeFocus.Contact(this,torso!=null);
            spent=true;Striking=false;hitLanded=true;contactAt=Time.time;contactExtension=liveExtension;rig.Balance.SetStrikeDrive(0);Vector3 point=c.GetContact(0).point;
            chapter.PlayPunchCue(point,Mathf.Clamp(speed+c.impulse.magnitude*.25f,1.5f,8f));
            if(torso&&!freeRoam)chapter.ReceiveHit(Mathf.Clamp((.055f+speed*.009f)*attackPower,.04f,.115f));
            if(EuphoriaQuestPlayer.HapticsOn){
                foreach(var node in new[]{XRNode.LeftHand,XRNode.RightHand}){
                    if(playerHand&&playerHand.node!=node)continue;
                    var device=InputDevices.GetDeviceAtXRNode(node);if(device.TryGetHapticCapabilities(out var cap)&&cap.supportsImpulse)device.SendHapticImpulse(0,torso?.40f:.23f,.065f);
                }
            }
        }
    }
}
