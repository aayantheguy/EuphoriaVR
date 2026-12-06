using System;
using UnityEngine;
using UnityEngine.XR;

namespace EuphoriaVR {
    // Choices are independent of pause menus and gameplay captions.
    // Locomotion is locked by the chapter, but head and controller tracking remain live.
    public sealed class CampaignDialogue : MonoBehaviour {
        public bool Active=>root!=null;
        EuphoriaQuestPlayer player;CampaignChapter chapter;GameObject root;
        Transform panel;Material surface,letters,veil;Font font;
        Renderer[] tiles;TextMesh[] labels;
        readonly Color paper=new Color(.97f,.88f,.72f),gold=new Color(.92f,.66f,.30f),dark=new Color(.14f,.085f,.06f);
        readonly MaterialPropertyBlock block=new();
        Action<int> completion;int selected;float opened,focus;
        bool armed,closing;int choice=-1;bool stickHeld;
        public void Setup(EuphoriaQuestPlayer p,CampaignChapter c){player=p;chapter=c;}
        public void Open(string speaker,string prompt,string[] options,Action<int> callback){
            if(Active||options==null||options.Length<2||options.Length>4)return;
            completion=callback;selected=0;choice=-1;closing=false;armed=false;stickHeld=true;opened=0;focus=0;
            var shader=Resources.Load<Shader>("CampaignDialogue");
            if(!shader||!shader.isSupported){completion=null;callback?.Invoke(0);return;}
            root=new GameObject("Dialogue choice overlay");root.transform.SetParent(transform,false);
            panel=new GameObject("Anchored conversation card").transform;panel.SetParent(root.transform,false);
            var h=player.HeadTransform;Vector3 forward=Vector3.ProjectOnPlane(h.forward,Vector3.up);if(forward.sqrMagnitude<.001f)forward=Vector3.forward;
            panel.SetPositionAndRotation(h.position+forward.normalized*1.20f-Vector3.up*.07f,Quaternion.LookRotation(forward));
            surface=new Material(shader){renderQueue=3200};surface.mainTexture=Texture2D.whiteTexture;
            letters=new Material(shader){renderQueue=3202};
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");if(font)letters.mainTexture=font.material.mainTexture;
            var fade=Resources.Load<Shader>("CampaignFade");
            if(fade){
                veil=new Material(fade){renderQueue=3190};
                var screen=GameObject.CreatePrimitive(PrimitiveType.Quad);screen.name="Dialogue focus dim";screen.transform.SetParent(h,false);
                // Parent to the card root for cleanup via an explicit reference.
                screen.transform.localPosition=Vector3.forward*.18f;screen.transform.localScale=new Vector3(3,3,1);
                var col=screen.GetComponent<Collider>();col.enabled=false;Destroy(col);screen.GetComponent<Renderer>().sharedMaterial=veil;dim=screen;
            }
            float height=.32f+options.Length*.115f;
            Quad("Ink backing",0,.005f,1.10f,height+.06f,.018f,new Color(.065f,.045f,.035f));
            Quad("Gold edge",0,.005f,1.065f,height+.023f,.014f,gold);
            Quad("Conversation card",0,.005f,1.048f,height,.010f,dark);
            float top=height*.5f;
            Letter(speaker.ToUpperInvariant(),0,top-.047f,.026f,gold,true);
            Letter(prompt,0,top-.125f,.026f,paper,false);
            tiles=new Renderer[options.Length];labels=new TextMesh[options.Length];
            for(int i=0;i<options.Length;i++){
                float y=OptionY(i,options.Length);
                Quad("Choice border",0,y,.99f,.092f,.004f,new Color(.45f,.31f,.17f));
                tiles[i]=Quad("Choice "+i,0,y,.976f,.080f,0,new Color(.22f,.145f,.10f));
                labels[i]=Letter(options[i],0,y,.027f,paper,false);
            }
            Letter("POINT + TRIGGER    /    STICK + A OR X",0,-top+.032f,.016f,new Color(.72f,.60f,.45f),false);
            SetFocus(0);player.SetCampaignLock(true);
        }
        GameObject dim;
        static float OptionY(int index,int count)=>(.32f+count*.115f)*.5f-.225f-index*.115f;
        Renderer Quad(string name,float x,float y,float w,float h,float z,Color c){
            var go=GameObject.CreatePrimitive(PrimitiveType.Quad);go.name=name;go.transform.SetParent(panel,false);
            go.transform.localPosition=new Vector3(x,y,z);go.transform.localScale=new Vector3(w,h,1);
            var col=go.GetComponent<Collider>();col.enabled=false;Destroy(col);
            var r=go.GetComponent<Renderer>();r.sharedMaterial=surface;Tint(r,c);return r;
        }
        void Tint(Renderer renderer,Color color){block.Clear();block.SetColor("_Color",color);renderer.SetPropertyBlock(block);}
        TextMesh Letter(string text,float x,float y,float size,Color c,bool bold){
            var go=new GameObject("Dialogue text");go.transform.SetParent(panel,false);go.transform.localPosition=new Vector3(x,y,-.022f);
            var tm=go.AddComponent<TextMesh>();tm.font=font;tm.fontSize=64;tm.characterSize=size/6.4f;tm.anchor=TextAnchor.MiddleCenter;tm.alignment=TextAlignment.Center;tm.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;tm.lineSpacing=1.05f;tm.text=text;tm.color=c;
            go.GetComponent<Renderer>().sharedMaterial=letters;return tm;
        }
        void SetFocus(float value){
            focus=value;Shader.SetGlobalFloat("_CampaignDialogueFocus",value);Shader.SetGlobalFloat("_DialogueOpacity",value);
            if(veil)veil.SetFloat("_Alpha",value*.43f);
        }
        static bool Button(InputDevice device,InputFeatureUsage<bool> feature)=>device.TryGetFeatureValue(feature,out bool v)&&v;
        static bool Trigger(InputDevice d)=>Button(d,CommonUsages.triggerButton)||(d.TryGetFeatureValue(CommonUsages.trigger,out float v)&&v>.65f);
        int Point(Transform aim){
            if(!aim||!panel)return -1;
            Vector3 o=panel.InverseTransformPoint(aim.position),d=panel.InverseTransformVector(aim.forward);
            if(d.z<=.001f||o.z>=0)return -1;float t=-o.z/d.z;if(t<0||t>4)return -1;
            Vector3 p=o+d*t;if(Mathf.Abs(p.x)>.49f)return -1;
            for(int i=0;i<tiles.Length;i++)if(Mathf.Abs(p.y-OptionY(i,tiles.Length))<.045f)return i;return -1;
        }
        void Update(){
            if(!Active||!player)return;
            if(!Application.isFocused||!player.HeadReady||player.MenuOpen){armed=false;stickHeld=true;return;}
            float dt=Mathf.Min(Time.unscaledDeltaTime,.05f);
            if(font&&letters&&letters.mainTexture!=font.material.mainTexture)letters.mainTexture=font.material.mainTexture;
            opened+=dt;
            float target=closing?0:1;SetFocus(Mathf.MoveTowards(focus,target,dt*(closing?5f:3.5f)));
            panel.localScale=Vector3.one*Mathf.Lerp(.96f,1f,focus);
            if(closing){if(focus<=0){int result=choice;var done=completion;Cancel();done?.Invoke(result);}return;}
            // Bring the stationary card back into view only when the player turns well away.
            Vector3 delta=panel.position-player.HeadTransform.position;Vector3 view=Vector3.ProjectOnPlane(player.HeadTransform.forward,Vector3.up);
            if(view.sqrMagnitude>.01f&&Vector3.Dot(view.normalized,Vector3.ProjectOnPlane(delta,Vector3.up).normalized)<.38f){
                panel.SetPositionAndRotation(player.HeadTransform.position+view.normalized*1.20f-Vector3.up*.07f,Quaternion.LookRotation(view));armed=false;
            }
            var l=InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);var r=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            bool lt=l.isValid&&Trigger(l),rt=r.isValid&&Trigger(r),confirm=(l.isValid&&Button(l,CommonUsages.primaryButton))||(r.isValid&&Button(r,CommonUsages.primaryButton));
            int left=l.isValid&&(!l.TryGetFeatureValue(CommonUsages.isTracked,out bool lTracked)||lTracked)?Point(player.LeftAim): -1;
            int right=r.isValid&&(!r.TryGetFeatureValue(CommonUsages.isTracked,out bool rTracked)||rTracked)?Point(player.RightAim): -1;
            int old=selected;
            if(right>=0)selected=right;else if(left>=0)selected=left;
            Vector2 stick=Vector2.zero;if(r.TryGetFeatureValue(CommonUsages.primary2DAxis,out var rs))stick=rs;if(Mathf.Abs(stick.y)<.25f&&l.TryGetFeatureValue(CommonUsages.primary2DAxis,out var ls))stick=ls;
            if(Mathf.Abs(stick.y)<.35f)stickHeld=false;
            if(!stickHeld&&Mathf.Abs(stick.y)>.65f){selected=(selected+(stick.y>0?-1:1)+tiles.Length)%tiles.Length;stickHeld=true;}
            if(old!=selected)chapter.MenuSound(false);
            for(int i=0;i<tiles.Length;i++){Tint(tiles[i],i==selected?gold:new Color(.22f,.145f,.10f));labels[i].color=i==selected?dark:paper;}
            if(!lt&&!rt&&!confirm){armed=true;return;}
            if(!armed||opened<.35f)return;
            if(lt&&left>=0)choice=left;else if(rt&&right>=0)choice=right;else if(confirm)choice=selected;
            if(choice>=0){armed=false;closing=true;chapter.MenuSound(true);}
        }
        public void Cancel(){
            bool wasActive=Active;completion=null;SetFocus(0);if(root){root.SetActive(false);Destroy(root);}root=null;panel=null;
            if(dim){dim.SetActive(false);Destroy(dim);}dim=null;
            if(surface)Destroy(surface);if(letters)Destroy(letters);if(veil)Destroy(veil);surface=letters=veil=null;tiles=null;labels=null;
            if(wasActive&&player&&(!chapter||!chapter.IsTransitioning))player.SetCampaignLock(false);
        }
        void OnDestroy(){Cancel();}
    }
}
