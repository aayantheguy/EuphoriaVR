using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace EuphoriaVR {
    [DefaultExecutionOrder(-100)]
    public sealed class EuphoriaQuestPlayer : MonoBehaviour {
        Transform heightOffset, head, left, right;
        EuphoriaHeightMenu menu;
        EuphoriaLab lab;
        EuphoriaPlayerAvatar avatar;
        bool headPoseReady;
        readonly List<XRInputSubsystem> inputs = new();
        bool floorReady, turnHeld;
        float nextFloorCheck;
        EuphoriaPhysicalHand leftPhysical,rightPhysical; EuphoriaGrab leftGrab,rightGrab; EuphoriaBodyProxy proxy; bool slowHeld, slow;
        float resetHold;
        bool resetLatched;
        public void Setup(EuphoriaLab sceneLab) {
            lab=sceneLab;
            SlowSpeed=Mathf.Clamp(PlayerPrefs.GetFloat("Euphoria.Slow",.35f),.2f,.65f);MoveSpeed=Mathf.Clamp(PlayerPrefs.GetFloat("Euphoria.Move",1.2f),.8f,1.8f);TurnAngle=Mathf.Clamp(PlayerPrefs.GetFloat("Euphoria.Turn",30),15,45);
            heightOffset=Child(transform,"Height Offset");
            head=Child(heightOffset,"Main Camera"); head.tag="MainCamera";
            var camera=head.gameObject.AddComponent<Camera>(); camera.nearClipPlane=.05f; camera.farClipPlane=35;
            head.gameObject.AddComponent<AudioListener>();
            left=MakeHand(XRNode.LeftHand); right=MakeHand(XRNode.RightHand);
            menu=gameObject.AddComponent<EuphoriaHeightMenu>();
            menu.floorTrackingReady=()=>floorReady && headPoseReady;
            menu.floorReference=transform; menu.heightOffset=heightOffset; menu.headset=head;
            menu.leftController=left; menu.rightController=right; menu.targetEyeHeight=EuphoriaRig.NominalEyeHeight;
            
            leftGrab=left.GetComponent<EuphoriaGrab>();rightGrab=right.GetComponent<EuphoriaGrab>();
            menu.suspendWhileOpen=new Behaviour[]{leftGrab,rightGrab};
            menu.sandboxLab=lab; menu.player=this;
            proxy=new GameObject("Physical torso proxy").AddComponent<EuphoriaBodyProxy>();proxy.Setup(head);
            avatar=gameObject.AddComponent<EuphoriaPlayerAvatar>(); avatar.Setup(transform,head,leftPhysical.transform,rightPhysical.transform,menu);
        }
        static Transform Child(Transform parent,string name) {var go=new GameObject(name);go.transform.SetParent(parent,false);return go.transform;}
        Transform MakeHand(XRNode node) {
            var hand=Child(heightOffset,node.ToString());
            var physical=new GameObject(node+" | Physical hand").AddComponent<EuphoriaPhysicalHand>();physical.Setup(hand,node);
            var grab=hand.gameObject.AddComponent<EuphoriaGrab>();grab.node=node;grab.playerRoot=transform;grab.hand=physical;physical.Grab=grab;
            if(node==XRNode.LeftHand)leftPhysical=physical;else rightPhysical=physical;
            return hand;
        }
        void OnEnable(){Application.onBeforeRender+=BeforeRender;}
        void OnDisable(){Application.onBeforeRender-=BeforeRender;SetSlow(false);if(proxy)proxy.Ready=false;if(leftPhysical){leftPhysical.Ready=false;leftPhysical.ResetPose();}if(rightPhysical){rightPhysical.Ready=false;rightPhysical.ResetPose();}}
        void OnDestroy(){if(proxy)Destroy(proxy.gameObject);if(leftPhysical)Destroy(leftPhysical.gameObject);if(rightPhysical)Destroy(rightPhysical.gameObject);}
        public float SlowSpeed {get;private set;}=.35f; public float MoveSpeed {get;private set;}=1.2f; public float TurnAngle {get;private set;}=30f;
        public void CycleSlow(){SlowSpeed=SlowSpeed<.3f?.35f:SlowSpeed<.5f?.65f:.2f;PlayerPrefs.SetFloat("Euphoria.Slow",SlowSpeed);PlayerPrefs.Save();}
        public void CycleMove(){MoveSpeed=MoveSpeed<1f?1.2f:MoveSpeed<1.5f?1.8f:.8f;PlayerPrefs.SetFloat("Euphoria.Move",MoveSpeed);PlayerPrefs.Save();}
        public void CycleTurn(){TurnAngle=TurnAngle<22?30:TurnAngle<38?45:15;PlayerPrefs.SetFloat("Euphoria.Turn",TurnAngle);PlayerPrefs.Save();}
        void SetSlow(bool value){if(slow==value&&Mathf.Approximately(Time.timeScale,value?SlowSpeed:1f))return;slow=value;Time.timeScale=value?SlowSpeed:1f;Time.fixedDeltaTime=Time.timeScale/72f;Time.maximumDeltaTime=4f*Time.fixedDeltaTime;}
        void BeforeRender(){if(head && floorReady && Application.isFocused && headPoseReady) ReadPose(XRNode.Head,head);}
        bool ReadPose(XRNode node,Transform t) {
            var d=InputDevices.GetDeviceAtXRNode(node);
            if(!d.isValid || (d.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked)&&!tracked))return false;
            if(!d.TryGetFeatureValue(CommonUsages.devicePosition,out Vector3 p)||!d.TryGetFeatureValue(CommonUsages.deviceRotation,out Quaternion q))return false;
            if(float.IsNaN(p.sqrMagnitude)||float.IsInfinity(p.sqrMagnitude)||p.sqrMagnitude>400f)return false;
            float norm=q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w;
            if(float.IsNaN(norm)||float.IsInfinity(norm)||norm<.5f||norm>1.5f)return false;
            t.SetLocalPositionAndRotation(p,q.normalized);return true;
        }
        void CheckFloor(){
            if(Time.unscaledTime<nextFloorCheck)return;nextFloorCheck=Time.unscaledTime+1;
            SubsystemManager.GetSubsystems(inputs);floorReady=false;
            foreach(var input in inputs){if(!input.running)continue;
                if(input.GetTrackingOriginMode()!=TrackingOriginModeFlags.Floor)input.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                if(input.GetTrackingOriginMode()==TrackingOriginModeFlags.Floor)floorReady=true;
            }
        }
        void Update(){
            if(!head)return;CheckFloor();
            if(!floorReady || !Application.isFocused){headPoseReady=false;SetTracking(false,false,false);resetHold=0;resetLatched=false;turnHeld=false;return;}
            bool h=ReadPose(XRNode.Head,head);bool l=ReadPose(XRNode.LeftHand,left);bool r=ReadPose(XRNode.RightHand,right);
            headPoseReady=h;SetTracking(h,h&&l,h&&r);
            if(!h || !menu || menu.IsOpen){SetSlow(false);slowHeld=true;resetHold=0;resetLatched=false;turnHeld=false;return;}
            var ld=InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);var rd=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            bool a=r&&rd.TryGetFeatureValue(CommonUsages.primaryButton,out bool ap)&&ap;if(a&&!slowHeld)SetSlow(!slow);slowHeld=a;
            bool reset=l&&r&&ld.TryGetFeatureValue(CommonUsages.primary2DAxisClick,out bool lc)&&lc&&rd.TryGetFeatureValue(CommonUsages.primary2DAxisClick,out bool rc)&&rc;
            if(reset){resetHold+=Time.unscaledDeltaTime;if(!resetLatched&&resetHold>.8f){leftGrab.Release();rightGrab.Release();if(lab)lab.ResetNPC();leftPhysical.ResetPose();rightPhysical.ResetPose();resetLatched=true;}return;}
            resetHold=0;resetLatched=false;
            if(l && ld.TryGetFeatureValue(CommonUsages.primary2DAxis,out Vector2 stick) && stick.magnitude>.2f){
                Vector3 forward=Vector3.ProjectOnPlane(head.forward,Vector3.up).normalized;
                if(forward.sqrMagnitude<.01f)forward=transform.forward;
                Vector3 side=Vector3.Cross(Vector3.up,forward);
                Vector3 delta=Vector3.ClampMagnitude(forward*stick.y+side*stick.x,1)*MoveSpeed*Mathf.Min(Time.unscaledDeltaTime,.05f);
                // Room-limited artificial movement with a short wall clearance sweep; not a full avatar collider.
                Vector3 proposed=transform.position+delta;
                proposed.x=Mathf.Clamp(proposed.x,-7.3f,7.3f);proposed.z=Mathf.Clamp(proposed.z,-4.3f,10.3f);
                Vector3 movement=proposed-transform.position;
                if(movement.sqrMagnitude>.000001f){
                    Vector3 center=head.position;center.y=Mathf.Max(.68f,center.y-.65f);
                    movement=proxy.LimitMove(center,movement,transform);
                    transform.position+=movement;
                }
            }
            if(r && rd.TryGetFeatureValue(CommonUsages.primary2DAxis,out Vector2 turn)){
                if(Mathf.Abs(turn.x)>.75f && !turnHeld && !leftGrab.Holding && !rightGrab.Holding){transform.RotateAround(head.position,Vector3.up,Mathf.Sign(turn.x)*TurnAngle);avatar.ResetFeet();leftPhysical.ResetPose();rightPhysical.ResetPose();turnHeld=true;}
                else if(Mathf.Abs(turn.x)<.35f)turnHeld=false;
            }
        }
        void SetTracking(bool h,bool l,bool r){
            bool suspended=!menu || menu.IsOpen;
            if(avatar)avatar.SetTracking(h,l&&(leftPhysical.Available||suspended),r&&(rightPhysical.Available||suspended));
            leftPhysical.Ready=l;rightPhysical.Ready=r;leftPhysical.Suspended=suspended;rightPhysical.Suspended=suspended;
            leftGrab.TrackingReady=l&&!suspended;rightGrab.TrackingReady=r&&!suspended;proxy.Ready=h&&!suspended;
            if(!h)SetSlow(false);

        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap(){
            if(Application.platform!=RuntimePlatform.Android)return;
            if(FindAnyObjectByType<EuphoriaQuestPlayer>())return;
            Physics.IgnoreLayerCollision(EuphoriaBodyProxy.Layer,EuphoriaBodyProxy.Layer,true);
            var lab=FindAnyObjectByType<EuphoriaLab>();if(!lab)lab=new GameObject("Euphoria Lab").AddComponent<EuphoriaLab>();lab.desktopTest=false;
            var player=new GameObject("XR Floor Origin").AddComponent<EuphoriaQuestPlayer>();player.Setup(lab);
            Time.fixedDeltaTime=1f/72f;
            Time.maximumDeltaTime=4f/72f;
            QualitySettings.vSyncCount=0;
            QualitySettings.antiAliasing=2;
            QualitySettings.shadows=ShadowQuality.Disable;
            QualitySettings.pixelLightCount=1;
            QualitySettings.realtimeReflectionProbes=false;
        }
    }
}
