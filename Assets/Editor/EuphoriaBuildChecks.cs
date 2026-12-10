using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using EuphoriaVR;
public static class EuphoriaBuildChecks {
    static void Require(bool condition,string message){if(!condition)throw new BuildFailedException("Euphoria preflight: "+message);}
    [MenuItem("Tools/Euphoria VR/Run build checks")]
    public static void Run(){
        Require(!EditorApplication.isCompiling,"Editor scripts are still compiling; rerun the build after compilation.");
        Require(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/QuestLab.unity")!=null,"Quest scene missing");
        Require(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/ChapterOne.unity")!=null,"Campaign scene missing");
        Require(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/TitleScreen.unity")!=null,"Title screen scene missing");
        CampaignMusicImport.Ensure();
        var continuousMusic=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/CampaignMusic/Dance_with_STEEL_BALL_RUN_2.mp3");Require(continuousMusic&&continuousMusic.channels==2&&continuousMusic.length>287f&&continuousMusic.length<288f,"Continuous soundtrack import missing or invalid");
        Require(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/CampaignFade.shader")!=null,"Campaign fade shader missing");
        Require(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/CampaignSurface.shader")!=null,"Campaign surface shader missing");
        Require(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/CampaignContact.shader")!=null,"Campaign contact shader missing");
        Require(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/CampaignMenu.shader")!=null,"Campaign menu shader missing");
        foreach(string name in new[]{"CampaignFade","CampaignSurface","CampaignContact","CampaignMenu","CampaignDialogue","CampaignStrikeEcho","CampaignAtmosphericBeam","CampaignSky","CampaignGround","CampaignMenuInk","CampaignLoading","CampaignInkOutline","CampaignMapSurface","CampaignMapGround","CampaignMapDecal","CampaignWindowGlass","CampaignDistanceBlur","CampaignClassicCampSurface"}){
            var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/"+name+".shader");
            Require(shader&&!ShaderUtil.ShaderHasError(shader),"Shader import errors: "+name);
        }
        Require(CampaignEnvironmentPhysics.ProfileFor("corked_glass_bottle",out var glass)&&glass.mass<1&&glass.fracture>0,"Physical glass profile");
        Require(CampaignEnvironmentPhysics.ProfileFor("plank_writing_table",out var table)&&table.mass>10&&table.fracture>glass.fracture,"Heavy furniture profile");
        Require(!CampaignEnvironmentPhysics.ProfileFor("registration_pencil",out _)&&!CampaignEnvironmentPhysics.ProfileFor("leather_mission_purse",out _),"Mission items excluded from environmental physics");
        Require(CampaignEnvironmentPhysics.GripForce(19,true,false)>CampaignEnvironmentPhysics.GripForce(19,false,false),"Two-hand heavy prop resistance");
        Require(CampaignWaistEquipment.InsertionZone(new Vector3(0,.09f,0),1)&&!CampaignWaistEquipment.InsertionZone(new Vector3(.3f,.09f,0),1)&&!CampaignWaistEquipment.InsertionZone(new Vector3(0,-.2f,0),1),"Left satchel insertion volume");
        CampaignMapMaterialBake.Validate();
        Require(CampaignWorld.MapTextureCount==13,"Map texture profile count: expected 13 including geometry-face materials, got "+CampaignWorld.MapTextureCount);
        for(int kind=1;kind<=CampaignWorld.MapTextureCount;kind++){
            int expected=kind<=3||(kind>=8&&kind<=10)?1024:512;
            Require(CampaignWorld.MapTextureSize(kind)==expected,"Map texture budget mismatch at profile "+kind);
        }
        Require(CampaignWorld.MapMaterialProfile("Frontier / Weathered blue paint")==2&&CampaignWorld.MapMaterialProfile("Frontier / Rough foundation stone")==4&&CampaignWorld.MapMaterialProfile("Frontier / Damp service yard")==10&&CampaignWorld.MapMaterialProfile("Approved / Walnut") ==0,"Environment material selection and source prop protection");
        Require(CampaignWorld.MapInkEdgeName("Painted window casing"),"Architectural detail classification");
        Require(CampaignWorld.ValidateFrontierLayout()>=28,"Authored frontier layout missing");
        Require(Mathf.Abs(CampaignWorld.RoadClearance(new Vector2(0,5),new Vector2(-10,0),new Vector2(10,0),8)-1f)<.001f&&CampaignWorld.RoadClearance(Vector2.zero,new Vector2(-10,0),new Vector2(10,0),8)<0,"Road decoration clearance");
        Require(EuphoriaQuestPlayer.RecentHandPose(.10f)&&!EuphoriaQuestPlayer.RecentHandPose(.20f),"Controller dropout grace");
        Require(Vector3.Distance(EuphoriaPlayerAvatar.SleeveOverlap(Vector3.zero,Vector3.forward),Vector3.forward*.014f)<.0001f,"Sleeve overlaps the physical wrist");
        var garment=EuphoriaPlayerAvatar.ClosedGarmentMesh();try{Require(garment.vertexCount==50&&garment.triangles.Length==288,"Closed garment includes both caps");}finally{UnityEngine.Object.DestroyImmediate(garment);}
        var vestWeight=EuphoriaSmoothHuman.CorrectTorsoWeight(new Vector3(0,1.11f,.12f),new BoneWeight{boneIndex0=1,weight0=1});Require(vestWeight.weight0>.1f&&vestWeight.weight1>.1f,"Vest and chest share continuous torso deformation");
        var bridge=EuphoriaSmoothHuman.TorsoBridgeWeight(1.11f);Require(bridge.weight0>.1f&&bridge.weight1>.1f&&Mathf.Abs(bridge.weight0+bridge.weight1-1)<.0001f,"NPC waist skin blends pelvis and chest");
        var torsoBind=new Matrix4x4[15];for(int j=0;j<torsoBind.Length;j++)torsoBind[j]=Matrix4x4.identity;
        var torsoCore=EuphoriaSmoothHuman.CreateGarmentCore(torsoBind);try{Require(torsoCore.vertexCount==130&&torsoCore.triangles.Length==768&&torsoCore.bindposes.Length==15,"Closed NPC torso core uses full cast skeleton");}finally{UnityEngine.Object.DestroyImmediate(torsoCore);}
        Require(Vector3.Distance(CampaignTownMotion.ConnectedChest(Vector3.zero,Quaternion.identity,Quaternion.identity,new Vector3(0,.29f,.20f)),Vector3.up*.29f)<=.0251f,"Animated chest stays connected to pelvis");
        Require(EuphoriaPlayerAvatar.ArmReachScale(.9f,.59f)*.59f>.90f,"Wrist reach must not clamp short of hand");
        var left=EuphoriaQuestPlayer.GripToHand(UnityEngine.XR.XRNode.LeftHand);
        var right=EuphoriaQuestPlayer.GripToHand(UnityEngine.XR.XRNode.RightHand);
        Require(Vector3.Dot(left*Vector3.down,Vector3.right)>.999f&&Vector3.Dot(right*Vector3.down,Vector3.left)>.999f,"Mirrored palm orientation");
        Require(Vector3.Dot(left*Vector3.right,Vector3.forward)>.999f&&Vector3.Dot(right*Vector3.left,Vector3.forward)>.999f,"Thumb toward index end of grip");
        Require(Vector3.Dot(left*Vector3.forward,Vector3.down)>.999f&&Vector3.Dot(right*Vector3.forward,Vector3.down)>.999f,"Hand forward basis");
        var prop=new GameObject("Mission prop preflight");var mount=new GameObject("Mount");var holderObject=new GameObject("Holder");
        try{
            var body=prop.AddComponent<Rigidbody>();var collider=prop.AddComponent<BoxCollider>();var grip=prop.AddComponent<CampaignPencilGrip>();var holder=holderObject.AddComponent<EuphoriaGrab>();grip.Purse=true;
            grip.MountOn(mount.transform,new Vector3(.1f,0,0));Require(body.isKinematic&&!grip.Detached,"Initial purse mount");
            grip.Attach(holder);Require(grip.IsHeldBy(holder)&&grip.Detached&&!collider.enabled&&body.isKinematic,"Light prop pickup");
            grip.Detach(holder);Require(!grip.IsHeldBy(holder)&&collider.enabled&&!body.isKinematic,"Light prop release");
            grip.Stow(mount.transform,Vector3.zero);Require(grip.Stowed&&body.isKinematic&&collider.isTrigger,"Purse belt stow without solid player collision");
            grip.Attach(holder);Require(grip.IsHeldBy(holder)&&!grip.Stowed&&!collider.enabled,"Stored purse retrieved without duplication");grip.Detach(holder);Require(!body.isKinematic&&!collider.isTrigger&&collider.enabled,"Retrieved purse becomes solid when dropped");
        }finally{Object.DestroyImmediate(prop);Object.DestroyImmediate(mount);Object.DestroyImmediate(holderObject);}
        Require(Vector3.Dot(Quaternion.Euler(-90,0,0)*Vector3.down,Vector3.forward)>.999f,"Approved graphite points toward the physical writing tip");
        Require(CampaignWriting.TryPaperUV(Vector3.zero,out var uv)&&Vector2.Distance(uv,new Vector2(.5f,.5f))<.001f,"Paper centre UV");
        Require(!CampaignWriting.TryPaperUV(new Vector3(.4f,0,0),out _),"Paper edge rejection");
        foreach(string role in new[]{"Rider","Clerk","Stranger","Deputy"}){var cast=CampaignCastMesh.Load(role);Require(cast.vertices.Length>10000&&cast.triangles.Length>30000,"Approved cast missing geometry: "+role);}
        // Validate the actual imported original banks, not merely archive byte counts.
        foreach(string role in CampaignApprovedActor.Roles){
            var bank=CampaignApprovedActor.LoadMotion(role);
            Require(bank!=null&&bank.Count==21,"Motion bank missing "+role);
            string[] required=role=="Stranger"?new[]{"Idle_Relaxed","Idle_Alert","Talk_Angry","Guard_Bounce","Walk","Left_Jab","Right_Cross","Left_Hook","Right_Uppercut","Body_Punch","Crouch_Recovery","Brace_Wall","Brace_Forward","Stumble_Right","Stumble_Left","Stumble_Back"}:
                new[]{"Idle_Relaxed","Idle_Alert","Idle_Weight_Shift","Walk","Run","Talk_Explain","Talk_Calm"};
            foreach(string name in required)Require(bank.HasClip(name),"Missing referenced motion "+role+"/"+name);
            foreach(string name in bank.ClipNames){
                float duration=bank.Duration(name);Require(duration>0,"Invalid duration "+role+"/"+name);
                for(int frame=0;frame<=8;frame++)for(int bone=0;bone<15;bone++){
                    Require(bank.Sample(name,duration*frame/8f,false,bone,out var p,out var q),"Cannot sample "+role+"/"+name);
                    Require(!float.IsNaN(p.sqrMagnitude)&&!float.IsInfinity(p.sqrMagnitude)&&Mathf.Abs(Quaternion.Dot(q,q)-1f)<.003f,"Invalid pose "+role+"/"+name);
                }
            }
            Require(!bank.Sample(null,0,true,0,out _,out _),"Missing motion must fail safely");
            var batchP=new Vector3[15];var batchQ=new Quaternion[15];
            Require(bank.SamplePose("Walk",bank.Duration("Walk")*.37f,true,batchP,batchQ),"Batched locomotion sampling");
            for(int bone=0;bone<15;bone++){
                Require(bank.Sample("Walk",bank.Duration("Walk")*.37f,true,bone,out var singleP,out var singleQ),"Individual pose sampling");
                Require(Vector3.Distance(singleP,batchP[bone])<.0001f&&Mathf.Abs(Quaternion.Dot(singleQ,batchQ[bone]))>.99999f,"Cached pose equivalence");
            }
            var layer=new CampaignApprovedActor.MotionLayer(bank);
            layer.Tick("Idle_Relaxed",.1f);layer.Tick("Walk",.09f);
            Require(layer.Pose(1,out var interruptedP,out var interruptedQ),"Interrupted transition snapshot");
            layer.Tick("Talk_Calm",0f);
            Require(layer.Pose(1,out var continuedP,out var continuedQ)&&Vector3.Distance(interruptedP,continuedP)<.0001f&&Mathf.Abs(Quaternion.Dot(interruptedQ,continuedQ))>.9999f,"Interrupted crossfade continuity");
        }
        // Anchor-coincidence regression for a rotated child and parent; the kinematic pose must not preload separation.
        var parentPosition=new Vector3(.3f,1.2f,-.4f);var parentRotation=Quaternion.Euler(12,45,-8);
        var childRotation=Quaternion.Euler(-20,65,14);var connectedAnchor=new Vector3(.17f,.1f,0);var childAnchor=new Vector3(0,.15f,.02f);
        var childPosition=CampaignOpponent.AttachedPosition(parentPosition,parentRotation,connectedAnchor,childRotation,childAnchor);
        Require(Vector3.Distance(parentPosition+parentRotation*connectedAnchor,childPosition+childRotation*childAnchor)<.0001f,"Idle-to-physics connected anchors");
        for(int i=0;i<=90;i++){
            float value=CampaignOpponent.StrikePose(i*.01f);
            Require(value>=-.351f&&value<=1.001f,"Strike envelope bounds");
        }
        Require(CampaignStrikeFocus.MeaningfulAvoid(Vector3.zero,Vector3.right*.25f,Vector3.forward,Vector3.zero),"Strike focus lateral avoidance");
        Require(!CampaignStrikeFocus.MeaningfulAvoid(Vector3.zero,Vector3.back*.25f,Vector3.forward,Vector3.zero),"Approaching an incoming hand is not avoidance");
        Require(CampaignOpponent.PredictThreat(new Vector3(0,0,1),new Vector3(0,0,-4),.34f,.23f,out var arrival)&&Mathf.Abs(arrival-.25f)<.001f,"Approaching game hand threat");
        Require(!CampaignOpponent.PredictThreat(Vector3.forward,Vector3.forward*4,.34f,.23f,out _),"Receding hand must not trigger defense");
        Require(CampaignOpponent.ProceduralStrike(.4f,.18f,.4f,.48f,.9f,false)>.99f&&CampaignOpponent.ProceduralStrike(.4f,.18f,.4f,.48f,.9f,true)<=0,"Strike and harmless feint envelopes");
        Require(CampaignOpponent.ChooseAttackArm(0,true,false)==1&&CampaignOpponent.ChooseAttackArm(1,false,true)==0,"Free hand can attack while other hand covers");
        Require(CampaignOpponent.ChooseAttackArm(0,false,false)==1&&CampaignOpponent.ChooseAttackArm(1,false,false)==0,"Alternating attacks after release");
        Require(CampaignOpponent.BoxingDefenseEnvelope(0)==0&&CampaignOpponent.BoxingDefenseEnvelope(.4f)>.99f&&CampaignOpponent.BoxingDefenseEnvelope(1)==0,"Smooth high guard and dodge envelope");
        Require(CampaignOpponent.ChooseAttackArm(0,true,true)==-1,"Never attack with reserved hands");
        Require(EuphoriaCondition.ProtectionEnvelope(1f,0f,4f,1f)>.99f&&EuphoriaCondition.ProtectionEnvelope(3f,0f,4f,1f)<.75f&&EuphoriaCondition.ProtectionEnvelope(4f,0f,4f,1f)==0f,"Smooth local protection release");
        // Contextual defense is probabilistic and must never predate the sampled reaction time.
        Require(EuphoriaBalance.DefenseChance(-1f,0f,0f)==0f,"No anticipatory guard from an unseen rear strike");
        float alertChance=EuphoriaBalance.DefenseChance(1f,0f,0f);
        Require(alertChance>0f&&alertChance<1f&&EuphoriaBalance.DefenseChance(1f,1f,1f)<alertChance,"Guard is imperfect and degrades with fatigue and pressure");
        float fast=EuphoriaBalance.DefenseLatency(0f,0f,0f),slow=EuphoriaBalance.DefenseLatency(1f,1f,1f);
        Require(fast>=.12f&&slow>fast&&slow<.40f,"Bounded nonzero defensive reaction latency");
        Require(EuphoriaBalance.DefenseEnvelope(.10f,.15f,.5f,.8f)==0f&&Mathf.Abs(EuphoriaBalance.DefenseEnvelope(.2f,.15f,.5f,.8f)-.8f)<.001f&&EuphoriaBalance.DefenseEnvelope(.5f,.15f,.5f,.8f)==0f,"Guard activates only in scheduled window");
        // Active ragdoll response is continuous, directional, and bounded.
        Require(EuphoriaCondition.KnockoutStrength(0f)==0f&&EuphoriaCondition.KnockoutStrength(3f)==0f&&EuphoriaCondition.KnockoutStrength(100f)==0f,"Knockout has no muscle recovery at any age");
        var koObject=new GameObject("Knockout latch smoke check");try{
            var ko=koObject.AddComponent<EuphoriaCondition>();ko.LockDown();ko.Exert(.1f);Require(ko.Incapacitated&&ko.LockedDown&&ko.StrengthScale==0f,"True knockout is latched and limp");
            ko.ResetCondition();Require(!ko.Incapacitated&&!ko.LockedDown&&ko.StrengthScale==1f,"Explicit reset clears knockout");
        }finally{UnityEngine.Object.DestroyImmediate(koObject);}
        Require(!EuphoriaBalance.RecoveryStalled(1f,1f)&&!EuphoriaBalance.RecoveryStalled(5f,.5f)&&EuphoriaBalance.RecoveryStalled(5f,3f),"Stalled get-up retry watchdog");
        Require(EuphoriaBalance.ImpactResponse(.5f)==0f&&EuphoriaBalance.ImpactResponse(1.2f)<.02f&&EuphoriaBalance.ImpactResponse(6f)>EuphoriaBalance.ImpactResponse(3f)&&EuphoriaBalance.ImpactResponse(99f)==1f,"Weak and strong impact scaling");
        Vector3 captureStill=EuphoriaBalance.CapturePoint(Vector3.up,Vector3.zero,1f);
        Vector3 captureRight=EuphoriaBalance.CapturePoint(Vector3.up,Vector3.right,1f);
        Vector3 captureLeft=EuphoriaBalance.CapturePoint(Vector3.up,Vector3.left,1f);
        Require(captureStill.sqrMagnitude<.001f&&captureRight.x>.30f&&captureLeft.x<-.30f&&Mathf.Abs(captureRight.x+captureLeft.x)<.001f,"Momentum-dependent capture point");
        Require(EuphoriaBalance.RecoveryReserve(0f,0f)==1f&&EuphoriaBalance.RecoveryReserve(1f,1f)>=.46f&&EuphoriaBalance.RecoveryReserve(1f,0f)<EuphoriaBalance.RecoveryReserve(0f,0f),"Gradual fatigue and condition balance reserve");
        Require(EuphoriaRig.ReactionDriveScale(1f,0f,0f,0f,false)<EuphoriaRig.ReactionDriveScale(0f,0f,0f,0f,false),"Local hit muscle compliance");
        Require(EuphoriaRig.ReactionDriveScale(0f,0f,1f,0f,true)>EuphoriaRig.ReactionDriveScale(0f,0f,1f,1f,true),"Fatigue limits stance reinforcement");
        Require(EuphoriaImpactContact.ContactResponse(.2f,.1f)<.1f&&EuphoriaImpactContact.ContactResponse(8f,20f)>EuphoriaImpactContact.ContactResponse(2f,1f)&&EuphoriaImpactContact.ContactResponse(100f,100f)<=12f,"Measured contact response bounds");
        Require(!EuphoriaBalance.UncontrolledFall(true,false,false,0,10,0,0)&&EuphoriaBalance.UncontrolledFall(false,false,false,.2f,25,-2,-2)&&!EuphoriaBalance.UncontrolledFall(false,false,false,.02f,25,-2,-2),"Airborne fall state ignores momentary gait contact loss");
        Require(EuphoriaBalance.UncontrolledFall(true,false,false,0,55,-1,-1)&&!EuphoriaBalance.UncontrolledFall(true,true,false,0,55,-1,-1),"Tipping fall activates before body contact but not after resting");
        Require(EuphoriaBalance.FallCoverWeight(.8f)==0f&&EuphoriaBalance.FallCoverWeight(.1f)==1f&&EuphoriaBalance.FallCoverWeight(.30f)>.1f,"Protective curl transitions as landing approaches");
        Require(EuphoriaBalance.FallTimeToContact(2,5,9.81f)<EuphoriaBalance.FallTimeToContact(2,0,9.81f)&&EuphoriaBalance.FallTimeToContact(0,5,9.81f)==0f,"Predicted impact time accounts for descent speed");
        Require(EuphoriaGrab.GripSeat(0f)==0f&&EuphoriaGrab.GripSeat(.12f)==1f&&EuphoriaGrab.GripSeat(.06f)>.45f&&EuphoriaGrab.GripSeat(.06f)<.55f,"Grab anchors seat smoothly without a large initial constraint error");
        Require(EuphoriaGrab.HoldForce(55,true,false)>EuphoriaGrab.HoldForce(55,false,false)&&EuphoriaGrab.HoldForce(55,false,false)>EuphoriaGrab.HoldForce(1,false,false),"Mass-aware hand controller supports deliberate two-hand lifting");
        Require(EuphoriaGrab.LiftFraction(true,true)>EuphoriaGrab.LiftFraction(true,false)&&EuphoriaGrab.LiftFraction(true,true)<1f,"Held-only lift assistance retains gravity and physical mass");
        Require(EuphoriaRig.GripYieldStep(1f,false,.02f)>.9f&&EuphoriaRig.GripYieldStep(0f,true,.02f)>.1f,"Grab release restores muscle effort progressively");
        Vector3 invalidRecoil=new Vector3(float.NaN,0,0),invalidVelocity=Vector3.one;
        EuphoriaBalance.RecoilSpring(ref invalidRecoil,ref invalidVelocity,9f,.72f,.02f,.34f);
        Require(invalidRecoil==Vector3.zero&&invalidVelocity==Vector3.zero,"Invalid recoil input cannot poison joint targets");
        Require(EuphoriaRig.LoadYield(0f,1f,1f)==0f&&EuphoriaRig.LoadYield(12f,1f,1f)>EuphoriaRig.LoadYield(12f,0f,0f),"Fast loaded joints yield without weakening idle posture");
        Require(EuphoriaRig.MuscleDamping(0f,1f,1f)==0f&&EuphoriaRig.MuscleDamping(.8f,1f,0f)>EuphoriaRig.MuscleDamping(.8f,0f,0f),"No active damping when limp; loaded joints retain damping");
        Require(EuphoriaBalance.SupportCapacity(0,0,1,0)==0f&&EuphoriaBalance.SupportCapacity(2,0,1,0)>EuphoriaBalance.SupportCapacity(1,0,1,0)&&EuphoriaBalance.SupportCapacity(1,45f,.5f,.8f)<EuphoriaBalance.SupportCapacity(1,0,1,0),"Support requires real contacts and weakens with tilt and fatigue");
        Require(EuphoriaBalance.PredictedFall(0,0,0,0)==0f&&EuphoriaBalance.PredictedFall(40f,4f,-1.2f,.25f)>.62f,"Brace anticipates combined angular and falling momentum");
        Vector3 recoilPositionA=Vector3.right*.24f,recoilVelocityA=Vector3.right*.65f,recoilPositionB=recoilPositionA,recoilVelocityB=recoilVelocityA;
        for(int k=0;k<60;k++)EuphoriaBalance.RecoilSpring(ref recoilPositionA,ref recoilVelocityA,9f,.72f,1f/60f,.34f);
        for(int k=0;k<90;k++)EuphoriaBalance.RecoilSpring(ref recoilPositionB,ref recoilVelocityB,9f,.72f,1f/90f,.34f);
        Require(recoilPositionA.magnitude<.003f&&Vector3.Distance(recoilPositionA,recoilPositionB)<.0001f&&Vector3.Distance(recoilVelocityA,recoilVelocityB)<.001f,"Recoil settles and is insensitive to physics tick rate");
        Require(EuphoriaRig.ChainCompliance(0)==1f&&EuphoriaRig.ChainCompliance(1)>EuphoriaRig.ChainCompliance(2)&&EuphoriaRig.ChainCompliance(3)>EuphoriaRig.ChainCompliance(4)&&EuphoriaRig.ChainCompliance(6)==0f,"Compliance decays across the skeleton");
        Require(EuphoriaRig.ReactionDriveScale(1f,1f,1f,0f,false)>=.24f&&EuphoriaRig.ReactionDriveScale(1f,0f,0f,0f,false)<.40f,"Strong impacts yield without fully disabling drives");
        Require(EuphoriaBalance.ImpactResistance(0f)==1f&&EuphoriaBalance.ImpactResistance(1f)<.30f&&EuphoriaBalance.ImpactResistance(.5f)>EuphoriaBalance.ImpactResistance(1f),"Stance correction yields continuously to impact energy");
        Vector3 normalHit=EuphoriaImpactContact.ContactDirection(Vector3.back,Vector3.forward);
        Vector3 sideHit=EuphoriaImpactContact.ContactDirection(Vector3.back,Vector3.forward,Vector3.forward+Vector3.right);
        Require(Vector3.Dot(normalHit,Vector3.forward)>.99f&&sideHit.x>.05f&&sideHit.z>.85f,"Contact normals orient into target and preserve oblique travel");
        Require(EuphoriaImpactContact.TransferImpulse(0f,10f)==0f&&EuphoriaImpactContact.TransferImpulse(2f,10f)==2f&&EuphoriaImpactContact.TransferImpulse(100f,10f)<=6f&&EuphoriaImpactContact.TransferImpulse(100f,.5f)<1f,"Handoff impulse is measured, mass-aware and capped");
        Require(EuphoriaCondition.PunchSeverity(2f,1f)*5f<.2f&&EuphoriaCondition.PunchSeverity(100f,100f)<=.106f,"Weak contacts cannot rapidly exhaust distress");
        Quaternion positiveKnee=EuphoriaBalance.LimitJointDelta(Quaternion.AngleAxis(155f,Vector3.right),-3,125,6,6);
        Quaternion negativeKnee=EuphoriaBalance.LimitJointDelta(Quaternion.AngleAxis(-35f,Vector3.right),-3,125,6,6);
        Quaternion kneeTwist=EuphoriaBalance.LimitJointDelta(Quaternion.AngleAxis(80f,Vector3.up),-3,125,6,6);
        Require(Quaternion.Angle(positiveKnee,Quaternion.AngleAxis(125f,Vector3.right))<.05f&&Quaternion.Angle(negativeKnee,Quaternion.AngleAxis(-3f,Vector3.right))<.05f&&Quaternion.Angle(kneeTwist,Quaternion.AngleAxis(6f,Vector3.up))<.05f,"Handoff and IK targets respect knee twist and swing");
        Vector3 parentV=Vector3.forward*.7f,parentW=Vector3.up*1.8f,childW=Vector3.right*2.1f,parentOffset=Vector3.right*.3f,childOffset=Vector3.up*.2f;
        Vector3 childV=CampaignApprovedActor.AnchorVelocity(parentV,parentW,parentOffset,childW,childOffset);
        Require(Vector3.Distance(parentV+Vector3.Cross(parentW,parentOffset),childV+Vector3.Cross(childW,childOffset))<.0001f,"Connected anchors preserve velocity at handoff");
        Require(Mathf.Abs(CampaignApprovedActor.AngularVelocity(Quaternion.identity,Quaternion.AngleAxis(10f,Vector3.up),.1f,10f).y-10f*Mathf.Deg2Rad/.1f)<.001f,"Measured pose angular velocity");
        Require(CampaignApprovedActor.AngularVelocity(Quaternion.identity,Quaternion.AngleAxis(90f,Vector3.up),.5f,10f)==Vector3.zero,"Stale motion sample rejected");
        Require(CampaignApprovedActor.StepLift(0)==0&&CampaignApprovedActor.StepLift(.5f)>.999f&&CampaignApprovedActor.StepLift(1)<.00001f&&CampaignApprovedActor.StepLift(.01f)<.002f,"Step swing has gentle takeoff and landing");
        Require(CampaignTownMotion.NoticeStrength(0,.8f)==0&&CampaignTownMotion.NoticeStrength(.5f,.8f)>CampaignTownMotion.NoticeStrength(.5f,.2f),"Temperament-dependent disturbance perception");
        Require(CampaignTownMotion.AvoidanceWeight(2f,.8f)==0&&CampaignTownMotion.AvoidanceWeight(.7f,.8f)>CampaignTownMotion.AvoidanceWeight(.7f,.2f),"Contextual personal-space response");
        Require(Mathf.Abs(EuphoriaBalance.AttentionYaw(90,.5f)-24f)<.001f&&Mathf.Abs(EuphoriaBalance.AttentionYaw(-90,1f)+48f)<.001f,"Bounded physical gaze");
        CampaignInkCast.ValidateAll();
        var mesh=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/EuphoriaVR/Resources/EuphoriaHuman.bytes");
        Require(mesh!=null&&mesh.bytes.Length>16,"Human mesh missing");
        var labSurface=AssetDatabase.LoadAssetAtPath<Shader>("Assets/EuphoriaVR/Resources/EuphoriaSurface.shader");
        Require(labSurface&&!ShaderUtil.ShaderHasError(labSurface),"Training surface shader missing or invalid");
        Require(CampaignPerformance.FogScale==0f,"Volumetric fog must remain disabled");
        // Both user-selectable shadow modes are valid; never require an editor's saved preference to be OFF.
        Require(CampaignPerformance.ResolveEnvironmentShadowLevel(0)==0&&CampaignPerformance.ResolveEnvironmentShadowLevel(1)==1,"Environment shadow preference mapping");
        Require(CampaignPerformance.EnvironmentShadowMode(false)==LightShadows.None&&CampaignPerformance.EnvironmentShadowMode(true)==LightShadows.Soft,"Environment shadow modes");
        Require(CampaignPerformance.EnvironmentShadowStrength(false)==0f&&Mathf.Abs(CampaignPerformance.EnvironmentShadowStrength(true)-.72f)<.001f,"Environment shadows have visible but bounded strength");
        for(int profile=0;profile<3;profile++){
            Require(CampaignPerformance.EnvironmentShadowDistance(profile,false)==0f,"Disabled environment shadow distance");
            Require(CampaignPerformance.EnvironmentShadowDistance(profile,true)==(profile==0?16f:24f),"Bounded environment shadow distance");
        }
        Require(CampaignWorld.CampPorchFootprint.z>2.5f&&CampaignWorld.CampPorchLighting.x>2.3f&&CampaignWorld.CampPorchLighting.w>.6f,"Office canopy receives broad local shade");
        var timberRelief=CampaignWorld.CampMaterialRelief("Honey cedar",0,true);
        var fabricRelief=CampaignWorld.CampMaterialRelief("Cream canvas",0,true);
        var metalRelief=CampaignWorld.CampMaterialRelief("Brass",.85f,false);
        Require(timberRelief.y>fabricRelief.y&&metalRelief.y==0&&timberRelief.y<=.009f,"Camp material tiers limit parallax");
        Require(CampaignWorld.CampMaterialRelief("Pacific blue",0,true).z==0,"Ocean excluded from environment relief");
        var sandShader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/CampaignGround.shader");
        Require(sandShader&&!ShaderUtil.ShaderHasError(sandShader),"Coastal sand shader import");
        var sandMap=CampaignWorld.GenerateCoastalSandDetail(128,true);
        try{
            var pixels=sandMap.GetPixels32();int minHeight=255,maxHeight=0,sloped=0;
            foreach(var pixel in pixels){minHeight=Mathf.Min(minHeight,pixel.a);maxHeight=Mathf.Max(maxHeight,pixel.a);if(Mathf.Abs(pixel.r-128)>4||Mathf.Abs(pixel.g-128)>4)sloped++;}
            Require(sandMap.mipmapCount>1&&sandMap.wrapMode==TextureWrapMode.Repeat&&maxHeight-minHeight>40&&sloped>pixels.Length/8,"Sand has mip-filtered height and normal variation");
        }finally{Object.DestroyImmediate(sandMap);}
        var characterShader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/CampaignSurface.shader");
        var environmentShader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/CampaignMapSurface.shader");
        var characterMaterial=new Material(characterShader);var environmentMaterial=new Material(environmentShader);
        try{
            Require(characterMaterial.FindPass("SHADOWCASTER")<0,"Character shader must not cast projected shadows");
            Require(environmentMaterial.FindPass("SHADOWCASTER")>=0,"Environment shader must support projected shadows");
        }finally{Object.DestroyImmediate(characterMaterial);Object.DestroyImmediate(environmentMaterial);}
        Require(EuphoriaRig.LegIndex("Left Thigh")==0&&EuphoriaRig.LegIndex("Right Shin")==1&&EuphoriaRig.LegIndex("Chest")==-1,"Leg classification");
        Require(CampaignOpponent.StrikePose(.20f)<-.25f&&CampaignOpponent.StrikePose(.45f)>.95f&&Mathf.Abs(CampaignOpponent.StrikePose(.91f))<.001f,"Strike wind-up, extension and recovery");
        Require(EuphoriaCondition.PunchSeverity(5f,4f)>EuphoriaCondition.PunchSeverity(1.5f,.4f)&&EuphoriaCondition.PunchSeverity(99f,99f)<=.23f,"Punch response curve");
        var go=new GameObject("Temporary grip preflight");
        try{
            var rig=go.AddComponent<EuphoriaRig>();
            rig.BeginGrab(0);Require(!rig.SingleLegGrip,"Single grip activates compliance");
            rig.BeginGrab(1);Require(!rig.SingleLegGrip,"Mixed legs activate compliance");
            rig.EndGrab(1);rig.BeginGrab(0);Require(rig.LegCaptured(0)&&!rig.LegCaptured(1)&&rig.GrabCount==2,"Same-leg grip registration");
            rig.EndGrab(0);Require(!rig.SingleLegGrip&&rig.GrabCount==1,"Release leaves capture active");
            rig.EndGrab(0);Require(rig.GrabCount==0,"Grip count not cleared");
        }finally{Object.DestroyImmediate(go);}
        Require(CampaignApprovedFurniture.ValidateGeometry()==1056,"Approved furniture triangle count");
        Require(CampaignDialogue.Wrap("one two three",7)=="one two\nthree","Dialogue wrapping");
        Require(EuphoriaCondition.PunchSeverity(99f,99f)<=.151f,"Punch damage cap");
        var horseMeshes=new Mesh[2][];
        for(int l=0;l<2;l++){horseMeshes[l]=new Mesh[4];for(int g=0;g<4;g++)horseMeshes[l][g]=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/EuphoriaVR/Resources/ApprovedHorse/LOD"+l+"_"+CampaignApprovedHorse.GroupName(g)+".asset");}
        CampaignApprovedHorse.Validate(horseMeshes);
        EuphoriaStabilityChecks.Run();
        Debug.Log("Euphoria preflight PASS: shader imports, resources, mission prop ownership and grip bookkeeping. Runtime tests still required.");
    }
}
