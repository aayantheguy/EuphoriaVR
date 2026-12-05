using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace EuphoriaVR {
    // Floor-mode XR Origin; offset a dedicated parent of head AND both controllers.
    // World-space menu built entirely at runtime, no EventSystem or UI assets needed.
    [DefaultExecutionOrder(100)]
    public sealed class EuphoriaHeightMenu : MonoBehaviour {
        public CampaignChapter campaign;
        public void OpenCampaignMenu(){if(!valid||!campaign)return;sandbox=true;options=false;handAngles=false;physicsPage=false;if(IsOpen)Rebuild();else Open();}
        public EuphoriaLab sandboxLab; public EuphoriaQuestPlayer player; bool sandbox, options, handAngles, editLeft=true, physicsPage;
        Transform leftRay,rightRay;
        readonly MaterialPropertyBlock hoverBlock=new();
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
        bool restoreHeightPending,leftWasTracked,rightWasTracked;
        string notice="Stand or sit in your normal playing posture.";
        Material backgroundMaterial;
        sealed class MenuButton {
            public Rect rect;
            public TextMesh text;public Renderer tile;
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
            restoreHeightPending=player&&PlayerPrefs.HasKey("Euphoria.HeightOffset");
            sandbox=restoreHeightPending&&sandboxLab;Open();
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
            leftWasTracked=rightWasTracked=false;IsOpen=true; options=false;handAngles=false;physicsPage=false; nextSuspendCheck=0; placed=false; trackingReady=false; readySince=-1;
            notice=sandbox?"B/Y or A/X to resume.":"AUTO MATCH, then CONFIRM (or press A/X).";
            if(suspendWhileOpen==null || suspendWhileOpen.Length==0) foreach(var p in FindObjectsByType<EuphoriaPunch>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)) Suspend(p);
            if(suspendWhileOpen!=null) foreach(var b in suspendWhileOpen) Suspend(b);
            // Require release before selecting, even when a trigger is already held.
            prevLeftTrigger=prevRightTrigger=true;
            try{BuildPanel();}catch(System.Exception e){Debug.LogException(e,this);Close();}
        }
        public void Close() {
            if(!IsOpen) return;
            if(restoreHeightPending&&valid)RestoreSavedHeight();
            IsOpen=false; placed=false; Restore();
            if(panel){ panel.SetActive(false); Destroy(panel); }
            panel=null;leftRay=rightRay=null; buttons.Clear();
            if(backgroundMaterial) Destroy(backgroundMaterial);
            backgroundMaterial=null;
        }
        void OnDisable(){ Close(); }
        void OnDestroy(){ Close(); }
        void RestoreSavedHeight(){restoreHeightPending=false;float saved=PlayerPrefs.GetFloat("Euphoria.HeightOffset",0);if(!float.IsNaN(saved)&&!float.IsInfinity(saved))Apply(saved,true);}
        void Apply(float amount,bool restoring=false) {
            if(!trackingReady&&!restoring) return;
            float next=Mathf.Clamp(amount,-maxOffset,maxOffset);
            float delta=next-AppliedOffset;
            AppliedOffset=next;
            if(player){PlayerPrefs.SetFloat("Euphoria.HeightOffset",next);PlayerPrefs.Save();}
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
            if(campaign&&campaign.Transitioning){prevReopen=true;return;}
            if(campaign&&options&&message&&campaign.Performance)message.text=campaign.Performance.Readout;
            if(!Application.isFocused){prevReopen=prevLeftTrigger=prevRightTrigger=true;leftWasTracked=rightWasTracked=false;trackingReady=false;readySince=-1;placed=false;if(panel)panel.SetActive(false);return;}
            bool reopen=Button(XRNode.LeftHand,CommonUsages.secondaryButton)||Button(XRNode.RightHand,CommonUsages.secondaryButton);
            if(reopen && !prevReopen){if(!IsOpen){sandbox=campaign!=null||(sandboxLab&&player);Open();}else Close();}
            prevReopen=reopen;
            if(!IsOpen) return;if(!panel){Close();return;}
            if((suspendWhileOpen==null || suspendWhileOpen.Length==0) && Time.unscaledTime>=nextSuspendCheck){nextSuspendCheck=Time.unscaledTime+1f;foreach(var p in FindObjectsByType<EuphoriaPunch>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))Suspend(p);}
            bool tracked=Application.isFocused && (floorTrackingReady!=null ? floorTrackingReady() : Tracked(XRNode.Head));
            if(tracked) { if(readySince<0) readySince=Time.unscaledTime; }
            else readySince=-1;
            trackingReady=tracked && Time.unscaledTime-readySince>=.35f;
            bool l=TriggerPressed(XRNode.LeftHand),r=TriggerPressed(XRNode.RightHand);
            if(!trackingReady){ panel.SetActive(false); placed=false; leftWasTracked=rightWasTracked=false;prevLeftTrigger=l; prevRightTrigger=r; return; }
            if(restoreHeightPending)RestoreSavedHeight();
            if(!placed) { PlacePanel(); prevLeftTrigger=l; prevRightTrigger=r; }
            bool lt=Tracked(XRNode.LeftHand),rt=Tracked(XRNode.RightHand);if(!leftWasTracked)prevLeftTrigger=l;if(!rightWasTracked)prevRightTrigger=r;leftWasTracked=lt;rightWasTracked=rt;
            var left=Pointer(leftController,leftRay,lt);
            var right=Pointer(rightController,rightRay,rt);
            foreach(var b in buttons){bool hover=b==left||b==right;b.text.color=hover?new Color(.63f,1f,.91f):Color.white;if(b.tile){hoverBlock.Clear();hoverBlock.SetColor("_Color",hover?new Color(.17f,.48f,.44f):campaign?new Color(.26f,.17f,.10f):new Color(.16f,.25f,.33f));b.tile.SetPropertyBlock(hoverBlock);}}
            try{if(l && !prevLeftTrigger && left!=null) left.action();
            else if(r && !prevRightTrigger && right!=null) right.action();}catch(System.Exception e){Debug.LogException(e,this);notice="Action failed. See player log.";}
            prevLeftTrigger=l; prevRightTrigger=r;
            if(!IsOpen || !stats || !message) return;
            if(Time.unscaledTime<nextReadout)return;nextReadout=Time.unscaledTime+.10f;
            if(physicsPage&&sandboxLab){stats.text=$"ASSIST {(sandboxLab.StandAssistEnabled?"ON":"OFF")} | GET UP {(sandboxLab.AutoGetUp?"ON":"OFF")}\nMUSCLE {sandboxLab.strength*100:0}%\n{sandboxLab.Status}";}else if(handAngles&&player){var angles=editLeft?player.LeftHandAngles:player.RightHandAngles;stats.text=$"{(editLeft?"LEFT":"RIGHT")} HAND\nPITCH {angles.x:+0;-0;0}°  |  YAW {angles.y:+0;-0;0}°\nROLL {angles.z:+0;-0;0}°";}else if(options&&campaign&&player){stats.text=$"TURN {(player.SmoothTurning?"SMOOTH":"SNAP")}  |  MOVE {player.MoveSpeed:F1} m/s\nHAPTICS {(player.HapticsEnabled?"ON":"OFF")}  |  VOLUME {AudioListener.volume*100:0}%\n{(campaign.Performance?campaign.Performance.Label:"")}";}else if(sandbox&&campaign){stats.text=campaign.Objective+"\n"+(campaign.IsMenu?"CHAPTER I":$"CONDITION {campaign.PlayerHealth*100:0}%");}else if(options&&sandboxLab&&player){stats.text=$"TURN {(player.SmoothTurning?"SMOOTH":"SNAP")}  |  HAPTICS {(player.HapticsEnabled?"ON":"OFF")}\nBODY {(player.BodyVisible?"ON":"OFF")}  |  BLOOD {sandboxLab.BloodLabel}\nSLOW {player.SlowSpeed*100:0}%  |  MOVE {player.MoveSpeed:F1} m/s";}else if(sandbox&&sandboxLab&&player){stats.text=$"BOTS {sandboxLab.BotCount}/{EuphoriaLab.MaxBots}   |   MUSCLES {sandboxLab.strength*100:0}%\nRECOVERY {(sandboxLab.AutoGetUp?"ON":"OFF")}   |   SLOW {player.SlowSpeed*100:0}%\nMOVE {player.MoveSpeed:F1} m/s   |   TURN {player.TurnAngle:0}°";}else stats.text=$"NPC EYE LEVEL   {targetEyeHeight:F2} m\nYOUR EYE LEVEL   {VirtualEyeHeight:F2} m\nHEIGHT OFFSET   {AppliedOffset*100:+0;-0;0} cm";
            message.text=notice;
        }
        MenuButton Pointer(Transform controller,Transform beam,bool tracked){
            if(!beam||!controller||!tracked){if(beam)beam.gameObject.SetActive(false);return null;}
            Vector3 origin=panel.transform.InverseTransformPoint(controller.position), direction=panel.transform.InverseTransformDirection(controller.forward);
            float distance=direction.z>.001f?-origin.z/direction.z:-1;
            bool validRay=distance>0&&distance<4;beam.gameObject.SetActive(validRay);
            if(!validRay)return null;
            beam.position=controller.position+controller.forward*distance*.5f;beam.rotation=Quaternion.FromToRotation(Vector3.up,controller.forward);beam.localScale=new Vector3(.004f,distance*.5f,.004f);
            return PointAt(controller);
        }
        Transform MakeRay(string name){var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);go.name=name;go.transform.SetParent(panel.transform,false);var col=go.GetComponent<Collider>();if(col)col.enabled=false;var rend=go.GetComponent<Renderer>();if(rend&&backgroundMaterial){rend.sharedMaterial=backgroundMaterial;var b=new MaterialPropertyBlock();b.SetColor("_Color",new Color(.30f,1f,.82f));rend.SetPropertyBlock(b);}go.SetActive(false);return go.transform;}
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
            var go=new GameObject(name);go.transform.SetParent(panel.transform,false);go.transform.localPosition=new Vector3(x,y,-.021f);
            var tm=go.AddComponent<TextMesh>();var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if(font){tm.font=font;go.GetComponent<MeshRenderer>().sharedMaterial=font.material;}
            tm.text=value;tm.anchor=TextAnchor.MiddleCenter;tm.alignment=TextAlignment.Center;tm.fontSize=64;
            // TextMesh uses fontSize * characterSize, not characterSize as an actual text height.
            tm.characterSize=size/6.4f;tm.lineSpacing=1.05f;tm.color=color;return tm;
        }
        Renderer Tile(string name,float x,float y,float w,float h,Color color){
            var go=GameObject.CreatePrimitive(PrimitiveType.Quad);go.name=name;go.transform.SetParent(panel.transform,false);
            go.transform.localPosition=new Vector3(x,y,-.010f);go.transform.localScale=new Vector3(w,h,1);
            var collider=go.GetComponent<Collider>();if(collider)collider.enabled=false;
            var renderer=go.GetComponent<Renderer>();if(renderer&&backgroundMaterial){renderer.sharedMaterial=backgroundMaterial;var block=new MaterialPropertyBlock();block.SetColor("_Color",color);block.SetColor("_BaseColor",color);renderer.SetPropertyBlock(block);}return renderer;
        }
        void AddButton(string label,float x,float y,float w,System.Action action) {
            var tile=Tile("Button "+label,x,y,w,.086f,new Color(.16f,.25f,.33f));
            var b=new MenuButton{rect=new Rect(x-w/2,y-.048f,w,.096f),text=Text(label,label,x,y,.030f,Color.white),action=action,tile=tile};buttons.Add(b);
        }
        void SwitchPage(){physicsPage=false;handAngles=false;options=false;sandbox=!sandbox;Rebuild();}
        void OpenOptions(){physicsPage=false;handAngles=false;options=true;Rebuild();}
        void OpenHandAngles(){physicsPage=false;handAngles=true;options=false;Rebuild();}
        void AdjustAngle(int axis,float delta){player.AdjustHandAngle(editLeft,axis,delta);notice="Adjust until the hand feels natural.";}
        void OpenPhysics(){physicsPage=true;handAngles=false;options=false;Rebuild();}
        void BackToSandbox(){physicsPage=false;handAngles=false;options=false;sandbox=true;Rebuild();}
        void Rebuild(){if(panel){panel.SetActive(false);Destroy(panel);}if(backgroundMaterial)Destroy(backgroundMaterial);backgroundMaterial=null;prevLeftTrigger=prevRightTrigger=true;notice=sandbox?"Changes apply immediately.":"Adjust your eye level.";placed=false;try{BuildPanel();if(trackingReady)PlacePanel();}catch(System.Exception e){Debug.LogException(e,this);Close();}}
        void BuildPanel() {
            buttons.Clear(); panel=new GameObject("EUPHORIA | Height Calibration");
            var quad=GameObject.CreatePrimitive(PrimitiveType.Quad); quad.name="Backdrop";
            quad.transform.SetParent(panel.transform,false); quad.transform.localPosition=new Vector3(0,0,.006f);
            quad.transform.localScale=new Vector3(1.30f,1.10f,1); var backdropCollider=quad.GetComponent<Collider>();if(backdropCollider)backdropCollider.enabled=false;
            Shader shader=Resources.Load<Shader>("EuphoriaSurface");
            if(!shader) shader=Shader.Find("Unlit/Color");
            if(!shader) shader=Shader.Find("Sprites/Default");
            if(shader){ backgroundMaterial=new Material(shader); var dark=campaign?new Color(.095f,.065f,.042f,1):new Color(.055f,.075f,.095f,1);
                if(backgroundMaterial.HasProperty("_BaseColor")) backgroundMaterial.SetColor("_BaseColor",dark);
                if(backgroundMaterial.HasProperty("_Color")) backgroundMaterial.SetColor("_Color",dark);
                quad.GetComponent<MeshRenderer>().sharedMaterial=backgroundMaterial;
            } else quad.SetActive(false);
            leftRay=MakeRay("Left menu ray");rightRay=MakeRay("Right menu ray");
            Text("Title",campaign&&sandbox&&!options&&!handAngles?(campaign.IsMenu?"STEEL BALL RUN":"CHAPTER PAUSED"):physicsPage?"NPC PHYSICS":handAngles?"HAND CALIBRATION":options?"COMFORT / EFFECTS":sandbox?"SANDBOX":"HEIGHT CALIBRATION",0,.455f,.048f,campaign?new Color(.94f,.75f,.42f):new Color(.37f,1f,.85f));
            stats=Text("Height readout","",0,.315f,.030f,Color.white);
            if(campaign&&options&&player){
                AddButton("TURN MODE",-.30f,.135f,.55f,player.ToggleTurnMode);
                AddButton("HAPTICS",.30f,.135f,.55f,player.ToggleHaptics);
                AddButton("MOVE SPEED",-.30f,.025f,.55f,player.CycleMove);
                AddButton("TURN ANGLE",.30f,.025f,.55f,player.CycleTurn);
                AddButton("VOLUME -",-.30f,-.085f,.55f,()=>AudioListener.volume=Mathf.Max(0,AudioListener.volume-.1f));
                AddButton("VOLUME +",.30f,-.085f,.55f,()=>AudioListener.volume=Mathf.Min(1,AudioListener.volume+.1f));
                AddButton("HEIGHT",-.30f,-.195f,.55f,SwitchPage);
                AddButton("HAND ANGLES",.30f,-.195f,.55f,OpenHandAngles);
                AddButton("SLOW SPEED",-.30f,-.305f,.55f,player.CycleSlow);
                AddButton("GRAPHICS",.30f,-.305f,.55f,()=>{if(campaign.Performance)campaign.Performance.Cycle();});
                AddButton("BACK",0,-.415f,1.12f,BackToSandbox);
                message=Text("Status",campaign.Performance?campaign.Performance.Readout:"Comfort & audio",0,-.505f,.020f,new Color(.76f,.88f,.96f));
            }else if(campaign&&sandbox&&!handAngles){
                AddButton(campaign.IsMenu?"PLAY CHAPTER I":"RESUME",0,.135f,1.12f,()=>{if(campaign.IsMenu)campaign.BeginChapter();else Close();});
                AddButton("RESTART CHECKPOINT",0,.025f,1.12f,campaign.RestartCheckpoint);
                AddButton("SETTINGS",0,-.085f,1.12f,OpenOptions);
                AddButton("CAMPAIGN MENU",0,-.195f,1.12f,campaign.ReturnToMenu);
                AddButton("BENCHMARK",-.30f,-.305f,.55f,()=>{if(campaign.Performance){campaign.Performance.SaveReport();notice=campaign.Performance.ReportStatus;}});
                AddButton("CAPTIONS",.30f,-.305f,.55f,()=>{campaign.ToggleCaptions();notice=campaign.Captions?"Captions on":"Captions off";});
                message=Text("Status","1890  /  THE AMERICAN WEST",0,-.40f,.022f,new Color(.89f,.76f,.53f));
            }else if(physicsPage&&sandboxLab&&player){
                AddButton("STAND ASSIST",-.30f,.135f,.55f,sandboxLab.ToggleStandAssist);
                AddButton("AUTO GET UP",.30f,.135f,.55f,sandboxLab.ToggleGetUp);
                AddButton("RECOVER BOTS",0,.025f,1.12f,()=>{player.ReleaseHands();sandboxLab.RecoverBots();notice="Recovery requested.";});
                AddButton("MUSCLE -",-.30f,-.085f,.55f,()=>sandboxLab.ChangeStrength(-.1f));
                AddButton("MUSCLE +",.30f,-.085f,.55f,()=>sandboxLab.ChangeStrength(.1f));
                AddButton("RECALL SPAWN TOOL",0,-.195f,1.12f,()=>{player.ReleaseHands();sandboxLab.RecallSpawnTool();notice="Spawn tool returned to table.";});
                AddButton("BACK",-.30f,-.415f,.55f,BackToSandbox);
                AddButton("RESUME",.30f,-.415f,.55f,Close);
                message=Text("Status",notice,0,-.505f,.022f,new Color(.76f,.88f,.96f));
            }else if(handAngles&&player){
                AddButton("LEFT HAND",-.30f,.135f,.55f,()=>{editLeft=true;notice="Editing left hand.";});
                AddButton("RIGHT HAND",.30f,.135f,.55f,()=>{editLeft=false;notice="Editing right hand.";});
                AddButton("PITCH -15",-.30f,.025f,.55f,()=>AdjustAngle(0,-15));
                AddButton("PITCH +15",.30f,.025f,.55f,()=>AdjustAngle(0,15));
                AddButton("YAW -15",-.30f,-.085f,.55f,()=>AdjustAngle(1,-15));
                AddButton("YAW +15",.30f,-.085f,.55f,()=>AdjustAngle(1,15));
                AddButton("ROLL -15",-.30f,-.195f,.55f,()=>AdjustAngle(2,-15));
                AddButton("ROLL +15",.30f,-.195f,.55f,()=>AdjustAngle(2,15));
                AddButton("RESET HANDS",0,-.305f,1.12f,()=>{player.ResetHandAngles();notice="Hand angles reset.";});
                AddButton("BACK",-.30f,-.415f,.55f,OpenOptions);
                AddButton("RESUME",.30f,-.415f,.55f,Close);
                message=Text("Status",notice,0,-.505f,.022f,new Color(.76f,.88f,.96f));
            }else if(options&&sandboxLab&&player){
                AddButton("TURN MODE",-.30f,.135f,.55f,player.ToggleTurnMode);
                AddButton("HAPTICS",.30f,.135f,.55f,player.ToggleHaptics);
                AddButton("PLAYER BODY",-.30f,.025f,.55f,player.ToggleBody);
                AddButton("BLOOD QUALITY",.30f,.025f,.55f,sandboxLab.CycleBloodQuality);
                AddButton("CLEAR BLOOD",-.30f,-.085f,.55f,()=>{sandboxLab.ClearBlood();notice="Blood cleared.";});
                AddButton("REMOVE BOT",.30f,-.085f,.55f,()=>{player.ReleaseHands();notice=sandboxLab.RemoveBot()?"Bot removed.":"One bot minimum.";});
                AddButton("HAND ANGLES",-.30f,-.195f,.55f,OpenHandAngles);
                AddButton("RESET SETTINGS",.30f,-.195f,.55f,()=>{player.ResetSettings();sandboxLab.ResetSettings();ResetHeight();notice="Defaults restored.";});
                AddButton("HEIGHT",-.30f,-.305f,.55f,SwitchPage);
                AddButton("BACK",.30f,-.305f,.55f,BackToSandbox);
                AddButton("RESUME",0,-.415f,1.12f,Close);
                message=Text("Status",notice,0,-.505f,.022f,new Color(.76f,.88f,.96f));
            }else if(sandbox&&sandboxLab&&player){
                AddButton("SPAWN BOT",0,.135f,1.12f,()=>{notice=sandboxLab.SpawnBot()?"Bot spawned.":"Bot limit or spawn occupied.";});
                AddButton("RESET NPCs",-.30f,.025f,.55f,()=>{player.ReleaseHands();sandboxLab.ResetNPC();notice=sandboxLab.BotCount>0?"NPCs reset.":"Spawn blocked. Move and spawn a bot.";});
                AddButton("RESET ARENA",.30f,.025f,.55f,()=>{player.ReleaseHands();sandboxLab.ResetArena();notice="Arena reset.";});
                AddButton("MUSCLE -",-.30f,-.085f,.55f,()=>sandboxLab.ChangeStrength(-.1f));
                AddButton("MUSCLE +",.30f,-.085f,.55f,()=>sandboxLab.ChangeStrength(.1f));
                AddButton("NPC PHYSICS",-.30f,-.195f,.55f,OpenPhysics);
                AddButton("SLOW SPEED",.30f,-.195f,.55f,player.CycleSlow);
                AddButton("MOVE SPEED",-.30f,-.305f,.55f,player.CycleMove);
                AddButton("TURN ANGLE",.30f,-.305f,.55f,player.CycleTurn);
                AddButton("OPTIONS",-.30f,-.415f,.55f,OpenOptions);
                AddButton("RESUME",.30f,-.415f,.55f,Close);
                message=Text("Status",notice,0,-.505f,.022f,new Color(.76f,.88f,.96f));
            }else{
                AddButton("AUTO MATCH",0,.13f,1.12f,AutoMatch);
                AddButton($"- {manualStep*100:0} cm",-.30f,.02f,.55f,()=>Manual(-1));
                AddButton($"+ {manualStep*100:0} cm",.30f,.02f,.55f,()=>Manual(1));
                AddButton("RESET",-.30f,-.09f,.55f,ResetHeight);
                AddButton("CONFIRM",.30f,-.09f,.55f,()=>{if(trackingReady)Close();});
                if((sandboxLab||campaign)&&player)AddButton(campaign?"CAMPAIGN MENU":"SANDBOX SETTINGS",0,-.20f,1.12f,SwitchPage);
                message=Text("Status",notice,0,-.36f,.022f,new Color(.76f,.88f,.96f));
            }
            panel.SetActive(false);
        }
    }
}
