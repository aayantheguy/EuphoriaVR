using System;
using System.Text;
using UnityEngine;
using UnityEngine.XR;
namespace EuphoriaVR {
    // Minimal, world-anchored conversation strip. No background blur, forced camera or giant modal panel.
    public sealed class CampaignDialogue:MonoBehaviour {
        public bool Active=>root!=null;
        EuphoriaQuestPlayer player;CampaignChapter chapter;GameObject root;
        Transform panel,speakerAnchor;Material surface,letters;Font font;TextMesh choiceText,hint;
        string[] choices;Action<int> completion;int selected;float opened,opacity;
        bool armed,closing,stickHeld;int choice=-1;
        readonly Color ivory=new Color(.98f,.93f,.82f),gold=new Color(.96f,.76f,.42f),muted=new Color(.78f,.76f,.69f);
        public void Setup(EuphoriaQuestPlayer p,CampaignChapter c){player=p;chapter=c;}
        public static string Wrap(string text,int columns){
            if(string.IsNullOrEmpty(text))return "";
            var result=new StringBuilder();int used=0;
            foreach(string word in text.Replace("\n"," ").Split(' ')){
                if(word.Length==0)continue;
                if(used>0&&used+1+word.Length>columns){result.Append('\n');used=0;}
                if(used>0){result.Append(' ');used++;}result.Append(word);used+=word.Length;
            }
            return result.ToString();
        }
        void Place(){
            var h=player.HeadTransform;
            Vector3 toward=speakerAnchor?Vector3.ProjectOnPlane(speakerAnchor.position-h.position,Vector3.up):Vector3.ProjectOnPlane(h.forward,Vector3.up);
            Vector3 view=Vector3.ProjectOnPlane(h.forward,Vector3.up);
            if(toward.sqrMagnitude<.01f||view.sqrMagnitude>.01f&&Vector3.Dot(view.normalized,toward.normalized)<.35f)toward=view;
            if(toward.sqrMagnitude<.01f)toward=Vector3.forward;toward.Normalize();
            panel.SetPositionAndRotation(h.position+toward*1.48f-Vector3.up*.38f,Quaternion.LookRotation(toward));
        }
        public void Open(string speaker,string prompt,string[] options,Action<int> callback,Transform anchor=null){
            if(Active||options==null||options.Length<2||options.Length>4)return;
            var shader=Resources.Load<Shader>("CampaignDialogue");
            if(!shader||!shader.isSupported){callback?.Invoke(0);return;}
            choices=options;completion=callback;speakerAnchor=anchor;selected=0;choice=-1;closing=false;armed=false;stickHeld=true;opened=opacity=0;
            root=new GameObject("Conversation / minimal caption strip");root.transform.SetParent(transform,false);
            panel=new GameObject("World-space conversation anchor").transform;panel.SetParent(root.transform,false);Place();
            surface=new Material(shader){renderQueue=3200};surface.mainTexture=Texture2D.whiteTexture;
            letters=new Material(shader){renderQueue=3202};
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");if(font)letters.mainTexture=font.material.mainTexture;
            Quad("Subtle caption scrim",0,0,.94f,.255f,new Color(.025f,.023f,.020f,.70f));
            Quad("Editorial accent",0,.128f,.25f,.0025f,new Color(.80f,.61f,.34f,.88f));
            Letter(speaker.ToUpperInvariant(),0,.096f,.021f,gold,true);
            Letter(Wrap(prompt,43),0,.040f,.025f,ivory,false);
            choiceText=Letter("",0,-.052f,.024f,gold,true);
            hint=Letter("THUMBSTICK  •  SELECT     A / X  •  REPLY",0,-.101f,.0145f,muted,false);
            SetChoice();SetOpacity(0);player.SetCampaignLock(true);
        }
        void Quad(string name,float x,float y,float w,float h,Color color){
            var go=GameObject.CreatePrimitive(PrimitiveType.Quad);go.name=name;go.transform.SetParent(panel,false);go.transform.localPosition=new Vector3(x,y,.010f);go.transform.localScale=new Vector3(w,h,1);
            var c=go.GetComponent<Collider>();c.enabled=false;Destroy(c);var renderer=go.GetComponent<Renderer>();renderer.sharedMaterial=surface;
            var block=new MaterialPropertyBlock();block.SetColor("_Color",color);renderer.SetPropertyBlock(block);
        }
        TextMesh Letter(string value,float x,float y,float size,Color color,bool bold){
            var go=new GameObject("Conversation lettering");go.transform.SetParent(panel,false);go.transform.localPosition=new Vector3(x,y,-.014f);
            var tm=go.AddComponent<TextMesh>();tm.font=font;tm.fontSize=64;tm.characterSize=size/6.4f;tm.anchor=TextAnchor.MiddleCenter;tm.alignment=TextAlignment.Center;tm.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;tm.lineSpacing=1.04f;tm.text=value;tm.color=color;go.GetComponent<Renderer>().sharedMaterial=letters;return tm;
        }
        void SetChoice(){if(choiceText)choiceText.text="‹  "+choices[selected]+"  ›";if(hint)hint.text=(selected+1)+" / "+choices.Length+"     THUMBSTICK  •  SELECT     A / X  •  REPLY";}
        void SetOpacity(float value){opacity=value;Shader.SetGlobalFloat("_CampaignDialogueFocus",0);Shader.SetGlobalFloat("_DialogueOpacity",value);}
        static bool Pressed(InputDevice d,InputFeatureUsage<bool> feature)=>d.isValid&&d.TryGetFeatureValue(feature,out bool v)&&v;
        void Update(){
            if(!Active||!player)return;
            if(!Application.isFocused||!player.HeadReady||player.MenuOpen){armed=false;stickHeld=true;return;}
            float dt=Mathf.Min(Time.unscaledDeltaTime,.05f);
            if(font&&letters&&letters.mainTexture!=font.material.mainTexture)letters.mainTexture=font.material.mainTexture;
            opened+=dt;SetOpacity(Mathf.MoveTowards(opacity,closing?0:1,dt*(closing?5f:3.2f)));
            if(closing){if(opacity<=0){var done=completion;int result=choice;Cancel();done?.Invoke(result);}return;}
            Vector3 delta=Vector3.ProjectOnPlane(panel.position-player.HeadTransform.position,Vector3.up),view=Vector3.ProjectOnPlane(player.HeadTransform.forward,Vector3.up);
            if(view.sqrMagnitude>.01f&&delta.sqrMagnitude>.01f&&Vector3.Dot(view.normalized,delta.normalized)<.45f){Place();armed=false;}
            var l=InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);var r=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            bool confirm=Pressed(l,CommonUsages.primaryButton)||Pressed(r,CommonUsages.primaryButton);
            Vector2 stick=Vector2.zero;
            if(r.isValid&&r.TryGetFeatureValue(CommonUsages.primary2DAxis,out var rs))stick=rs;
            if(stick.magnitude<.25f&&l.isValid&&l.TryGetFeatureValue(CommonUsages.primary2DAxis,out var ls))stick=ls;
            if(stick.magnitude<.35f)stickHeld=false;
            if(!stickHeld&&stick.magnitude>.65f){
                float axis=Mathf.Abs(stick.x)>Mathf.Abs(stick.y)?stick.x:-stick.y;
                selected=(selected+(axis>0?1:-1)+choices.Length)%choices.Length;stickHeld=true;SetChoice();chapter.MenuSound(false);
            }
            if(!confirm){armed=true;return;}
            if(!armed||opened<.55f)return;
            armed=false;choice=selected;closing=true;chapter.MenuSound(true);
        }
        public void Cancel(){
            bool wasActive=Active;completion=null;SetOpacity(0);if(root){root.SetActive(false);Destroy(root);}root=null;panel=null;speakerAnchor=null;
            if(surface)Destroy(surface);if(letters)Destroy(letters);surface=letters=null;choiceText=hint=null;choices=null;
            if(wasActive&&player&&(!chapter||!chapter.IsTransitioning))player.SetCampaignLock(false);
        }
        void OnDestroy(){Cancel();}
    }
}
