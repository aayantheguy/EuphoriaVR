using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
namespace EuphoriaVR {
    // Quiet performance before the confrontation; one physical pose owner from the first combat contact onward.
    [DefaultExecutionOrder(-10)]
    public sealed class CampaignOpponent:MonoBehaviour {
        public bool Hostile;
        public bool Civilian{get;private set;}
        public bool CanSuspend=>Civilian&&rig&&rig.GrabCount==0&&!Striking;
        public bool Striking{get;private set;}
        public bool Animated{get;private set;}
        CampaignChapter chapter;EuphoriaRig rig;Rigidbody[] bones;
        Vector3[] local,idlePositions,idleChildAnchor,idleParentAnchor;Quaternion[] rotations,idleRotations;Quaternion heading;
        int[] idleParent;bool[] idleResolved;
        Vector3 center,attackTarget;EuphoriaSmoothHuman skin;CampaignApprovedActor.MotionBank motionBank;CampaignApprovedActor.MotionLayer performance;float speechUntil;float nextAttack,attackAt=-100,orbitSign=1f;
        int arm,style,comboLeft,sequence;bool spent;float nextOrbit,strikeSeconds;Vector3 attackHeading;
        float defenseUntil,nextDefense,defenseDirection;Vector3 lastEye;bool eyeSampled;Vector3 eyeVelocity;
        public static float StrikeDuration(int kind)=>kind==0?.67f:kind==1?.84f:kind==2?.96f:kind==3?.82f:1.02f;
        public static float StrikeWindup(int kind)=>kind==0?.24f:kind==1?.29f:kind==2?.34f:kind==3?.28f:.35f;
        public static float StrikeExtension(int kind,float phase){
            float wind=StrikeWindup(kind),peak=kind==0?.45f:kind==2?.56f:.53f;
            if(phase<0||phase>=1)return 0;
            if(phase<wind)return -.35f*Mathf.SmoothStep(0,1,phase/wind);
            if(phase<peak)return Mathf.Lerp(-.35f,1,Mathf.SmoothStep(0,1,(phase-wind)/(peak-wind)));
            return 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(peak+.06f,1,phase));
        }
        public static bool StrikeWindow(int kind,float phase)=>phase>=StrikeWindup(kind)+.065f&&phase<=(kind==2?.67f:kind==4?.65f:.62f);
        public void Setup(CampaignChapter owner,EuphoriaRig body,bool civilian=false){
            chapter=owner;rig=body;Civilian=civilian;rig.Condition.ConfigureCampaignFight();rig.Balance.MaxStep=.50f;rig.Balance.StepTime=.26f;rig.Balance.CaptureMargin=.085f;rig.Balance.BraceTilt=36f;motionBank=CampaignApprovedActor.LoadMotion("Stranger");if(motionBank!=null)performance=new CampaignApprovedActor.MotionLayer(motionBank);rig.Balance.SetMotionReference(motionBank);skin=rig.GetComponentInChildren<EuphoriaSmoothHuman>();bones=rig.GetComponentsInChildren<Rigidbody>();
            local=new Vector3[bones.Length];rotations=new Quaternion[bones.Length];
            idlePositions=new Vector3[bones.Length];idleRotations=new Quaternion[bones.Length];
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
            center=rig.pelvis.position-Vector3.up;heading=Quaternion.LookRotation(Vector3.back);
            for(int i=0;i<bones.Length;i++){
                var b=bones[i];local[i]=Quaternion.Inverse(heading)*(b.position-center);rotations[i]=Quaternion.Inverse(heading)*b.rotation;
                if(b.name.EndsWith("Hand"))b.gameObject.AddComponent<CampaignOpponentContact>().Owner=this;
                if(!b.isKinematic){b.linearVelocity=Vector3.zero;b.angularVelocity=Vector3.zero;}
                b.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;b.isKinematic=true;
            }
            rig.Balance.enabled=false;Animated=true;nextAttack=Time.time+1.4f;
        }
        public void EnterPhysics(){
            if(Animated){
                Animated=false;foreach(var b in bones){b.isKinematic=false;b.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;b.linearVelocity=Vector3.zero;b.angularVelocity=Vector3.zero;b.WakeUp();}
                rig.Balance.enabled=true;rig.ResumeMuscles();rig.Balance.AutoGetUp=true;
            }
            CancelAttack(.60f);
        }
        public void SpeakFor(float seconds){speechUntil=Time.time+Mathf.Max(0,seconds);}
        public void PlayerPunch(Vector3 point,float strength){if(Civilian)Hostile=true;if(Animated)EnterPhysics();else CancelAttack(Mathf.Lerp(.16f,.48f,Mathf.InverseLerp(1.2f,8f,strength)));if(chapter)chapter.PlayPunchCue(point,strength);}
        public static float StrikePose(float t)=>t<0||t>.90f?0:t<.22f?-.35f*Mathf.SmoothStep(0,1,t/.22f):t<.43f?Mathf.Lerp(-.35f,1f,Mathf.SmoothStep(0,1,(t-.22f)/.21f)):t<.52f?1f:Mathf.Lerp(1,0,Mathf.SmoothStep(0,1,(t-.52f)/.38f));
        static Vector3 Flat(Vector3 p)=>Vector3.ProjectOnPlane(p,Vector3.up);
        void CancelAttack(float cooldown){Striking=false;spent=true;attackAt=-100;comboLeft=0;nextAttack=Mathf.Max(nextAttack,Time.time+cooldown);}
        public static int ChooseAttackArm(int previous,bool leftBusy,bool rightBusy)=>ProceduralPunch.PickArm(0,previous,leftBusy,rightBusy);
        void StartAttack(Vector3 eye,float lateral,float distance){
            int chosen=ProceduralPunch.PickArm(lateral,arm,rig.Balance.IsArmCovering(0),rig.Balance.IsArmCovering(1));
            if(chosen<0)return;arm=chosen;sequence++;
            // Off-axis players are met with a same-side hook or straight, not a frontal replay.
            style=Mathf.Abs(lateral)>.38f?2:distance<.63f&&sequence%3==0?4:sequence%5==0?3:sequence%4==0?2:arm==0?0:1;
            if(comboLeft<=0)comboLeft=rig.Condition.Endurance>.65f&&sequence%3==0?3:sequence%2==0?2:1;
            strikeSeconds=StrikeDuration(style)*Mathf.Lerp(1f,1.20f,rig.Condition.Fatigue);
            attackAt=Time.time;attackHeading=ProceduralPunch.FlatDirection(eye-rig.pelvis.position,rig.pelvis.transform.forward);
            attackTarget=ProceduralPunch.ContactPoint(eye,rig.pelvis.position,style);spent=false;
            rig.Condition.Exert(style==0?.025f:style==1?.042f:.055f);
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
            float yaw=toward.sqrMagnitude>.04f?Mathf.Clamp(Vector3.SignedAngle(heading*Vector3.forward,toward,Vector3.up),-35,35):0;
            float t=Time.time;bool talking=Time.time<speechUntil;bool argument=chapter.State==CampaignChapter.Phase.Argument;
            if(performance!=null)performance.Tick(talking?"Talk_Angry":argument?"Idle_Alert":"Idle_Relaxed",Time.fixedDeltaTime);
            if(skin)skin.SetFace(talking?-.42f:-.12f,talking?Mathf.Max(0,Mathf.Sin(t*6.5f))*.70f:0,yaw/35f);
            for(int i=0;i<bones.Length;i++){
                var b=bones[i];Vector3 p=center+heading*local[i];Quaternion q=heading*rotations[i];string n=b.name;
                if(n=="Chest"||n=="Head"||n.EndsWith("Arm")||n.EndsWith("Forearm")||n.EndsWith("Hand")){
                    float breath=Mathf.Sin(t*2.1f)*1.2f;
                    if(n=="Chest")q=Quaternion.AngleAxis(breath,heading*Vector3.right)*q;
                    float turn=n=="Head"?yaw:yaw*.17f;q=Quaternion.AngleAxis(turn,Vector3.up)*q;
                    if(talking&&n.StartsWith("Right ")&&(n.EndsWith("Forearm")||n.EndsWith("Hand")))q=Quaternion.AngleAxis(Mathf.Sin(t*2.2f)*8f,heading*Vector3.right)*q;
                }
                int bone=CampaignApprovedActor.BoneIndex(n);if(performance!=null&&bone>=0&&(bone==1||bone==2||bone>=3&&bone<=5||bone>=9&&bone<=11)&&performance.Pose(bone,out _,out var delta)){
                    q=Quaternion.Slerp(q,heading*delta*rotations[i],.35f);
                }
                idlePositions[i]=p;idleRotations[i]=q;idleResolved[i]=false;
            }
            for(int i=0;i<bones.Length;i++){
                bones[i].MovePosition(ResolveIdlePosition(i));bones[i].MoveRotation(idleRotations[i]);
            }
        }
        void FixedUpdate(){
            if(!rig||!chapter||!chapter.Player)return;
            if(Animated&&chapter.DialogueActive&&!chapter.Player.MenuOpen&&chapter.Player.HeadReady&&Application.isFocused){IdlePerformance();return;}
            if(chapter.Player.MenuOpen||chapter.Player.CampaignLocked||!chapter.Player.HeadReady||!Application.isFocused){eyeSampled=false;eyeVelocity=Vector3.zero;defenseUntil=0;CancelAttack(.45f);if(!Animated)rig.Balance.SetCampaignCombat(Vector3.zero,-1,0,false);return;}
            bool fighting=Hostile&&(Civilian?!chapter.IsMenu&&!chapter.DialogueActive&&!chapter.IsTransitioning&&Flat(chapter.Player.HeadTransform.position-rig.pelvis.position).sqrMagnitude<36f:chapter.State==CampaignChapter.Phase.Fight);
            if(Animated){if(!fighting){IdlePerformance();return;}EnterPhysics();}
            if(rig.Condition.Incapacitated){CancelAttack(.5f);rig.Balance.SetCampaignCombat(Vector3.zero,-1,0,false);rig.Balance.AutoGetUp=Civilian;if(Civilian)Hostile=false;return;}
            if(!fighting){eyeSampled=false;eyeVelocity=Vector3.zero;CancelAttack(.45f);rig.Balance.SetCampaignCombat(Vector3.zero,-1,0,false);return;}
            float dt=Time.fixedDeltaTime;
            Vector3 eye=chapter.Player.HeadTransform.position;
            Vector3 observed=eyeSampled?Vector3.ClampMagnitude((eye-lastEye)/Mathf.Max(dt,.001f),2.5f):Vector3.zero;
            eyeVelocity=Vector3.Lerp(eyeVelocity,observed,1-Mathf.Exp(-dt*12));lastEye=eye;eyeSampled=true;
            Vector3 delta=Flat(eye-rig.pelvis.position);float dist=delta.magnitude;
            Vector3 front=dist>.04f?delta/dist:Flat(rig.pelvis.transform.forward).normalized;
            if(front.sqrMagnitude<.01f)front=Vector3.forward;
            Vector3 right=Vector3.Cross(Vector3.up,front);
            Vector3 target=ProceduralPunch.ContactPoint(eye,rig.pelvis.position,style);
            bool stable=rig.Balance.StableForCombat&&rig.GrabCount==0&&rig.Balance.CoveringHands<2;
            // A visible incoming fist can provoke a small step or a guard; no immunity or auto-hit.
            if(stable&&rig.Balance.IncomingWarning&&Time.time>=nextDefense&&attackAt<-90&&dist<1.65f){
                defenseDirection=Vector3.Dot(rig.Balance.WarningDirection,right)>0?-1f:1f;defenseUntil=Time.time+.33f;nextDefense=Time.time+1.10f;
            }
            bool defensive=Time.time<defenseUntil;
            Vector3 facing=Flat(rig.pelvis.transform.forward);
            Vector3 bodyForward=ProceduralPunch.FlatDirection(facing,front),bodyRight=Vector3.Cross(Vector3.up,bodyForward);
            float lateral=Vector3.Dot(front,bodyRight);
            bool aligned=Vector3.Angle(bodyForward,front)<68f;
            bool allowed=stable&&!rig.Balance.Guarding&&!defensive&&rig.Condition.Endurance>.18f&&aligned;
            // Launch requires a stable stance; a deliberate weight transfer need not cancel a live strike.
            bool canContinue=rig.Balance.CanContinueStrike&&rig.GrabCount==0&&!rig.Balance.Guarding&&!rig.Balance.IsArmCovering(arm)&&!defensive;
            if(!canContinue&&attackAt>-90)CancelAttack(.40f);
            if(Time.time>=nextOrbit){orbitSign=-orbitSign;nextOrbit=Time.time+2.0f+(sequence%3)*.3f;}
            float age=Time.time-attackAt;
            float attackDuration=Mathf.Max(.01f,strikeSeconds);
            if(attackAt>-90&&age>attackDuration){
                attackAt=-100;comboLeft=Mathf.Max(0,comboLeft-1);nextAttack=Time.time+(comboLeft>0&&dist<1.15f?.10f:Mathf.Lerp(.36f,1.05f,rig.Condition.Fatigue));if(dist>1.15f)comboLeft=0;
            }
            if(allowed&&attackAt<-90&&Time.time>=nextAttack&&dist>.38f&&dist<1.02f){StartAttack(eye,lateral,dist);canContinue=rig.Balance.CanContinueStrike&&rig.GrabCount==0&&!rig.Balance.Guarding&&!rig.Balance.IsArmCovering(arm)&&!defensive;}
            target=ProceduralPunch.ContactPoint(eye,rig.pelvis.position,style);
            age=Time.time-attackAt;
            attackDuration=Mathf.Max(.01f,strikeSeconds);
            float phase=Mathf.Clamp01(age/attackDuration);
            float ext=attackAt>-90?StrikeExtension(style,phase):0;
            bool attacking=attackAt>-90;
            // The live target is sampled during anticipation, then committed; the player can evade.
            if(attacking&&phase<StrikeWindup(style)){
                attackTarget=Vector3.Lerp(attackTarget,target+Vector3.ClampMagnitude(eyeVelocity*.065f,.10f),1-Mathf.Exp(-dt*16f));
                attackHeading=Vector3.RotateTowards(attackHeading,ProceduralPunch.FlatDirection(attackTarget-rig.pelvis.position,attackHeading),dt*5.2f,0).normalized;
            }
            Striking=canContinue&&!spent&&attacking&&StrikeWindow(style,phase);
            Vector3 move=Vector3.zero;
            if(stable||attacking&&canContinue){
                if(dist>.89f)move=front*Mathf.Clamp((dist-.77f)*1.65f,.14f,.93f);
                else if(dist<.52f)move=-front*.40f;
                else if(!attacking)move=right*orbitSign*.28f;
                if(defensive)move=-front*.38f+right*defenseDirection*.46f;
                else if(attacking){float drive=ProceduralPunch.Drive(style,phase);move=attackHeading*(spent?0:.08f+drive*(style==0?.55f:.87f));if(dist<.45f)move*=.2f;}
                // Keep pursuit from pushing through the alley walls or into solid scenery.
                if(move.sqrMagnitude>.001f&&Physics.SphereCast(rig.pelvis.position,.23f,move.normalized,out _,.30f,~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer)),QueryTriggerInteraction.Ignore))move=Vector3.zero;
                if(move.sqrMagnitude>.08f)rig.Condition.Exert(dt*.006f);
            }
            float twist=attacking?ProceduralPunch.HipYaw(arm,style,phase):0;
            if(skin)skin.SetFace(-.48f,Time.time<speechUntil?.45f:0,Mathf.Clamp(lateral,-.65f,.65f));
            rig.Balance.SetCombatIntent(attacking?attackTarget:target,arm,ext,true,move,twist,style);
            rig.Balance.SetProceduralStrike(attacking,phase,attackHeading,!spent);
        }
        public void Contact(Collision c,int contactArm,Rigidbody hand){
            if(attackAt<-90||spent||contactArm!=arm||rig.Balance.IsArmCovering(contactArm)||!hand||c==null||!c.collider||c.contactCount==0)return;
            float phase=(Time.time-attackAt)/Mathf.Max(.01f,strikeSeconds);
            if(phase<StrikeWindup(style)||phase>ProceduralPunch.Peak(style)+.10f)return;
            if(c.collider.GetComponentInParent<EuphoriaRig>()==rig)return;
            var playerHand=c.rigidbody?c.rigidbody.GetComponent<EuphoriaPhysicalHand>():null;
            var torso=c.rigidbody?c.rigidbody.GetComponent<EuphoriaBodyProxy>():null;
            float speed=Mathf.Abs(Vector3.Dot(c.relativeVelocity,c.GetContact(0).normal));
            Vector3 handVelocity=hand.GetPointVelocity(c.GetContact(0).point)-rig.pelvis.linearVelocity;
            if(speed<.60f||Vector3.Dot(handVelocity,attackHeading)<.24f)return;
            bool scored=Striking;spent=true;Striking=false;rig.Balance.StopStrikeDrive();
            // Recover on real obstruction as well as player contact. Never continue powering into a wall.
            attackAt=Mathf.Min(attackAt,Time.time-strikeSeconds*(ProceduralPunch.Peak(style)+.07f));
            if(!playerHand&&!torso)return;if(!scored)return;Vector3 point=c.GetContact(0).point;
            chapter.PlayPunchCue(point,Mathf.Clamp(speed+c.impulse.magnitude*.25f,1.5f,8f));
            if(torso){float weight=style==0?.80f:style==1?1.04f:1.12f;chapter.ReceiveHit(Mathf.Clamp((.047f+speed*.010f)*weight,.04f,.13f),Civilian);}
            if(EuphoriaQuestPlayer.HapticsOn){
                foreach(var node in new[]{XRNode.LeftHand,XRNode.RightHand}){
                    if(playerHand&&playerHand.node!=node)continue;
                    var device=InputDevices.GetDeviceAtXRNode(node);if(device.TryGetHapticCapabilities(out var cap)&&cap.supportsImpulse)device.SendHapticImpulse(0,torso?.40f:.23f,.065f);
                }
            }
        }
    }
}
