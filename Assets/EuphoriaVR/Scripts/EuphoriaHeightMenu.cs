using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace EuphoriaVR {
    // Floor-mode XR Origin; offset a dedicated parent of head AND both controllers.
    // World-space menu built entirely at runtime, no EventSystem or UI assets needed.
    [DefaultExecutionOrder(100)]
    public sealed class EuphoriaHeightMenu : MonoBehaviour {
        public EuphoriaLab sandboxLab; public EuphoriaQuestPlayer player; bool sandbox;
        public Transform floorReference, heightOffset, headset, leftController, rightController;
        public Behaviour[] suspendWhileOpen;
        public System.Func<bool> floorTrackingReady;
        [Range(.9f,2.2f)] public float targetEyeHeight=EuphoriaRig.NominalEyeHeight;
        [Range(.01f,.1f)] public float manualStep=.05f;
        [Range(.1f,1.2f)] public float maxOffset=.9f;
        public bool IsOpen { get; private set; }
        public float AppliedOffset { get; private set; }
        public float VirtualEyeHeight => Vector3.Dot(headset.position-floorReference.position,Vector3.up);
        public float UnadjustedEyeHeight => VirtualEyeHeight-AppliedOffset;
        readonly Dictionary<Behaviour,bool> suspended = new();
        readonly List<MenuButton> buttons = new();
        GameObject panel;
        TextMesh stats, message;
        Vector3 baseLocal;
        bool prevLeftTrigger,prevRightTrigger,prevReopen=true,trackingReady,placed,valid;
        float readySince=-1, nextSuspendCheck,nextReadout;
        string notice="Stand or sit in your normal playing posture.";
        Material backgroundMaterial;
        sealed class MenuButton {
            public Rect rect;
            public TextMesh text;
            public System.Action action;
        }
        public static float MatchingOffset(float target,float measured,float limit) {
            return Mathf.Clamp(target-measured,-Mathf.Abs(limit),Mathf.Abs(limit));
        }
        void Start() {
            valid=floorReference && heightOffset && headset && leftController && rightController &&
                  heightOffset.parent && heightOffset!=floorReference && heightOffset.IsChildOf(floorReference) &&
                  headset!=heightOffset && leftController!=heightOffset && rightController!=heightOffset &&
                  headset.IsChildOf(heightOffset) && leftController.IsChildOf(heightOffset) && rightController.IsChildOf(heightOffset);
            if(!valid){ Debug.LogError("Euphoria height menu: assign floor, dedicated offset parent, headset and both controller transforms. See README.",this); enabled=false; return; }
            baseLocal=heightOffset.localPosition;
            Open();
        }
        static bool Button(XRNode node,InputFeatureUsage<bool> usage) {
            var d=InputDevices.GetDeviceAtXRNode(node);
            return d.isValid && d.TryGetFeatureValue(usage,out bool pressed) && pressed;
        }
        static bool Tracked(XRNode node) {
            var d=InputDevices.GetDeviceAtXRNode(node);
            if(!d.isValid) return false;
            if(d.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked)) return tracked;
            return d.TryGetFeatureValue(CommonUsages.devicePosition,out Vector3 _);
        }
        void Suspend(Behaviour b) {
            if(!b || b==this || suspended.ContainsKey(b)) return;
            suspended.Add(b,b.enabled); b.enabled=false;
        }
        void Restore() { foreach(var pair in suspended) if(pair.Key) pair.Key.enabled=pair.Value; suspended.Clear(); }
        public void Open() {
            if(!valid || IsOpen) return;
            IsOpen=true; nextSuspendCheck=0; placed=false; trackingReady=false; readySince=-1;
            notice=sandbox?"B/Y or A/X to resume.":"AUTO MATCH, then CONFIRM (or press A/X).";
            if(suspendWhileOpen==null || suspendWhileOpen.Length==0) foreach(var p in FindObjectsByType<EuphoriaPunch>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)) Suspend(p);
            if(suspendWhileOpen!=null) foreach(var b in suspendWhileOpen) Suspend(b);
            // Require release before selecting, even when a trigger is already held.
            prevLeftTrigger=prevRightTrigger=true;
            try{BuildPanel();}catch(System.Exception e){Debug.LogException(e,this);Close();}
        }
        public void Close() {
            if(!IsOpen) return;
            IsOpen=false; placed=false; Restore();
            if(panel){ panel.SetActive(false); Destroy(panel); }
            panel=null; buttons.Clear();
            if(backgroundMaterial) Destroy(backgroundMaterial);
            backgroundMaterial=null;
        }
        void OnDisable(){ Close(); }
        void OnDestroy(){ Close(); }
        void Apply(float amount) {
            if(!trackingReady) return;
            float next=Mathf.Clamp(amount,-maxOffset,maxOffset);
            float delta=next-AppliedOffset;
            AppliedOffset=next;
            heightOffset.localPosition=baseLocal+heightOffset.parent.InverseTransformVector(Vector3.up*next);
            if(panel && placed) panel.transform.position+=Vector3.up*delta;
        }
        public void AutoMatch() {
            if(!trackingReady) return;
            float raw=UnadjustedEyeHeight;
            if(raw<.35f || raw>2.6f) { notice="Tracking height invalid. Check floor setup."; return; }
            Apply(MatchingOffset(targetEyeHeight,raw,maxOffset));
            notice=Mathf.Abs(VirtualEyeHeight-targetEyeHeight)<.015f ? "Eye levels matched." : "Offset limit reached. Check floor setup.";
        }
        void Manual(float direction) { if(!trackingReady)return; Apply(AppliedOffset+direction*manualStep); notice="Manual adjustment applied."; }
        void ResetHeight() { Apply(0); notice="Natural tracked height restored."; }
        static bool TriggerPressed(XRNode node){var d=InputDevices.GetDeviceAtXRNode(node);return d.isValid&&((d.TryGetFeatureValue(CommonUsages.triggerButton,out bool pressed)&&pressed)||(d.TryGetFeatureValue(CommonUsages.trigger,out float value)&&value>.65f));}
        void LateUpdate() {
            if(!Application.isFocused){prevReopen=prevLeftTrigger=prevRightTrigger=true;trackingReady=false;readySince=-1;placed=false;if(panel)panel.SetActive(false);return;}
            bool reopen=Button(XRNode.LeftHand,CommonUsages.secondaryButton)||Button(XRNode.RightHand,CommonUsages.secondaryButton);
            if(reopen && !prevReopen){if(!IsOpen){sandbox=sandboxLab&&player;Open();}else Close();}
            prevReopen=reopen;
            if(!IsOpen || !panel) return;
            if((suspendWhileOpen==null || suspendWhileOpen.Length==0) && Time.unscaledTime>=nextSuspendCheck){nextSuspendCheck=Time.unscaledTime+1f;foreach(var p in FindObjectsByType<EuphoriaPunch>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))Suspend(p);}
            bool tracked=Application.isFocused && (floorTrackingReady!=null ? floorTrackingReady() : Tracked(XRNode.Head));
            if(tracked) { if(readySince<0) readySince=Time.unscaledTime; }
            else readySince=-1;
            trackingReady=tracked && Time.unscaledTime-readySince>=.35f;
            bool l=TriggerPressed(XRNode.LeftHand),r=TriggerPressed(XRNode.RightHand);
            if(!trackingReady){ panel.SetActive(false); placed=false; prevLeftTrigger=l; prevRightTrigger=r; return; }
            if(!placed) { PlacePanel(); prevLeftTrigger=l; prevRightTrigger=r; }
            var left=Tracked(XRNode.LeftHand)?PointAt(leftController):null;
            var right=Tracked(XRNode.RightHand)?PointAt(rightController):null;
            foreach(var b in buttons) b.text.color=(b==left||b==right)?new Color(.37f,1f,.85f):Color.white;
            try{if(l && !prevLeftTrigger && left!=null) left.action();
            else if(r && !prevRightTrigger && right!=null) right.action();}catch(System.Exception e){Debug.LogException(e,this);notice="Action failed. See player log.";}
            prevLeftTrigger=l; prevRightTrigger=r;
            if(!IsOpen || !stats || !message) return;
            if(Time.unscaledTime<nextReadout)return;nextReadout=Time.unscaledTime+.10f;
            if(sandbox&&sandboxLab&&player){stats.text=$"NPC: {sandboxLab.Status}\nMUSCLES {sandboxLab.strength*100:0}% | RECOVERY {(sandboxLab.AutoGetUp?"ON":"OFF")}\nSLOW {player.SlowSpeed*100:0}% | MOVE {player.MoveSpeed:F1} m/s | TURN {player.TurnAngle:0}°";}else stats.text=$"NPC EYE LEVEL   {targetEyeHeight:F2} m\nYOUR EYE LEVEL   {VirtualEyeHeight:F2} m\nHEIGHT OFFSET   {AppliedOffset*100:+0;-0;0} cm";
            message.text=notice;
        }
        MenuButton PointAt(Transform controller) {
            Vector3 origin=panel.transform.InverseTransformPoint(controller.position);
            Vector3 direction=panel.transform.InverseTransformDirection(controller.forward);
            if(direction.z<=.001f || origin.z>=0) return null;
            float t=-origin.z/direction.z;
            if(t<0||t>4) return null;
            Vector3 p=origin+t*direction;
            foreach(var b in buttons) if(b.rect.Contains(new Vector2(p.x,p.y))) return b;
            return null;
        }
        void PlacePanel() {
            Vector3 f=Vector3.ProjectOnPlane(headset.forward,Vector3.up);
            if(f.sqrMagnitude<.001f) f=Vector3.ProjectOnPlane(floorReference.forward,Vector3.up);
            if(f.sqrMagnitude<.001f) f=Vector3.forward;
            f.Normalize();
            panel.transform.SetPositionAndRotation(headset.position+f*1.35f-Vector3.up*.06f,Quaternion.LookRotation(f,Vector3.up));
            panel.SetActive(true); placed=true;
        }
        TextMesh Text(string name,string value,float x,float y,float size,Color color) {
            var go=new GameObject(name); go.transform.SetParent(panel.transform,false);
            go.transform.localPosition=new Vector3(x,y,-.016f);
            var tm=go.AddComponent<TextMesh>();
            // Runtime-created TextMesh does not rely on an editor-created font assignment.
            var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if(font){tm.font=font;go.GetComponent<MeshRenderer>().sharedMaterial=font.material;}
            tm.text=value; tm.anchor=TextAnchor.MiddleCenter;
            tm.alignment=TextAlignment.Center; tm.fontSize=64; tm.characterSize=size; tm.color=color;
            return tm;
        }
        void AddButton(string label,float x,float y,float w,System.Action action) {
            var b=new MenuButton{rect=new Rect(x-w/2,y-.049f,w,.098f),text=Text(label,"[  "+label+"  ]",x,y,.037f,Color.white),action=action};
            buttons.Add(b);
        }
        void SwitchPage(){if(panel){panel.SetActive(false);Destroy(panel);}if(backgroundMaterial)Destroy(backgroundMaterial);backgroundMaterial=null;sandbox=!sandbox;prevLeftTrigger=prevRightTrigger=true;notice=sandbox?"Changes apply immediately.":"Adjust your eye level.";placed=false;try{BuildPanel();if(trackingReady)PlacePanel();}catch(System.Exception e){Debug.LogException(e,this);Close();}}
        void BuildPanel() {
            buttons.Clear(); panel=new GameObject("EUPHORIA | Height Calibration");
            var quad=GameObject.CreatePrimitive(PrimitiveType.Quad); quad.name="Backdrop";
            quad.transform.SetParent(panel.transform,false); quad.transform.localPosition=new Vector3(0,0,.006f);
            quad.transform.localScale=new Vector3(1.16f,.84f,1); var backdropCollider=quad.GetComponent<Collider>();if(backdropCollider)backdropCollider.enabled=false;
            Shader shader=Shader.Find("Universal Render Pipeline/Unlit");
            if(!shader) shader=Shader.Find("Unlit/Color");
            if(!shader) shader=Shader.Find("Sprites/Default");
            if(shader){ backgroundMaterial=new Material(shader); var dark=new Color(.055f,.075f,.095f,1);
                if(backgroundMaterial.HasProperty("_BaseColor")) backgroundMaterial.SetColor("_BaseColor",dark);
                if(backgroundMaterial.HasProperty("_Color")) backgroundMaterial.SetColor("_Color",dark);
                quad.GetComponent<MeshRenderer>().sharedMaterial=backgroundMaterial;
            } else quad.SetActive(false);
            Text("Title",sandbox?"EUPHORIA / SANDBOX":"EUPHORIA / HEIGHT CALIBRATION",0,.34f,.043f,new Color(.37f,1f,.85f));
            stats=Text("Height readout","",0,.205f,.036f,Color.white);
            if(sandbox&&sandboxLab&&player){
                AddButton("RESET NPC",-.29f,.065f,.53f,()=>{player.ReleaseHands();sandboxLab.ResetNPC();notice="NPC reset.";});
                AddButton("RESET ARENA",.29f,.065f,.53f,()=>{player.ReleaseHands();sandboxLab.ResetArena();notice="Arena reset.";});
                AddButton("MUSCLE -",-.29f,-.04f,.53f,()=>sandboxLab.ChangeStrength(-.1f));
                AddButton("MUSCLE +",.29f,-.04f,.53f,()=>sandboxLab.ChangeStrength(.1f));
                AddButton("GET UP",-.29f,-.145f,.53f,sandboxLab.ToggleGetUp);
                AddButton("SLOW SPEED",.29f,-.145f,.53f,player.CycleSlow);
                AddButton("MOVE SPEED",-.29f,-.25f,.53f,player.CycleMove);
                AddButton("TURN ANGLE",.29f,-.25f,.53f,player.CycleTurn);
                AddButton("HEIGHT",-.29f,-.355f,.53f,SwitchPage);
                AddButton("RESUME",.29f,-.355f,.53f,Close);
                message=Text("Status",notice,0,.115f,.018f,new Color(.7f,.83f,.9f));
            }else{
                AddButton("AUTO MATCH",0,.045f,1.04f,AutoMatch);
                AddButton($"- {manualStep*100:0} cm",-.29f,-.067f,.53f,()=>Manual(-1));
                AddButton($"+ {manualStep*100:0} cm",.29f,-.067f,.53f,()=>Manual(1));
                AddButton("RESET",-.29f,-.179f,.53f,ResetHeight);
                AddButton("CONFIRM",.29f,-.179f,.53f,()=>{if(trackingReady)Close();});
                if(sandboxLab&&player)AddButton("SANDBOX SETTINGS",0,-.285f,1.04f,SwitchPage);
                message=Text("Status",notice,0,-.365f,.019f,new Color(.7f,.83f,.9f));
            }
            panel.SetActive(false);
        }
    }
}
