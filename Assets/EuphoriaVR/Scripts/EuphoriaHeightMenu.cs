using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace EuphoriaVR {
    // Floor-mode XR Origin; offset a dedicated parent of head AND both controllers.
    // World-space menu built entirely at runtime, no EventSystem or UI assets needed.
    [DefaultExecutionOrder(100)]
    public sealed class EuphoriaHeightMenu : MonoBehaviour {
        public CampaignChapter campaign;
        int campaignPage;
        float panelOpened,hoverSoundAt,contentX;
        bool CinematicHome=>campaign&&sandbox&&!handAngles&&campaignPage==0&&campaign.IsMenu;
        MenuButton lastHover;
        static readonly Color GoldInk=CampaignInterfaceStyle.Gold,PaperInk=CampaignInterfaceStyle.Ivory,MutedInk=CampaignInterfaceStyle.Muted;
        static readonly Color Oxblood=new Color(.38f,.048f,.033f),RedWax=new Color(.69f,.105f,.065f),OldPaper=new Color(.87f,.75f,.56f),DarkInk=new Color(.12f,.065f,.040f);
        int helpReturn,interfaceReturn=1;
        public void OpenCampaignMenu(){if(!valid||!campaign)return;campaignPage=0;sandbox=true;options=false;handAngles=false;physicsPage=false;if(IsOpen)Rebuild();else Open();}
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
        public bool OnCampaignPage=>campaign&&sandbox;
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
        Material backgroundMaterial,plateMaterial,inkMaterial;Font menuFont;
        readonly List<(TextMesh label,Color color,float delay)> reveals=new();
        sealed class MenuButton {
            public Rect rect;
            public TextMesh text;public Renderer tile,marker,underline;public bool editorial,primary;public float highlight,delay;public Vector3 restingLabel;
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
            sandbox=restoreHeightPending&&(sandboxLab||campaign);Open();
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
            if(campaign)campaign.PreparePause();
            leftWasTracked=rightWasTracked=false;IsOpen=true; campaignPage=0;options=false;handAngles=false;physicsPage=false; nextSuspendCheck=0; placed=false; trackingReady=false; readySince=-1;
            notice=campaign&&sandbox?"":sandbox?"B / Y or A / X to resume.":"Stand or sit normally. AUTO MATCH, then CONFIRM.";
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
            panel=null;leftRay=rightRay=null;lastHover=null; buttons.Clear();
            if(backgroundMaterial) Destroy(backgroundMaterial);if(plateMaterial)Destroy(plateMaterial);plateMaterial=null;if(inkMaterial)Destroy(inkMaterial);inkMaterial=null;reveals.Clear();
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
            if(campaign&&campaign.Transitioning){prevReopen=prevLeftTrigger=prevRightTrigger=true;if(panel)panel.SetActive(false);placed=false;return;}
            
            if(!Application.isFocused){prevReopen=prevLeftTrigger=prevRightTrigger=true;leftWasTracked=rightWasTracked=false;trackingReady=false;readySince=-1;placed=false;if(panel)panel.SetActive(false);return;}
            bool reopen=Button(XRNode.LeftHand,CommonUsages.secondaryButton)||Button(XRNode.RightHand,CommonUsages.secondaryButton);
            if(reopen && !prevReopen){if(!IsOpen){sandbox=campaign!=null||(sandboxLab&&player);Open();}else if(campaign&&sandbox&&(campaign.IsMenu||campaignPage!=0||handAngles)){if(handAngles)Page(4);else if(campaignPage==10)Page(helpReturn);else if(campaignPage==13)Page(interfaceReturn);else if(campaignPage>=3&&campaignPage<=6)Page(1);else BackToSandbox();}else Close();}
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
            float opening=Mathf.Clamp01((Time.unscaledTime-panelOpened)/.34f);panel.transform.localScale=Vector3.one*CampaignInterfaceStyle.OpeningScale(opening,campaign&&CampaignInterfaceStyle.ReducedMotion);
            if(inkMaterial&&menuFont&&inkMaterial.mainTexture!=menuFont.material.mainTexture)inkMaterial.mainTexture=menuFont.material.mainTexture;
            if(campaign){foreach(var item in reveals){if(!item.label)continue;float alpha=CampaignInterfaceStyle.ReducedMotion?1:Mathf.SmoothStep(0,1,Mathf.Clamp01((Time.unscaledTime-panelOpened-item.delay)/.22f));Color color=item.color;color.a*=alpha;item.label.color=color;}}
            if(campaign&&!l&&!r&&opening>=1&&Time.unscaledTime-panelOpened>1.1f){Vector3 delta=panel.transform.position-headset.position;Vector3 look=Vector3.ProjectOnPlane(headset.forward,Vector3.up);Vector3 toward=Vector3.ProjectOnPlane(delta,Vector3.up);if(delta.magnitude>2.8f||delta.magnitude<.65f||(look.sqrMagnitude>.01f&&toward.sqrMagnitude>.01f&&Vector3.Angle(look,toward)>80)){PlacePanel();prevLeftTrigger=prevRightTrigger=true;return;}}
            bool lt=Tracked(XRNode.LeftHand),rt=Tracked(XRNode.RightHand);if(!leftWasTracked)prevLeftTrigger=l;if(!rightWasTracked)prevRightTrigger=r;leftWasTracked=lt;rightWasTracked=rt;
            var left=Pointer(leftController,leftRay,lt);
            var right=Pointer(rightController,rightRay,rt);
            foreach(var b in buttons){bool hover=b==left||b==right;float dt=Time.unscaledDeltaTime;b.highlight=Mathf.Lerp(b.highlight,hover?1:0,1-Mathf.Exp(-dt*16));float reveal=campaign&&!CampaignInterfaceStyle.ReducedMotion?Mathf.SmoothStep(0,1,Mathf.Clamp01((Time.unscaledTime-panelOpened-b.delay)/.20f)):1;
                Color ink=campaign?Color.Lerp(PaperInk,b.editorial?Color.white:GoldInk,b.highlight):(hover?new Color(.63f,1f,.91f):Color.white);ink.a=reveal;b.text.color=ink;
                b.text.transform.localPosition=b.restingLabel+Vector3.right*(campaign&&!CampaignInterfaceStyle.ReducedMotion?b.highlight*.012f:0);
                if(b.tile){hoverBlock.Clear();Color tint=campaign?(b.editorial?Color.Lerp(b.primary?Oxblood:new Color(.075f,.043f,.035f,.82f),RedWax,b.highlight):Color.Lerp(CampaignInterfaceStyle.Tile,Oxblood,b.highlight)):(hover?new Color(.17f,.48f,.44f):new Color(.16f,.25f,.33f));tint.a=reveal;hoverBlock.SetColor("_Color",tint);hoverBlock.SetColor("_BaseColor",tint);hoverBlock.SetFloat("_Style",b.editorial?3:1);hoverBlock.SetFloat("_Highlight",b.highlight);b.tile.SetPropertyBlock(hoverBlock);}
                if(b.marker){hoverBlock.Clear();Color tint=GoldInk;tint.a=reveal*Mathf.Lerp(.24f,1,b.highlight);hoverBlock.SetColor("_Color",tint);hoverBlock.SetFloat("_Style",2);b.marker.SetPropertyBlock(hoverBlock);}
                if(b.underline){b.underline.transform.localScale=new Vector3(Mathf.Max(.002f,b.rect.width*.92f*(CampaignInterfaceStyle.ReducedMotion?1:b.highlight)),.003f,1);hoverBlock.Clear();Color tint=GoldInk;tint.a=reveal*b.highlight;hoverBlock.SetColor("_Color",tint);hoverBlock.SetFloat("_Style",2);b.underline.SetPropertyBlock(hoverBlock);}
            }
            var activeHover=left??right;if(campaign&&activeHover!=null&&activeHover!=lastHover&&Time.unscaledTime>=hoverSoundAt){campaign.MenuSound(false);hoverSoundAt=Time.unscaledTime+.10f;}lastHover=activeHover;
            try{if(opening>=.85f&&l && !prevLeftTrigger && left!=null){if(campaign){campaign.MenuSound(true);MenuHaptic(XRNode.LeftHand);}left.action();}
            else if(opening>=.85f&&r && !prevRightTrigger && right!=null){if(campaign){campaign.MenuSound(true);MenuHaptic(XRNode.RightHand);}right.action();}}catch(System.Exception e){Debug.LogException(e,this);notice="Action failed. See player log.";}
            // A page action may rebuild the panel; both triggers must be released again.
            if(!IsOpen || !stats || !message) return;
            if(Time.unscaledTime-panelOpened<.05f){prevLeftTrigger=prevRightTrigger=true;}else{prevLeftTrigger=l;prevRightTrigger=r;}
            if(Time.unscaledTime<nextReadout)return;nextReadout=Time.unscaledTime+.10f;
            if(physicsPage&&sandboxLab){stats.text=$"ASSIST {(sandboxLab.StandAssistEnabled?"ON":"OFF")} | GET UP {(sandboxLab.AutoGetUp?"ON":"OFF")}\nMUSCLE {sandboxLab.strength*100:0}%\n{sandboxLab.Status}";}else if(handAngles&&player){var angles=editLeft?player.LeftHandAngles:player.RightHandAngles;stats.text=$"{(editLeft?"LEFT":"RIGHT")} HAND\nPITCH {angles.x:+0;-0;0}°  |  YAW {angles.y:+0;-0;0}°\nROLL {angles.z:+0;-0;0}°";}else if(campaign&&sandbox){stats.text=CampaignInterfaceStyle.WrapLines(CampaignStatus(),CinematicHome?43:59);}else if(options&&sandboxLab&&player){stats.text=$"TURN {(player.SmoothTurning?"SMOOTH":"SNAP")}  |  HAPTICS {(player.HapticsEnabled?"ON":"OFF")}\nBODY {(player.BodyVisible?"ON":"OFF")}  |  BLOOD {sandboxLab.BloodLabel}\nSLOW {player.SlowSpeed*100:0}%  |  MOVE {player.MoveSpeed:F1} m/s";}else if(sandbox&&sandboxLab&&player){stats.text=$"BOTS {sandboxLab.BotCount}/{EuphoriaLab.MaxBots}   |   MUSCLES {sandboxLab.strength*100:0}%\nRECOVERY {(sandboxLab.AutoGetUp?"ON":"OFF")}   |   SLOW {player.SlowSpeed*100:0}%\nMOVE {player.MoveSpeed:F1} m/s   |   TURN {player.TurnAngle:0}°";}else stats.text=$"NPC EYE LEVEL   {targetEyeHeight:F2} m\nYOUR EYE LEVEL   {VirtualEyeHeight:F2} m\nHEIGHT OFFSET   {AppliedOffset*100:+0;-0;0} cm";
            message.text=campaign?CampaignInterfaceStyle.WrapLines(notice,CinematicHome?48:65):notice;
        }
        static void MenuHaptic(XRNode node){var d=InputDevices.GetDeviceAtXRNode(node);if(EuphoriaQuestPlayer.HapticsOn&&d.isValid&&d.TryGetHapticCapabilities(out var caps)&&caps.supportsImpulse)d.SendHapticImpulse(0,.18f,.035f);}
        MenuButton Pointer(Transform controller,Transform beam,bool tracked){
            if(!beam||!controller||!tracked){if(beam)beam.gameObject.SetActive(false);return null;}
            Vector3 origin=panel.transform.InverseTransformPoint(controller.position), direction=panel.transform.InverseTransformVector(controller.forward);
            float distance=direction.z>.001f?-origin.z/direction.z:-1;
            bool validRay=distance>0&&distance<4;beam.gameObject.SetActive(validRay);
            if(!validRay)return null;
            beam.position=controller.position+controller.forward*distance*.5f;beam.rotation=Quaternion.FromToRotation(Vector3.up,controller.forward);beam.localScale=new Vector3(.004f,distance*.5f,.004f)/Mathf.Max(.01f,panel.transform.localScale.x);
            return PointAt(controller);
        }
        Transform MakeRay(string name){var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);go.name=name;go.transform.SetParent(panel.transform,false);var col=go.GetComponent<Collider>();if(col)col.enabled=false;var rend=go.GetComponent<Renderer>();if(rend&&backgroundMaterial){rend.sharedMaterial=backgroundMaterial;var b=new MaterialPropertyBlock();b.SetColor("_Color",campaign?GoldInk:new Color(.30f,1f,.82f));rend.SetPropertyBlock(b);}go.SetActive(false);return go.transform;}
        MenuButton PointAt(Transform controller) {
            Vector3 origin=panel.transform.InverseTransformPoint(controller.position);
            Vector3 direction=panel.transform.InverseTransformVector(controller.forward);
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
            panel.transform.SetPositionAndRotation(headset.position+f*(CinematicHome?1.90f:campaign&&sandbox?1.65f:1.35f)-Vector3.up*.06f,Quaternion.LookRotation(f,Vector3.up));
            panel.SetActive(true); placed=true;panelOpened=Time.unscaledTime;
        }
        TextMesh Text(string name,string value,float x,float y,float size,Color color) {
            var go=new GameObject(name);go.transform.SetParent(panel.transform,false);go.transform.localPosition=new Vector3(x+contentX,y,-.021f);
            var tm=go.AddComponent<TextMesh>();var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if(font){tm.font=font;menuFont=font;if(campaign&&!inkMaterial){var shader=Resources.Load<Shader>("CampaignMenuInk");if(shader&&shader.isSupported){inkMaterial=new Material(shader){renderQueue=3125};inkMaterial.mainTexture=font.material.mainTexture;}}go.GetComponent<MeshRenderer>().sharedMaterial=inkMaterial?inkMaterial:font.material;}
            tm.text=value;tm.anchor=TextAnchor.MiddleCenter;tm.alignment=TextAlignment.Center;tm.fontSize=64;
            // TextMesh uses fontSize * characterSize, not characterSize as an actual text height.
            tm.characterSize=size/6.4f;tm.lineSpacing=1.05f;tm.color=color;if(campaign){if(name=="Title"||name=="Chapter subtitle"||name=="Masthead")tm.fontStyle=FontStyle.Bold;if(CinematicHome&&name=="Title"){var logoBlock=new MaterialPropertyBlock();logoBlock.SetFloat("_LogoInk",1);go.GetComponent<MeshRenderer>().SetPropertyBlock(logoBlock);}reveals.Add((tm,color,Mathf.Min(.17f,reveals.Count*.012f)));}return tm;
        }
        Renderer Tile(string name,float x,float y,float w,float h,Color color){
            var go=GameObject.CreatePrimitive(PrimitiveType.Quad);go.name=name;go.transform.SetParent(panel.transform,false);
            go.transform.localPosition=new Vector3(x+contentX,y,-.010f);go.transform.localScale=new Vector3(w,h,1);
            var collider=go.GetComponent<Collider>();if(collider)collider.enabled=false;
            var renderer=go.GetComponent<Renderer>();if(renderer&&backgroundMaterial){renderer.sharedMaterial=backgroundMaterial;var block=new MaterialPropertyBlock();block.SetColor("_Color",color);block.SetColor("_BaseColor",color);renderer.SetPropertyBlock(block);}return renderer;
        }
        void AddButton(string label,float x,float y,float w,System.Action action) {
            var tile=Tile("Button "+label,x,y,w,.086f,campaign?new Color(.085f,.075f,.065f):new Color(.16f,.25f,.33f));
            var b=new MenuButton{rect=new Rect(x+contentX-w/2,y-.048f,w,.096f),text=Text(label,label,x,y,campaign&&label.Length>18?.025f:.030f,campaign?PaperInk:Color.white),action=action,tile=tile,delay=Mathf.Min(.18f,buttons.Count*.023f)};b.restingLabel=b.text.transform.localPosition;
            if(campaign){b.marker=Tile("Brass selection diamond",x-w*.5f+.028f,y,.012f,.012f,GoldInk);b.marker.transform.localRotation=Quaternion.Euler(0,0,45);b.marker.transform.localPosition-=Vector3.forward*.005f;b.underline=Tile("Animated selection rule",x,y-.039f,w*.92f,.003f,GoldInk);b.underline.transform.localPosition-=Vector3.forward*.005f;}buttons.Add(b);
        }
        TextMesh LeftText(string name,string value,float x,float y,float size,Color color){
            var t=Text(name,value,x,y,size,color);t.anchor=TextAnchor.MiddleLeft;t.alignment=TextAlignment.Left;return t;
        }
        Renderer ArtTile(string name,float x,float y,float w,float h,Color color,float mode){
            var r=Tile(name,x,y,w,h,color);if(r){var block=new MaterialPropertyBlock();block.SetColor("_Color",color);block.SetFloat("_Style",mode);r.SetPropertyBlock(block);}return r;
        }
        void WesternRow(string label,float x,float y,float w,System.Action action,bool primary=false){
            AddButton(label,x,y,w,action);var b=buttons[buttons.Count-1];b.editorial=true;b.primary=primary;
            b.text.anchor=TextAnchor.MiddleLeft;b.text.alignment=TextAlignment.Left;b.text.fontStyle=FontStyle.Bold;
            b.text.transform.localPosition=new Vector3(x+contentX-w*.5f+.063f,y,-.021f);b.restingLabel=b.text.transform.localPosition;
            if(b.marker)b.marker.transform.localRotation=Quaternion.identity;
        }
        void Seal(float x,float y){
            ArtTile("Wax seal engraving",x,y,.135f,.135f,RedWax,5);
            Text("Seal monogram","E",x,y,.044f,PaperInk).fontStyle=FontStyle.Bold;
        }
        void Rule(float x,float y,float w){ArtTile("Letterpress divider",x,y,w,.004f,GoldInk,2);}
        void SwitchPage(){physicsPage=false;handAngles=false;options=false;campaignPage=0;sandbox=!sandbox;Rebuild();}
        void OpenOptions(){physicsPage=false;handAngles=false;options=true;campaignPage=1;Rebuild();}
        void OpenHandAngles(){physicsPage=false;handAngles=true;options=false;Rebuild();}
        void AdjustAngle(int axis,float delta){player.AdjustHandAngle(editLeft,axis,delta);notice="Adjust until the hand feels natural.";}
        void OpenPhysics(){physicsPage=true;handAngles=false;options=false;Rebuild();}
        void BackToSandbox(){physicsPage=false;handAngles=false;options=false;campaignPage=0;sandbox=true;Rebuild();}
        void OpenHelp(int returnPage){helpReturn=returnPage;Page(10);}
        void OpenInterface(int returnPage){interfaceReturn=returnPage;Page(13);}
        void Page(int p){if(p==3)p=1;campaignPage=p;options=p>=1&&p<=6;handAngles=false;sandbox=true;Rebuild();}
        void Rebuild(){bool anchored=panel&&placed;Vector3 p=anchored?panel.transform.position:Vector3.zero;Quaternion q=anchored?panel.transform.rotation:Quaternion.identity;if(panel){panel.SetActive(false);Destroy(panel);}if(backgroundMaterial)Destroy(backgroundMaterial);if(plateMaterial)Destroy(plateMaterial);plateMaterial=null;if(inkMaterial)Destroy(inkMaterial);inkMaterial=null;reveals.Clear();backgroundMaterial=null;lastHover=null;prevLeftTrigger=prevRightTrigger=true;notice=campaign&&sandbox?"":sandbox?"Changes apply immediately.":"Adjust your eye level.";placed=false;try{BuildPanel();if(trackingReady){if(anchored){// Keep the menu world anchor stable across page changes.
                        panel.transform.SetPositionAndRotation(p,q);panel.SetActive(true);placed=true;panelOpened=Time.unscaledTime;}else PlacePanel();}}catch(System.Exception e){Debug.LogException(e,this);Close();}}
        void ChangeVolume(float amount){AudioListener.volume=Mathf.Clamp01(AudioListener.volume+amount);PlayerPrefs.SetFloat("Euphoria.MasterVolume",AudioListener.volume);PlayerPrefs.Save();}
        string CampaignTitle(){
            switch(campaignPage){case 1:return "SETTINGS";case 2:return "THE RACE JOURNAL";case 4:return "CONTROLS";case 5:return "AUDIO";case 6:return "VR COMFORT";case 7:return "CREDITS";case 8:return "LEAVE THE RACE?";case 9:return "START A NEW JOURNEY?";case 10:return "FIELD GUIDE";case 11:return "RESTART CHECKPOINT?";case 12:return "RETURN TO TITLE?";case 13:return "INTERFACE";default:return campaign.IsMenu?"EUPHORIA VR":"CHAPTER PAUSED";}
        }
        string CampaignStatus(){
            switch(campaignPage){
                case 1:return "Make the journey yours.";
                case 2:return campaign.RegistrationRecorded?"ENTRY RECORDED  /  1 OF 1 AVAILABLE MILESTONE":"THE ENTRY  /  0 OF 1 AVAILABLE MILESTONE";
                case 4:return $"TURN {(player.SmoothTurning?"SMOOTH":"SNAP")}  |  MOVE {player.MoveSpeed:F1} m/s";
                case 5:return $"MASTER {AudioListener.volume*100:0}%   |   MUSIC {campaign.MusicVolume*100:0}%\nVOICE {campaign.VoiceVolume*100:0}%";
                case 6:return $"HAPTICS {(player.HapticsEnabled?"ON":"OFF")}  |  STRIKE FOCUS {CampaignStrikeFocus.Label}";
                case 7:return "An independent fan-made VR prototype.";
                case 8:return "Your last checkpoint is saved.";
                case 9:return "Restart Chapter I from San Diego.";
                case 10:return "TOUCH CONTROLLERS  /  FIELD REFERENCE";
                case 11:return "Unsaved progress since the checkpoint will be lost.";
                case 12:return "Resume from your last saved checkpoint.";
                case 13:return CampaignInterfaceStyle.Label;
                default:return campaign.IsMenu?"THE AMERICAN WEST   /   1890":campaign.Objective;
            }
        }
        void BuildCampaignPage(){
            stats.characterSize=.022f/6.4f;stats.color=MutedInk;
            switch(campaignPage){
                case 0:
                    if(campaign.IsMenu){
                        LeftText("Chapter subtitle","A BORROWED FUTURE",-.51f,.222f,.025f,GoldInk);
                        WesternRow(campaign.HasContinue?"CONTINUE":"BEGIN THE JOURNEY",0,.137f,1.04f,campaign.HasContinue?(System.Action)campaign.ContinueChapter:campaign.BeginChapter,true);
                        WesternRow("NEW GAME",0,.032f,1.04f,()=>Page(9));
                        WesternRow("CHAPTER SELECT",0,-.073f,1.04f,()=>Page(2));
                        WesternRow("SETTINGS",0,-.178f,1.04f,OpenOptions);
                        WesternRow("CREDITS",-.28f,-.283f,.48f,()=>Page(7));
                        WesternRow("QUIT",.28f,-.283f,.48f,()=>Page(8));
                        Rule(0,-.353f,1.02f);
                        LeftText("Footer",campaign.HasContinue?"CHECKPOINT  /  ENTRY OFFICE":"SAN DIEGO  /  NEW YORK",-.50f,-.390f,.018f,MutedInk);
                        LeftText("Input legend","POINT + TRIGGER TO SELECT",-.50f,-.432f,.015f,MutedInk);
                        LeftText("Build label","BUILD "+Application.version,-.50f,-.472f,.014f,MutedInk);
                    }else{
                        WesternRow("RESUME",-.27f,.165f,.65f,Close,true);
                        WesternRow("RESTART CHECKPOINT",-.27f,.055f,.65f,()=>Page(11));
                        WesternRow("SETTINGS",-.27f,-.055f,.65f,OpenOptions);
                        WesternRow("TITLE SCREEN",-.27f,-.165f,.65f,()=>Page(12));
                        WesternRow("FIELD GUIDE",-.27f,-.275f,.65f,()=>OpenHelp(0));
                        ArtTile("Pause journal insert",.365f,-.055f,.43f,.53f,OldPaper,4);
                        Text("Pause journal folio","CHAPTER I",.365f,.135f,.021f,DarkInk);
                        Text("Pause journal title","THE\nENTRY",.365f,.035f,.043f,DarkInk).fontStyle=FontStyle.Bold;
                        Text("Pause journal date","SAN DIEGO\n1890",.365f,-.085f,.019f,DarkInk);
                        Seal(.365f,-.208f);
                    }break;
                case 1:
                    LeftText("Settings section index","01  /  PERSONAL PREFERENCES",-.56f,.225f,.017f,GoldInk);
                    WesternRow("CONTROLS",0,.133f,1.10f,()=>Page(4),true);
                    WesternRow("AUDIO",0,.028f,1.10f,()=>Page(5));
                    WesternRow("VR COMFORT",0,-.077f,1.10f,()=>Page(6));
                    WesternRow("INTERFACE",-.28f,-.182f,.52f,()=>OpenInterface(1));
                    WesternRow("FIELD GUIDE",.28f,-.182f,.52f,()=>OpenHelp(1));
                    AddButton("BACK",0,-.415f,1.08f,BackToSandbox);break;
                case 2:
                    ArtTile("Railroad entry ticket",0,.03f,1.12f,.39f,OldPaper,4);
                    LeftText("Journal route","01    /    SAN DIEGO",-.50f,.175f,.020f,DarkInk);
                    LeftText("Journal chapter","A BORROWED\nFUTURE",-.50f,.065f,.041f,DarkInk).fontStyle=FontStyle.Bold;
                    LeftText("Save record",campaign.HasContinue?campaign.CheckpointStamp:"NO CHECKPOINT SAVED",-.50f,-.100f,.018f,DarkInk);
                    ArtTile("Ticket perforation",.27f,.03f,.005f,.33f,DarkInk,2);
                    Text("Ticket serial","B-637",.41f,.12f,.026f,DarkInk).fontStyle=FontStyle.Bold;
                    Seal(.41f,.002f);
                    Text("Ticket year","1890",.41f,-.103f,.018f,DarkInk);
                    WesternRow(campaign.HasContinue?"RESUME ENTRY CHECKPOINT":"PLAY CHAPTER I",0,-.225f,1.10f,campaign.HasContinue?(System.Action)campaign.ContinueChapter:()=>Page(9),true);
                    Text("Story continuation","THE ENTRY  /  CHAPTER I",0,-.31f,.018f,MutedInk);
                    AddButton("BACK",0,-.415f,1.08f,BackToSandbox);break;
                case 4:
                    AddButton("TURN MODE",-.29f,.13f,.53f,player.ToggleTurnMode);AddButton("TURN ANGLE",.29f,.13f,.53f,player.CycleTurn);
                    AddButton("MOVE SPEED",-.29f,.02f,.53f,player.CycleMove);AddButton("SLOW SPEED",.29f,.02f,.53f,player.CycleSlow);
                    AddButton("HAND CALIBRATION",0,-.09f,1.08f,OpenHandAngles);AddButton("FIELD GUIDE",0,-.20f,1.08f,()=>OpenHelp(4));AddButton("BACK",0,-.415f,1.08f,()=>Page(1));break;
                case 5:
                    LeftText("Audio mixer label","MASTER VOLUME",-.53f,.19f,.019f,GoldInk);
                    AddButton("−",-.40f,.105f,.23f,()=>ChangeVolume(-.1f));AddButton("+",.40f,.105f,.23f,()=>ChangeVolume(.1f));
                    ArtTile("Mixer face",0,.105f,.49f,.078f,OldPaper,4);
                    Text("Mixer scale","SOUND LEVEL",0,.105f,.020f,DarkInk);
                    WesternRow("SOUNDTRACK",0,-.04f,1.05f,campaign.CycleMusic,true);
                    WesternRow("VOICE VOLUME",0,-.15f,1.05f,campaign.CycleVoiceVolume);
                    AddButton("BACK",0,-.415f,1.08f,()=>Page(1));break;
                case 6:
                    AddButton("HAPTICS",0,.13f,1.08f,player.ToggleHaptics);
                    AddButton("HEIGHT CALIBRATION",0,.02f,1.08f,SwitchPage);AddButton("STRIKE FOCUS",0,-.09f,1.08f,CampaignStrikeFocus.Cycle);AddButton("INTERFACE OPTIONS",0,-.20f,1.08f,()=>OpenInterface(6));AddButton("BACK",0,-.415f,1.08f,()=>Page(1));break;
                case 7:
                    Text("Credits detail","Inspired by the manga by Hirohiko Araki\nOriginal procedural environment, physics and audio\nNot affiliated with the official production",0,.03f,.022f,PaperInk);
                    AddButton("BACK",0,-.415f,1.08f,BackToSandbox);break;
                case 8:
                    AddButton("QUIT GAME",0,.03f,1.08f,()=>Application.Quit());AddButton("BACK",0,-.19f,1.08f,BackToSandbox);break;
                case 9:
                    AddButton("START CHAPTER I",0,.03f,1.08f,campaign.BeginChapter);AddButton("CANCEL",0,-.19f,1.08f,BackToSandbox);break;
                case 10:
                    Text("Movement guide","LEFT STICK  /  MOVE     PRESS  /  SPRINT\nRIGHT STICK  /  TURN     GRIP  /  HOLD OBJECT\nA  /  SLOW MOTION     B or Y  /  MENU",0,.10f,.022f,PaperInk);
                    Text("Conversation guide","MENU: POINT AND PRESS TRIGGER\nDIALOGUE IS VOICE ONLY",0,-.06f,.021f,GoldInk);
                    Text("Recovery guide","HOLD X  /  RECENTER AT CURRENT LOCATION\nHOLD BOTH STICK CLICKS  /  RESTART CHECKPOINT\nPURSE: RELEASE INTO LEFT HIP SATCHEL",0,-.23f,.020f,MutedInk);
                    AddButton("BACK",0,-.415f,1.08f,()=>Page(helpReturn));break;
                case 11:
                    AddButton("RESTART",0,.03f,1.08f,campaign.RestartCheckpoint);AddButton("CANCEL",0,-.19f,1.08f,BackToSandbox);break;
                case 12:
                    AddButton("RETURN TO TITLE",0,.03f,1.08f,campaign.ReturnToMenu);AddButton("CANCEL",0,-.19f,1.08f,BackToSandbox);break;
                case 13:
                    AddButton("TEXT SIZE",-.29f,.13f,.53f,CampaignInterfaceStyle.CycleText);AddButton("REDUCE UI MOTION",.29f,.13f,.53f,CampaignInterfaceStyle.ToggleMotion);
                    Text("Interface help","Text size and reduced motion apply to the menu.",0,-.16f,.021f,MutedInk);
                    AddButton("BACK",0,-.415f,1.08f,()=>Page(interfaceReturn));break;
            }
            message=Text("Status",notice,0,-.485f,.019f,GoldInk);
        }
        void BuildPanel() {
            buttons.Clear();reveals.Clear();contentX=0; panel=new GameObject("EUPHORIA | Frontier interface");
            var quad=GameObject.CreatePrimitive(PrimitiveType.Quad); quad.name="Backdrop";
            quad.transform.SetParent(panel.transform,false); quad.transform.localPosition=new Vector3(0,0,.006f);
            quad.transform.localScale=new Vector3(CinematicHome?1.22f:1.30f,1.10f,1);if(CinematicHome)quad.transform.localPosition=new Vector3(-.45f,0,.006f); var backdropCollider=quad.GetComponent<Collider>();if(backdropCollider)backdropCollider.enabled=false;
            Shader shader=campaign?Resources.Load<Shader>("CampaignMenu"):Resources.Load<Shader>("EuphoriaSurface");
            if(!shader) shader=Shader.Find("Unlit/Color");
            if(!shader) shader=Shader.Find("Sprites/Default");
            if(shader){ backgroundMaterial=new Material(shader); var dark=campaign?(CinematicHome?new Color(.17f,.022f,.016f,.97f):new Color(.075f,.033f,.025f,.97f)):new Color(.055f,.075f,.095f,1);
                if(backgroundMaterial.HasProperty("_BaseColor")) backgroundMaterial.SetColor("_BaseColor",dark);
                if(backgroundMaterial.HasProperty("_Color")) backgroundMaterial.SetColor("_Color",dark);
                if(campaign){plateMaterial=new Material(backgroundMaterial){renderQueue=3005};backgroundMaterial.renderQueue=3020;}quad.GetComponent<MeshRenderer>().sharedMaterial=plateMaterial?plateMaterial:backgroundMaterial;
            } else quad.SetActive(false);
            if(campaign){
                float width=CinematicHome?1.14f:1.20f;
                if(CinematicHome)contentX=-.45f;
                Rule(0,.525f,width);Rule(0,-.525f,width);
                ArtTile("Red letterpress margin",-width*.5f+.015f,0,.012f,1.01f,RedWax,2);
                foreach(int side in new[]{-1,1}){ArtTile("Printer corner",side*(width*.5f-.04f),.485f,.032f,.032f,GoldInk,5);ArtTile("Printer corner",side*(width*.5f-.04f),-.485f,.032f,.032f,GoldInk,5);}
                // Open right-hand sightline is the real live 3D street. Small caption card never covers the entire vista.
                if(CinematicHome){
                    contentX=0;var vista=Tile("Live scene caption",.51f,-.406f,.64f,.18f,new Color(.055f,.045f,.034f,.90f));vista.transform.localPosition+=Vector3.forward*.005f;
                    Text("Panorama label","THE FRONTIER",.51f,-.375f,.026f,PaperInk);
                    Text("Panorama date","SAN DIEGO  /  1890",.51f,-.430f,.017f,GoldInk);
                    contentX=-.45f;
                }
                Text("Masthead",CinematicHome?"EUPHORIA  /  AN ORIGINAL VR PROJECT":"EUPHORIA  /  FIELD JOURNAL",0,.502f,.014f,MutedInk);
            }
            leftRay=MakeRay("Left menu ray");rightRay=MakeRay("Right menu ray");
            Text("Title",campaign&&sandbox&&!handAngles?CampaignTitle():physicsPage?"NPC PHYSICS":handAngles?"HAND CALIBRATION":options?"COMFORT / EFFECTS":sandbox?"SANDBOX":"HEIGHT CALIBRATION",0,.435f,CinematicHome?.075f:.048f,campaign?PaperInk:new Color(.37f,1f,.85f));
            stats=Text("Height readout","",0,.315f,.030f,campaign?PaperInk:Color.white);
            if(campaign&&sandbox&&!handAngles&&player){BuildCampaignPage();}else if(physicsPage&&sandboxLab&&player){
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
