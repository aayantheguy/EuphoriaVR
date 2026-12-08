using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
namespace EuphoriaVR {
    // Quiet performance before the confrontation; one physical pose owner from the first combat contact onward.
    [DefaultExecutionOrder(-10)]
    public sealed class CampaignOpponent:MonoBehaviour {
        public bool Hostile;
        public bool Striking{get;private set;}
        public bool Animated{get;private set;}
        CampaignChapter chapter;EuphoriaRig rig;Rigidbody[] bones;
        Vector3[] local,idlePositions,idleChildAnchor,idleParentAnchor;Quaternion[] rotations,idleRotations;Quaternion heading;
        int[] idleParent;bool[] idleResolved;
        Vector3 center,attackTarget;EuphoriaSmoothHuman skin;CampaignApprovedActor.MotionBank motionBank;CampaignApprovedActor.MotionLayer performance,speechLayer;float tension,voiceBlend,gazeYaw,gazePitch,faceEmotion,faceSpeech,speechStart,challenge,combatStart=-100f;int dialogueStyle;string attackClip="Left_Jab";float speechUntil;float nextAttack,attackAt=-100,orbitSign=1f;
        int arm,style,comboLeft,sequence;bool spent;float nextOrbit;
        public void Setup(CampaignChapter owner,EuphoriaRig body){
            chapter=owner;rig=body;motionBank=CampaignApprovedActor.LoadMotion("Stranger");if(motionBank!=null){performance=new CampaignApprovedActor.MotionLayer(motionBank);speechLayer=new CampaignApprovedActor.MotionLayer(motionBank);}rig.Balance.SetMotionReference(motionBank);skin=rig.GetComponentInChildren<EuphoriaSmoothHuman>();bones=rig.GetComponentsInChildren<Rigidbody>();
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
                Animated=false;combatStart=Time.time;foreach(var b in bones){b.isKinematic=false;b.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;b.linearVelocity=Vector3.zero;b.angularVelocity=Vector3.zero;b.WakeUp();}
                rig.Balance.enabled=true;rig.ResumeMuscles();rig.Balance.AutoGetUp=true;
            }
            CancelAttack(.60f);
        }
        public void SpeakFor(float seconds){speechStart=Time.time;speechUntil=Time.time+Mathf.Max(0,seconds);}
        public void SetDialogueStyle(int style){dialogueStyle=Mathf.Clamp(style,0,2);challenge=Mathf.Clamp01(.35f+dialogueStyle*.28f);}
        public void PlayerPunch(Vector3 point,float strength){if(Animated)EnterPhysics();else CancelAttack(.40f);if(chapter)chapter.PlayPunchCue(point,strength);}
        public static float StrikePose(float t)=>t<0||t>.90f?0:t<.22f?-.35f*Mathf.SmoothStep(0,1,t/.22f):t<.43f?Mathf.Lerp(-.35f,1f,Mathf.SmoothStep(0,1,(t-.22f)/.21f)):t<.52f?1f:Mathf.Lerp(1,0,Mathf.SmoothStep(0,1,(t-.52f)/.38f));
        static Vector3 Flat(Vector3 p)=>Vector3.ProjectOnPlane(p,Vector3.up);
        void CancelAttack(float cooldown){Striking=false;spent=true;attackAt=-100;comboLeft=0;nextAttack=Mathf.Max(nextAttack,Time.time+cooldown);}
        public static int ChooseAttackArm(int previous,bool leftBusy,bool rightBusy){
            if(leftBusy&&rightBusy)return -1;
            if(leftBusy)return 1;if(rightBusy)return 0;
            return previous==0?1:0;
        }
        void StartAttack(Vector3 eye){
            int chosen=ChooseAttackArm(arm,rig.Balance.IsArmCovering(0),rig.Balance.IsArmCovering(1));
            if(chosen<0)return;arm=chosen;sequence++;
            style=sequence%5==0?(arm==1?4:3):sequence%3==0&&arm==0?2:arm==0?0:1;
            if(comboLeft<=0)comboLeft=rig.Condition.Endurance>.65f&&sequence%3==0?3:sequence%2==0?2:1;
            // Each physical strike has one hit window. Do not replay a three-hit clip during each single contact.
            attackClip=style==4?"Right_Uppercut":style==3?"Body_Punch":style==2?"Left_Hook":arm==0?"Left_Jab":"Right_Cross";
            attackAt=Time.time;attackTarget=eye-Vector3.up*(style==3?.48f:.26f);spent=false;rig.Condition.Exert(.045f+style*.008f);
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
            float dt=Time.fixedDeltaTime,t=Time.time;
            Vector3 toward=chapter.Player.HeadTransform.position-(center+Vector3.up*1.64f);
            Vector3 flat=Flat(toward);
            float yaw=flat.sqrMagnitude>.04f?Mathf.Clamp(Vector3.SignedAngle(heading*Vector3.forward,flat,Vector3.up),-40,40):0;
            float pitch=Mathf.Clamp(-Mathf.Atan2(toward.y,Mathf.Max(.25f,flat.magnitude))*Mathf.Rad2Deg,-20,20);
            gazeYaw=CampaignApprovedActor.Damp(gazeYaw,yaw,4f,dt);gazePitch=CampaignApprovedActor.Damp(gazePitch,pitch,3.5f,dt);
            bool talking=t<speechUntil,argument=chapter.State==CampaignChapter.Phase.Argument;
            float remaining=speechUntil-t;
            float targetTension=argument?Mathf.Clamp01(.35f+challenge*.45f+(talking&&remaining<1.1f?.16f:0)):.10f;
            tension=CampaignApprovedActor.Damp(tension,targetTension,2.8f,dt);
            voiceBlend=CampaignApprovedActor.Damp(voiceBlend,talking?1f:0f,5f,dt);
            float syllable=CampaignApprovedActor.SpeechEnvelope(t-speechStart,dialogueStyle+1);
            float gesture=voiceBlend*CampaignApprovedActor.GesturePulse(t-speechStart,Mathf.Max(.1f,speechUntil-speechStart));
            if(performance!=null)performance.Tick(argument?"Idle_Alert":"Idle_Relaxed",dt,.88f,.45f);
            if(speechLayer!=null)speechLayer.Tick("Talk_Angry",dt,.85f+challenge*.18f,.32f);
            faceEmotion=CampaignApprovedActor.Damp(faceEmotion,-.10f-tension*.65f,3.8f,dt);
            faceSpeech=CampaignApprovedActor.Damp(faceSpeech,talking?syllable*.83f:0,12f,dt);
            if(skin)skin.SetFace(faceEmotion,faceSpeech,gazeYaw/40f);
            for(int i=0;i<bones.Length;i++){
                var body=bones[i];Vector3 p=center+heading*local[i];Quaternion q=heading*rotations[i];string n=body.name;
                int bone=CampaignApprovedActor.BoneIndex(n);
                bool upper=bone==1||bone==2||bone>=3&&bone<=5||bone>=9&&bone<=11;
                if(upper&&performance!=null&&performance.Pose(bone,out _,out var delta))
                    q=Quaternion.Slerp(q,heading*delta*rotations[i],.27f);
                if(upper&&speechLayer!=null&&speechLayer.Pose(bone,out _,out var talk))
                    q=Quaternion.Slerp(q,heading*talk*rotations[i],gesture*(bone==2?.12f:bone==1?.25f:.43f));
                if(n=="Chest"){
                    q=Quaternion.AngleAxis(Mathf.Sin(t*2.1f)*1.3f+tension*3.5f,heading*Vector3.right)*q;
                    q=Quaternion.AngleAxis(gazeYaw*.18f+Mathf.Sin(t*.61f)*1.5f,Vector3.up)*q;
                }else if(n=="Head"){
                    q=Quaternion.AngleAxis(gazeYaw,Vector3.up)*q;
                    q=Quaternion.AngleAxis(gazePitch+Mathf.Sin(t*2.4f)*gesture*2.5f,heading*Vector3.right)*q;
                }else if(n.EndsWith("Arm")||n.EndsWith("Forearm")||n.EndsWith("Hand")){
                    float side=n.StartsWith("Right ")?1f:-1f;
                    float emphasis=side>0?1f:.42f;
                    q=Quaternion.AngleAxis(-gesture*emphasis*(8f+syllable*12f),heading*Vector3.right)*q;
                    // Subtle tightening before the confrontation, without moving the feet or replacing physics.
                    q=Quaternion.AngleAxis(side*tension*(n.EndsWith("Forearm")?9f:4f),heading*Vector3.forward)*q;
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
            if(chapter.Player.MenuOpen||chapter.Player.CampaignLocked||!chapter.Player.HeadReady||!Application.isFocused){CancelAttack(.45f);if(!Animated)rig.Balance.SetCampaignCombat(Vector3.zero,-1,0,false);return;}
            bool fighting=Hostile&&chapter.State==CampaignChapter.Phase.Fight;
            if(Animated){if(!fighting){IdlePerformance();return;}EnterPhysics();}
            if(rig.Condition.Incapacitated){CancelAttack(.5f);rig.Balance.SetCampaignCombat(Vector3.zero,-1,0,false);rig.Balance.AutoGetUp=false;return;}
            if(!fighting){CancelAttack(.45f);rig.Balance.SetCampaignCombat(Vector3.zero,-1,0,false);return;}
            float dt=Time.fixedDeltaTime;
            Vector3 eye=chapter.Player.HeadTransform.position;
            Vector3 delta=Flat(eye-rig.pelvis.position);float dist=delta.magnitude;
            Vector3 front=dist>.04f?delta/dist:Flat(rig.pelvis.transform.forward).normalized;
            if(front.sqrMagnitude<.01f)front=Vector3.forward;
            Vector3 right=Vector3.Cross(Vector3.up,front);
            Vector3 target=eye-Vector3.up*(style==3?.48f:.26f);
            bool stable=rig.Balance.StableForCombat&&rig.GrabCount==0&&!rig.Balance.Guarding&&rig.Balance.CoveringHands<2;
            Vector3 facing=Flat(rig.pelvis.transform.forward);
            bool aligned=facing.sqrMagnitude>.01f&&Vector3.Angle(facing,front)<58f;
            bool allowed=stable&&rig.Condition.Endurance>.20f&&aligned;
            if((!allowed||rig.Balance.IsArmCovering(arm))&&attackAt>-90)CancelAttack(.55f);
            if(Time.time>=nextOrbit){orbitSign=-orbitSign;nextOrbit=Time.time+2.0f+(sequence%3)*.3f;}
            float age=Time.time-attackAt;
            if(attackAt>-90&&age>.90f){
                attackAt=-100;comboLeft=Mathf.Max(0,comboLeft-1);nextAttack=Time.time+(comboLeft>0&&dist<1.15f?.18f:Mathf.Lerp(.75f,1.4f,rig.Condition.Fatigue));if(dist>1.15f)comboLeft=0;
            }
            if(allowed&&attackAt<-90&&Time.time>=nextAttack&&dist>.38f&&dist<1.08f)StartAttack(eye);
            target=eye-Vector3.up*(style==3?.48f:.26f);
            age=Time.time-attackAt;
            float ext=allowed?StrikePose(age):0;
            bool attacking=attackAt>-90;
            // The live target is sampled during anticipation, then committed; the player can evade.
            if(attacking&&age<.22f)attackTarget=Vector3.Lerp(attackTarget,target,dt*8f);
            Striking=allowed&&!spent&&age>=.29f&&age<=.57f;
            Vector3 move=Vector3.zero;
            if(stable){
                if(dist>1.0f)move=front*Mathf.Min(.85f,Mathf.Sqrt(2f*1.5f*Mathf.Max(0,dist-1f)));
                else if(dist<.52f)move=-front*.40f;
                else if(!attacking)move=right*orbitSign*.28f;
                if(attacking){move=front*(ext>0?.30f+.40f*ext:.08f);if(dist<.46f)move=Vector3.zero;}
                // Keep pursuit from pushing through the alley walls or into solid scenery.
                if(move.sqrMagnitude>.001f&&Physics.SphereCast(rig.pelvis.position,.23f,move.normalized,out _,.30f,~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer)),QueryTriggerInteraction.Ignore))move=Vector3.zero;
                if(move.sqrMagnitude>.08f)rig.Condition.Exert(dt*.006f);
            }
            float twist=(arm==0?-1:1)*Mathf.Lerp(0,style==2?29f:21f,Mathf.Abs(ext))*Mathf.Sign(ext);
            if(motionBank!=null){string reference=attacking?attackClip:"Guard_Bounce";float sample=attacking?Mathf.Clamp01(age/.90f)*motionBank.Duration(reference):Time.time;
                if(motionBank.Sample(reference,sample,!attacking,1,out _,out var torso)){float authored=Vector3.SignedAngle(Vector3.forward,torso*Vector3.forward,Vector3.up);twist=Mathf.Lerp(twist,Mathf.Clamp(authored,-29f,29f),attacking?.28f:.20f);}
            }
            float combatBlend=CampaignApprovedActor.Ease((Time.time-combatStart)/.65f);
            faceEmotion=CampaignApprovedActor.Damp(faceEmotion,-.43f-rig.Condition.Fatigue*.18f-rig.Balance.ReflexWeight*.20f,4f,dt);
            faceSpeech=CampaignApprovedActor.Damp(faceSpeech,Time.time<speechUntil?CampaignApprovedActor.SpeechEnvelope(Time.time-speechStart,dialogueStyle+1)*.8f:0,11f,dt);
            if(skin)skin.SetFace(faceEmotion,faceSpeech,Mathf.Clamp(Vector3.SignedAngle(facing,front,Vector3.up)/45f,-1,1));
            rig.Balance.SetCombatIntent(attacking?attackTarget:target,arm,ext*combatBlend,true,move*combatBlend,twist*combatBlend,style);
            rig.Balance.SetCombatMotion(attacking?attackClip:null,attacking?Mathf.Clamp01(age/.90f):0);
        }
        public void Contact(Collision c,int contactArm){
            if(!Striking||spent||contactArm!=arm||rig.Balance.IsArmCovering(contactArm)||c==null||!c.rigidbody||c.contactCount==0)return;
            var playerHand=c.rigidbody.GetComponent<EuphoriaPhysicalHand>();
            var torso=c.rigidbody.GetComponent<EuphoriaBodyProxy>();
            if(!playerHand&&!torso)return;
            float speed=Mathf.Abs(Vector3.Dot(c.relativeVelocity,c.GetContact(0).normal));
            if(speed<.60f)return;
            spent=true;Striking=false;Vector3 point=c.GetContact(0).point;
            chapter.PlayPunchCue(point,Mathf.Clamp(speed+c.impulse.magnitude*.25f,1.5f,8f));
            if(torso)chapter.ReceiveHit(Mathf.Clamp(.055f+speed*.009f,.055f,.115f));
            if(EuphoriaQuestPlayer.HapticsOn){
                foreach(var node in new[]{XRNode.LeftHand,XRNode.RightHand}){
                    if(playerHand&&playerHand.node!=node)continue;
                    var device=InputDevices.GetDeviceAtXRNode(node);if(device.TryGetHapticCapabilities(out var cap)&&cap.supportsImpulse)device.SendHapticImpulse(0,torso?.40f:.23f,.065f);
                }
            }
        }
    }
}
