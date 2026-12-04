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
        EuphoriaPunch leftPunch,rightPunch;
        float resetHold;
        bool resetLatched;
        public void Setup(EuphoriaLab sceneLab) {
            lab=sceneLab;
            heightOffset=Child(transform,"Height Offset");
            head=Child(heightOffset,"Main Camera"); head.tag="MainCamera";
            var camera=head.gameObject.AddComponent<Camera>(); camera.nearClipPlane=.05f; camera.farClipPlane=35;
            head.gameObject.AddComponent<AudioListener>();
            left=MakeHand(XRNode.LeftHand); right=MakeHand(XRNode.RightHand);
            menu=gameObject.AddComponent<EuphoriaHeightMenu>();
            menu.floorTrackingReady=()=>floorReady && headPoseReady;
            menu.floorReference=transform; menu.heightOffset=heightOffset; menu.headset=head;
            menu.leftController=left; menu.rightController=right; menu.targetEyeHeight=EuphoriaRig.NominalEyeHeight;
            leftPunch=left.GetComponent<EuphoriaPunch>();rightPunch=right.GetComponent<EuphoriaPunch>();
            menu.suspendWhileOpen=new Behaviour[]{leftPunch,rightPunch};
            avatar=gameObject.AddComponent<EuphoriaPlayerAvatar>(); avatar.Setup(transform,head,left,right,menu);
        }
        static Transform Child(Transform parent,string name) {var go=new GameObject(name);go.transform.SetParent(parent,false);return go.transform;}
        Transform MakeHand(XRNode node) {
            var hand=Child(heightOffset,node.ToString());
            var visual=GameObject.CreatePrimitive(PrimitiveType.Sphere);visual.name="Fist visual";
            visual.transform.SetParent(hand,false);visual.transform.localScale=new Vector3(.13f,.10f,.16f);
            visual.GetComponent<Collider>().enabled=false;Destroy(visual.GetComponent<Collider>());
            var punch=hand.gameObject.AddComponent<EuphoriaPunch>();punch.trackedHand=hand;punch.trackingOrigin=heightOffset;
            punch.playerCollisionRoot=transform;punch.handNode=node;
            return hand;
        }
        void OnEnable(){Application.onBeforeRender+=BeforeRender;}
        void OnDisable(){Application.onBeforeRender-=BeforeRender;}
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
            if(!h || !menu || menu.IsOpen){resetHold=0;resetLatched=false;turnHeld=false;return;}
            var ld=InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);var rd=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            bool reset=l&&r&&ld.TryGetFeatureValue(CommonUsages.primary2DAxisClick,out bool lc)&&lc&&rd.TryGetFeatureValue(CommonUsages.primary2DAxisClick,out bool rc)&&rc;
            if(reset){resetHold+=Time.unscaledDeltaTime;if(!resetLatched&&resetHold>.8f){if(lab)lab.ResetNPC();leftPunch.ResetTracking();rightPunch.ResetTracking();resetLatched=true;}return;}
            resetHold=0;resetLatched=false;
            if(l && ld.TryGetFeatureValue(CommonUsages.primary2DAxis,out Vector2 stick) && stick.magnitude>.2f){
                Vector3 forward=Vector3.ProjectOnPlane(head.forward,Vector3.up).normalized;
                if(forward.sqrMagnitude<.01f)forward=transform.forward;
                Vector3 side=Vector3.Cross(Vector3.up,forward);
                Vector3 delta=Vector3.ClampMagnitude(forward*stick.y+side*stick.x,1)*1.2f*Time.deltaTime;
                // Room-limited artificial movement with a short wall clearance sweep; not a full avatar collider.
                Vector3 proposed=transform.position+delta;
                proposed.x=Mathf.Clamp(proposed.x,-3,3);proposed.z=Mathf.Clamp(proposed.z,-1.5f,5);
                Vector3 movement=proposed-transform.position;
                if(movement.sqrMagnitude>.000001f){
                    Vector3 center=head.position;center.y=Mathf.Max(.35f,center.y-.45f);
                    if(Physics.SphereCast(center,.18f,movement.normalized,out var hit,movement.magnitude+.02f,~0,QueryTriggerInteraction.Ignore))movement=movement.normalized*Mathf.Max(0,hit.distance-.02f);
                    transform.position+=movement;
                }
            }
            if(r && rd.TryGetFeatureValue(CommonUsages.primary2DAxis,out Vector2 turn)){
                if(Mathf.Abs(turn.x)>.75f && !turnHeld){transform.RotateAround(head.position,Vector3.up,Mathf.Sign(turn.x)*30);avatar.ResetFeet();turnHeld=true;}
                else if(Mathf.Abs(turn.x)<.35f)turnHeld=false;
            }
        }
        void SetTracking(bool h,bool l,bool r){
            if(avatar)avatar.SetTracking(h,l,r);
            leftPunch.TrackingReady=l;rightPunch.TrackingReady=r;
            double stamp=Time.unscaledTimeAsDouble;
            if(l)leftPunch.SampleTime=stamp;else leftPunch.ResetTracking();
            if(r)rightPunch.SampleTime=stamp;else rightPunch.ResetTracking();
            if(left.GetChild(0).gameObject.activeSelf!=l)left.GetChild(0).gameObject.SetActive(l);
            if(right.GetChild(0).gameObject.activeSelf!=r)right.GetChild(0).gameObject.SetActive(r);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap(){
            if(Application.platform!=RuntimePlatform.Android)return;
            if(FindAnyObjectByType<EuphoriaQuestPlayer>())return;
            var lab=new GameObject("Euphoria Lab").AddComponent<EuphoriaLab>();lab.desktopTest=false;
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
