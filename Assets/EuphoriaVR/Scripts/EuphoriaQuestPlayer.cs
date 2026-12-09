using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace EuphoriaVR {
    [DefaultExecutionOrder(-100)]
    public sealed class EuphoriaQuestPlayer : MonoBehaviour {
        Transform heightOffset, head, left, right, leftHandTarget, rightHandTarget,leftAim,rightAim;
        static readonly InputFeatureUsage<Vector3> PointerPosition=new("PointerPosition");
        static readonly InputFeatureUsage<Quaternion> PointerRotation=new("PointerRotation");
        public Vector3 LeftHandAngles {get;private set;}
        public Vector3 RightHandAngles {get;private set;}
        EuphoriaHeightMenu menu;
        EuphoriaLab lab;
        EuphoriaPlayerAvatar avatar;
        bool headPoseReady;float leftPoseAt=-100,rightPoseAt=-100;
        const float HandTrackingGrace=.16f;
        readonly List<XRInputSubsystem> inputs = new();
        bool floorReady, turnHeld, deviceOrigin, liftSet, setupComplete, confirmHeld=true;
        float trackingLift;
        float nextFloorCheck;
        EuphoriaPhysicalHand leftPhysical,rightPhysical; EuphoriaGrab leftGrab,rightGrab; EuphoriaBodyProxy proxy; bool slowHeld, slow;
        float resetHold, recenterHold;
        bool recenterLatched, inputNeedsNeutral=true, moveNeedsNeutral=true, resetNeedsRelease=true, recenterNeedsRelease=true;
        bool resetLatched;
        CampaignChapter campaign;Rect campaignBounds=new Rect(-7,-4,14,14);bool campaignLocked;
        public Transform HeadTransform=>head;
        public bool TryWaistPose(out Vector3 position,out Quaternion rotation,out float scale){position=Vector3.zero;rotation=Quaternion.identity;scale=1;return avatar&&avatar.TryWaistPose(out position,out rotation,out scale);}
        public Transform LeftAim=>leftAim;
        public Transform RightAim=>rightAim;
        public EuphoriaPhysicalHand CombatHand(int side)=>side==0?leftPhysical:side==1?rightPhysical:null;
        public EuphoriaGrab[] CampaignHands=>new[]{leftGrab,rightGrab};
        bool CarryingHeavy=> (leftGrab.Holding&&!leftGrab.HoldingLightProp)||(rightGrab.Holding&&!rightGrab.HoldingLightProp);
        public bool HeadReady=>headPoseReady&&floorReady;
        public bool MenuOpen=>menu&&menu.IsOpen;
        public bool CampaignLocked=>campaignLocked;
        public void BindCampaign(CampaignChapter owner){campaign=owner;if(menu)menu.campaign=owner;}
        public void OpenCampaignMenu(){if(menu)menu.OpenCampaignMenu();}
        public void CloseMenu(){if(menu)menu.Close();}
        public void CancelSlow()=>SetSlow(false);
        public void SetCampaignBounds(Rect bounds){campaignBounds=bounds;}
        public void SetCampaignLock(bool value){if(campaignLocked==value)return;campaignLocked=value;moveNeedsNeutral=true;inputNeedsNeutral=true;if(value){ReleaseHands();SetSlow(false);if(proxy)proxy.ResetPose();}if(setupComplete)SetTracking(HeadReady,leftPhysical.Ready,rightPhysical.Ready);}
        public void TeleportCampaign(Vector3 floor,Quaternion heading){
            ReleaseHands();if(proxy)proxy.ResetPose();SetSlow(false);
            Vector3 offset=Vector3.ProjectOnPlane(head.position-transform.position,Vector3.up);
            transform.position=floor-offset;
            Vector3 facing=Vector3.ProjectOnPlane(head.forward,Vector3.up);
            if(facing.sqrMagnitude>.001f)transform.RotateAround(head.position,Vector3.up,Vector3.SignedAngle(facing,heading*Vector3.forward,Vector3.up));
            if(avatar)avatar.ResetFeet();moveNeedsNeutral=true;inputNeedsNeutral=true;
        }
        public void SetCampaignOutfit(bool flashback){if(avatar)avatar.SetWesternOutfit(flashback);if(leftPhysical)leftPhysical.SetCampaignStyle();if(rightPhysical)rightPhysical.SetCampaignStyle();}
        public void Setup(EuphoriaLab sceneLab) {
            lab=sceneLab;SmoothTurning=PlayerPrefs.GetInt("Euphoria.SmoothTurn",0)!=0;BodyVisible=PlayerPrefs.GetInt("Euphoria.BodyVisible",1)!=0;HapticsOn=PlayerPrefs.GetInt("Euphoria.Haptics",1)!=0;
            SlowSpeed=Mathf.Clamp(PlayerPrefs.GetFloat("Euphoria.Slow",.35f),.2f,.65f);MoveSpeed=Mathf.Clamp(PlayerPrefs.GetFloat("Euphoria.Move",1.2f),.8f,1.8f);TurnAngle=Mathf.Clamp(PlayerPrefs.GetFloat("Euphoria.Turn",30),15,45);
            heightOffset=Child(transform,"Height Offset");
            head=Child(heightOffset,"Main Camera"); head.tag="MainCamera";
            head.localPosition=Vector3.up*EuphoriaRig.NominalEyeHeight;
            var camera=head.gameObject.AddComponent<Camera>(); camera.nearClipPlane=.05f; camera.farClipPlane=60;
            if(CampaignPerformance.QuestRecovery){camera.allowHDR=false;camera.allowMSAA=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.53f,.76f,.84f);}
            head.gameObject.AddComponent<AudioListener>();
            // Version calibration keys: old offsets compensated for the incorrect grip basis.
            LeftHandAngles=LoadHandAngles("Left");RightHandAngles=LoadHandAngles("Right");
            left=MakeHand(XRNode.LeftHand); right=MakeHand(XRNode.RightHand);ApplyHandAngles();
            leftAim=Child(left,"UI aim pose");rightAim=Child(right,"UI aim pose");
            menu=gameObject.AddComponent<EuphoriaHeightMenu>();
            menu.floorTrackingReady=()=>floorReady && headPoseReady;
            menu.floorReference=transform; menu.heightOffset=heightOffset; menu.headset=head;
            menu.leftController=leftAim; menu.rightController=rightAim; menu.targetEyeHeight=EuphoriaRig.NominalEyeHeight;
            
            leftGrab=left.GetComponent<EuphoriaGrab>();rightGrab=right.GetComponent<EuphoriaGrab>();leftGrab.Other=rightGrab;rightGrab.Other=leftGrab;
            menu.suspendWhileOpen=new Behaviour[]{leftGrab,rightGrab};
            menu.sandboxLab=lab; menu.player=this;
            proxy=new GameObject("Physical torso proxy").AddComponent<EuphoriaBodyProxy>();proxy.Setup(head,transform);
            avatar=gameObject.AddComponent<EuphoriaPlayerAvatar>(); avatar.Setup(transform,head,leftPhysical.transform,rightPhysical.transform,menu);
            setupComplete=true;
            Debug.Log("Euphoria: XR rig initialized; waiting for tracking.");
        }
        static Transform Child(Transform parent,string name) {var go=new GameObject(name);go.transform.SetParent(parent,false);return go.transform;}
        Transform MakeHand(XRNode node) {
            var hand=Child(heightOffset,node.ToString());
            var target=Child(hand,"Adjustable virtual wrist");
            if(node==XRNode.LeftHand)leftHandTarget=target;else rightHandTarget=target;
            var physical=new GameObject(node+" | Physical hand").AddComponent<EuphoriaPhysicalHand>();physical.Setup(target,node);
            var grab=hand.gameObject.AddComponent<EuphoriaGrab>();grab.node=node;grab.playerRoot=transform;grab.hand=physical;physical.Grab=grab;
            if(node==XRNode.LeftHand)leftPhysical=physical;else rightPhysical=physical;
            return hand;
        }
        static Vector3 LoadHandAngles(string side){return new Vector3(Mathf.Clamp(PlayerPrefs.GetFloat("Euphoria.HandV2."+side+".Pitch",0),-60,60),Mathf.Clamp(PlayerPrefs.GetFloat("Euphoria.HandV2."+side+".Yaw",0),-60,60),Mathf.Clamp(PlayerPrefs.GetFloat("Euphoria.HandV2."+side+".Roll",0),-90,90));}
        static void SaveHandAngles(string side,Vector3 angles){PlayerPrefs.SetFloat("Euphoria.HandV2."+side+".Pitch",angles.x);PlayerPrefs.SetFloat("Euphoria.HandV2."+side+".Yaw",angles.y);PlayerPrefs.SetFloat("Euphoria.HandV2."+side+".Roll",angles.z);}
        // OpenXR grip +X is the left palm outward / right palm inward normal;
        // +Z in Unity runs along the controller grip toward the index finger.
        // Our model instead has fingers +Z, palm -Y and mirrored thumb X.
        public static Quaternion GripToHand(XRNode node)=>Quaternion.LookRotation(Vector3.down,node==XRNode.LeftHand?Vector3.left:Vector3.right);
        void ApplyHandAngles(){
            if(leftHandTarget){leftHandTarget.localRotation=GripToHand(XRNode.LeftHand)*Quaternion.Euler(LeftHandAngles);leftHandTarget.localPosition=leftHandTarget.localRotation*Vector3.back*.015f;}
            if(rightHandTarget){rightHandTarget.localRotation=GripToHand(XRNode.RightHand)*Quaternion.Euler(RightHandAngles);rightHandTarget.localPosition=rightHandTarget.localRotation*Vector3.back*.015f;}
        }
        void ReadAim(XRNode node,Transform aim,Transform wrist){
            if(!aim||!wrist)return;
            var d=InputDevices.GetDeviceAtXRNode(node);
            if(d.TryGetFeatureValue(PointerPosition,out Vector3 p)&&d.TryGetFeatureValue(PointerRotation,out Quaternion q)&&p.sqrMagnitude<400f){
                float norm=q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w;
                if(norm>.5f&&norm<1.5f&&!float.IsNaN(p.sqrMagnitude)&&!float.IsInfinity(p.sqrMagnitude)){if(deviceOrigin)p.y+=trackingLift;aim.SetPositionAndRotation(heightOffset.TransformPoint(p),heightOffset.rotation*q.normalized);return;}
            }
            // If the runtime does not expose aim, point from the corrected wrist.
            aim.SetPositionAndRotation(wrist.position,wrist.rotation);
        }
        public void AdjustHandAngle(bool isLeft,int axis,float delta){if(axis<0||axis>2)return;Vector3 angles=isLeft?LeftHandAngles:RightHandAngles;float limit=axis==2?90f:60f;angles[axis]=Mathf.Clamp(angles[axis]+delta,-limit,limit);if(isLeft)LeftHandAngles=angles;else RightHandAngles=angles;SaveHandAngles(isLeft?"Left":"Right",angles);PlayerPrefs.Save();ReleaseHands();ApplyHandAngles();}
        public void ResetHandAngles(){LeftHandAngles=RightHandAngles=Vector3.zero;SaveHandAngles("Left",LeftHandAngles);SaveHandAngles("Right",RightHandAngles);PlayerPrefs.Save();ReleaseHands();ApplyHandAngles();}
        void OnEnable(){Application.onBeforeRender+=BeforeRender;}
        void OnDisable(){Application.onBeforeRender-=BeforeRender;SuspendInput();if(proxy)proxy.Ready=false;if(leftPhysical){leftPhysical.Ready=false;leftPhysical.ResetPose();}if(rightPhysical){rightPhysical.Ready=false;rightPhysical.ResetPose();}}
        void OnApplicationPause(bool paused){if(paused)SuspendInput();}
        void OnApplicationFocus(bool focused){if(!focused)SuspendInput();}
        void SuspendInput(){SetSlow(false);ReleaseHands();if(proxy)proxy.ResetPose();inputNeedsNeutral=moveNeedsNeutral=resetNeedsRelease=recenterNeedsRelease=true;turnHeld=slowHeld=confirmHeld=true;resetHold=recenterHold=0;resetLatched=recenterLatched=false;}
        void OnDestroy(){Time.timeScale=1;Time.fixedDeltaTime=1f/72f;Time.maximumDeltaTime=4f/72f;Application.onBeforeRender-=BeforeRender;if(proxy)Destroy(proxy.gameObject);if(leftPhysical)Destroy(leftPhysical.gameObject);if(rightPhysical)Destroy(rightPhysical.gameObject);}
        public bool SlowActive=>slow;
        float strikeFocusScale=1f;
        public void SetStrikeFocusScale(float value){strikeFocusScale=Mathf.Clamp(value,.42f,1f);ApplyTimeScale();}
        void ApplyTimeScale(){float scale=slow?SlowSpeed:strikeFocusScale;Time.timeScale=scale;Time.fixedDeltaTime=scale/72f;Time.maximumDeltaTime=4f*Time.fixedDeltaTime;}
        public bool SmoothTurning {get;private set;}
        public bool BodyVisible {get;private set;}=true;
        public static bool HapticsOn {get;private set;}=true;
        public bool HapticsEnabled=>HapticsOn;
        public void ToggleTurnMode(){SmoothTurning=!SmoothTurning;PlayerPrefs.SetInt("Euphoria.SmoothTurn",SmoothTurning?1:0);PlayerPrefs.Save();turnHeld=true;}
        public void ToggleBody(){BodyVisible=!BodyVisible;PlayerPrefs.SetInt("Euphoria.BodyVisible",BodyVisible?1:0);PlayerPrefs.Save();}
        public void ToggleHaptics(){HapticsOn=!HapticsOn;PlayerPrefs.SetInt("Euphoria.Haptics",HapticsOn?1:0);PlayerPrefs.Save();}
        public void ResetSettings(){ResetHandAngles();SlowSpeed=.35f;MoveSpeed=1.2f;TurnAngle=30;SmoothTurning=false;BodyVisible=HapticsOn=true;SetSlow(false);PlayerPrefs.SetFloat("Euphoria.Slow",SlowSpeed);PlayerPrefs.SetFloat("Euphoria.Move",MoveSpeed);PlayerPrefs.SetFloat("Euphoria.Turn",TurnAngle);PlayerPrefs.SetInt("Euphoria.SmoothTurn",0);PlayerPrefs.SetInt("Euphoria.BodyVisible",1);PlayerPrefs.SetInt("Euphoria.Haptics",1);PlayerPrefs.Save();}
        public float SlowSpeed {get;private set;}=.35f; public float MoveSpeed {get;private set;}=1.2f; public float TurnAngle {get;private set;}=30f;
        public void CycleSlow(){SlowSpeed=SlowSpeed<.3f?.35f:SlowSpeed<.5f?.65f:.2f;PlayerPrefs.SetFloat("Euphoria.Slow",SlowSpeed);PlayerPrefs.Save();if(slow)SetSlow(true);}
        public void CycleMove(){MoveSpeed=MoveSpeed<1f?1.2f:MoveSpeed<1.5f?1.8f:.8f;PlayerPrefs.SetFloat("Euphoria.Move",MoveSpeed);PlayerPrefs.Save();}
        public void CycleTurn(){TurnAngle=TurnAngle<22?30:TurnAngle<38?45:15;PlayerPrefs.SetFloat("Euphoria.Turn",TurnAngle);PlayerPrefs.Save();}
        void SetSlow(bool value){if(campaign&&campaign.StrikeFocus)campaign.StrikeFocus.Abort();strikeFocusScale=1f;slow=value;ApplyTimeScale();}
        static void Feedback(InputDevice device,float strength=.22f){if(HapticsOn&&device.isValid&&device.TryGetHapticCapabilities(out var caps)&&caps.supportsImpulse)device.SendHapticImpulse(0,strength,.055f);}
        static bool Pressed(InputDevice d,InputFeatureUsage<bool> usage)=>d.isValid&&d.TryGetFeatureValue(usage,out bool pressed)&&pressed;
        static Vector2 Stick(InputDevice d){if(!d.isValid||!d.TryGetFeatureValue(CommonUsages.primary2DAxis,out Vector2 value)||float.IsNaN(value.sqrMagnitude)||float.IsInfinity(value.sqrMagnitude))return Vector2.zero;return Vector2.ClampMagnitude(value,1);}
        public void ReleaseHands(){if(leftGrab)leftGrab.CancelUntilRelease();if(rightGrab)rightGrab.CancelUntilRelease();if(leftPhysical)leftPhysical.ResetPose();if(rightPhysical)rightPhysical.ResetPose();}
        void RecenterPlayer(){ReleaseHands();if(proxy)proxy.ResetPose();SetSlow(false);Vector3 offset=Vector3.ProjectOnPlane(head.position-transform.position,Vector3.up);transform.position=-offset;Vector3 heading=Vector3.ProjectOnPlane(head.forward,Vector3.up);if(heading.sqrMagnitude>.001f)transform.RotateAround(head.position,Vector3.up,Vector3.SignedAngle(heading,Vector3.forward,Vector3.up));if(avatar)avatar.ResetFeet();}
        void BeforeRender(){if(head && floorReady && Application.isFocused && headPoseReady){ReadPose(XRNode.Head,head);if(avatar)avatar.RefreshRenderArms();}}
        public static bool RecentHandPose(float age)=>age>=0&&age<=HandTrackingGrace;
        void PollHandPoses(bool h){
            bool l=ReadPose(XRNode.LeftHand,left),r=ReadPose(XRNode.RightHand,right);float now=Time.unscaledTime;
            if(l){leftPoseAt=now;ReadAim(XRNode.LeftHand,leftAim,leftHandTarget);}if(r){rightPoseAt=now;ReadAim(XRNode.RightHand,rightAim,rightHandTarget);}
            leftPhysical.PoseFresh=h&&l;rightPhysical.PoseFresh=h&&r;
            SetTracking(h,h&&RecentHandPose(now-leftPoseAt),h&&RecentHandPose(now-rightPoseAt));
        }
        void FixedUpdate(){if(setupComplete&&floorReady&&Application.isFocused&&headPoseReady)PollHandPoses(true);}
        bool ReadPose(XRNode node,Transform t) {
            var d=InputDevices.GetDeviceAtXRNode(node);
            if(!d.isValid || (d.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked)&&!tracked))return false;
            Vector3 p=Vector3.zero; Quaternion q=Quaternion.identity;
            bool pose=node==XRNode.Head && d.TryGetFeatureValue(CommonUsages.centerEyePosition,out p) && d.TryGetFeatureValue(CommonUsages.centerEyeRotation,out q);
            if(!pose && (!d.TryGetFeatureValue(CommonUsages.devicePosition,out p)||!d.TryGetFeatureValue(CommonUsages.deviceRotation,out q)))return false;
            if(float.IsNaN(p.sqrMagnitude)||float.IsInfinity(p.sqrMagnitude)||p.sqrMagnitude>400f)return false;
            float norm=q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w;
            if(float.IsNaN(norm)||float.IsInfinity(norm)||norm<.5f||norm>1.5f)return false;
            if(deviceOrigin){
                if(node==XRNode.Head&&!liftSet){trackingLift=EuphoriaRig.NominalEyeHeight-p.y;liftSet=true;}
                if(!liftSet)return false;
                p.y+=trackingLift;
            }
            t.SetLocalPositionAndRotation(p,q.normalized);return true;
        }
        void CheckFloor(){
            if(Time.unscaledTime<nextFloorCheck)return;nextFloorCheck=Time.unscaledTime+1;
            SubsystemManager.GetSubsystems(inputs);
            bool ready=false, useDevice=false;
            foreach(var input in inputs){
                if(!input.running)continue;
                var mode=input.GetTrackingOriginMode();
                if(!deviceOrigin && (mode&TrackingOriginModeFlags.Floor)==0 && (input.GetSupportedTrackingOriginModes()&TrackingOriginModeFlags.Floor)!=0){
                    input.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                    mode=input.GetTrackingOriginMode();
                }
                if((mode&TrackingOriginModeFlags.Floor)!=0){ready=true;useDevice=false;break;}
                if(Time.unscaledTime>2f && (mode&TrackingOriginModeFlags.Device)!=0){ready=true;useDevice=true;}
            }
            if(ready && (!floorReady || useDevice!=deviceOrigin)){liftSet=false;trackingLift=0;Debug.Log("Euphoria: tracking origin "+(useDevice?"device (estimated floor)":"floor"));}
            deviceOrigin=useDevice;floorReady=ready;
        }
        void Update(){
            if(!setupComplete || !head)return;CheckFloor();
            if(!floorReady || !Application.isFocused){headPoseReady=false;leftPoseAt=rightPoseAt=-100;leftPhysical.PoseFresh=rightPhysical.PoseFresh=false;SetTracking(false,false,false);SetSlow(false);resetHold=recenterHold=0;resetLatched=recenterLatched=false;turnHeld=true;slowHeld=confirmHeld=true;inputNeedsNeutral=moveNeedsNeutral=resetNeedsRelease=recenterNeedsRelease=true;return;}
            bool h=ReadPose(XRNode.Head,head);headPoseReady=h;PollHandPoses(h);
            var ld=InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);var rd=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            bool a=Pressed(rd,CommonUsages.primaryButton), x=Pressed(ld,CommonUsages.primaryButton);
            bool confirm=a||x;
            bool reset=Pressed(ld,CommonUsages.primary2DAxisClick)&&Pressed(rd,CommonUsages.primary2DAxisClick);
            Vector2 stick=Stick(ld), turn=Stick(rd);
            if(!h || campaignLocked || (campaign&&campaign.IsTransitioning) || (menu && menu.IsOpen)){
                if(h&&menu&&menu.IsOpen&&confirm&&!confirmHeld&&!(campaign&&campaign.IsMenu&&menu.OnCampaignPage)){menu.Close();Feedback(a?rd:ld);}
                confirmHeld=confirm;SetSlow(false);slowHeld=true;resetHold=recenterHold=0;resetLatched=recenterLatched=false;turnHeld=true;inputNeedsNeutral=moveNeedsNeutral=resetNeedsRelease=recenterNeedsRelease=true;return;
            }
            confirmHeld=confirm;
            bool choosing=campaign&&campaign.DialogueActive;
            if(choosing){if(slow)SetSlow(false);inputNeedsNeutral=true;slowHeld=true;recenterNeedsRelease=true;turnHeld=true;}
            // Rearm each input independently; a drifting stick must not disable unrelated buttons.
            if(!choosing&&inputNeedsNeutral && !a){inputNeedsNeutral=false;slowHeld=false;}
            if(moveNeedsNeutral && stick.magnitude<=.25f)moveNeedsNeutral=false;
            if(resetNeedsRelease && !reset)resetNeedsRelease=false;
            if(!choosing&&recenterNeedsRelease && !x)recenterNeedsRelease=false;
            if(!choosing&&!inputNeedsNeutral&&a&&!slowHeld){SetSlow(!slow);Feedback(rd,slow?.38f:.16f);Debug.Log("Euphoria: slow motion "+(slow?"on":"off"));}slowHeld=a;
            if(reset&&!resetNeedsRelease){resetHold+=Time.unscaledDeltaTime;if(!resetLatched&&resetHold>.8f){ReleaseHands();if(campaign)campaign.RestartCheckpoint();else if(lab)lab.ResetNPC();Feedback(ld);Feedback(rd);resetLatched=true;}return;}
            resetHold=0;resetLatched=false;
            if(!choosing&&x&&!recenterNeedsRelease){recenterHold+=Time.unscaledDeltaTime;if(!recenterLatched&&recenterHold>.8f){if(campaign)TeleportCampaign(new Vector3(head.position.x,campaign.FrontierActive?CampaignWorld.FrontierHeight(head.position.x,head.position.z):0,head.position.z),transform.rotation);else RecenterPlayer();Feedback(ld);recenterLatched=true;}return;}
            recenterHold=0;recenterLatched=false;
            if(!moveNeedsNeutral&&stick.magnitude>.2f){
                stick=stick.normalized*Mathf.Clamp01((stick.magnitude-.2f)/.8f);
                Vector3 forward=Vector3.ProjectOnPlane(head.forward,Vector3.up).normalized;
                if(forward.sqrMagnitude<.01f)forward=transform.forward;
                Vector3 side=Vector3.Cross(Vector3.up,forward);
                float sprint=campaign&&Pressed(ld,CommonUsages.primary2DAxisClick)?1.55f:1f;
                Vector3 delta=Vector3.ClampMagnitude(forward*stick.y+side*stick.x,1)*MoveSpeed*sprint*(slow?Mathf.Max(.5f,Time.timeScale):1f)*Mathf.Min(Time.unscaledDeltaTime,.05f);
                // Room-limited artificial movement with a short wall clearance sweep; not a full avatar collider.
                Vector3 proposed=head.position+delta;
                // Bound the tracked head rather than the origin, which may be offset by room-scale motion.
                float minX=campaign?campaignBounds.xMin:-7.3f,maxX=campaign?campaignBounds.xMax:7.3f,minZ=campaign?campaignBounds.yMin:-4.3f,maxZ=campaign?campaignBounds.yMax:10.3f;
                proposed.x=Mathf.Clamp(proposed.x,Mathf.Min(head.position.x,minX),Mathf.Max(head.position.x,maxX));
                proposed.z=Mathf.Clamp(proposed.z,Mathf.Min(head.position.z,minZ),Mathf.Max(head.position.z,maxZ));
                Vector3 movement=Vector3.ProjectOnPlane(proposed-head.position,Vector3.up);
                if(movement.sqrMagnitude>.000001f){
                    Vector3 center=proxy.CenterForHead(head.position);
                    movement=proxy.LimitMove(center,movement,transform);
                    transform.position+=movement;
                }
            }
            if(campaign&&campaign.FrontierActive){
                // Smooth floor following on the authored ridge; do not alter physical hand tracking.
                Vector3 origin=transform.position;float floor=CampaignWorld.FrontierHeight(head.position.x,head.position.z);
                origin.y=Mathf.MoveTowards(origin.y,floor,Mathf.Min(Time.unscaledDeltaTime,.05f)*.8f);transform.position=origin;
            }
            if(rd.isValid&&!choosing){
                if(CarryingHeavy&&Mathf.Abs(turn.x)>.35f)turnHeld=true;
                if(SmoothTurning){if(Mathf.Abs(turn.x)<.35f)turnHeld=false;if(!turnHeld&&!CarryingHeavy&&Mathf.Abs(turn.x)>.2f){float axis=Mathf.Sign(turn.x)*Mathf.Clamp01((Mathf.Abs(turn.x)-.2f)/.8f);transform.RotateAround(head.position,Vector3.up,axis*65f*Mathf.Min(Time.unscaledDeltaTime,.05f));}}
                else if(Mathf.Abs(turn.x)>.75f && !turnHeld && !CarryingHeavy){transform.RotateAround(head.position,Vector3.up,Mathf.Sign(turn.x)*TurnAngle);avatar.ResetFeet();if(!leftGrab.HoldingLightProp)leftPhysical.ResetPose();if(!rightGrab.HoldingLightProp)rightPhysical.ResetPose();if(proxy)proxy.ResetPose();turnHeld=true;}
                else if(Mathf.Abs(turn.x)<.35f)turnHeld=false;
            }
        }
        void SetTracking(bool h,bool l,bool r){
            bool suspended=campaignLocked||(campaign&&campaign.IsTransitioning)||(menu && menu.IsOpen);
            if(avatar)avatar.SetTracking(h,l,r,BodyVisible);
            leftPhysical.Ready=l;rightPhysical.Ready=r;leftPhysical.Suspended=suspended;rightPhysical.Suspended=suspended;
            leftGrab.TrackingReady=l&&!suspended;rightGrab.TrackingReady=r&&!suspended;proxy.Ready=h&&!suspended;
            if(!h&&slow)SetSlow(false);

        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap(){
            string activeScene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            bool chapter=activeScene=="TitleScreen"||activeScene=="ChapterOne";
            if(Application.platform!=RuntimePlatform.Android&&!chapter)return;
            if(FindAnyObjectByType<EuphoriaQuestPlayer>())return;
            Physics.IgnoreLayerCollision(EuphoriaBodyProxy.Layer,EuphoriaBodyProxy.Layer,true);
            var lab=FindAnyObjectByType<EuphoriaLab>();
            if(!chapter){if(!lab)lab=new GameObject("Euphoria Lab").AddComponent<EuphoriaLab>();lab.desktopTest=false;}
            var player=new GameObject("XR Floor Origin").AddComponent<EuphoriaQuestPlayer>();player.Setup(chapter?null:lab);
            if(chapter){var campaign=new GameObject("Campaign director").AddComponent<CampaignChapter>();player.BindCampaign(campaign);campaign.Setup(player);}
            Debug.Log("Euphoria: Android bootstrap complete.");
            Time.fixedDeltaTime=1f/72f;
            Time.maximumDeltaTime=4f/72f;
            QualitySettings.vSyncCount=0;
            QualitySettings.antiAliasing=2;
            QualitySettings.shadows=ShadowQuality.Disable;
            QualitySettings.pixelLightCount=2;
            QualitySettings.realtimeReflectionProbes=false;
        }
    }
}
