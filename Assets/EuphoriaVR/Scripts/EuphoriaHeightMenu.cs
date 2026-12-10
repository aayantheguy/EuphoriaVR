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
        readonly List<(Renderer r,Vector3 at,float delay,float style,Color color)> raceArt=new();
        readonly List<Mesh> raceMeshes=new();
        Material raceBack,raceMiddle,raceFront;
        Font displayFace,readingFace;
        readonly Dictionary<Font,Material> fontInks=new();
        readonly List<(TextMesh label,Vector3 rest)> typeMotion=new();
        readonly List<(Renderer renderer,Vector3 scale,Quaternion rotation)> artMotion=new();
        TextMesh audioNeedleLabel;Renderer audioNeedle;
        static readonly Color RaceBlue=new Color(.105f,.23f,.32f),RaceGreen=new Color(.27f,.46f,.29f),RaceCream=new Color(.96f,.84f,.57f);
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
        Material backgroundMaterial,plateMaterial;
        readonly List<(TextMesh label,Color color,float delay)> reveals=new();
        sealed class MenuButton {
            public Rect rect;
            public TextMesh text;public Renderer tile,marker,underline;public bool editorial,primary,plain;public float highlight,delay;public Vector3 restingLabel;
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
            if(backgroundMaterial) Destroy(backgroundMaterial);if(plateMaterial)Destroy(plateMaterial);plateMaterial=null;ClearFontInks();reveals.Clear();ClearRaceArt();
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
            foreach(var pair in fontInks)if(pair.Key&&pair.Value&&pair.Value.mainTexture!=pair.Key.material.mainTexture)pair.Value.mainTexture=pair.Key.material.mainTexture;
            if(campaign){
                float age=Time.unscaledTime-panelOpened;bool reduced=CampaignInterfaceStyle.ReducedMotion;
                for(int i=0;i<raceArt.Count;i++){var art=raceArt[i];if(!art.r||i>=artMotion.Count)continue;
                    float u=reduced?1:Mathf.Clamp01((age-art.delay)/.40f);
                    float ease=1-Mathf.Pow(1-u,3);var motion=artMotion[i];
                    Vector3 travel=campaignPage==2?new Vector3(.11f,-.035f,0):campaignPage==1?new Vector3(0,-.045f,0):new Vector3(-.075f,.022f,0);
                    art.r.transform.localPosition=art.at+travel*(1-ease);
                    art.r.transform.localScale=motion.scale*Mathf.Lerp(art.style==7||art.style==12?.90f:.97f,1,ease);
                    art.r.transform.localRotation=motion.rotation*Quaternion.Euler(0,0,(art.style==9?-4f:art.style==7?4f:0)*(1-ease));
                    hoverBlock.Clear();var c=art.color;c.a*=Mathf.SmoothStep(0,1,u);hoverBlock.SetColor("_Color",c);hoverBlock.SetFloat("_Style",art.style);hoverBlock.SetFloat("_Still",reduced?1:0);hoverBlock.SetFloat("_Reveal",ease);art.r.SetPropertyBlock(hoverBlock);
                }
                if(audioNeedle){float x=Mathf.Lerp(-.265f,.265f,AudioListener.volume);var p=audioNeedle.transform.localPosition;p.x=contentX+x;audioNeedle.transform.localPosition=p;}
                if(audioNeedleLabel){string value=Mathf.RoundToInt(AudioListener.volume*100)+"%";if(audioNeedleLabel.text!=value)audioNeedleLabel.text=value;}
            }
            if(campaign){
                for(int i=0;i<reveals.Count;i++){var item=reveals[i];if(!item.label)continue;float alpha=CampaignInterfaceStyle.ReducedMotion?1:Mathf.SmoothStep(0,1,Mathf.Clamp01((Time.unscaledTime-panelOpened-item.delay)/.28f));Color color=item.color;color.a*=alpha;item.label.color=color;
                    // Only fixed text elements travel; button label positions are managed by their hit regions.
                    if(i<typeMotion.Count&&typeMotion[i].label==item.label&&item.label!=stats&&item.label!=message){var t=typeMotion[i];t.label.transform.localPosition=t.rest+Vector3.up*((1-alpha)*.012f);}
                }
            }
            if(campaign&&!l&&!r&&opening>=1&&Time.unscaledTime-panelOpened>1.1f){Vector3 delta=panel.transform.position-headset.position;Vector3 look=Vector3.ProjectOnPlane(headset.forward,Vector3.up);Vector3 toward=Vector3.ProjectOnPlane(delta,Vector3.up);if(delta.magnitude>2.8f||delta.magnitude<.65f||(look.sqrMagnitude>.01f&&toward.sqrMagnitude>.01f&&Vector3.Angle(look,toward)>80)){PlacePanel();prevLeftTrigger=prevRightTrigger=true;return;}}
            bool lt=Tracked(XRNode.LeftHand),rt=Tracked(XRNode.RightHand);if(!leftWasTracked)prevLeftTrigger=l;if(!rightWasTracked)prevRightTrigger=r;leftWasTracked=lt;rightWasTracked=rt;
            var left=Pointer(leftController,leftRay,lt);
            var right=Pointer(rightController,rightRay,rt);
            foreach(var b in buttons){bool hover=b==left||b==right;float dt=Time.unscaledDeltaTime;b.highlight=Mathf.Lerp(b.highlight,hover?1:0,1-Mathf.Exp(-dt*16));float reveal=campaign&&!CampaignInterfaceStyle.ReducedMotion?Mathf.SmoothStep(0,1,Mathf.Clamp01((Time.unscaledTime-panelOpened-b.delay)/.20f)):1;
                Color ink=campaign?Color.Lerp(PaperInk,b.editorial?Color.white:GoldInk,b.highlight):(hover?new Color(.63f,1f,.91f):Color.white);ink.a=reveal;b.text.color=ink;
                b.text.transform.localPosition=b.restingLabel+(campaign&&!CampaignInterfaceStyle.ReducedMotion?new Vector3(b.highlight*.012f-(1-reveal)*.018f,0,0):Vector3.zero);
                if(b.tile){hoverBlock.Clear();Color tint=campaign?(b.editorial?Color.Lerp(b.primary?Oxblood:new Color(.075f,.043f,.035f,.82f),RedWax,b.highlight):Color.Lerp(CampaignInterfaceStyle.Tile,Oxblood,b.highlight)):(hover?new Color(.17f,.48f,.44f):new Color(.16f,.25f,.33f));tint.a=reveal*(b.plain?Mathf.Lerp(.03f,1,b.highlight):1);hoverBlock.SetColor("_Color",tint);hoverBlock.SetColor("_BaseColor",tint);hoverBlock.SetFloat("_Style",b.editorial?3:1);hoverBlock.SetFloat("_Highlight",b.highlight);hoverBlock.SetFloat("_Still",CampaignInterfaceStyle.ReducedMotion?1:0);hoverBlock.SetFloat("_Reveal",reveal);b.tile.SetPropertyBlock(hoverBlock);}
                if(b.marker){b.marker.transform.localScale=new Vector3(.012f,.012f,1)*Mathf.Lerp(1,1.35f,b.highlight);hoverBlock.Clear();Color tint=GoldInk;tint.a=reveal*Mathf.Lerp(.24f,1,b.highlight);hoverBlock.SetColor("_Color",tint);hoverBlock.SetFloat("_Style",2);b.marker.SetPropertyBlock(hoverBlock);}
                if(b.underline){b.underline.transform.localScale=new Vector3(Mathf.Max(.002f,b.rect.width*.92f*(CampaignInterfaceStyle.ReducedMotion?1:b.highlight)),.003f,1);hoverBlock.Clear();Color tint=GoldInk;tint.a=reveal*b.highlight;hoverBlock.SetColor("_Color",tint);hoverBlock.SetFloat("_Style",2);b.underline.SetPropertyBlock(hoverBlock);}
            }
            var activeHover=left??right;if(campaign&&activeHover!=null&&activeHover!=lastHover&&Time.unscaledTime>=hoverSoundAt){campaign.MenuSound(false);hoverSoundAt=Time.unscaledTime+.10f;}lastHover=activeHover;
            try{if(opening>=.85f&&lt&&l && !prevLeftTrigger && left!=null){if(campaign){campaign.MenuSound(true);MenuHaptic(XRNode.LeftHand);}left.action();}
            else if(opening>=.85f&&rt&&r && !prevRightTrigger && right!=null){if(campaign){campaign.MenuSound(true);MenuHaptic(XRNode.RightHand);}right.action();}}catch(System.Exception e){Debug.LogException(e,this);notice="Action failed. See player log.";}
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
        void ClearFontInks(){foreach(var m in fontInks.Values)if(m)Destroy(m);fontInks.Clear();typeMotion.Clear();}
        Font SelectMenuFace(string name){
            if(campaign){if(!displayFace)displayFace=Resources.Load<Font>("RaceRye");if(!readingFace)readingFace=Resources.Load<Font>("RaceBreeSerif");
                bool heading=name=="Title"||name.StartsWith("Race display")||name=="Panorama label"||name=="Race number"||name=="Ticket serial";
                if(heading&&displayFace)return displayFace;if(readingFace)return readingFace;}
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
        Material InkFor(Font font){
            if(!campaign)return font.material;
            if(fontInks.TryGetValue(font,out var existing)&&existing)return existing;
            var s=Resources.Load<Shader>("CampaignMenuInk");if(!s||!s.isSupported)return font.material;
            var material=new Material(s){renderQueue=3125};material.mainTexture=font.material.mainTexture;fontInks.Add(font,material);return material;
        }
        // Bound text width using the actual imported typeface's metrics. Keep labels inside the VR hit area.
        void FitMenuText(TextMesh t,float width,float maxHeight){
            if(!t||!t.font||string.IsNullOrEmpty(t.text))return;
            t.font.RequestCharactersInTexture(t.text,t.fontSize,t.fontStyle);
            float line=0,longest=0;int lines=1;
            foreach(char ch in t.text){if(ch=='\n'){longest=Mathf.Max(longest,line);line=0;lines++;continue;}
                if(t.font.GetCharacterInfo(ch,out var glyph,t.fontSize,t.fontStyle))line+=glyph.advance;
            }
            longest=Mathf.Max(longest,line);
            var bounds=t.GetComponent<Renderer>().localBounds.size;
            float scale=1;
            if(bounds.x>.0001f&&bounds.y>.0001f)scale=Mathf.Min(width/bounds.x,maxHeight/bounds.y);
            else if(longest>0)scale=Mathf.Min(width/(longest*t.characterSize*.1f),maxHeight/(t.fontSize*t.characterSize*.1f*lines));
            if(!float.IsNaN(scale)&&!float.IsInfinity(scale)&&scale>0)t.characterSize*=Mathf.Clamp(scale,.35f,2.5f);
        }
        TextMesh Text(string name,string value,float x,float y,float size,Color color) {
            var go=new GameObject(name);go.transform.SetParent(panel.transform,false);go.transform.localPosition=new Vector3(x+contentX,y,-.021f);
            var tm=go.AddComponent<TextMesh>();var font=SelectMenuFace(name);
            if(font){tm.font=font;go.GetComponent<MeshRenderer>().sharedMaterial=InkFor(font);}
            tm.text=value;tm.anchor=TextAnchor.MiddleCenter;tm.alignment=TextAlignment.Center;tm.fontSize=64;
            // TextMesh uses fontSize * characterSize, not characterSize as an actual text height.
            tm.characterSize=size/6.4f;tm.lineSpacing=1.05f;tm.color=color;if(campaign){
                if(font!=displayFace&&(name=="Title"||name=="Chapter subtitle"||name=="Masthead"))tm.fontStyle=FontStyle.Bold;
                if(name=="Title"||name.StartsWith("Race display")){var logoBlock=new MaterialPropertyBlock();logoBlock.SetFloat("_LogoInk",1);go.GetComponent<MeshRenderer>().SetPropertyBlock(logoBlock);}
                reveals.Add((tm,color,Mathf.Min(.20f,reveals.Count*.014f)));typeMotion.Add((tm,go.transform.localPosition));}
            return tm;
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
            if(campaign){FitMenuText(b.text,w-.09f,.042f*CampaignInterfaceStyle.ReadScale);b.marker=Tile("Brass selection diamond",x-w*.5f+.028f,y,.012f,.012f,GoldInk);b.marker.transform.localRotation=Quaternion.Euler(0,0,45);b.marker.transform.localPosition-=Vector3.forward*.005f;b.underline=Tile("Animated selection rule",x,y-.039f,w*.92f,.003f,GoldInk);b.underline.transform.localPosition-=Vector3.forward*.005f;}buttons.Add(b);
        }
        TextMesh LeftText(string name,string value,float x,float y,float size,Color color){
            var t=Text(name,value,x,y,size,color);t.anchor=TextAnchor.MiddleLeft;t.alignment=TextAlignment.Left;return t;
        }
        Renderer ArtTile(string name,float x,float y,float w,float h,Color color,float mode){
            var r=Tile(name,x,y,w,h,color);if(r){var block=new MaterialPropertyBlock();block.SetColor("_Color",color);block.SetFloat("_Style",mode);r.SetPropertyBlock(block);}return r;
        }
        void WesternRow(string label,float x,float y,float w,System.Action action,bool primary=false){
            AddButton(label,x,y,w,action);var b=buttons[buttons.Count-1];b.editorial=true;b.primary=primary;b.plain=!primary;
            b.text.anchor=TextAnchor.MiddleLeft;b.text.alignment=TextAlignment.Left;b.text.fontStyle=FontStyle.Normal;FitMenuText(b.text,w-.115f,.043f*CampaignInterfaceStyle.ReadScale);
            b.text.transform.localPosition=new Vector3(x+contentX-w*.5f+.063f,y,-.021f);b.restingLabel=b.text.transform.localPosition;
            if(b.marker)b.marker.transform.localRotation=Quaternion.identity;
        }
        // Original display lettering: individually designed slab-serif strokes, not a borrowed font or image.
        static readonly Dictionary<char,string> RaceGlyphs=new(){
            {'E',"00 04 34|02 22|00 30"},{'U',"04 01 10 20 31 34"},{'P',"00 04 24 33 32 02"},{'H',"00 04|30 34|02 32"},{'O',"10 01 03 14 24 33 31 20 10"},{'R',"00 04 24 33 32 02|12 30"},{'I',"04 34|14 10|00 30"},{'A',"00 14 24 30|01 31"},{'V',"04 10 20 34"},{'S',"34 14 03 02 22 31 30 00"},{'T',"04 34|14 10"},{'L',"04 00 30"},{'B',"00 04 24 33 32 02|22 31 30 00"},{'N',"00 04 30 34"},{'C',"34 14 03 01 10 30"},{'D',"00 04 24 33 31 20 00"},{'G',"34 14 03 01 10 30 32 22"},{'M',"00 04 12 22 34 30"},{'F',"00 04 34|02 22"},{'W',"04 00 12 22 30 34"},{'Y',"04 12 22 34|12 10"}
        };
        void RaceLogo(string words,float x,float y,float width,float height,Color color){
            if(SelectMenuFace("Race display")&&displayFace){var label=Text("Race display "+words,words,x,y,height,color);label.fontStyle=FontStyle.Normal;FitMenuText(label,width*.96f,height);return;}
            var vertices=new List<Vector3>();var indices=new List<int>();var uv=new List<Vector2>();
            float pitch=width/Mathf.Max(1,words.Length),sx=pitch*.72f/3,sy=height/4;
            void Quad(Vector2 a,Vector2 b,float thickness){
                Vector2 d=b-a;if(d.sqrMagnitude<1e-8f)return;Vector2 n=new Vector2(-d.y,d.x).normalized*thickness;int k=vertices.Count;
                foreach(var p in new[]{a+n,a-n,b-n,b+n}){vertices.Add(new Vector3(p.x,p.y,0));uv.Add(new Vector2(p.x/width+.5f,p.y/height+.5f));}
                indices.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
            }
            for(int j=0;j<words.Length;j++){if(!RaceGlyphs.TryGetValue(words[j],out var shape))continue;float start=-width*.5f+pitch*(j+.13f);
                Vector2 Pt(string token)=>new Vector2(start+(token[0]-'0')*sx,((token[1]-'0')-2)*sy);
                foreach(var stroke in shape.Split('|')){var pts=stroke.Split(' ');for(int i=1;i<pts.Length;i++){Vector2 a=Pt(pts[i-1]),b=Pt(pts[i]);Quad(a,b,pitch*.075f);
                    if(i==1||i==pts.Length-1){Vector2 end=i==1?a:b;Quad(end-Vector2.right*pitch*.13f,end+Vector2.right*pitch*.13f,pitch*.037f);}}}
            }
            if(vertices.Count==0)return;var mesh=new Mesh{name="Original race slab lettering"};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateBounds();raceMeshes.Add(mesh);
            var g=new GameObject("Original SBR-inspired display lettering");g.transform.SetParent(panel.transform,false);g.transform.localPosition=new Vector3(x+contentX,y,-.023f);g.AddComponent<MeshFilter>().sharedMesh=mesh;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=RaceLayer(2);r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
            var block=new MaterialPropertyBlock();block.SetColor("_Color",color);block.SetFloat("_Style",2);r.SetPropertyBlock(block);raceArt.Add((r,g.transform.localPosition,.035f,2,color));artMotion.Add((r,g.transform.localScale,g.transform.localRotation));
        }
        Material RaceLayer(int layer){
            if(layer==0){if(!raceBack)raceBack=new Material(backgroundMaterial){renderQueue=3008};return raceBack;}
            if(layer==1){if(!raceMiddle)raceMiddle=new Material(backgroundMaterial){renderQueue=3012};return raceMiddle;}
            if(!raceFront)raceFront=new Material(backgroundMaterial){renderQueue=3030};return raceFront;
        }
        Renderer RaceArt(string name,float x,float y,float w,float h,Color color,float mode,float delay=.06f){
            var r=ArtTile(name,x,y,w,h,color,mode);if(r){r.sharedMaterial=RaceLayer(mode==4||mode==6||mode==9?0:1);raceArt.Add((r,r.transform.localPosition,delay,mode,color));artMotion.Add((r,r.transform.localScale,r.transform.localRotation));}return r;
        }
        void ClearRaceArt(){raceArt.Clear();artMotion.Clear();audioNeedle=null;audioNeedleLabel=null;foreach(var mesh in raceMeshes)if(mesh)Destroy(mesh);raceMeshes.Clear();if(raceBack)Destroy(raceBack);if(raceMiddle)Destroy(raceMiddle);if(raceFront)Destroy(raceFront);raceBack=raceMiddle=raceFront=null;}
        void RaceRoute(float x,float y,float w,float h){
            RaceArt("Engraved transcontinental route",x,y,w,h,RaceCream,8);
            Text("Route west","SAN DIEGO",x-w*.32f,y-h*.31f,.014f,DarkInk);
            Text("Route east","NEW YORK",x+w*.32f,y+h*.30f,.014f,DarkInk);
            RaceArt("Route compass engraving",x-w*.35f,y+h*.25f,h*.29f,h*.29f,DarkInk,13,.20f);
        }
        void Seal(float x,float y){
            RaceArt("Wax seal engraving",x,y,.135f,.135f,RaceGreen,7);
            Text("Seal monogram","B",x,y,.031f,PaperInk).fontStyle=FontStyle.Bold;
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
        void Rebuild(){bool anchored=panel&&placed;Vector3 p=anchored?panel.transform.position:Vector3.zero;Quaternion q=anchored?panel.transform.rotation:Quaternion.identity;if(panel){panel.SetActive(false);Destroy(panel);}if(backgroundMaterial)Destroy(backgroundMaterial);if(plateMaterial)Destroy(plateMaterial);plateMaterial=null;ClearFontInks();reveals.Clear();ClearRaceArt();backgroundMaterial=null;lastHover=null;prevLeftTrigger=prevRightTrigger=true;notice=campaign&&sandbox?"":sandbox?"Changes apply immediately.":"Adjust your eye level.";placed=false;try{BuildPanel();if(trackingReady){if(anchored){// Keep the menu world anchor stable across page changes.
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
                default:return campaign.IsMenu?"":"RIDER PAUSED";
            }
        }
        void BuildCampaignPage(){
            stats.characterSize=.022f/6.4f;stats.color=MutedInk;
            switch(campaignPage){
                case 0:
                    if(campaign.IsMenu){
                        // Two separate diegetic pieces: torn race broadside left, live 3D vista right.
                        RaceArt("Diagonal race broadside",0,.17f,1.12f,.48f,Oxblood,6);
                        RaceLogo("EUPHORIA",0,.395f,1.02f,.14f,RaceCream);
                        RaceLogo("VR",.39f,.286f,.22f,.055f,PaperInk);
                        LeftText("Chapter subtitle","STEEL BALL RUN  /  THE ENTRY",-.49f,.245f,.018f,RaceCream);
                        RaceArt("Steel ball engraved crest",-.34f,.025f,.31f,.31f,RaceGreen,7,.10f);
                        RaceArt("Entry compass mark",-.34f,-.235f,.085f,.085f,GoldInk,13,.19f);
                        Text("Race number","369",-.34f,-.156f,.030f,GoldInk).fontStyle=FontStyle.Bold;
                        WesternRow(campaign.HasContinue?"CONTINUE":"BEGIN JOURNEY",.15f,.12f,.74f,campaign.HasContinue?(System.Action)campaign.ContinueChapter:campaign.BeginChapter,true);
                        WesternRow("NEW GAME",.15f,.015f,.74f,()=>Page(9));
                        WesternRow("CHAPTER SELECT",.15f,-.09f,.74f,()=>Page(2));
                        WesternRow("SETTINGS",.15f,-.195f,.74f,OpenOptions);
                        WesternRow("CREDITS",-.28f,-.315f,.47f,()=>Page(7));
                        WesternRow("QUIT",.28f,-.315f,.47f,()=>Page(8));
                        Rule(0,-.385f,1.02f);
                        LeftText("Footer","23 SEPTEMBER 1890   /   THE STARTING LINE",-.50f,-.425f,.015f,MutedInk);
                    }else{
                        RaceArt("Pause journal insert",-.31f,-.025f,.56f,.57f,RaceCream,4);
                        Text("Pause journal folio","RIDER'S JOURNAL  /  I",-.31f,.215f,.017f,DarkInk);
                        RaceRoute(-.31f,.015f,.48f,.28f);
                        Text("Pause journal date","THE ENTRY  /  SAN DIEGO",-.31f,-.218f,.016f,DarkInk);
                        WesternRow("RESUME",.30f,.175f,.56f,Close,true);
                        WesternRow("RESTART",.30f,.065f,.56f,()=>Page(11));
                        WesternRow("SETTINGS",.30f,-.045f,.56f,OpenOptions);
                        WesternRow("TITLE SCREEN",.30f,-.155f,.56f,()=>Page(12));
                        WesternRow("FIELD GUIDE",.30f,-.265f,.56f,()=>OpenHelp(0));
                    }break;
                case 1:
                    // Personal rider dossier: four category stamps around a large race seal.
                    RaceArt("Rider dossier",0,-.025f,1.12f,.59f,RaceBlue,6);
                    RaceArt("Dossier steel ball",0,-.015f,.30f,.30f,RaceGreen,7,.11f);
                    RaceArt("Dossier compass rose",-.46f,-.015f,.12f,.12f,GoldInk,13,.18f);RaceArt("Dossier compass rose",.46f,-.015f,.12f,.12f,GoldInk,13,.21f);
                    WesternRow("CONTROLS",-.29f,.17f,.53f,()=>Page(4),true);
                    WesternRow("AUDIO",.29f,.17f,.53f,()=>Page(5));
                    WesternRow("VR COMFORT",-.29f,-.18f,.53f,()=>Page(6));
                    WesternRow("INTERFACE",.29f,-.18f,.53f,()=>OpenInterface(1));
                    Text("Dossier caption","RIDER CONFIGURATION",0,-.295f,.018f,RaceCream);
                    WesternRow("FIELD GUIDE",-.27f,-.415f,.52f,()=>OpenHelp(1));
                    WesternRow("BACK",.27f,-.415f,.52f,BackToSandbox);break;
                case 2:
                    RaceArt("Railroad entry ticket",0,.015f,1.15f,.46f,RaceCream,9);
                    RaceRoute(.19f,.055f,.67f,.30f);
                    LeftText("Journal route","STAGE 01",-.52f,.185f,.020f,DarkInk);
                    RaceLogo("THE ENTRY",-.28f,.105f,.43f,.065f,DarkInk);
                    LeftText("Save record",campaign.HasContinue?"ENTRY RECORDED":"NOT REGISTERED",-.52f,-.008f,.017f,DarkInk);
                    Text("Ticket serial","369",-.29f,-.100f,.028f,DarkInk).fontStyle=FontStyle.Bold;
                    Text("Ticket year","1890",-.29f,-.165f,.019f,DarkInk);
                    RaceArt("Ticket registration ink stamp",-.12f,-.155f,.090f,.090f,RedWax,13,.18f);
                    WesternRow(campaign.HasContinue?"RESUME ENTRY CHECKPOINT":"PLAY CHAPTER I",0,-.265f,1.10f,campaign.HasContinue?(System.Action)campaign.ContinueChapter:()=>Page(9),true);
                    WesternRow("BACK",0,-.415f,1.08f,BackToSandbox);break;
                case 4:
                    RaceArt("Technical rider control sheet",-.32f,-.015f,.48f,.56f,RaceCream,4);
                    RaceArt("Controller diagram",-.32f,.055f,.37f,.29f,DarkInk,10);
                    Text("Control plate caption","RIDER EQUIPMENT\nTOUCH CONTROLLERS",-.32f,-.165f,.017f,DarkInk);
                    WesternRow("TURN MODE",.28f,.19f,.58f,player.ToggleTurnMode);
                    WesternRow("TURN ANGLE",.28f,.085f,.58f,player.CycleTurn);
                    WesternRow("MOVE SPEED",.28f,-.02f,.58f,player.CycleMove);
                    WesternRow("SLOW SPEED",.28f,-.125f,.58f,player.CycleSlow);
                    WesternRow("HAND CALIBRATION",.28f,-.23f,.58f,OpenHandAngles);
                    WesternRow("FIELD GUIDE",-.27f,-.415f,.52f,()=>OpenHelp(4));WesternRow("BACK",.27f,-.415f,.52f,()=>Page(1));break;
                case 5:
                    RaceArt("Phonograph record sleeve",-.32f,.02f,.48f,.48f,RaceBlue,6);
                    RaceArt("Animated shellac record",-.32f,.02f,.42f,.42f,DarkInk,11);
                    Text("Record label","SBR",-.32f,.02f,.026f,RaceCream).fontStyle=FontStyle.Bold;
                    LeftText("Audio mixer label","MASTER VOLUME",.02f,.20f,.019f,GoldInk);
                    AddButton("−",.10f,.11f,.18f,()=>ChangeVolume(-.1f));AddButton("+",.46f,.11f,.18f,()=>ChangeVolume(.1f));
                    audioNeedleLabel=Text("Mixer scale","",.28f,.11f,.024f,RaceCream);
                    ArtTile("Volume track",0,-.255f,.55f,.012f,GoldInk,2);audioNeedle=ArtTile("Volume indicator",0,-.255f,.018f,.036f,RaceCream,2);
                    WesternRow("SOUNDTRACK",.28f,-.015f,.58f,campaign.CycleMusic,true);
                    WesternRow("VOICE VOLUME",.28f,-.12f,.58f,campaign.CycleVoiceVolume);
                    WesternRow("BACK",0,-.415f,1.08f,()=>Page(1));break;
                case 6:
                    RaceArt("Comfort horseshoe",-.33f,.04f,.42f,.42f,RaceCream,12);
                    Text("Comfort caption","RIDE YOUR WAY",-.33f,-.205f,.019f,GoldInk);
                    WesternRow("HAPTICS",.28f,.17f,.58f,player.ToggleHaptics);
                    WesternRow("HEIGHT CALIBRATION",.28f,.06f,.58f,SwitchPage);
                    WesternRow("STRIKE FOCUS",.28f,-.05f,.58f,CampaignStrikeFocus.Cycle);
                    WesternRow("INTERFACE OPTIONS",.28f,-.16f,.58f,()=>OpenInterface(6));
                    WesternRow("BACK",0,-.415f,1.08f,()=>Page(1));break;
                case 7:
                    Text("Credits detail","Inspired by the manga by Hirohiko Araki\nOriginal procedural environment, physics and audio\nNot affiliated with the official production",0,.03f,.022f,PaperInk);
                    AddButton("BACK",0,-.415f,1.08f,BackToSandbox);break;
                case 8:
                    RaceArt("Departure notice",0,.09f,.80f,.22f,RaceCream,9);Text("Departure stamp","WITHDRAW FROM THE RACE?",0,.09f,.025f,DarkInk);WesternRow("QUIT GAME",-.27f,-.16f,.50f,()=>Application.Quit(),true);WesternRow("BACK",.27f,-.16f,.50f,BackToSandbox);break;
                case 9:
                    RaceRoute(0,.06f,.90f,.27f);WesternRow("START CHAPTER I",-.27f,-.18f,.52f,campaign.BeginChapter,true);WesternRow("CANCEL",.27f,-.18f,.52f,BackToSandbox);break;
                case 10:
                    Text("Movement guide","LEFT STICK  /  MOVE     PRESS  /  SPRINT\nRIGHT STICK  /  TURN     GRIP  /  HOLD OBJECT\nA  /  SLOW MOTION     B or Y  /  MENU",0,.10f,.022f,PaperInk);
                    Text("Conversation guide","MENU: POINT AND PRESS TRIGGER\nDIALOGUE IS VOICE ONLY",0,-.06f,.021f,GoldInk);
                    Text("Recovery guide","HOLD X  /  RECENTER AT CURRENT LOCATION\nHOLD BOTH STICK CLICKS  /  RESTART CHECKPOINT\nPURSE: RELEASE INTO LEFT HIP SATCHEL",0,-.23f,.020f,MutedInk);
                    AddButton("BACK",0,-.415f,1.08f,()=>Page(helpReturn));break;
                case 11:
                    RaceArt("Checkpoint seal",0,.07f,.24f,.24f,RedWax,7);WesternRow("RESTART",-.27f,-.18f,.52f,campaign.RestartCheckpoint,true);WesternRow("CANCEL",.27f,-.18f,.52f,BackToSandbox);break;
                case 12:
                    RaceArt("Return ticket",0,.06f,.83f,.25f,RaceCream,9);Text("Return destination","SAN DIEGO  /  THE START",0,.06f,.025f,DarkInk);WesternRow("RETURN TO TITLE",-.27f,-.18f,.52f,campaign.ReturnToMenu,true);WesternRow("CANCEL",.27f,-.18f,.52f,BackToSandbox);break;
                case 13:
                    AddButton("TEXT SIZE",-.29f,.13f,.53f,CampaignInterfaceStyle.CycleText);AddButton("REDUCE UI MOTION",.29f,.13f,.53f,CampaignInterfaceStyle.ToggleMotion);
                    Text("Interface help","Text size and reduced motion apply to the menu.",0,-.16f,.021f,MutedInk);
                    AddButton("BACK",0,-.415f,1.08f,()=>Page(interfaceReturn));break;
            }
            message=Text("Status",notice,0,-.485f,.019f,GoldInk);
        }
        void BuildPanel() {
            buttons.Clear();reveals.Clear();ClearRaceArt();contentX=0; panel=new GameObject("EUPHORIA | Frontier interface");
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
                    Text("Panorama label","THE STARTING LINE",.51f,-.375f,.026f,PaperInk);
                    Text("Panorama date","SAN DIEGO  /  1890",.51f,-.430f,.017f,GoldInk);
                    contentX=-.45f;
                }
                Text("Masthead",CinematicHome?"STEEL BALL RUN  /  FAN PROJECT":"RACE ADMINISTRATION  /  1890",0,.502f,.014f,MutedInk);
            }
            leftRay=MakeRay("Left menu ray");rightRay=MakeRay("Right menu ray");
            var heading=Text("Title",CinematicHome?"":campaign&&sandbox&&!handAngles?CampaignTitle():physicsPage?"NPC PHYSICS":handAngles?"HAND CALIBRATION":options?"COMFORT / EFFECTS":sandbox?"SANDBOX":"HEIGHT CALIBRATION",0,.435f,CinematicHome?.075f:.048f,campaign?PaperInk:new Color(.37f,1f,.85f));if(campaign)FitMenuText(heading,1.08f,.067f);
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
