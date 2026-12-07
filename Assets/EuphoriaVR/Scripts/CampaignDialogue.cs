using System;
using System.Text;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
namespace EuphoriaVR {
    // One reusable speaker bubble and a separate, response-only list. No head-locked NPC text.
    [DefaultExecutionOrder(180)]
    public sealed class CampaignDialogue:MonoBehaviour {
        CampaignChapter chapter;EuphoriaQuestPlayer player;AudioSource voice;Transform speaker,choiceSpeaker;
        bool paused,resumeVoice,armed,stickHeld,closing;float remaining,bubbleAlpha,choiceAlpha,opened,answerDistanceTime;int selected;
        GameObject bubble,choicesRoot;Material bubblePaper,bubbleInk,choicePaper,choiceInk;Font font;
        TextMesh bubbleText;TextMesh[] rows;Renderer bubbleBackdrop;Action<int> completion;string[] options;
        readonly HashSet<string> missing=new();
        readonly Color ivory=CampaignInterfaceStyle.Ivory,gold=CampaignInterfaceStyle.Gold,muted=CampaignInterfaceStyle.Muted;
        const int SceneMask=~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer));
        public bool Active=>choicesRoot!=null;
        public bool Playing=>voice&&(voice.isPlaying||paused&&resumeVoice);
        public void Setup(EuphoriaQuestPlayer p,CampaignChapter owner){
            player=p;chapter=owner;var root=new GameObject("Positional character voice");root.transform.SetParent(transform,false);
            voice=root.AddComponent<AudioSource>();voice.playOnAwake=false;voice.loop=false;voice.spatialBlend=1;voice.dopplerLevel=0;voice.minDistance=1.2f;voice.maxDistance=22;voice.rolloffMode=AudioRolloffMode.Logarithmic;
            var shader=Resources.Load<Shader>("CampaignDialogue");font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if(!shader||!shader.isSupported||!font)return;
            bubblePaper=new Material(shader){renderQueue=3100};bubblePaper.SetFloat("_Rounded",1);bubbleInk=new Material(shader){renderQueue=3101};
            bubbleInk.mainTexture=font.material.mainTexture;
            choicePaper=new Material(shader){renderQueue=3200};choiceInk=new Material(shader){renderQueue=3201};choiceInk.mainTexture=font.material.mainTexture;
            choicePaper.SetFloat("_ZTest",8);choiceInk.SetFloat("_ZTest",8);
            bubble=new GameObject("NPC speech / overhead bubble");bubble.transform.SetParent(transform,false);
            bubbleBackdrop=Quad(bubble.transform,"Rounded charcoal paper",0,0,1,.24f,CampaignInterfaceStyle.Charcoal,bubblePaper);
            Quad(bubble.transform,"Speech pointer",0,-.115f,.045f,.045f,CampaignInterfaceStyle.Charcoal,bubblePaper).transform.localRotation=Quaternion.Euler(0,0,45);
            bubbleText=Letter(bubble.transform,"",0,0,.025f,ivory,bubbleInk);
            bubble.SetActive(false);
        }
        public float Play(string id,string text,Transform anchor,float fallback){
            StopLine();speaker=anchor;
            string line=text??"";int colon=line.IndexOf(':');if(colon>=0)line=line.Substring(colon+1).Trim();
            float length=Mathf.Max(fallback,Mathf.Clamp(line.Length*.055f*CampaignInterfaceStyle.ReadScale,2.6f,12f));
            var clip=voice?Resources.Load<AudioClip>("CampaignVoices/"+id):null;
            if(clip&&voice){voice.clip=clip;voice.spatialBlend=speaker?1:0;voice.volume=chapter?chapter.VoiceVolume:1;if(speaker)voice.transform.position=speaker.position;voice.Play();length=Mathf.Max(length,clip.length);}
            else if(missing.Add(id))Debug.Log("Optional campaign voice not supplied: "+id);
            remaining=length;bubbleAlpha=0;
            if(bubble&&speaker&&!string.IsNullOrEmpty(line)){
                float scale=CampaignInterfaceStyle.ReadScale;string wrapped=Wrap(line,scale>1.2f?27:scale>1.1f?30:33);int lines=wrapped.Split('\n').Length;
                float height=.075f+lines*.034f*scale; bubbleText.characterSize=.025f*scale/6.4f;
                bubbleBackdrop.transform.localScale=new Vector3(.96f,height,1);
                bubble.transform.Find("Speech pointer").localPosition=new Vector3(0,-height*.5f,.012f);
                bubbleText.text=wrapped;PlaceBubble(true);SetBubbleOpacity(0);bubble.SetActive(!paused);
            }
            return length;
        }
        public void Open(string[] choices,Action<int> done,Transform anchor){
            CancelChoices();if(choices==null||choices.Length<2||choices.Length>4||!choiceInk){done?.Invoke(0);return;}
            options=choices;completion=done;choiceSpeaker=anchor;selected=0;opened=answerDistanceTime=choiceAlpha=0;armed=false;stickHeld=true;closing=false;
            choicesRoot=new GameObject("Conversation / replies only");choicesRoot.transform.SetParent(transform,false);
            rows=new TextMesh[choices.Length];float top=.06f;
            Quad(choicesRoot.transform,"Brass line",0,top+.045f,.79f,.002f,new Color(.74f,.52f,.28f,.85f),choicePaper);
            for(int i=0;i<rows.Length;i++){Quad(choicesRoot.transform,"Reply backing "+i,0,top-i*.060f,.83f,.053f,new Color(.025f,.021f,.017f,.74f),choicePaper);rows[i]=Letter(choicesRoot.transform,"",0,top-i*.060f,.023f*CampaignInterfaceStyle.ReadScale,ivory,choiceInk);}
            Letter(choicesRoot.transform,"RIGHT STICK / SELECT     A / REPLY",0,top-rows.Length*.06f-.005f,.014f,muted,choiceInk);
            SetChoices();PlaceChoices(true);SetChoiceOpacity(0);
        }
        Renderer Quad(Transform parent,string name,float x,float y,float w,float h,Color color,Material mat){
            var g=GameObject.CreatePrimitive(PrimitiveType.Quad);g.name=name;g.transform.SetParent(parent,false);g.transform.localPosition=new Vector3(x,y,.012f);g.transform.localScale=new Vector3(w,h,1);
            var col=g.GetComponent<Collider>();col.enabled=false;Destroy(col);
            var r=g.GetComponent<Renderer>();r.sharedMaterial=mat;var block=new MaterialPropertyBlock();block.SetColor("_Color",color);r.SetPropertyBlock(block);return r;
        }
        TextMesh Letter(Transform parent,string text,float x,float y,float size,Color color,Material mat){
            var g=new GameObject("Lettering");g.transform.SetParent(parent,false);g.transform.localPosition=new Vector3(x,y,-.014f);
            var tm=g.AddComponent<TextMesh>();tm.font=font;tm.fontSize=64;tm.characterSize=size/6.4f;tm.lineSpacing=1.06f;tm.anchor=TextAnchor.MiddleCenter;tm.alignment=TextAlignment.Center;tm.text=text;tm.color=color;g.GetComponent<Renderer>().sharedMaterial=mat;return tm;
        }
        void PlaceBubble(bool snap){
            if(!bubble||!speaker||!player||!player.HeadTransform)return;
            var h=player.HeadTransform;float distance=Vector3.Distance(speaker.position,h.position);
            float scale=Mathf.Clamp(distance/2.3f,.65f,1.5f);float height=bubbleBackdrop.transform.localScale.y*scale;
            float offset=speaker.name=="Head"?.34f:.45f;
            if(speaker.parent&&speaker.parent.GetComponent<CampaignTownMotion>()&&speaker.name!="Head")offset=.40f;
            // Fallback actor root is near its feet; true head transforms use only a short hat clearance.
            if(speaker.GetComponent<CampaignTownMotion>())offset=2.05f;
            Vector3 target=speaker.position+Vector3.up*(offset+height*.5f);
            Vector3 facing=target-h.position;if(facing.sqrMagnitude<.001f)facing=h.forward;
            float blend=snap?1:1-Mathf.Exp(-Time.unscaledDeltaTime*18);
            bubble.transform.position=Vector3.Lerp(bubble.transform.position,target,blend);
            bubble.transform.rotation=Quaternion.Slerp(bubble.transform.rotation,Quaternion.LookRotation(facing,Vector3.up),blend);
            bubble.transform.localScale=Vector3.one*scale;
        }
        void PlaceChoices(bool snap){
            if(!choicesRoot||!player||!player.HeadTransform)return;
            var h=player.HeadTransform;Vector3 direction=Vector3.ProjectOnPlane(h.forward,Vector3.up).normalized;
            if(direction.sqrMagnitude<.01f)direction=Vector3.forward;
            Vector3 target=h.position+direction*1.65f-Vector3.up*.38f;
            float blend=snap?1:1-Mathf.Exp(-Time.unscaledDeltaTime*(CampaignInterfaceStyle.ReducedMotion?4:8));
            choicesRoot.transform.position=Vector3.Lerp(choicesRoot.transform.position,target,blend);
            choicesRoot.transform.rotation=Quaternion.Slerp(choicesRoot.transform.rotation,Quaternion.LookRotation(direction,Vector3.up),blend);
        }
        void SetChoices(){for(int i=0;i<rows.Length;i++){rows[i].text=(i==selected?"›  ":"   ")+options[i];rows[i].color=i==selected?gold:ivory;rows[i].fontStyle=i==selected?FontStyle.Bold:FontStyle.Normal;}}
        void SetBubbleOpacity(float a){if(bubblePaper)bubblePaper.SetFloat("_DialogueOpacity",a);if(bubbleInk)bubbleInk.SetFloat("_DialogueOpacity",a);}
        void SetChoiceOpacity(float a){if(choicePaper)choicePaper.SetFloat("_DialogueOpacity",a);if(choiceInk)choiceInk.SetFloat("_DialogueOpacity",a);}
        public void SetPaused(bool value){
            if(paused==value)return;paused=value;armed=false;stickHeld=true;
            if(voice){if(value){resumeVoice=voice.isPlaying;if(resumeVoice)voice.Pause();}else if(resumeVoice){voice.UnPause();resumeVoice=false;}}
            if(bubble)bubble.SetActive(!value&&remaining>0&&speaker);
            if(choicesRoot)choicesRoot.SetActive(!value);
        }
        void StopLine(){remaining=0;resumeVoice=false;speaker=null;if(voice){voice.Stop();voice.clip=null;}if(bubble)bubble.SetActive(false);}
        public void CancelChoices(){completion=null;if(choicesRoot){choicesRoot.SetActive(false);Destroy(choicesRoot);}choicesRoot=null;choiceSpeaker=null;rows=null;options=null;closing=false;}
        public void Cancel(){CancelChoices();StopLine();}
        void FinishChoice(){var done=completion;int index=selected;CancelChoices();done?.Invoke(index);}
        void LateUpdate(){
            if(!player||!player.HeadTransform)return;if(voice){if(speaker)voice.transform.position=speaker.position;if(chapter)voice.volume=chapter.VoiceVolume;}
            if(paused||player.MenuOpen||!player.HeadReady||!Application.isFocused){if(bubble)bubble.SetActive(false);if(choicesRoot)choicesRoot.SetActive(false);armed=false;stickHeld=true;return;}
            float dt=Mathf.Min(Time.unscaledDeltaTime,.05f);remaining=Mathf.Max(0,remaining-Time.unscaledDeltaTime);
            if(font){if(bubbleInk)bubbleInk.mainTexture=font.material.mainTexture;if(choiceInk)choiceInk.mainTexture=font.material.mainTexture;}
            if(bubble&&speaker&&remaining>0){
                PlaceBubble(false);Vector3 to=bubble.transform.position-player.HeadTransform.position;float distance=to.magnitude;
                bool visible=distance>.55f&&distance<7f&&Vector3.Dot(to.normalized,player.HeadTransform.forward)>.15f&&!Physics.Raycast(player.HeadTransform.position,to.normalized,Mathf.Max(0,distance-.12f),SceneMask,QueryTriggerInteraction.Ignore);
                bubbleAlpha=Mathf.MoveTowards(bubbleAlpha,visible?Mathf.Min(1,remaining/.22f):0,dt*5f);SetBubbleOpacity(bubbleAlpha);bubble.SetActive(bubbleAlpha>.005f);
            }else if(bubble)bubble.SetActive(false);
            if(!Active)return;
            if(!choiceSpeaker){FinishChoice();return;}
            choicesRoot.SetActive(true);PlaceChoices(false);opened+=dt;
            if(Vector3.Distance(choiceSpeaker.position,player.HeadTransform.position)>6f)answerDistanceTime+=dt;else answerDistanceTime=0;
            if(answerDistanceTime>2f){selected=options.Length-1;FinishChoice();return;}
            choiceAlpha=Mathf.MoveTowards(choiceAlpha,closing?0:1,dt*(closing?6:4));SetChoiceOpacity(choiceAlpha);
            if(closing){if(choiceAlpha<=0)FinishChoice();return;}
            var r=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);if(!r.isValid||(r.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked)&&!tracked)){armed=false;stickHeld=true;return;}bool a=r.TryGetFeatureValue(CommonUsages.primaryButton,out bool held)&&held;
            Vector2 stick=Vector2.zero;r.TryGetFeatureValue(CommonUsages.primary2DAxis,out stick);if(float.IsNaN(stick.sqrMagnitude)||float.IsInfinity(stick.sqrMagnitude))stick=Vector2.zero;
            if(stick.magnitude<.35f)stickHeld=false;
            if(!stickHeld&&Mathf.Abs(stick.y)>.65f){selected=(selected+(stick.y<0?1:-1)+rows.Length)%rows.Length;stickHeld=true;SetChoices();chapter.MenuSound(false);}
            if(!a){armed=true;return;}if(!armed||opened<.55f)return;armed=false;closing=true;chapter.MenuSound(true);
        }
        void OnDisable(){Cancel();}
        void OnDestroy(){Cancel();if(bubblePaper)Destroy(bubblePaper);if(bubbleInk)Destroy(bubbleInk);if(choicePaper)Destroy(choicePaper);if(choiceInk)Destroy(choiceInk);}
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
    }
}
