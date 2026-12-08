using System.Collections;
using UnityEngine;
namespace EuphoriaVR {
    // A world-space card at a comfortable optical distance. No camera animation, no video or generated image.
    public sealed class CampaignCinematicPresentation:MonoBehaviour {
        Transform head,root,bar;Material paper,ink,solid;Font font;TextMesh title,kicker,stage,percent,tip,quote,studio,date;
        float progress,opened,nextTip;int tipIndex;bool showing,logo,dateVisible;
        readonly string[] tips={"Grip holds objects. Release to let go.","Use the trigger to select a menu option.","Both grip and trigger form a fist.","Use Settings to adjust snap turning and height.","Reduced motion removes decorative UI movement."};
        readonly string[] quotes={"Every journey begins with a choice.","The frontier remembers every step.","The road east begins here."};
        public void Setup(Transform viewer){
            head=viewer;root=new GameObject("Cinematic presentation / world anchor").transform;root.SetParent(transform,false);
            var shader=Resources.Load<Shader>("CampaignLoading");var textShader=Resources.Load<Shader>("CampaignMenuInk");var solidShader=Resources.Load<Shader>("CampaignDialogue");
            if(shader)paper=new Material(shader){renderQueue=3800};if(textShader){ink=new Material(textShader){renderQueue=4001};ink.SetFloat("_ZTest",8);}
            if(solidShader){solid=new Material(solidShader){renderQueue=3900};solid.SetFloat("_ZTest",8);}
            Quad("Original vector western illustration",Vector3.zero,new Vector3(1.86f,1.03f,1),paper,Color.white);
            Quad("Editorial gold rule",new Vector3(.40f,.31f,-.006f),new Vector3(.86f,.004f,1),solid,CampaignInterfaceStyle.Gold);
            Quad("Actual progress track",new Vector3(.40f,-.22f,-.006f),new Vector3(.86f,.012f,1),solid,new Color(.24f,.19f,.14f));
            bar=Quad("Completed construction progress",new Vector3(-.03f,-.22f,-.009f),new Vector3(.001f,.012f,1),solid,CampaignInterfaceStyle.Gold);
            kicker=Label("Chapter kicker","",new Vector3(.40f,.39f,-.016f),.021f,CampaignInterfaceStyle.Gold);
            title=Label("Title","",new Vector3(.40f,.22f,-.016f),.043f,CampaignInterfaceStyle.Ivory);title.fontStyle=FontStyle.Bold;var logoBlock=new MaterialPropertyBlock();logoBlock.SetFloat("_LogoInk",1);title.GetComponent<Renderer>().SetPropertyBlock(logoBlock);
            quote=Label("Narrative quotation","",new Vector3(.40f,.095f,-.016f),.023f,CampaignInterfaceStyle.Muted);
            stage=Label("Actual completed stage","",new Vector3(.40f,-.125f,-.016f),.021f,CampaignInterfaceStyle.Ivory);
            percent=Label("Completed work percent","",new Vector3(.40f,-.267f,-.016f),.023f,CampaignInterfaceStyle.Gold);
            tip=Label("Rotating field tip","",new Vector3(.40f,-.40f,-.016f),.018f,CampaignInterfaceStyle.Muted);
            studio=Label("Original studio mark","",new Vector3(-.40f,-.40f,-.016f),.023f,CampaignInterfaceStyle.Gold);studio.fontStyle=FontStyle.Bold;
            date=Label("1890 opening date","1890",new Vector3(0,0,-.016f),.083f,Color.white);date.fontStyle=FontStyle.Bold;date.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
        }
        Transform Quad(string name,Vector3 p,Vector3 scale,Material mat,Color color){var g=GameObject.CreatePrimitive(PrimitiveType.Quad);g.name=name;g.transform.SetParent(root,false);g.transform.localPosition=p;g.transform.localScale=scale;var collider=g.GetComponent<Collider>();collider.enabled=false;Destroy(collider);var r=g.GetComponent<Renderer>();if(mat){r.sharedMaterial=mat;var block=new MaterialPropertyBlock();block.SetColor("_Color",color);r.SetPropertyBlock(block);}else r.enabled=false;return g.transform;}
        TextMesh Label(string name,string value,Vector3 p,float size,Color color){var label=CampaignWorld.Text(root,value,p,size/6.4f,color,Quaternion.identity);label.name=name;label.fontSize=64;font=label.font;if(ink&&font){ink.mainTexture=font.material.mainTexture;label.GetComponent<Renderer>().sharedMaterial=ink;}return label;}
        void Anchor(){if(!head||!root)return;Vector3 f=Vector3.ProjectOnPlane(head.forward,Vector3.up);if(f.sqrMagnitude<.01f)f=Vector3.forward;f.Normalize();root.SetPositionAndRotation(head.position+f*1.85f-Vector3.up*.035f,Quaternion.LookRotation(f,Vector3.up));}
        public void Begin(bool titleMode,string heading,string context){
            if(!root)return;foreach(Transform child in root)child.gameObject.SetActive(child!=date.transform);dateVisible=false;showing=true;logo=false;opened=Time.unscaledTime;nextTip=opened+3.5f;tipIndex=0;progress=0;Anchor();root.gameObject.SetActive(true);
            if(paper){paper.SetFloat("_TitleMode",titleMode?1:0);paper.SetFloat("_Motion",CampaignInterfaceStyle.ReducedMotion?0:1);}
            kicker.text=titleMode?"EUPHORIA  /  ORIGINAL PROJECT":"CHAPTER I  /  THE ENTRY";title.text=heading;quote.text=context;tip.text=tips[0];studio.text="✦  EUPHORIA  ✦";Report(0,"Preparing scene");
        }
        // Percent reflects actual construction milestones, never an elapsed-time imitation of asset streaming.
        public void Report(float value,string description){if(!showing)return;progress=Mathf.Max(progress,Mathf.Clamp01(value));stage.text=description;percent.text=Mathf.RoundToInt(progress*100)+"%  /  SCENE PREPARATION";bar.localScale=new Vector3(Mathf.Max(.001f,.86f*progress),.012f,1);bar.localPosition=new Vector3(-.03f+.43f*progress,-.22f,-.009f);}
        public void RevealLogo(){logo=true;kicker.text="AN ORIGINAL VR PROJECT";title.text="EUPHORIA VR";quote.text="A BORROWED FUTURE";stage.text="THE FRONTIER  /  1890";percent.text="";tip.text="";studio.text="✦";bar.gameObject.SetActive(false);}
        public void LogoProgress(float u){if(!logo)return;float a=CampaignInterfaceStyle.ReducedMotion?1:Mathf.SmoothStep(0,1,Mathf.Clamp01((u-.15f)/.42f));Color c=CampaignInterfaceStyle.Ivory;c.a=a;title.color=c;Color g=CampaignInterfaceStyle.Gold;g.a=Mathf.SmoothStep(0,1,Mathf.Clamp01(u*4));kicker.color=g;studio.color=g;Color q=CampaignInterfaceStyle.Muted;q.a=Mathf.SmoothStep(0,1,Mathf.Clamp01((u-.48f)*3));quote.color=q;}
        public IEnumerator CompleteHold(){float elapsed=0;while(elapsed<(CampaignInterfaceStyle.ReducedMotion?.18f:.75f)){if(Application.isFocused)elapsed+=Time.unscaledDeltaTime;yield return null;}}
        public IEnumerator RevealDate(){
            showing=true;logo=false;dateVisible=true;Anchor();foreach(Transform child in root)child.gameObject.SetActive(child==date.transform);root.gameObject.SetActive(true);
            date.color=new Color(1,1,1,0);float elapsed=0;const float duration=.85f;
            while(elapsed<duration){if(Application.isFocused)elapsed+=Mathf.Min(Time.unscaledDeltaTime,.05f);float u=Mathf.Clamp01(elapsed/duration);float ease=1-Mathf.Pow(1-u,3);date.transform.localScale=Vector3.one*(CampaignInterfaceStyle.ReducedMotion?1:Mathf.Lerp(1.045f,1,ease));date.color=new Color(1,1,1,Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/.30f)));yield return null;}
            date.color=Color.white;date.transform.localScale=Vector3.one;
        }
        public IEnumerator HoldAndFadeDate(){
            float elapsed=0;while(elapsed<1f){if(Application.isFocused)elapsed+=Mathf.Min(Time.unscaledDeltaTime,.05f);yield return null;}
            elapsed=0;const float duration=1.30f;while(elapsed<duration){if(Application.isFocused)elapsed+=Mathf.Min(Time.unscaledDeltaTime,.05f);date.color=new Color(1,1,1,1-Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/duration)));yield return null;}
            Hide();
        }
        public void Hide(){showing=false;logo=false;dateVisible=false;if(date)date.gameObject.SetActive(false);if(root)root.gameObject.SetActive(false);if(bar)bar.gameObject.SetActive(true);if(title)title.color=CampaignInterfaceStyle.Ivory;if(kicker)kicker.color=CampaignInterfaceStyle.Gold;if(quote)quote.color=CampaignInterfaceStyle.Muted;if(studio)studio.color=CampaignInterfaceStyle.Gold;}
        void LateUpdate(){if(!showing||!root||!head)return;if(ink&&font&&ink.mainTexture!=font.material.mainTexture)ink.mainTexture=font.material.mainTexture;
            Vector3 toward=Vector3.ProjectOnPlane(root.position-head.position,Vector3.up),look=Vector3.ProjectOnPlane(head.forward,Vector3.up);if(toward.magnitude<.8f||toward.magnitude>2.7f||Vector3.Angle(toward,look)>70f)Anchor();
            if(!logo&&!dateVisible&&Application.isFocused&&Time.unscaledTime>=nextTip){nextTip=Time.unscaledTime+4;tipIndex=(tipIndex+1)%tips.Length;tip.text=tips[tipIndex];if(progress>.3f&&progress<1)quote.text=quotes[tipIndex%quotes.Length];}
        }
        void OnDestroy(){if(root)Destroy(root.gameObject);if(paper)Destroy(paper);if(ink)Destroy(ink);if(solid)Destroy(solid);}
    }
}
