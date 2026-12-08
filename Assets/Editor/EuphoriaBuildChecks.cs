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
        var startupMusic=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/CampaignMusic/01_Startup_Menu.mp3");Require(startupMusic&&startupMusic.channels==2&&startupMusic.length>14f&&startupMusic.length<16f,"Track 01 menu music import missing or invalid");
        var openingMusic=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/CampaignMusic/02_Chapter_One_Opening.mp3");Require(openingMusic&&openingMusic.channels==2&&openingMusic.length>22f&&openingMusic.length<23f,"Track 02 opening music import missing or invalid");
        var loopMusic=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/CampaignMusic/03_Chapter_One_Loop.mp3");Require(loopMusic&&loopMusic.channels==2&&loopMusic.length>14f&&loopMusic.length<16f,"Track 03 looping music import missing or invalid");
        var flashbackMusic=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/CampaignMusic/04_Flashback_Loop.mp3");Require(flashbackMusic&&flashbackMusic.channels==2&&flashbackMusic.length>14f&&flashbackMusic.length<16f,"Track 04 flashback music import missing or invalid");
        var firstPunchMusic=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/CampaignMusic/05_First_Punch.mp3");Require(firstPunchMusic&&firstPunchMusic.channels==2&&firstPunchMusic.length>43f&&firstPunchMusic.length<44f,"Track 05 first punch music import missing or invalid");
        Require(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/CampaignFade.shader")!=null,"Campaign fade shader missing");
        Require(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/CampaignSurface.shader")!=null,"Campaign surface shader missing");
        Require(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/CampaignContact.shader")!=null,"Campaign contact shader missing");
        Require(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/CampaignMenu.shader")!=null,"Campaign menu shader missing");
        foreach(string name in new[]{"CampaignFade","CampaignSurface","CampaignContact","CampaignMenu","CampaignDialogue","CampaignStrikeEcho","CampaignAtmosphericBeam","CampaignSky","CampaignGround","CampaignMenuInk","CampaignLoading"}){
            var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/"+name+".shader");
            Require(shader&&!ShaderUtil.ShaderHasError(shader),"Shader import errors: "+name);
        }
        Require(CampaignEnvironmentPhysics.ProfileFor("corked_glass_bottle",out var glass)&&glass.mass<1&&glass.fracture>0,"Physical glass profile");
        Require(CampaignEnvironmentPhysics.ProfileFor("plank_writing_table",out var table)&&table.mass>10&&table.fracture>glass.fracture,"Heavy furniture profile");
        Require(!CampaignEnvironmentPhysics.ProfileFor("registration_pencil",out _)&&!CampaignEnvironmentPhysics.ProfileFor("leather_mission_purse",out _),"Mission items excluded from environmental physics");
        Require(CampaignEnvironmentPhysics.GripForce(19,true,false)>CampaignEnvironmentPhysics.GripForce(19,false,false),"Two-hand heavy prop resistance");
        Require(CampaignWaistEquipment.InsertionZone(new Vector3(0,.09f,0),1)&&!CampaignWaistEquipment.InsertionZone(new Vector3(.3f,.09f,0),1)&&!CampaignWaistEquipment.InsertionZone(new Vector3(0,-.2f,0),1),"Left satchel insertion volume");
        Require(CampaignWorld.ValidateFrontierLayout()>=28,"Authored frontier layout missing");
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
        var mesh=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/EuphoriaVR/Resources/EuphoriaHuman.bytes");
        Require(mesh!=null&&mesh.bytes.Length>16,"Human mesh missing");
        Require(AssetDatabase.LoadAssetAtPath<Shader>("Assets/EuphoriaVR/Resources/EuphoriaSurface.shader")!=null,"Surface shader missing");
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
