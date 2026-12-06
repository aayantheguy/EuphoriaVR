using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace EuphoriaVR {
    // One chapter, one state owner. Essential props and AI are rebuilt at checkpoints.
    public sealed class CampaignChapter : MonoBehaviour {
        public enum Phase { Menu, Arrival, Signing, Registered, Flashback, Approach, Argument, Fight, Retrieve, Escape, Complete, Failed }
        public Phase State {get;private set;}=Phase.Menu;
        public EuphoriaQuestPlayer Player {get;private set;}
        public CampaignPerformance Performance {get;private set;}
        public bool IsTransitioning=>transition;
        public bool Captions=>PlayerPrefs.GetInt("Euphoria.CampaignCaptions",1)!=0;
        public void ToggleCaptions(){PlayerPrefs.SetInt("Euphoria.CampaignCaptions",Captions?0:1);PlayerPrefs.Save();if(!Captions&&subtitle)subtitle.text="";}
        public bool Transitioning=>transition;
        public bool FrontierActive=>world&&world.FrontierActive;
        public bool IsMenu => State==Phase.Menu||State==Phase.Complete||State==Phase.Failed;
        public bool HasContinue=>PlayerPrefs.GetInt("Euphoria.Chapter1Checkpoint",0)>0;
        public bool FlashbackUnlocked=>PlayerPrefs.GetInt("Euphoria.Chapter1Flashback",0)>0;
        public bool ChapterComplete=>PlayerPrefs.GetInt("Euphoria.Chapter1Complete",0)>0;
        public void ContinueChapter(){if(!transition&&HasContinue)StartCoroutine(StartFrom(PlayerPrefs.GetInt("Euphoria.Chapter1Checkpoint",0)==2));}
        public void ReplayFlashback(){if(!transition&&FlashbackUnlocked)StartCoroutine(StartFrom(true));}
        public float MusicVolume=>PlayerPrefs.GetFloat("Euphoria.MenuMusic",.65f);
        public void CycleMusic(){float v=MusicVolume;PlayerPrefs.SetFloat("Euphoria.MenuMusic",v>=.99f?0:Mathf.Min(1,v+.25f));PlayerPrefs.Save();}
        public void MenuSound(bool select){if(menuSound&&uiTick){menuSound.pitch=select?.88f:1.28f;menuSound.PlayOneShot(uiTick,select?.48f:.17f);}}
        public string Objective {get;private set;}="Chapter I • A borrowed future";
        public float PlayerHealth {get;private set;}=1;
        CampaignWorld world;CampaignWriting writing;CampaignOpponent opponent;CampaignDialogue dialogue;
        public bool DialogueActive=>dialogue&&dialogue.Active;
        public CampaignStrikeFocus StrikeFocus {get;private set;}
        bool signingReminder,fightBark,lawSecondLine,purseReminder;float fightDelay;
        string activeCaption="";
        Rigidbody bag,beltAnchor;CampaignPencilGrip purseGrip;EuphoriaRig rig;EuphoriaGrab[] hands;
        Transform[] law=new Transform[2];readonly Vector3[] lawGoals=new Vector3[2];float lawPathAt;bool bagDetached,everHeld,checkpointAlley,transition,initialMenu;
        float stateAt,nextShot,damageAt,subtitleUntil,exposure,escapeStarted,bagRecoveryAt;
        Vector3 bagGrabStart;EuphoriaGrab lastHolder;
        TextMesh subtitle,overlayText,titleKicker,titleDate,objectiveHud,healthHud;Renderer overlay;Material fadeMaterial,titleMaterial;GameObject overlayRoot;
        AudioSource cinematicCue;
        AudioSource ambience,cues,punchCues,music,menuSound,footsteps,areaAmbience;AudioClip wind,shot,hit,sting,uiTick,coastBed,townBed;readonly AudioClip[] dirtSteps=new AudioClip[3],woodSteps=new AudioClip[3];
        ParticleSystem dustPool;Material dustMaterial;Vector3 lastStepPosition;float stepTravel;int stepIndex;readonly List<AudioClip> clips=new();
        readonly Color ink=new Color(.98f,.86f,.65f);
        public void Setup(EuphoriaQuestPlayer player){
            Player=player;Performance=gameObject.AddComponent<CampaignPerformance>();hands=player.CampaignHands;
            BuildAudio();StrikeFocus=gameObject.AddComponent<CampaignStrikeFocus>();StrikeFocus.Setup(this,ambience.gameObject,areaAmbience.gameObject,footsteps.gameObject);BuildOverlay();dialogue=gameObject.AddComponent<CampaignDialogue>();dialogue.Setup(player,this);LoadArea(false,true);Enter(Phase.Menu,"CHAPTER I  •  A BORROWED FUTURE");
        }
        void Enter(Phase next,string objective){
            State=next;stateAt=Time.unscaledTime;Objective=objective;
        }
        float Age=>Time.unscaledTime-stateAt;
        bool Paused=>!Player||Player.MenuOpen||!Player.HeadReady||!Application.isFocused;
        Vector3 Head=>Player.HeadTransform.position;
        void Update(){
            if(!Player||!world)return;
            if(areaAmbience)areaAmbience.volume=Mathf.MoveTowards(areaAmbience.volume,transition?0:.14f,Time.unscaledDeltaTime*.20f);
            if(music){float target=(IsMenu&&!transition)?MusicVolume*.24f:0;music.volume=Mathf.MoveTowards(music.volume,target,Time.unscaledDeltaTime*.24f);}
            if(subtitle){string visible=Captions&&!Paused&&!transition&&!DialogueActive&&Time.unscaledTime<subtitleUntil?activeCaption:"";if(subtitle.text!=visible)subtitle.text=visible;}
            UpdateFrontierHud();
            if(transition)return;
            if(DialogueActive){stateAt+=Time.unscaledDeltaTime;lastStepPosition=Head;stepTravel=0;return;}
            if(!initialMenu&&Player.HeadReady){initialMenu=true;if(IsMenu&&!Player.MenuOpen)Player.OpenCampaignMenu();}
            if(Paused){foreach(var deputy in law)if(deputy){var actor=deputy.GetComponent<CampaignTownMotion>();if(actor)actor.StopPursuit();}lastStepPosition=Head;stepTravel=0;stateAt+=Time.unscaledDeltaTime;if(State==Phase.Escape){escapeStarted+=Time.unscaledDeltaTime;nextShot+=Time.unscaledDeltaTime;}return;}
            if(IsMenu){if(!Player.MenuOpen&&Age>1f)Player.OpenCampaignMenu();return;}
            UpdateFootsteps();
            if(Head.y<CampaignWorld.FrontierHeight(Head.x,Head.z)-.25f||!CampaignWorld.FrontierContains(Head,1.0f)){RestartCheckpoint();return;}
            if(State==Phase.Arrival&&Head.z>3.45f&&Head.z<4.9f&&Mathf.Abs(Head.x)<1.5f){
                Enter(Phase.Signing,"Sign the registration document");
                dialogue.Open("Race clerk","Twelve hundred dollars, and a name for the record.\nYou have come to enter the race?",new[]{
                    "Where does the race end?","What happens to the winner?","I'm ready to sign."
                },RegistrationReply,world.OfficerHead);if(world.OfficerHead){var clerk=world.OfficerHead.parent.GetComponent<CampaignTownMotion>();if(clerk)clerk.SpeakFor(4.5f);}
            }
            if(State==Phase.Signing&&writing&&!writing.Signed&&!signingReminder&&Age>20f&&!Held(writing.Pencil)&&Head.z>3.5f&&Head.z<5f&&Mathf.Abs(Head.x)<1.5f){signingReminder=true;Say("Clerk: On the line at the bottom, if you please.",4.5f);}
            if(State==Phase.Signing&&writing&&writing.Signed&&Time.unscaledTime-writing.LastMark>.85f&&!Held(writing.Pencil)){
                writing.Stamp();world.IssueEntryItems();Enter(Phase.Registered,"Leave the entry office");
                Say("Clerk: Number B-637. Keep that medal. I hope to see you in New York.",5.5f);cues.PlayOneShot(sting,.45f);
            }
            if(State==Phase.Registered&&Age>1.5f&&Head.z<2.85f){StartCoroutine(Flashback());return;}
            if(State==Phase.Approach&&rig&&Vector3.Distance(new Vector3(Head.x,0,Head.z),new Vector3(rig.pelvis.position.x,0,rig.pelvis.position.z))<2.6f){
                Enter(Phase.Argument,"Speak with the stranger");
                dialogue.Open("Stranger","Hold a moment. This is my stretch of road.\nA man has to pay his way around here.",new[]{
                    "I'm just passing through.","How much are you asking?","Get out of my way."
                },StrangerReply,rig.transform.Find("Head"));opponent.SpeakFor(4.5f);
            }
            if(State==Phase.Argument&&rig&&opponent){
                bool provoked=rig.GrabCount>0||rig.Condition.Severity>.09f;
                bool passing=Head.z>rig.pelvis.position.z+.50f;
                if(provoked||passing||Age>=fightDelay)BeginFight(provoked?"So that's how it is!":passing?"Not so fast.":"Well then. Show me what you've got.");
            }
            if(State==Phase.Approach||State==Phase.Argument||State==Phase.Fight){
                // No bypass of the objective, but allow the player to walk around the encounter.
                if(!rig||!opponent||rig.pelvis.position.y<-.4f){RestartCheckpoint();return;}
                if(State==Phase.Approach&&rig&&opponent&&(rig.GrabCount>0||rig.Condition.Severity>.09f)){BeginFight("You picked the wrong man.");}
            }
            if(State==Phase.Fight&&rig&&!rig.Condition.Incapacitated&&!fightBark&&rig.Condition.Severity>.40f&&Time.unscaledTime>subtitleUntil){fightBark=true;Say("Stranger: Damn you... I thought you were an easy mark.",3.8f);}
            if(State==Phase.Fight&&rig&&rig.Condition.Incapacitated){
                if(purseGrip)purseGrip.InteractionLocked=false;
                opponent.Hostile=false;rig.Balance.AutoGetUp=false;rig.Condition.LockDown();Enter(Phase.Retrieve,"Take the leather purse");Player.SetCampaignBounds(CampaignWorld.FrontierBounds);Say("Stranger: All right... enough!",2.6f);
            }
            if(bag)UpdateBag();
            if(State==Phase.Retrieve&&bagDetached&&Held(bag)){
                if(opponent)opponent.Hostile=false;
                everHeld=true;Enter(Phase.Escape,"Reach the north railway exit with the purse");escapeStarted=Time.unscaledTime;nextShot=Time.unscaledTime+1.5f;
                SpawnLaw();Say("Deputy: You there! Stop where you are!",3.5f);
            }
            if(State==Phase.Escape)UpdateEscape();
            if(transition)return;
            if(PlayerHealth<=0&&State!=Phase.Failed){StartCoroutine(Finish(false));}
        }
        void RegistrationReply(int index){
            if(State!=Phase.Signing)return;stateAt=Time.unscaledTime;
            string[] responses={"Clerk: New York. Coast to coast, by horseback. We set out on the twenty-fifth.","Clerk: Fifty million dollars. But getting to New York is another matter.","Clerk: Very good. The pencil is beside the register."};
            Say(responses[Mathf.Clamp(index,0,2)],5.5f);if(writing){writing.Present();if(world&&world.OfficerHead){var clerk=world.OfficerHead.parent.GetComponent<CampaignTownMotion>();if(clerk)clerk.PresentAt(new Vector3(.24f,1.10f,5.21f));}}
        }
        void StrangerReply(int index){
            if(State!=Phase.Argument||!rig||!opponent)return;
            stateAt=Time.unscaledTime;
            string[] responses={"Stranger: That is what they all say. Nobody passes for nothing.","Stranger: Everything in your pockets. Do I look like a man who bargains?","Stranger: A sharp tongue. Let us see if your fists are as quick."};
            fightDelay=index==0?5.5f:index==1?4.5f:3.6f;
            Say(responses[Mathf.Clamp(index,0,2)],fightDelay);
        }
        void BeginFight(string line){if(!opponent)return;Enter(Phase.Fight,"Defend yourself");opponent.Hostile=true;opponent.EnterPhysics();Say("Stranger: "+line,2.6f);}
        public bool Held(Rigidbody b)=>Holder(b)!=null;
        EuphoriaGrab Holder(Rigidbody b){if(b&&hands!=null)foreach(var h in hands)if(h&&h.HeldBody==b)return h;return null;}
        void FixedUpdate(){if(beltAnchor&&Player&&Player.HeadReady){beltAnchor.MovePosition(BeltPoint());}}
        Vector3 BeltPoint(){Vector3 side=Vector3.ProjectOnPlane(Player.HeadTransform.right,Vector3.up).normalized;return Head+side*.27f-Vector3.up*.72f-Vector3.ProjectOnPlane(Player.HeadTransform.forward,Vector3.up).normalized*.055f;}
        void UpdateBag(){
            var holder=Holder(bag);
            bagDetached=purseGrip&&purseGrip.Detached;
            if(!holder&&lastHolder&&bagDetached&&State==Phase.Escape&&beltAnchor&&Vector3.Distance(bag.position,BeltPoint())<.24f){
                purseGrip.Stow(beltAnchor.transform,Vector3.zero);
            }
            lastHolder=holder;
            // The expanded town has legitimate side routes. Do not recall a bag merely
            // because it left the old two-metre alley. Only recover a lost prop.
            if(!holder&&bagDetached&&purseGrip&&!purseGrip.Stowed&&Time.unscaledTime>=bagRecoveryAt){
                Vector3 p=bag.position;
                if(float.IsNaN(p.sqrMagnitude)||float.IsInfinity(p.sqrMagnitude)||p.y<CampaignWorld.FrontierHeight(p.x,p.z)-.25f||!CampaignWorld.FrontierContains(p,.25f)){
                    bagRecoveryAt=Time.unscaledTime+.30f;
                    TryRestoreBag();
                }
            }
        }
        // Seek a real nearby floor surface with clear access rather than placing a
        // mission-critical object at an arbitrary coordinate inside a wall.
        bool TryRestoreBag(){
            if(!bag||bag.isKinematic)return false;
            Vector3 front=Vector3.ProjectOnPlane(Player.HeadTransform.forward,Vector3.up).normalized;
            if(front.sqrMagnitude<.01f)front=Vector3.forward;
            Vector3 side=Vector3.Cross(Vector3.up,front);
            int mask=~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer));
            Vector3 origin=Head;
            foreach(Vector3 direction in new[]{front,side,-side,-front}){
                Vector3 probe=origin+direction*.55f;
                if(!CampaignWorld.FrontierContains(probe,-.3f))continue;
                if(!Physics.Raycast(probe,Vector3.down,out var ground,2.8f,mask,QueryTriggerInteraction.Ignore)||ground.rigidbody||ground.normal.y<.65f)continue;
                Vector3 p=ground.point+Vector3.up*.14f;
                if(Physics.CheckSphere(p,.102f,mask,QueryTriggerInteraction.Ignore))continue;
                Vector3 reach=p-origin;if(reach.sqrMagnitude<.001f||Physics.Raycast(origin,reach.normalized,out _,Mathf.Max(0,reach.magnitude-.12f),mask,QueryTriggerInteraction.Ignore))continue;
                bag.position=p;bag.rotation=Quaternion.identity;bag.linearVelocity=Vector3.zero;bag.angularVelocity=Vector3.zero;return true;
            }
            return false;
        }
        void SpawnLaw(){
            for(int i=0;i<2;i++){
                Vector3 start=CampaignWorld.FrontierPoint(i==0?"deputy_a":"deputy_b");
                var h=world.Person(start,new Color(.20f,.25f,.29f),true,"Deputy");law[i]=h.parent;
                bool continuous=law[i].GetComponent<CampaignTownMotion>().Continuous;law[i].rotation=Quaternion.LookRotation(continuous?Vector3.forward:Vector3.back);
                var cast=law[i].GetComponentInChildren<EuphoriaSmoothHuman>();if(!cast||!cast.IsApprovedCast)CampaignWorld.Visual(law[i],PrimitiveType.Sphere,"Badge",new Vector3(-.13f,1.34f,continuous?.14f:-.14f),Vector3.one*.048f,world.Gold,Quaternion.identity);
            }
        }
        void UpdateEscape(){
            float elapsed=Time.unscaledTime-escapeStarted;
            if(!lawSecondLine&&elapsed>7f&&Time.unscaledTime>subtitleUntil){lawSecondLine=true;Say("Deputy: He's making for the main street!",3f);}
            if(!law[0]||!law[1]){if(law[0])Destroy(law[0].gameObject);if(law[1])Destroy(law[1].gameObject);SpawnLaw();}
            for(int i=0;i<law.Length;i++)if(law[i]){
                if(Time.unscaledTime>=lawPathAt)lawGoals[i]=CampaignWorld.FrontierPursuitGoal(law[i].position,Head);
                var actor=law[i].GetComponent<CampaignTownMotion>();if(actor)actor.Pursue(lawGoals[i],1.40f+i*.12f);
            }
            if(Time.unscaledTime>=lawPathAt)lawPathAt=Time.unscaledTime+.4f;
            if(Time.unscaledTime>=nextShot&&elapsed>2f){
                nextShot=Time.unscaledTime+1.25f;int i=(Mathf.FloorToInt(elapsed)%2);if(law[i]){
                    cues.transform.position=law[i].position+Vector3.up*1.2f;cues.PlayOneShot(shot,.65f);
                    Vector3 origin=law[i].position+Vector3.up*1.2f;Vector3 target=Head+new Vector3(i==0?-1.0f:1.0f,-.18f,.4f);
                    if(Physics.Raycast(origin,(target-origin).normalized,out var impact,20f,~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer)),QueryTriggerInteraction.Ignore))Dust(impact.point);
                    // Fictional exposure model: only sustained, unobstructed proximity costs health.
                    Vector3 d=Head-origin;if(d.magnitude<7&&!Physics.Raycast(origin,d.normalized,d.magnitude-.3f,~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer)),QueryTriggerInteraction.Ignore))exposure+=.22f;else exposure=Mathf.Max(0,exposure-.18f);
                    if(exposure>1f){PlayerHealth=Mathf.Max(0,PlayerHealth-.15f);exposure=.55f;}
                }
            }
            var exit=CampaignWorld.FrontierPoint("escape");
            if(Head.z>exit.z-1.0f&&Mathf.Abs(Head.x-exit.x)<3.25f){
                if(everHeld&&bag&&Vector3.Distance(bag.position,Head)<1.25f&&(Held(bag)||(purseGrip&&purseGrip.Stowed)))StartCoroutine(Finish(true));
                else if(!purseReminder&&Time.unscaledTime>subtitleUntil){purseReminder=true;Say("The purse is still behind you.",2.5f);}
            }
        }
        public void PlayPunchCue(Vector3 point,float strength){
            if(Paused||transition||!punchCues||!hit)return;
            punchCues.transform.position=point;punchCues.pitch=Mathf.Lerp(1.16f,.78f,Mathf.InverseLerp(1.5f,8f,strength));punchCues.PlayOneShot(hit,Mathf.Lerp(.32f,.86f,Mathf.InverseLerp(1.5f,8f,strength)));
        }
        void BuildDust(){
            var g=new GameObject("Reusable dust emitter");g.transform.SetParent(transform,false);dustPool=g.AddComponent<ParticleSystem>();dustPool.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=dustPool.main;main.loop=false;main.playOnAwake=false;main.duration=.5f;main.startLifetime=new ParticleSystem.MinMaxCurve(.25f,.55f);main.startSpeed=new ParticleSystem.MinMaxCurve(.28f,.85f);main.startSize=new ParticleSystem.MinMaxCurve(.025f,.08f);main.startColor=new Color(.72f,.55f,.36f,.55f);main.maxParticles=36;main.simulationSpace=ParticleSystemSimulationSpace.World;
            var emission=dustPool.emission;emission.enabled=false;
            var shape=dustPool.shape;shape.enabled=false;
            var shader=Shader.Find("Particles/Standard Unlit");if(!shader)shader=Shader.Find("Sprites/Default");if(shader){dustMaterial=new Material(shader);dustPool.GetComponent<ParticleSystemRenderer>().sharedMaterial=dustMaterial;}
        }
        void Dust(Vector3 p){
            if(!dustPool)return;if(!dustPool.isPlaying)dustPool.Play();dustPool.transform.position=p+Vector3.up*.035f;dustPool.Emit(PlayerPrefs.GetInt("Euphoria.CampaignGraphics",1)==0?5:10);
        }
        void UpdateFootsteps(){
            Vector3 p=Head;Vector3 delta=Vector3.ProjectOnPlane(p-lastStepPosition,Vector3.up);lastStepPosition=p;
            if(delta.sqrMagnitude>.16f){stepTravel=0;return;}
            stepTravel+=delta.magnitude;if(stepTravel<.49f||delta.sqrMagnitude<.0000001f)return;stepTravel=0;
            bool inside=(int)State<=(int)Phase.Registered&&p.z>3.2f&&p.z<7.9f&&Mathf.Abs(p.x)<2.65f;
            footsteps.transform.position=p-Vector3.up*Mathf.Min(1.55f,p.y-.06f);
            var clips=inside?woodSteps:dirtSteps;var clip=clips[stepIndex++%clips.Length];
            footsteps.pitch=.92f+(stepIndex%3)*.055f;footsteps.PlayOneShot(clip,inside?.25f:.19f);
        }
        public void ReceiveHit(float severity){
            if(State!=Phase.Fight||Paused||Time.unscaledTime<damageAt)return;
            damageAt=Time.unscaledTime+.8f;PlayerHealth=Mathf.Clamp01(PlayerHealth-Mathf.Clamp(severity,.04f,.13f));
        }
        public void PreparePause(){
            if(State!=Phase.Escape||!bag||!purseGrip||!beltAnchor)return;
            var holder=Holder(bag);if(!holder)return;
            holder.Release();purseGrip.Stow(beltAnchor.transform,Vector3.zero);lastHolder=null;
        }
        public void BeginChapter(){if(!transition)StartCoroutine(StartFrom(false));}
        void SaveCheckpoint(bool alley){PlayerPrefs.SetInt("Euphoria.Chapter1Checkpoint",alley?2:1);if(alley)PlayerPrefs.SetInt("Euphoria.Chapter1Flashback",1);PlayerPrefs.Save();}
        public void RestartCheckpoint(){if(!transition)StartCoroutine(StartFrom(IsMenu?PlayerPrefs.GetInt("Euphoria.Chapter1Checkpoint",0)==2:checkpointAlley));}
        public void ReturnToMenu(){if(!transition)StartCoroutine(ToMenu());}
        IEnumerator ToMenu(){
            transition=true;Player.CloseMenu();yield return Fade(1,.5f);LoadArea(false,true);Enter(Phase.Menu,"CHAPTER I  •  A BORROWED FUTURE");checkpointAlley=false;yield return Fade(0,.45f);transition=false;Player.OpenCampaignMenu();
        }
        IEnumerator StartFrom(bool alley){
            transition=true;Player.CloseMenu();yield return Fade(1,.65f);SetTitle(alley?"CHAPTER I  /  A BORROWED FUTURE\nJUNE 1890":"CHAPTER I  /  A BORROWED FUTURE\nSAN DIEGO BEACH   •   SEPTEMBER 23, 1890");
            yield return null;LoadArea(alley);checkpointAlley=alley;SaveCheckpoint(alley);yield return null;if(cinematicCue)cinematicCue.PlayOneShot(sting,.45f);yield return TitleHold(alley?1.8f:3.0f);
            Enter(alley?Phase.Approach:Phase.Arrival,alley?"Follow the service lane north":"Follow the race boulevard to the entry office");SetTitle("");yield return Fade(0,.65f);transition=false;
        }
        IEnumerator Flashback(){
            transition=true;Player.ReleaseHands();Say("",0);yield return Fade(1,1.35f);SetTitle("THREE MONTHS EARLIER\nJUNE 1890");if(cinematicCue)cinematicCue.PlayOneShot(sting,.65f);yield return TitleHold(3.4f);
            LoadArea(true);checkpointAlley=true;SaveCheckpoint(true);Enter(Phase.Approach,"Follow the service lane north");yield return null;SetTitle("");yield return Fade(0,1.1f);transition=false;
        }
        IEnumerator Finish(bool success){
            transition=true;Player.ReleaseHands();Say("",0);yield return Fade(1,.9f);SetTitle(success?"CHAPTER I COMPLETE\nA BORROWED FUTURE":"CHECKPOINT FAILED");if(success){PlayerPrefs.SetInt("Euphoria.Chapter1Complete",1);PlayerPrefs.DeleteKey("Euphoria.Chapter1Checkpoint");PlayerPrefs.Save();}if(cinematicCue)cinematicCue.PlayOneShot(sting,.65f);
            yield return TitleHold(2.8f);LoadArea(false,true);SetTitle("");Enter(success?Phase.Complete:Phase.Failed,success?"The purse holds more than money.":"Try the checkpoint again.");yield return Fade(0,.5f);transition=false;Player.OpenCampaignMenu();
        }
        void LoadArea(bool alley,bool title=false){
            if(StrikeFocus)StrikeFocus.Abort();if(DialogueActive)dialogue.Cancel();activeCaption="";subtitleUntil=0;signingReminder=fightBark=lawSecondLine=purseReminder=false;fightDelay=6f;
            Player.ReleaseHands();Player.CancelSlow();if(dustPool)dustPool.Clear();stepTravel=0;if(world){world.gameObject.SetActive(false);Destroy(world.gameObject);}
            rig=null;writing=null;opponent=null;bag=null;purseGrip=null;beltAnchor=null;lastHolder=null;bagDetached=everHeld=false;bagRecoveryAt=0;exposure=0;PlayerHealth=1;damageAt=0;law=new Transform[2];lawPathAt=0;
            var root=new GameObject(title?"Title screen / Pacific overlook":alley?"Chapter I / Flashback town":"Chapter I / Registration square");root.transform.SetParent(transform,false);world=root.AddComponent<CampaignWorld>();world.Build(alley,title);
            if(areaAmbience){areaAmbience.Stop();areaAmbience.clip=alley?townBed:coastBed;areaAmbience.transform.position=alley?new Vector3(1,2.2f,10):new Vector3(-12,1,5);areaAmbience.volume=0;areaAmbience.Play();}
            Player.SetCampaignBounds(title?new Rect(-11,-5,22,21):CampaignWorld.FrontierBounds);Player.TeleportCampaign(title?Vector3.zero:CampaignWorld.FrontierPoint(alley?"flashback_spawn":"race_spawn"),Quaternion.identity);Player.SetCampaignOutfit(alley);lastStepPosition=Head;
            if(title){if(ambience){ambience.pitch=1.04f;ambience.volume=transition?0:.10f;}Physics.SyncTransforms();return;}
            world.TrackContact(Player.HeadTransform,.74f,.63f);
            if(!alley){
                var sheet=new GameObject("Secured registration document");sheet.transform.SetParent(root.transform,false);sheet.transform.position=new Vector3(-.10f,1.034f,4.83f);
                writing=sheet.AddComponent<CampaignWriting>();writing.Build(hands,new Vector3(.24f,1.055f,4.84f),world.Wood,world.Iron);
                
            }else{
                var npc=new GameObject("The stranger");npc.transform.SetParent(root.transform,false);rig=npc.AddComponent<EuphoriaRig>();rig.enableSelectiveSelfCollision=false;rig.muscleStrength=.95f;Vector3 anchorPoint=CampaignWorld.FrontierPoint("stranger");Vector3 feet=new Vector3(anchorPoint.x,EuphoriaRig.SpawnOriginY(anchorPoint.y),anchorPoint.z);rig.Build(feet,"Stranger");
                // Rotate all bodies together before simulation, retaining the existing local joint frames.
                var rot=Quaternion.Euler(0,180,0);foreach(var rb in npc.GetComponentsInChildren<Rigidbody>()){rb.position=feet+rot*(rb.position-feet);rb.rotation=rot*rb.rotation;}
                Physics.SyncTransforms();rig.ResumeMuscles();rig.Balance.AutoGetUp=true;
                var skin=rig.GetComponentInChildren<EuphoriaSmoothHuman>();if(skin)skin.SetWesternPalette(true,true);
                var headBone=rig.transform.Find("Head");if(headBone&&(!skin||!skin.IsApprovedCast)){
                    CampaignWorld.Visual(headBone,PrimitiveType.Cylinder,"Dusty hat brim",Vector3.up*.105f,new Vector3(.37f,.018f,.31f),world.Leather,Quaternion.identity);
                    CampaignWorld.Visual(headBone,PrimitiveType.Cylinder,"Hat crown",Vector3.up*.16f,new Vector3(.23f,.06f,.21f),world.Leather,Quaternion.identity);
                    CampaignWorld.Visual(headBone,PrimitiveType.Cylinder,"Hat band",Vector3.up*.125f,new Vector3(.24f,.015f,.22f),world.Dark,Quaternion.identity);
                }
                var anchor=new GameObject("Physical belt socket");anchor.transform.SetParent(root.transform,false);anchor.transform.position=BeltPoint();beltAnchor=anchor.AddComponent<Rigidbody>();beltAnchor.isKinematic=true;beltAnchor.useGravity=false;
                opponent=npc.AddComponent<CampaignOpponent>();opponent.Setup(this,rig);
                world.TrackContact(rig.pelvis.transform,1.0f,.76f);
                CreateBag();
            }
            Physics.SyncTransforms();if(ambience){ambience.pitch=alley?.78f:1.04f;ambience.volume=transition?0:(alley?.13f:.10f);}
        }
        void CreateBag(){
            var g=new GameObject("Stitched leather money purse");g.transform.SetParent(world.transform,false);g.transform.position=rig.pelvis.position+rig.pelvis.transform.right*.235f;g.transform.rotation=rig.pelvis.rotation;
            bag=g.AddComponent<Rigidbody>();bag.mass=.075f;bag.interpolation=RigidbodyInterpolation.Interpolate;bag.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;bag.maxDepenetrationVelocity=2;
            var c=g.AddComponent<BoxCollider>();c.size=new Vector3(.13f,.16f,.09f);
            CampaignWorld.Visual(g.transform,PrimitiveType.Sphere,"Leather pouch",Vector3.zero,new Vector3(.14f,.18f,.10f),world.Leather,Quaternion.identity);
            CampaignWorld.Visual(g.transform,PrimitiveType.Cylinder,"Drawstring",Vector3.up*.075f,new Vector3(.075f,.009f,.06f),world.Dark,Quaternion.identity);
            for(int i=0;i<7;i++)CampaignWorld.Visual(g.transform,PrimitiveType.Sphere,"Saddle stitch",new Vector3(-.045f+i*.015f,-.055f,-.041f),Vector3.one*.008f,world.Canvas,Quaternion.identity);
            CampaignApprovedArt.Dress(g.transform,"leather_mission_purse",Vector3.zero,new Vector3(.14f,.17f,.10f),Quaternion.identity);
            purseGrip=g.AddComponent<CampaignPencilGrip>();purseGrip.Purse=true;purseGrip.InteractionLocked=true;purseGrip.MountOn(rig.pelvis.transform,new Vector3(.235f,-.045f,0));
            foreach(var col in rig.GetComponentsInChildren<Collider>())Physics.IgnoreCollision(c,col,true);
            var proxy=FindAnyObjectByType<EuphoriaBodyProxy>();if(proxy){var pc=proxy.GetComponent<Collider>();if(pc)Physics.IgnoreCollision(c,pc,true);}
        }
        void BuildOverlay(){
            var h=Player.HeadTransform;overlayRoot=new GameObject("Comfort-safe transition overlay");overlayRoot.transform.SetParent(h,false);
            var q=GameObject.CreatePrimitive(PrimitiveType.Quad);q.name="Fade";q.transform.SetParent(overlayRoot.transform,false);q.transform.localPosition=new Vector3(0,0,.22f);q.transform.localScale=new Vector3(3,3,1);q.GetComponent<Collider>().enabled=false;Destroy(q.GetComponent<Collider>());
            fadeMaterial=new Material(Resources.Load<Shader>("CampaignFade"));overlay=q.GetComponent<Renderer>();overlay.sharedMaterial=fadeMaterial;overlay.enabled=false;
            overlayText=CampaignWorld.Text(overlayRoot.transform,"",new Vector3(0,0,.18f),.0017f,ink,Quaternion.identity);
            var fontRenderer=overlayText.GetComponent<Renderer>();titleMaterial=new Material(fontRenderer.sharedMaterial){renderQueue=4000};fontRenderer.sharedMaterial=titleMaterial;
            overlayText.fontStyle=FontStyle.Bold;
            titleKicker=CampaignWorld.Text(overlayRoot.transform,"",new Vector3(0,.028f,.18f),.00070f,new Color(.87f,.66f,.36f),Quaternion.identity);
            titleDate=CampaignWorld.Text(overlayRoot.transform,"",new Vector3(0,-.028f,.18f),.00076f,new Color(.87f,.84f,.76f),Quaternion.identity);
            titleKicker.GetComponent<Renderer>().sharedMaterial=titleMaterial;titleDate.GetComponent<Renderer>().sharedMaterial=titleMaterial;
            subtitle=CampaignWorld.Text(h,"",new Vector3(0,-.36f,1.55f),.0019f,new Color(.98f,.94f,.86f),Quaternion.identity);
            objectiveHud=CampaignWorld.Text(h,"",new Vector3(-.37f,.30f,1.65f),.00145f,new Color(.98f,.94f,.86f),Quaternion.identity);
            healthHud=CampaignWorld.Text(h,"",new Vector3(.38f,-.25f,1.65f),.00165f,new Color(.94f,.69f,.43f),Quaternion.identity);
        }
        void UpdateFrontierHud(){
            bool show=!IsMenu&&!Paused&&!transition&&!DialogueActive;
            string objective=show&&Age<6f?"CHAPTER I  /  OBJECTIVE\n"+CampaignDialogue.Wrap(Objective,36):"";
            string health=show&&(State==Phase.Fight||State==Phase.Escape||PlayerHealth<.35f)?"VITALITY  /  "+Mathf.RoundToInt(Mathf.Clamp01(PlayerHealth)*100)+"%":"";
            if(objectiveHud&&objectiveHud.text!=objective)objectiveHud.text=objective;
            if(healthHud&&healthHud.text!=health)healthHud.text=health;
        }
        void SetTitle(string s){
            if(!overlayText)return;string[] lines=(s??"").Split('\n');string main=lines[0],kicker="",date=lines.Length>1?lines[1]:"";
            const string prefix="CHAPTER I  /  ";if(main.StartsWith(prefix)){kicker="CHAPTER I";main=main.Substring(prefix.Length);}else if(main=="THREE MONTHS EARLIER")kicker="A BORROWED FUTURE";
            overlayText.text=main;titleKicker.text=kicker;titleDate.text=date;TitleOpacity(1);
        }
        void TitleOpacity(float a){if(overlayText)overlayText.color=new Color(.96f,.87f,.72f,a);if(titleKicker)titleKicker.color=new Color(.87f,.66f,.36f,a);if(titleDate)titleDate.color=new Color(.87f,.84f,.76f,a);}
        IEnumerator TitleHold(float duration){float t=0;TitleOpacity(0);while(t<duration){if(Application.isFocused)t+=Mathf.Min(Time.unscaledDeltaTime,.05f);float a=Mathf.Min(Mathf.Clamp01(t/.45f),Mathf.Clamp01((duration-t)/.45f));TitleOpacity(Mathf.SmoothStep(0,1,a));yield return null;}SetTitle("");}
        IEnumerator Fade(float target,float seconds){
            Player.SetCampaignLock(true);float initial=fadeMaterial.GetFloat("_Alpha");float elapsed=0;overlay.enabled=true;
            float startVolume=ambience?ambience.volume:0,endVolume=target>.5f?0:(ambience&&ambience.pitch<.9f?.13f:.10f);
            while(elapsed<seconds){if(Application.isFocused)elapsed+=Mathf.Min(Time.unscaledDeltaTime,.05f);float u=Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/Mathf.Max(.01f,seconds)));fadeMaterial.SetFloat("_Alpha",Mathf.Lerp(initial,target,u));if(ambience)ambience.volume=Mathf.Lerp(startVolume,endVolume,u);yield return null;}
            fadeMaterial.SetFloat("_Alpha",target);if(ambience)ambience.volume=endVolume;overlay.enabled=target>.001f;if(target==0)Player.SetCampaignLock(false);
        }
        void Say(string text,float duration){
            if(text.StartsWith("Clerk:")&&world&&world.OfficerHead){var actor=world.OfficerHead.parent.GetComponent<CampaignTownMotion>();if(actor)actor.SpeakFor(duration);}
            if(text.StartsWith("Stranger:")&&opponent)opponent.SpeakFor(duration);
            activeCaption=CampaignDialogue.Wrap(text.Replace("  •  ",": "),48);
            subtitleUntil=Time.unscaledTime+Mathf.Clamp(duration,0,7f);
            if(subtitle)subtitle.text=Captions&&!DialogueActive?activeCaption:"";
        }
        AudioClip Noise(string name,float duration,int mode){
            const int rate=22050;int n=Mathf.RoundToInt(duration*rate);var data=new float[n];uint seed=9051;float smooth=0;
            for(int i=0;i<n;i++){seed=1664525u*seed+1013904223u;float random=(seed>>8)/16777215f*2-1;float t=i/(float)rate;smooth=Mathf.Lerp(smooth,random,mode==0?.015f:.22f);
                data[i]=mode==0?smooth*.6f:mode==1?(random*.65f+Mathf.Sin(t*220)*.25f)*Mathf.Exp(-t*13):mode==2?(smooth*.7f+Mathf.Sin(t*380)*.2f)*Mathf.Exp(-t*28):(.18f*Mathf.Sin(t*2*Mathf.PI*110)+.10f*Mathf.Sin(t*2*Mathf.PI*164.81f))*Mathf.Sin(Mathf.PI*t/duration);}
            var clip=AudioClip.Create(name,n,1,rate,false);clip.SetData(data,0);clips.Add(clip);return clip;
        }
        AudioClip EnvironmentBed(bool coast){
            const int rate=22050;const int duration=18;var data=new float[rate*duration];uint seed=27491;float low=0,mid=0;
            for(int i=0;i<data.Length;i++){
                float t=i/(float)rate;seed=1664525u*seed+1013904223u;float noise=(seed>>8)/16777215f*2-1;low=Mathf.Lerp(low,noise,.0025f);mid=Mathf.Lerp(mid,noise,.045f);
                float cycle=Mathf.Sin(t*2*Mathf.PI/6),swell=.16f+.52f*Mathf.Pow(.5f+.5f*cycle,2);
                float edge=Mathf.Clamp01(Mathf.Min(t,duration-t)*2);
                if(coast)data[i]=(low*.38f+mid*swell*.45f+noise*.012f*swell)*edge;
                else{float creak=.5f+.5f*Mathf.Sin(t*2*Mathf.PI/4.5f);float pulse=Mathf.Repeat(t+.34f,3.6f);float hoof=Mathf.Exp(-pulse*22f)+.65f*Mathf.Exp(-Mathf.Abs(pulse-.20f)*26f);data[i]=(mid*.09f+low*.30f+Mathf.Sin(2*Mathf.PI*(126*t+2.1f*Mathf.Sin(t*1.9f)))*creak*.017f+hoof*(Mathf.Sin(t*2*Mathf.PI*81)*.045f+mid*.15f))*edge;}
            }
            var clip=AudioClip.Create(coast?"Pacific surf and breeze":"Street timber and distant hoofbeats",data.Length,1,rate,false);clip.SetData(data,0);clips.Add(clip);return clip;
        }
        AudioClip MenuTheme(){
            // Original quiet western-inspired plucked motif; no sampled or licensed music.
            const int rate=22050;const float duration=16f;var data=new float[(int)(duration*rate)];
            int[] melody={45,52,57,55,52,48,50,52,45,52,60,57,55,52,48,45};
            for(int i=0;i<data.Length;i++){
                float t=i/(float)rate;int beat=Mathf.Min(15,(int)t);float age=t-beat;float f=440*Mathf.Pow(2,(melody[beat]-69)/12f);
                float env=(1-Mathf.Exp(-age*85))*Mathf.Exp(-age*3.4f);
                float note=(Mathf.Sin(2*Mathf.PI*f*age)+.33f*Mathf.Sin(2*Mathf.PI*f*2*age)+.12f*Mathf.Sin(2*Mathf.PI*f*3.01f*age))*env;
                float bass=Mathf.Sin(2*Mathf.PI*55*t)*.12f+Mathf.Sin(2*Mathf.PI*82.5f*t)*.08f;
                float fade=Mathf.Clamp01(Mathf.Min(t,duration-t)*3);
                data[i]=(.22f*note+bass)*fade;
            }
            var clip=AudioClip.Create("Original coastal western theme",data.Length,1,rate,false);clip.SetData(data,0);clips.Add(clip);return clip;
        }
        AudioClip StepClip(bool wood,int variant){
            const int rate=22050;int count=(int)(rate*.23f);var samples=new float[count];uint seed=(uint)(811+variant*247);float low=0;
            for(int i=0;i<count;i++){
                seed=1664525u*seed+1013904223u;float noise=(seed>>8)/16777215f*2-1,t=i/(float)rate;low=Mathf.Lerp(low,noise,.09f);
                float env=(1-Mathf.Exp(-t*200))*Mathf.Exp(-t*(wood?24:19));
                float thump=Mathf.Sin(t*2*Mathf.PI*(wood?94+variant*12:62+variant*8))*Mathf.Exp(-t*28);
                samples[i]=env*(low*.55f+noise*(wood?.10f:.28f))+.21f*thump;
            }
            var clip=AudioClip.Create((wood?"Boardwalk":"Dust")+" step "+variant,count,1,rate,false);clip.SetData(samples,0);clips.Add(clip);return clip;
        }
        void BuildAudio(){
            wind=Noise("Desert wind",8,0);shot=Noise("Western cinematic report",.7f,1);hit=Noise("Leather and wood impact",.25f,2);sting=Noise("Original minor chord",2,3);
            AudioListener.volume=Mathf.Clamp01(PlayerPrefs.GetFloat("Euphoria.MasterVolume",1));
            ambience=gameObject.AddComponent<AudioSource>();ambience.clip=wind;ambience.loop=true;ambience.volume=.1f;ambience.Play();
            coastBed=EnvironmentBed(true);townBed=EnvironmentBed(false);var soundBed=new GameObject("Location ambience");soundBed.transform.SetParent(transform,false);areaAmbience=soundBed.AddComponent<AudioSource>();areaAmbience.loop=true;areaAmbience.spatialBlend=.8f;areaAmbience.minDistance=3;areaAmbience.maxDistance=30;areaAmbience.playOnAwake=false;
            music=gameObject.AddComponent<AudioSource>();music.clip=MenuTheme();music.loop=true;music.spatialBlend=0;music.volume=0;music.Play();
            menuSound=gameObject.AddComponent<AudioSource>();menuSound.spatialBlend=0;uiTick=Noise("Wood and brass menu tick",.12f,2);
            cinematicCue=gameObject.AddComponent<AudioSource>();cinematicCue.spatialBlend=0;cinematicCue.playOnAwake=false;cinematicCue.volume=.8f;
            var s=new GameObject("Spatial chapter cues");s.transform.SetParent(transform,false);cues=s.AddComponent<AudioSource>();cues.spatialBlend=.75f;cues.minDistance=2;cues.maxDistance=25;
            for(int i=0;i<3;i++){dirtSteps[i]=StepClip(false,i);woodSteps[i]=StepClip(true,i);}
            var feet=new GameObject("Surface footsteps");feet.transform.SetParent(transform,false);footsteps=feet.AddComponent<AudioSource>();footsteps.spatialBlend=.5f;footsteps.minDistance=.6f;footsteps.maxDistance=5;
            BuildDust();
            var punch=new GameObject("Contact-local punch audio");punch.transform.SetParent(transform,false);punchCues=punch.AddComponent<AudioSource>();punchCues.spatialBlend=.85f;punchCues.minDistance=.75f;punchCues.maxDistance=10;
        }
        void OnDestroy(){if(dustMaterial)Destroy(dustMaterial);foreach(var c in clips)if(c)Destroy(c);if(fadeMaterial)Destroy(fadeMaterial);if(titleMaterial)Destroy(titleMaterial);if(overlayRoot)Destroy(overlayRoot);if(subtitle)Destroy(subtitle.gameObject);if(objectiveHud)Destroy(objectiveHud.gameObject);if(healthHud)Destroy(healthHud.gameObject);}
    }
}
