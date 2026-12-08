using UnityEngine;
namespace EuphoriaVR {
    // One cinematic state owner. No camera transform, FOV or tracking manipulation.
    [DefaultExecutionOrder(80)]
    public sealed class CampaignStrikeFocus : MonoBehaviour {
        public static int Mode=>Mathf.Clamp(PlayerPrefs.GetInt("Euphoria.StrikeFocus",2),0,2);
        public static string Label=>Mode==0?"OFF":Mode==1?"REDUCED":"FULL";
        public static void Cycle(){PlayerPrefs.SetInt("Euphoria.StrikeFocus",(Mode+1)%3);PlayerPrefs.Save();}
        const int EchoCount=6;
        const float Cooldown=5.5f, MaximumRealTime=1.10f;
        CampaignChapter chapter;CampaignOpponent attacker,lastAttacker;int sequence=-1;
        float started,nextAllowed,nextEcho,weight,releaseStart=-1,releaseWeight;bool active;
        Vector3 initialHead,initialAim,initialFist,lastEcho;bool echoReady;
        Mesh fallbackEcho;
        readonly Renderer[] echoes=new Renderer[EchoCount];
        readonly float[] echoBirth=new float[EchoCount];int cursor;
        Material echoMaterial;MaterialPropertyBlock block;AudioSource sound;
        AudioClip heartbeat,whoosh;AudioLowPassFilter[] filters;
        public bool Active=>active;
        public void Setup(CampaignChapter owner,params GameObject[] audioBeds){
            chapter=owner;block=new MaterialPropertyBlock();
            filters=new AudioLowPassFilter[audioBeds.Length];
            for(int i=0;i<audioBeds.Length;i++){if(!audioBeds[i])continue;filters[i]=audioBeds[i].AddComponent<AudioLowPassFilter>();filters[i].cutoffFrequency=22000;filters[i].enabled=false;}
            var shader=Resources.Load<Shader>("CampaignStrikeEcho");
            if(shader&&shader.isSupported){
                echoMaterial=new Material(shader);
                for(int i=0;i<EchoCount;i++){var g=GameObject.CreatePrimitive(PrimitiveType.Sphere);g.name="Strike focus / fist echo "+i;g.transform.SetParent(transform,false);var collider=g.GetComponent<Collider>();collider.enabled=false;Destroy(collider);var r=g.GetComponent<Renderer>();r.sharedMaterial=echoMaterial;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;r.enabled=false;echoes[i]=r;if(!fallbackEcho)fallbackEcho=g.GetComponent<MeshFilter>().sharedMesh;}
            }
            var audioRoot=new GameObject("Strike focus / original audio");audioRoot.transform.SetParent(transform,false);sound=audioRoot.AddComponent<AudioSource>();sound.spatialBlend=0;sound.playOnAwake=false;
            heartbeat=MakeSound(true);whoosh=MakeSound(false);Shader.SetGlobalFloat("_StrikeFocus",0);
        }
        static AudioClip MakeSound(bool beat){
            const int rate=22050;int n=(int)(rate*(beat?.62f:.25f));var data=new float[n];uint seed=791;float smooth=0;
            for(int i=0;i<n;i++){float t=i/(float)rate;seed=1664525u*seed+1013904223u;float noise=(seed>>8)/16777215f*2-1;smooth=Mathf.Lerp(smooth,noise,.13f);
                if(beat){float a=Mathf.Exp(-t*24)*Mathf.Sin(t*380);float u=t-.17f;float b=u>0?Mathf.Exp(-u*28)*Mathf.Sin(u*310):0;data[i]=(a+b*.65f)*.34f*Mathf.Min(1,t*110);}
                else data[i]=smooth*Mathf.Sin(Mathf.PI*t/.25f)*.40f;
            }
            var clip=AudioClip.Create(beat?"Original focus heartbeat":"Original focus release",n,1,rate,false);clip.SetData(data,0);return clip;
        }
        bool Valid=>chapter&&chapter.Player&&chapter.State==CampaignChapter.Phase.Fight&&!chapter.IsTransitioning&&!chapter.DialogueActive&&!chapter.Player.MenuOpen&&chapter.Player.HeadReady&&Application.isFocused&&Mode>0&&!chapter.Player.SlowActive;
        public void TryBegin(CampaignOpponent enemy){
            if(active||releaseStart>=0||!Valid||!enemy||!enemy.FocusMajor||!enemy.FocusCommitted||!enemy.FocusHand||(lastAttacker==enemy&&enemy.FocusSequence==sequence)||Time.unscaledTime<nextAllowed)return;
            Vector3 eye=chapter.Player.HeadTransform.position;
            Vector3 toward=enemy.FocusHand.position-eye;
            if(toward.sqrMagnitude>1.35f||Vector3.Dot(chapter.Player.HeadTransform.forward,toward.normalized)<.10f)return;
            if(Vector3.Distance(eye-Vector3.up*.26f,enemy.FocusTarget)>.48f)return;
            attacker=lastAttacker=enemy;sequence=enemy.FocusSequence;started=Time.unscaledTime;initialHead=eye;initialAim=enemy.FocusTarget;initialFist=enemy.FocusHand.position;active=true;weight=0;nextEcho=started;echoReady=false;cursor=0;
            nextAllowed=started+Cooldown;
            if(sound&&heartbeat){sound.Stop();sound.PlayOneShot(heartbeat,.42f);}
        }
        public void Contact(CampaignOpponent enemy,bool cleanHit){if(active&&attacker==enemy)Finish(cleanHit?0:1);}
        public void Interrupted(CampaignOpponent enemy){if(active&&attacker==enemy)Finish(0);}
        public static bool MeaningfulAvoid(Vector3 initial,Vector3 now,Vector3 aim,Vector3 fist){
            Vector3 movement=now-initial,path=aim-fist;
            if(movement.sqrMagnitude<.0324f||movement.sqrMagnitude>1f||path.sqrMagnitude<.001f)return false;
            Vector3 direction=path.normalized;
            return Vector3.Dot(movement,direction)>.18f||Vector3.ProjectOnPlane(movement,direction).magnitude>.18f;
        }
        public void Abort(){
            if(!active&&releaseStart<0&&weight<=0)return;
            active=false;releaseStart=-1;weight=0;attacker=null;echoReady=false;Shader.SetGlobalFloat("_StrikeFocus",0);
            if(chapter&&chapter.Player)chapter.Player.SetStrikeFocusScale(1);
            if(sound)sound.Stop();ApplyAudio(0);
            for(int i=0;i<EchoCount;i++)if(echoes[i])echoes[i].enabled=false;
        }
        void Finish(int outcome){
            if(!active)return;active=false;releaseStart=Time.unscaledTime;releaseWeight=weight;
            // Clean contact restores simulation immediately; successful avoidance uses the same snappy release.
            if(chapter&&chapter.Player)chapter.Player.SetStrikeFocusScale(1);
            if(sound){sound.Stop();if(outcome>0&&whoosh)sound.PlayOneShot(whoosh,.55f);}
            if(outcome>0&&attacker)attacker.RewardFocusEscape();
        }
        void ApplyAudio(float amount){if(filters==null)return;foreach(var filter in filters)if(filter){filter.enabled=amount>.01f;filter.cutoffFrequency=Mathf.Lerp(22000,850,amount);}}
        void Update(){
            if(!active&&releaseStart<0)return;
            if(!Valid){Abort();return;}
            float now=Time.unscaledTime;
            if(active){
                if(!attacker||!attacker.FocusHand){Abort();return;}
                float age=now-started;
                bool avoided=MeaningfulAvoid(initialHead,chapter.Player.HeadTransform.position,initialAim,initialFist);
                // Only reward a miss after the physical contact window closes.
                if(!attacker.FocusCommitted)Finish(attacker.FocusPastPeak&&avoided?1:0);
                else if(age>=MaximumRealTime)Finish(0);
                else{
                    weight=Mathf.SmoothStep(0,1,age/.12f)*(Mode==1?.55f:1f);
                    chapter.Player.SetStrikeFocusScale(Mathf.Lerp(1,.48f,weight));
                    Vector3 fist=attacker.FocusHand.position;Vector3 elbow=attacker.FocusForearm?attacker.FocusForearm.position:fist;
                    Shader.SetGlobalVector("_StrikeFist",fist);Shader.SetGlobalVector("_StrikeElbow",elbow);Shader.SetGlobalVector("_StrikeView",chapter.Player.HeadTransform.forward);
                    if(Mode==2&&now>=nextEcho&&(!echoReady||Vector3.Distance(fist,lastEcho)>.035f)){
                        var r=echoes[cursor];if(r){r.transform.SetPositionAndRotation(fist,attacker.FocusHand.rotation);var silhouette=attacker.FocusHandMesh;r.GetComponent<MeshFilter>().sharedMesh=silhouette?silhouette:fallbackEcho;r.transform.localScale=silhouette?Vector3.one:new Vector3(.105f,.14f,.105f);r.enabled=true;echoBirth[cursor]=now;cursor=(cursor+1)%EchoCount;}
                        lastEcho=fist;echoReady=true;nextEcho=now+.065f;
                    }
                }
            }
            if(releaseStart>=0){float u=Mathf.Clamp01((now-releaseStart)/.16f);weight=releaseWeight*Mathf.SmoothStep(1,0,u);if(u>=1){Abort();return;}}
            Shader.SetGlobalFloat("_StrikeFocus",weight);ApplyAudio(weight);
            for(int i=0;i<EchoCount;i++){var r=echoes[i];if(!r||!r.enabled)continue;float age=now-echoBirth[i];float alpha=(1-Mathf.Clamp01(age/.31f))*weight*.42f;if(alpha<.015f){r.enabled=false;continue;}block.SetColor("_Color",new Color(1,.80f,.12f,alpha));r.SetPropertyBlock(block);}
        }
        void OnApplicationFocus(bool value){if(!value)Abort();}
        void OnDisable(){Abort();}
        void OnDestroy(){Abort();if(echoMaterial)Destroy(echoMaterial);if(heartbeat)Destroy(heartbeat);if(whoosh)Destroy(whoosh);}
    }
}
