using System.Collections;
using UnityEngine;
namespace EuphoriaVR {
    // A world-space card at a comfortable optical distance. No camera animation, no video or generated image.
    public sealed class CampaignCinematicPresentation:MonoBehaviour {
        Transform head,root,bar;Material paper,ink,solid;Font font;TextMesh title,kicker,stage,percent,tip,quote,studio;
        Transform date;Renderer dateRenderer;Material dateMaterial;Texture2D dateTexture;readonly MaterialPropertyBlock dateBlock=new();int dateSequence;
        public bool DateVisible=>dateVisible;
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
            // Original Western slab-serif numerals, authored as vector contours rather than depending on an installed font.
            dateTexture=CreateWesternDate();
            if(solidShader&&solidShader.isSupported){dateMaterial=new Material(solidShader){renderQueue=4002,mainTexture=dateTexture};dateMaterial.SetFloat("_ZTest",8);}
            date=Quad("1890 / original Western title lettering",new Vector3(0,0,-.016f),new Vector3(1.42f,.473333f,1),dateMaterial,Color.white);
            dateRenderer=date.GetComponent<Renderer>();date.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
        }
        Transform Quad(string name,Vector3 p,Vector3 scale,Material mat,Color color){var g=GameObject.CreatePrimitive(PrimitiveType.Quad);g.name=name;g.transform.SetParent(root,false);g.transform.localPosition=p;g.transform.localScale=scale;var collider=g.GetComponent<Collider>();collider.enabled=false;Destroy(collider);var r=g.GetComponent<Renderer>();if(mat){r.sharedMaterial=mat;var block=new MaterialPropertyBlock();block.SetColor("_Color",color);r.SetPropertyBlock(block);}else r.enabled=false;return g.transform;}
        TextMesh Label(string name,string value,Vector3 p,float size,Color color){var label=CampaignWorld.Text(root,value,p,size/6.4f,color,Quaternion.identity);label.name=name;label.fontSize=64;font=label.font;if(ink&&font){ink.mainTexture=font.material.mainTexture;label.GetComponent<Renderer>().sharedMaterial=ink;}return label;}
        void Anchor(){if(!head||!root)return;Vector3 f=Vector3.ProjectOnPlane(head.forward,Vector3.up);if(f.sqrMagnitude<.01f)f=Vector3.forward;f.Normalize();root.SetPositionAndRotation(head.position+f*1.85f-Vector3.up*.035f,Quaternion.LookRotation(f,Vector3.up));}
        public void Begin(bool titleMode,string heading,string context){
            if(!root)return;dateSequence++;foreach(Transform child in root)child.gameObject.SetActive(child!=date);dateVisible=false;showing=true;logo=false;opened=Time.unscaledTime;nextTip=opened+3.5f;tipIndex=0;progress=0;Anchor();root.gameObject.SetActive(true);
            if(paper){paper.SetFloat("_TitleMode",titleMode?1:0);paper.SetFloat("_Motion",CampaignInterfaceStyle.ReducedMotion?0:1);}
            kicker.text=titleMode?"EUPHORIA  /  ORIGINAL PROJECT":"CHAPTER I  /  THE ENTRY";title.text=heading;quote.text=context;tip.text=tips[0];studio.text="✦  EUPHORIA  ✦";Report(0,"Preparing scene");
        }
        // Percent reflects actual construction milestones, never an elapsed-time imitation of asset streaming.
        public void Report(float value,string description){if(!showing)return;progress=Mathf.Max(progress,Mathf.Clamp01(value));stage.text=description;percent.text=Mathf.RoundToInt(progress*100)+"%  /  SCENE PREPARATION";bar.localScale=new Vector3(Mathf.Max(.001f,.86f*progress),.012f,1);bar.localPosition=new Vector3(-.03f+.43f*progress,-.22f,-.009f);}
        public void RevealLogo(){logo=true;kicker.text="AN ORIGINAL VR PROJECT";title.text="EUPHORIA VR";quote.text="A BORROWED FUTURE";stage.text="THE FRONTIER  /  1890";percent.text="";tip.text="";studio.text="✦";bar.gameObject.SetActive(false);}
        public void LogoProgress(float u){if(!logo)return;float a=CampaignInterfaceStyle.ReducedMotion?1:Mathf.SmoothStep(0,1,Mathf.Clamp01((u-.15f)/.42f));Color c=CampaignInterfaceStyle.Ivory;c.a=a;title.color=c;Color g=CampaignInterfaceStyle.Gold;g.a=Mathf.SmoothStep(0,1,Mathf.Clamp01(u*4));kicker.color=g;studio.color=g;Color q=CampaignInterfaceStyle.Muted;q.a=Mathf.SmoothStep(0,1,Mathf.Clamp01((u-.48f)*3));quote.color=q;}
        public IEnumerator CompleteHold(){float elapsed=0;while(elapsed<(CampaignInterfaceStyle.ReducedMotion?.18f:.75f)){if(Application.isFocused)elapsed+=Time.unscaledDeltaTime;yield return null;}}
        // Shape-only scaling, not camera movement or a change to headset FOV.
        void SetDate(float scale,float opacity){
            date.localScale=new Vector3(1.42f,.473333f,1)*scale;
            if(dateRenderer){dateBlock.Clear();dateBlock.SetColor("_Color",Color.white);dateBlock.SetFloat("_DialogueOpacity",Mathf.Clamp01(opacity));dateRenderer.SetPropertyBlock(dateBlock);}
        }
        void AnchorDate(){
            if(!head||!root)return;
            root.SetPositionAndRotation(head.position+head.forward*1.85f,head.rotation);
        }
        public IEnumerator RevealDate(){
            int sequence=++dateSequence;showing=true;logo=false;dateVisible=true;AnchorDate();
            foreach(Transform child in root)child.gameObject.SetActive(child==date);root.gameObject.SetActive(true);
            bool reduced=CampaignInterfaceStyle.ReducedMotion;float elapsed=0;const float duration=.80f;
            SetDate(reduced?1f:1.14f,0);
            while(elapsed<duration&&sequence==dateSequence&&dateVisible){
                if(Application.isFocused)elapsed+=Mathf.Min(Time.unscaledDeltaTime,.05f);
                float u=Mathf.Clamp01(elapsed/duration),ease=1-Mathf.Pow(1-u,3);
                SetDate(reduced?1f:Mathf.Lerp(1.14f,1f,ease),Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/.42f)));yield return null;
            }
            if(sequence==dateSequence&&dateVisible)SetDate(1f,1f);
        }
        public IEnumerator HoldAndFadeDate(){
            int sequence=dateSequence;bool reduced=CampaignInterfaceStyle.ReducedMotion;float elapsed=0;
            float duration=reduced?1.15f:2.15f;
            // The game has already unlocked locomotion. Zoom and opacity use the same timeline.
            while(elapsed<duration&&sequence==dateSequence&&dateVisible){
                if(Application.isFocused)elapsed+=Mathf.Min(Time.unscaledDeltaTime,.05f);
                float u=Mathf.Clamp01(elapsed/duration),ease=Mathf.SmoothStep(0,1,u);
                SetDate(reduced?1f:Mathf.Lerp(1f,.63f,ease),1-Mathf.SmoothStep(0,1,u));yield return null;
            }
            if(sequence==dateSequence&&dateVisible)Hide();
        }
        public void Hide(){dateSequence++;showing=false;logo=false;dateVisible=false;if(date)date.gameObject.SetActive(false);if(root)root.gameObject.SetActive(false);if(bar)bar.gameObject.SetActive(true);if(title)title.color=CampaignInterfaceStyle.Ivory;if(kicker)kicker.color=CampaignInterfaceStyle.Gold;if(quote)quote.color=CampaignInterfaceStyle.Muted;if(studio)studio.color=CampaignInterfaceStyle.Gold;}
        // Four custom display glyphs. Heavy stems, angled shoulders, flared slab serifs and punched counters.
        static Vector2[] Contour(params float[] xy){var p=new Vector2[xy.Length/2];for(int i=0;i<p.Length;i++)p[i]=new Vector2(xy[i*2],xy[i*2+1]);return p;}
        static float SignedContour(Vector2 p,Vector2[] poly){
            bool inside=false;float d2=100f;
            for(int i=0,j=poly.Length-1;i<poly.Length;j=i++){
                Vector2 a=poly[j],b=poly[i],e=b-a;float u=Mathf.Clamp01(Vector2.Dot(p-a,e)/Mathf.Max(.000001f,e.sqrMagnitude));
                d2=Mathf.Min(d2,(p-a-e*u).sqrMagnitude);
                if((a.y>p.y)!=(b.y>p.y)&&p.x<(b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x)inside=!inside;
            }return Mathf.Sqrt(d2)*(inside?-1f:1f);
        }
        static Texture2D CreateWesternDate(){
            var glyphs=new Vector2[][][]{
                new[]{Contour(.12f,.04f,.88f,.04f,.88f,.20f,.66f,.20f,.66f,.94f,.48f,.94f,.12f,.75f,.12f,.58f,.36f,.69f,.36f,.20f,.12f,.20f)},
                new[]{Contour(.07f,.19f,.23f,.05f,.77f,.05f,.93f,.19f,.93f,.39f,.76f,.51f,.90f,.64f,.90f,.80f,.74f,.95f,.26f,.95f,.10f,.80f,.10f,.64f,.24f,.51f,.07f,.39f),
                    Contour(.37f,.62f,.63f,.62f,.69f,.69f,.69f,.77f,.62f,.83f,.38f,.83f,.31f,.77f,.31f,.69f),
                    Contour(.35f,.18f,.65f,.18f,.71f,.24f,.71f,.36f,.64f,.42f,.36f,.42f,.29f,.36f,.29f,.24f)},
                new[]{Contour(.08f,.61f,.25f,.47f,.68f,.47f,.68f,.28f,.60f,.20f,.16f,.20f,.16f,.05f,.76f,.05f,.93f,.21f,.93f,.79f,.76f,.95f,.25f,.95f,.08f,.79f),
                    Contour(.36f,.61f,.64f,.61f,.69f,.67f,.69f,.76f,.63f,.82f,.37f,.82f,.31f,.76f,.31f,.67f)},
                new[]{Contour(.07f,.21f,.23f,.05f,.77f,.05f,.93f,.21f,.93f,.79f,.77f,.95f,.23f,.95f,.07f,.79f),
                    Contour(.36f,.20f,.64f,.20f,.69f,.26f,.69f,.74f,.64f,.80f,.36f,.80f,.31f,.74f,.31f,.26f)}
            };
            const int width=768,height=256;var pixels=new Color32[width*height];
            Color low=new Color(.77f,.59f,.37f,1),high=new Color(1f,.94f,.80f,1),outline=new Color(.055f,.035f,.023f,1);
            for(int y=0;y<height;y++)for(int x=0;x<width;x++){
                float u=(x+.5f)/width,v=(y+.5f)/height,cell=(u-.045f)/.2275f;
                int digit=Mathf.FloorToInt(cell);if(digit<0||digit>3)continue;
                Vector2 q=new Vector2((cell-digit-.045f)/.91f,(v-.075f)/.85f);
                if(q.x<-.05f||q.x>1.05f||q.y<-.05f||q.y>1.05f)continue;
                var shapes=glyphs[digit];float sd=SignedContour(q,shapes[0]);for(int k=1;k<shapes.Length;k++)sd=Mathf.Max(sd,-SignedContour(q,shapes[k]));
                float opacity=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.016f,.026f,sd));
                if(opacity<=0)continue;
                float fill=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.012f,.004f,sd));
                float grain=Mathf.Sin((x*12.9898f+y*78.233f))*Mathf.Sin(x*.61f-y*1.7f);
                Color color=Color.Lerp(outline,Color.Lerp(low,high,Mathf.SmoothStep(0,1,v))*(.985f+grain*.015f),fill);
                color.a=opacity;pixels[y*width+x]=color;
            }
            var texture=new Texture2D(width,height,TextureFormat.RGBA32,true,false){name="Original Western 1890 lettering",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
            texture.SetPixels32(pixels);texture.Apply(true,true);return texture;
        }
        void LateUpdate(){if(!showing||!root||!head)return;if(ink&&font&&ink.mainTexture!=font.material.mainTexture)ink.mainTexture=font.material.mainTexture;
            if(dateVisible){AnchorDate();return;}
            Vector3 toward=Vector3.ProjectOnPlane(root.position-head.position,Vector3.up),look=Vector3.ProjectOnPlane(head.forward,Vector3.up);if(toward.magnitude<.8f||toward.magnitude>2.7f||Vector3.Angle(toward,look)>70f)Anchor();
            if(!logo&&!dateVisible&&Application.isFocused&&Time.unscaledTime>=nextTip){nextTip=Time.unscaledTime+4;tipIndex=(tipIndex+1)%tips.Length;tip.text=tips[tipIndex];if(progress>.3f&&progress<1)quote.text=quotes[tipIndex%quotes.Length];}
        }
        void OnDestroy(){if(root)Destroy(root.gameObject);if(paper)Destroy(paper);if(ink)Destroy(ink);if(solid)Destroy(solid);if(dateMaterial)Destroy(dateMaterial);if(dateTexture)Destroy(dateTexture);}
    }
}
