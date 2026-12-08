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
        public float VoiceVolume=>Mathf.Clamp01(PlayerPrefs.GetFloat("Euphoria.VoiceVolume",1));
        public void CycleVoiceVolume(){PlayerPrefs.SetFloat("Euphoria.VoiceVolume",VoiceVolume>=.99f?0:Mathf.Min(1,VoiceVolume+.25f));PlayerPrefs.Save();}
        public bool Transitioning=>transition;
        public bool FrontierActive=>world&&world.FrontierActive;
        public bool IsMenu => State==Phase.Menu||State==Phase.Complete||State==Phase.Failed;
        public bool HasContinue=>PlayerPrefs.GetInt("Euphoria.Chapter1Checkpoint",0)>0;
        // The alley story is retired. Assets and combat remain available for the replacement chapter.
        public bool FlashbackUnlocked=>false;
        public bool ChapterComplete=>PlayerPrefs.GetInt("Euphoria.Chapter1Complete",0)>0;
        public void ContinueChapter(){if(!transition&&HasContinue)StartCoroutine(StartFrom(false,true));}
        public void ReplayFlashback(){}
        public float MusicVolume=>Mathf.Clamp01(PlayerPrefs.GetFloat("Euphoria.MenuMusic",.65f));
        public void CycleMusic(){float v=MusicVolume;PlayerPrefs.SetFloat("Euphoria.MenuMusic",v>=.99f?0:Mathf.Min(1,v+.25f));PlayerPrefs.Save();}
        public void MenuSound(bool select){if(menuSound&&uiTick){menuSound.pitch=select?.88f:1.28f;menuSound.PlayOneShot(uiTick,select?.48f:.17f);}}
        public string Objective {get;private set;}="Chapter I • A borrowed future";
        public float PlayerHealth {get;private set;}=1;
        CampaignWorld world;CampaignWriting writing;CampaignOpponent opponent;CampaignDialogue dialogue;
        public bool DialogueActive=>dialogue&&dialogue.Active;
        public CampaignStrikeFocus StrikeFocus {get;private set;}
        bool signingReminder,fightBark;float fightDelay;
        enum ReunionBeat { Distant, Notice, Recognition, Memory, Reply, Demand, Silence, Ready, Done }
        ReunionBeat reunion;float reunionAge,reunionLight,nextAlleyDust,nextDistantStep;bool recognitionCue;
        AudioSource reunionScore,reunionFootsteps;AudioClip reunionTheme;Vector3 reunionAnchor;
        Rigidbody bag;CampaignWaistEquipment equipment;CampaignPencilGrip purseGrip;EuphoriaRig rig;EuphoriaGrab[] hands;
        bool bagDetached,checkpointAlley,transition,initialMenu,bootReveal;
        CampaignCinematicPresentation presentation;
        public bool RegistrationRecorded=>PlayerPrefs.GetInt("Euphoria.EntryRegistered",0)!=0;
        public string CheckpointStamp=>PlayerPrefs.GetString("Euphoria.CheckpointStamp","No checkpoint saved");
        float stateAt,damageAt,voiceUntil,bagRecoveryAt;bool purseNeedsRecovery;
        TextMesh overlayText,titleKicker,titleDate,objectiveHud,healthHud,guideHud;Renderer overlay;Material fadeMaterial,titleMaterial,hudPaper,hudInk;GameObject overlayRoot,objectivePanel,vitalityPanel;
        Transform vitalityFill;Renderer[] objectiveBacking,vitalityBacking;readonly MaterialPropertyBlock hudBlock=new();float objectiveOpacity,vitalityOpacity,appliedObjectiveOpacity=-1,appliedVitalityOpacity=-1;float cueUntil;string interactionCue="";string lastObjective="",wrappedObjective="";int lastTextLevel=-1,lastHealth=-1;
        AudioSource cinematicCue;
        AudioSource ambience,cues,punchCues,music,openingMusic,chapterLoopMusic,flashbackMusic,firstPunchMusic,menuSound,footsteps,areaAmbience;
        const float MusicCrossfadeSeconds=.35f,MusicGain=.55f;
        public int SoundtrackCount {get;private set;}
        public string SoundtrackStatus=>SoundtrackCount==5?"CUSTOM MUSIC 5/5":"MUSIC MISSING "+SoundtrackCount+"/5";
        bool openingRequested,chapterLoopRequested,flashbackRequested,firstPunchTriggered,firstPunchRequested;double openingEndsAt;AudioClip wind,hit,blockHit,sting,uiTick,coastBed,townBed;readonly AudioClip[] dirtSteps=new AudioClip[3],woodSteps=new AudioClip[3];
        ParticleSystem dustPool;Material dustMaterial;Vector3 lastStepPosition;float stepTravel;int stepIndex;readonly List<AudioClip> clips=new();
        readonly Color ink=new Color(.98f,.86f,.65f);
        public void Setup(EuphoriaQuestPlayer player){
            Player=player;if(PlayerPrefs.GetInt("Euphoria.Chapter1Checkpoint",0)>1)PlayerPrefs.SetInt("Euphoria.Chapter1Checkpoint",1);PlayerPrefs.DeleteKey("Euphoria.Chapter1Flashback");PlayerPrefs.Save();Performance=gameObject.AddComponent<CampaignPerformance>();hands=player.CampaignHands;
            BuildAudio();StrikeFocus=gameObject.AddComponent<CampaignStrikeFocus>();StrikeFocus.Setup(this,ambience.gameObject,areaAmbience.gameObject,footsteps.gameObject);BuildOverlay();presentation=gameObject.AddComponent<CampaignCinematicPresentation>();presentation.Setup(player.HeadTransform);dialogue=gameObject.AddComponent<CampaignDialogue>();dialogue.Setup(player,this);Enter(Phase.Menu,"CHAPTER I  •  A BORROWED FUTURE");StartCoroutine(BootPresentation());
        }
        IEnumerator BootPresentation(){
            transition=true;Player.SetCampaignLock(true);overlay.enabled=true;fadeMaterial.SetFloat("_Alpha",1);yield return null;
            while(!Player.HeadReady||!Application.isFocused)yield return null;
            presentation.Begin(true,"EUPHORIA VR","Preparing the frontier");yield return null;yield return LoadArea(false,true);presentation.Report(1,"Ready");yield return null;
            bootReveal=true;if(music&&music.clip){music.Stop();music.volume=0;music.Play();}presentation.RevealLogo();float elapsed=0,duration=CampaignInterfaceStyle.ReducedMotion?1.2f:3.6f;
            while(elapsed<duration){if(Application.isFocused&&Player.HeadReady)elapsed+=Time.unscaledDeltaTime;float revealTime=music&&music.isPlaying?Mathf.Min(duration,music.time):elapsed;presentation.LogoProgress(revealTime/duration);yield return null;}
            presentation.Hide();yield return Fade(0,.85f);bootReveal=false;transition=false;Player.SetCampaignLock(false);initialMenu=true;if(!Player.MenuOpen)Player.OpenCampaignMenu();
        }
        public void InterfaceCue(string text){if(string.IsNullOrEmpty(text))return;interactionCue=text;cueUntil=Time.unscaledTime+3.0f;}
        void Enter(Phase next,string objective){
            State=next;stateAt=Time.unscaledTime;Objective=objective;
        }
        float Age=>Time.unscaledTime-stateAt;
        bool Paused=>!Player||Player.MenuOpen||!Player.HeadReady||!Application.isFocused;
        public bool GameplayPaused=>Paused||transition||IsMenu;
        Vector3 Head=>Player.HeadTransform.position;
        void Update(){
            UpdateCampaignMusic();
            if(!Player||!world||!Player.HeadTransform)return;
            if(areaAmbience)areaAmbience.volume=Mathf.MoveTowards(areaAmbience.volume,transition?0:.14f,Time.unscaledDeltaTime*.20f);
            if(dialogue)dialogue.SetPaused(Paused||transition);
            UpdateFrontierHud();
            UpdateReunionAtmosphere();
            if(transition)return;
            if(!initialMenu&&Player.HeadReady){initialMenu=true;if(IsMenu&&!Player.MenuOpen)Player.OpenCampaignMenu();}
            if(Paused){voiceUntil+=Time.unscaledDeltaTime;lastStepPosition=Head;stepTravel=0;stateAt+=Time.unscaledDeltaTime;return;}
            if(IsMenu){if(!Player.MenuOpen&&Age>1f)Player.OpenCampaignMenu();return;}
            UpdateFootsteps();
            if(Head.y<CampaignWorld.FrontierHeight(Head.x,Head.z)-.25f||!CampaignWorld.FrontierContains(Head,1.0f)){RestartCheckpoint();return;}
            if(State==Phase.Arrival&&Head.z>3.45f&&Head.z<4.9f&&Mathf.Abs(Head.x)<1.5f){
                Enter(Phase.Signing,"Sign the registration document");
                Say("clerk_01_registration","Clerk: Twelve hundred dollars, and a name for the record. Sign here, if you please.",5.5f);
                dialogue.Open(new[]{"Where does the race end?","What happens to the winner?","I'm ready to sign."},RegistrationReply,world.OfficerHead);
            }
            if(State==Phase.Signing&&!DialogueActive&&writing&&!writing.Signed&&!signingReminder&&Age>20f&&!Held(writing.Pencil)&&Head.z>3.5f&&Head.z<5f&&Mathf.Abs(Head.x)<1.5f){signingReminder=true;Say("clerk_02_reminder","Clerk: On the line at the bottom, if you please.",4.5f);}
            if(State==Phase.Signing&&writing&&writing.Signed&&Time.unscaledTime-writing.LastMark>.85f&&!Held(writing.Pencil)){
                dialogue.CancelChoices();writing.Stamp();world.IssueEntryItems();PlayerPrefs.SetInt("Euphoria.EntryRegistered",1);PlayerPrefs.Save();Enter(Phase.Registered,"Registration complete — explore the town or return to menu");
                Say("clerk_03_registered","Clerk: Number B-637. Keep that medal. I hope to see you in New York.",5.5f);cues.PlayOneShot(sting,.45f);
            }
            // Registration is the current playable endpoint. No automatic flashback or alley encounter.
            if((State==Phase.Approach||State==Phase.Argument)&&rig&&opponent)UpdateReunion();
            if(State==Phase.Approach||State==Phase.Argument||State==Phase.Fight||State==Phase.Retrieve){
                // No bypass of the objective, but allow the player to walk around the encounter.
                if(!rig||!opponent||!rig.pelvis||rig.pelvis.position.y<CampaignWorld.FrontierHeight(rig.pelvis.position.x,rig.pelvis.position.z)-.4f){RestartCheckpoint();return;}
                if(State==Phase.Approach&&rig&&opponent&&(rig.GrabCount>0||rig.Condition.Severity>.09f)){BeginFight("friend_07_provoked","After all this time... is that how you greet me?");}
            }
            if(State==Phase.Fight&&rig&&!rig.Condition.Incapacitated&&!fightBark&&rig.Condition.Severity>.40f&&VoiceFinished){fightBark=true;Say("friend_08_bark","Old friend: You always did have a stubborn streak.",3.8f);}
            if(State==Phase.Fight&&rig&&rig.Condition.Incapacitated){
                if(purseGrip)purseGrip.InteractionLocked=false;
                opponent.Hostile=false;rig.Balance.AutoGetUp=false;rig.Condition.LockDown();Enter(Phase.Retrieve,"Take the purse and place it in your left satchel");Player.SetCampaignBounds(CampaignWorld.FrontierBounds);Say("friend_09_defeat","Old friend: Enough. Just take it... and go.",3.4f);
            }
            if(State==Phase.Retrieve&&(!bag||!purseGrip||!equipment)){Debug.LogError("Campaign essential purse or equipment lost; restoring checkpoint.");RestartCheckpoint();return;}
            if(bag)UpdateBag();
            if(State==Phase.Retrieve&&bagDetached&&purseGrip&&purseGrip.Settled&&equipment&&equipment.Contains(purseGrip)){
                if(opponent)opponent.Hostile=false;
                StartCoroutine(Finish(true));return;
            }
            if(transition)return;
            if(PlayerHealth<=0&&State!=Phase.Failed){StartCoroutine(Finish(false));}
        }
        void RegistrationReply(int index){
            if(State!=Phase.Signing)return;stateAt=Time.unscaledTime;
            string[] lines={"Clerk: New York. Coast to coast, by horseback. We set out on the twenty-fifth.","Clerk: Fifty million dollars. But getting to New York is another matter.","Clerk: Very good. The pencil is beside the register."};
            string[] ids={"clerk_route","clerk_prize","clerk_sign"};
            int i=Mathf.Clamp(index,0,2);Say(ids[i],lines[i],5.5f);
            if(writing){writing.Present();if(world&&world.OfficerHead){var clerk=world.OfficerHead.parent.GetComponent<CampaignTownMotion>();if(clerk)clerk.PresentAt(new Vector3(.24f,1.10f,5.21f));}}
        }
        void StrangerReply(int index){
            if(State!=Phase.Argument||reunion!=ReunionBeat.Reply||!opponent)return;
            Beat(ReunionBeat.Demand);opponent.SetReunionAct(4);
            string[] lines={"Old friend: Then remember me now. I'm owed more than a greeting. Empty your pockets.","Old friend: Hunger happened. Promises don't pay for supper. Hand over what you've got.","Old friend: Neither did I. But you're not walking past me without paying."};
            string[] ids={"friend_demand_remember","friend_03_demand","friend_demand_trouble"};
            int i=Mathf.Clamp(index,0,2);fightDelay=Say(ids[i],lines[i],5.4f)+.7f;
        }
        float FriendDistance=>rig?Vector3.ProjectOnPlane(Head-rig.pelvis.position,Vector3.up).magnitude:999;
        bool HasPassedFriend()=>Head.z>reunionAnchor.z+.85f;
        void Beat(ReunionBeat next){reunion=next;reunionAge=0;}
        void UpdateReunion(){
            if(rig.GrabCount>0||rig.Condition.Severity>.09f||HasPassedFriend()){BeginFight("friend_06_interrupt","I thought we knew each other better than that.");return;}
            float dt=Mathf.Min(Time.unscaledDeltaTime,.05f),distance=FriendDistance;
            if(reunion==ReunionBeat.Distant){
                if(distance<5.2f){Beat(ReunionBeat.Notice);opponent.SetReunionAct(1);if(!recognitionCue&&reunionScore){recognitionCue=true;}}
                return;
            }
            // Let a player who hangs back observe the performance; closing distance advances the conversation.
            if(distance>4.4f&&reunion!=ReunionBeat.Ready)return;
            reunionAge+=dt;
            switch(reunion){
                case ReunionBeat.Notice:
                    if(reunionAge>=1.25f&&distance<3.5f){Enter(Phase.Argument,"Hear out your old friend");Beat(ReunionBeat.Recognition);opponent.SetReunionAct(2);opponent.PrepareReunionStance();Say("friend_01_recognition","Old friend: ...Wait. Is that really you?",3.3f);}break;
                case ReunionBeat.Recognition:
                    if(reunionAge>=4.2f&&VoiceFinished&&distance<3.2f){Beat(ReunionBeat.Memory);opponent.SetReunionAct(3);Say("friend_02_memory","Old friend: I thought you'd left for good. We used to share whatever we had.",4.6f);}break;
                case ReunionBeat.Memory:
                    if(reunionAge>=5.5f&&VoiceFinished&&distance<3f){Beat(ReunionBeat.Reply);opponent.SetReunionAct(3);
                        Say("friend_choice_prompt","Old friend: Funny how a town remembers what people owe.",3.5f);
                        dialogue.Open(new[]{"I never forgot you.","What happened to us?","I don't want trouble."},StrangerReply,rig.transform.Find("Head"));
                    }break;
                case ReunionBeat.Reply: break;
                case ReunionBeat.Demand:
                    if(reunionAge>=fightDelay&&VoiceFinished){Beat(ReunionBeat.Silence);opponent.SetReunionAct(5);StopVoice();}break;
                case ReunionBeat.Silence:
                    if(reunionAge>=1.15f){Beat(ReunionBeat.Ready);opponent.SetReunionAct(6);Say("friend_04_warning","Old friend: Then don't make me ask again.",2.5f);opponent.PrepareReunionStance();}
                    break;
                case ReunionBeat.Ready:
                    if(reunionAge>=2.1f&&VoiceFinished&&distance<3.2f)BeginFight("friend_05_fight","I'm sorry it came to this.");break;
            }
        }
        void BeginFight(string id,string line){if(!opponent||State==Phase.Fight)return;if(dialogue)dialogue.CancelChoices();Beat(ReunionBeat.Done);Enter(Phase.Fight,"Defend yourself");opponent.Hostile=true;opponent.EnterPhysics();Say(id,"Old friend: "+line,3.1f);}
        void UpdateReunionAtmosphere(){
            bool near=rig&&opponent&&(State==Phase.Approach||State==Phase.Argument||State==Phase.Fight)&&!transition;
            float target=near?Mathf.Clamp01((6.5f-FriendDistance)/5f)*(State==Phase.Fight?.18f:(int)reunion>=(int)ReunionBeat.Demand?.90f:.53f):0;
            if(Paused||transition)target=0;
            reunionLight=Mathf.MoveTowards(reunionLight,target,Mathf.Min(Time.unscaledDeltaTime,.05f)*.55f);
            Shader.SetGlobalFloat("_ReunionMood",reunionLight);
            if(reunionScore){float volume=0; /* Custom tracks own all campaign music; never substitute procedural reunion music. */ reunionScore.volume=Mathf.MoveTowards(reunionScore.volume,volume,Time.unscaledDeltaTime*.28f);if(!near&&reunionScore.volume<.001f&&reunionScore.isPlaying)reunionScore.Stop();}
            if(near&&!Paused&&State!=Phase.Fight&&FriendDistance<6f&&reunionFootsteps&&Time.unscaledTime>=nextDistantStep){
                nextDistantStep=Time.unscaledTime+3.8f+Mathf.Repeat(Time.unscaledTime*.7f,2.6f);
                reunionFootsteps.transform.position=reunionAnchor+new Vector3(4.8f,.1f,5.5f);
                reunionFootsteps.pitch=.87f;reunionFootsteps.PlayOneShot(dirtSteps[stepIndex%3],.26f);
            }
            if(near&&!Paused&&State!=Phase.Fight&&FriendDistance<6f&&Time.unscaledTime>=nextAlleyDust){
                nextAlleyDust=Time.unscaledTime+2.4f;
                Vector3 q=reunionAnchor+new Vector3(Mathf.Sin(Time.unscaledTime*.67f)*.65f,0,-1.25f);
                q.y=CampaignWorld.FrontierHeight(q.x,q.z)+.045f;Dust(q);
            }
        }
        public bool Held(Rigidbody b)=>Holder(b)!=null;
        EuphoriaGrab Holder(Rigidbody b){if(b&&hands!=null)foreach(var h in hands)if(h&&h.HeldBody==b)return h;return null;}
        void UpdateBag(){
            var holder=Holder(bag);bagDetached=purseGrip&&purseGrip.Detached;
            if(holder&&bagDetached){purseNeedsRecovery=false;if(State==Phase.Retrieve&&Objective!="Place the purse inside your left hip satchel"){Objective="Place the purse inside your left hip satchel";stateAt=Time.unscaledTime;}}
            // The expanded town has legitimate side routes. Do not recall a bag merely
            // because it left the old two-metre alley. Only recover a lost prop.
            if(!holder&&bagDetached&&purseGrip&&!purseGrip.Stowed&&Time.unscaledTime>=bagRecoveryAt){
                Vector3 p=bag.position;
                if(float.IsNaN(p.sqrMagnitude)||float.IsInfinity(p.sqrMagnitude)||p.y<CampaignWorld.FrontierHeight(p.x,p.z)-.25f||!CampaignWorld.FrontierContains(p,.25f)){
                    bagRecoveryAt=Time.unscaledTime+.30f;
                    purseNeedsRecovery=!TryRestoreBag();
                    if(purseNeedsRecovery&&State==Phase.Retrieve&&Objective!="Move to a clear spot to recover the purse"){Objective="Move to a clear spot to recover the purse";stateAt=Time.unscaledTime;}
                    if(!purseNeedsRecovery){Objective="Take the purse and place it in your left satchel";stateAt=Time.unscaledTime;}
                }else purseNeedsRecovery=false;
            }
        }
        // Seek a real nearby floor surface with clear access rather than placing a
        // mission-critical object at an arbitrary coordinate inside a wall.
        bool TryRestoreBag(){
            if(!bag||bag.isKinematic)return false;
            Vector3 front=Vector3.ProjectOnPlane(Player.HeadTransform.forward,Vector3.up).normalized;
            if(front.sqrMagnitude<.01f)front=Vector3.forward;
            int mask=~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer));
            Vector3 origin=Head;
            // Search concentric rings. In tight rooms the four closest samples may all be blocked.
            for(int ring=0;ring<3;ring++)for(int i=0;i<8;i++){
                Vector3 direction=Quaternion.AngleAxis(i*45f,Vector3.up)*front;
                Vector3 probe=origin+direction*(.55f+ring*.28f);
                probe.y=Mathf.Max(origin.y,CampaignWorld.FrontierHeight(probe.x,probe.z)+1.35f);
                if(!CampaignWorld.FrontierContains(probe,-.3f))continue;
                if(!Physics.Raycast(probe,Vector3.down,out var ground,2.8f,mask,QueryTriggerInteraction.Ignore)||ground.rigidbody||ground.normal.y<.65f)continue;
                Vector3 p=ground.point+Vector3.up*.14f;
                if(Physics.CheckSphere(p,.102f,mask,QueryTriggerInteraction.Ignore))continue;
                Vector3 reach=p-origin;if(reach.sqrMagnitude<.001f||Physics.Raycast(origin,reach.normalized,out _,Mathf.Max(0,reach.magnitude-.12f),mask,QueryTriggerInteraction.Ignore))continue;
                bag.position=p;bag.rotation=Quaternion.identity;bag.linearVelocity=Vector3.zero;bag.angularVelocity=Vector3.zero;return true;
            }
            return false;
        }
        public void PlayPunchCue(Vector3 point,float strength,bool blocked=false){
            if(Paused||transition)return;
            // Both verified player fist impacts and accepted NPC strike contacts use this callback.
            if(State==Phase.Approach||State==Phase.Argument||State==Phase.Fight)BeginFirstPunchMusic();
            if(!punchCues||!hit)return;
            punchCues.transform.position=point;float power=Mathf.InverseLerp(1.5f,9f,strength);punchCues.pitch=Mathf.Lerp(1.10f,.88f,power);punchCues.PlayOneShot(blocked&&blockHit?blockHit:hit,Mathf.Lerp(.50f,.98f,power));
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
        public void PreparePause(){if(equipment)equipment.RefreshPose();}
        public void BeginChapter(){if(!transition){PlayerPrefs.SetInt("Euphoria.EntryRegistered",0);PlayerPrefs.Save();StartCoroutine(StartFrom(false,true));}}
        void BeginOpeningMusic(){
            EndOpeningMusic();if(!openingMusic||!openingMusic.clip)return;
            openingMusic.volume=0;openingRequested=true;
            // Schedule both clips on the same DSP clock. No frame polling delay, no overlap at the 02 -> 03 boundary.
            double starts=AudioSettings.dspTime+.05;
            openingEndsAt=starts+(double)openingMusic.clip.samples/openingMusic.clip.frequency;
            openingMusic.PlayScheduled(starts);openingMusic.SetScheduledEndTime(openingEndsAt);
            if(chapterLoopMusic&&chapterLoopMusic.clip){
                chapterLoopMusic.volume=MusicVolume*MusicGain;
                chapterLoopRequested=true;chapterLoopMusic.PlayScheduled(openingEndsAt);
            }
        }
        void EndOpeningMusic(){
            openingRequested=chapterLoopRequested=flashbackRequested=firstPunchRequested=firstPunchTriggered=false;openingEndsAt=0;
            if(openingMusic)openingMusic.Stop();if(chapterLoopMusic)chapterLoopMusic.Stop();if(flashbackMusic)flashbackMusic.Stop();if(firstPunchMusic)firstPunchMusic.Stop();
        }
        void BeginFirstPunchMusic(){
            if(firstPunchTriggered||!firstPunchMusic||!firstPunchMusic.clip)return;
            firstPunchTriggered=firstPunchRequested=true;flashbackRequested=false;
            firstPunchMusic.Stop();firstPunchMusic.volume=0;firstPunchMusic.Play();
        }
        void BeginFlashbackMusic(){
            EndOpeningMusic();if(!flashbackMusic||!flashbackMusic.clip)return;
            flashbackMusic.volume=MusicVolume*MusicGain;flashbackRequested=true;flashbackMusic.Play();
        }
        void UpdateCampaignMusic(){
            bool inMenu=IsMenu&&!transition||bootReveal;
            float level=MusicVolume*MusicGain,step=MusicGain*Mathf.Max(0,Time.unscaledDeltaTime)/MusicCrossfadeSeconds;
            if(music){if(inMenu&&music.clip&&!music.isPlaying&&Application.isFocused)music.Play();music.volume=Mathf.MoveTowards(music.volume,inMenu?level:0,step);if(!inMenu&&music.volume<=.001f&&music.isPlaying)music.Stop();}
            if(!openingMusic)return;
            if(openingRequested&&AudioSettings.dspTime>=openingEndsAt)openingRequested=false; // scheduled completion is terminal
            openingMusic.volume=Mathf.MoveTowards(openingMusic.volume,openingRequested?level:0,step);
            if(chapterLoopMusic&&chapterLoopRequested)chapterLoopMusic.volume=level;
            if(flashbackMusic){flashbackMusic.volume=Mathf.MoveTowards(flashbackMusic.volume,flashbackRequested?level:0,step);if(!flashbackRequested&&flashbackMusic.volume<=.001f&&flashbackMusic.isPlaying)flashbackMusic.Stop();}
            if(firstPunchMusic){if(firstPunchRequested&&!firstPunchMusic.isPlaying)firstPunchRequested=false;firstPunchMusic.volume=Mathf.MoveTowards(firstPunchMusic.volume,firstPunchRequested?level:0,step);}
        }
        void SaveCheckpoint(bool alley){PlayerPrefs.SetString("Euphoria.CheckpointStamp",System.DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm")+" UTC");PlayerPrefs.SetInt("Euphoria.Chapter1Checkpoint",alley?2:1);if(alley)PlayerPrefs.SetInt("Euphoria.Chapter1Flashback",1);PlayerPrefs.Save();}
        public void RestartCheckpoint(){if(!transition)StartCoroutine(StartFrom(false,IsMenu));}
        public void ReturnToMenu(){if(!transition)StartCoroutine(ToMenu());}
        IEnumerator ToMenu(){
            transition=true;EndOpeningMusic();Player.SetCampaignLock(true);StopVoice();Player.CloseMenu();yield return Fade(1,.5f);presentation.Begin(true,"RETURN TO THE FRONTIER","Preparing title scene");yield return LoadArea(false,true);presentation.Report(1,"Ready");yield return null;presentation.Hide();Enter(Phase.Menu,"CHAPTER I  •  A BORROWED FUTURE");checkpointAlley=false;yield return Fade(0,.45f);transition=false;Player.SetCampaignLock(false);Player.OpenCampaignMenu();
        }
        IEnumerator StartFrom(bool alley,bool playOpening=false){
            alley=false; // Retired scene cannot be loaded through the campaign entry point.
            bool fromTitle=IsMenu;transition=true;if(playOpening&&!alley)BeginOpeningMusic();else if(fromTitle)EndOpeningMusic();Player.SetCampaignLock(true);StopVoice();Player.CloseMenu();yield return Fade(1,.65f);if(alley){EndOpeningMusic();if(cinematicCue)cinematicCue.Stop();}presentation.Begin(false,"A BORROWED FUTURE","SAN DIEGO  /  SEPTEMBER 23, 1890");
            yield return null;yield return LoadArea(alley);checkpointAlley=alley;SaveCheckpoint(alley);presentation.Report(1,"The frontier awaits");yield return null;yield return presentation.CompleteHold();presentation.Hide();
            Enter(alley?Phase.Approach:Phase.Arrival,alley?"Follow the service lane north":"Follow the race boulevard to the entry office");SetTitle("");if(alley)BeginFlashbackMusic();yield return Fade(0,.65f);transition=false;Player.SetCampaignLock(false);
        }
        IEnumerator Flashback(){
            transition=true;Player.SetCampaignLock(true);StopVoice();yield return Fade(1,1.35f);EndOpeningMusic();if(cinematicCue)cinematicCue.Stop();SetTitle("THREE MONTHS EARLIER\nJUNE 1890");yield return TitleHold(3.4f);
            yield return LoadArea(true);checkpointAlley=true;SaveCheckpoint(true);Enter(Phase.Approach,"Follow the service lane north");yield return null;SetTitle("");BeginFlashbackMusic();yield return Fade(0,1.1f);transition=false;Player.SetCampaignLock(false);
        }
        IEnumerator Finish(bool success){
            transition=true;Player.SetCampaignLock(true);StopVoice();
            if(success){PlayerPrefs.SetInt("Euphoria.Chapter1Complete",1);PlayerPrefs.DeleteKey("Euphoria.Chapter1Checkpoint");PlayerPrefs.Save();}
            yield return Fade(1,.9f);EndOpeningMusic();if(cinematicCue)cinematicCue.Stop();
            if(!success){SetTitle("CHECKPOINT FAILED");if(cinematicCue)cinematicCue.PlayOneShot(sting,.65f);yield return TitleHold(2.8f);}
            presentation.Begin(true,"RETURN TO THE FRONTIER","Preparing title scene");yield return LoadArea(false,true);presentation.Report(1,"Ready");yield return null;presentation.Hide();SetTitle("");Enter(success?Phase.Complete:Phase.Failed,success?"Chapter I complete.":"Try the checkpoint again.");yield return Fade(0,.5f);transition=false;Player.SetCampaignLock(false);Player.OpenCampaignMenu();
        }
        IEnumerator LoadArea(bool alley,bool title=false){
            presentation.Report(.04f,"Releasing previous scene");
            if(StrikeFocus)StrikeFocus.Abort();StopVoice();Beat(ReunionBeat.Distant);recognitionCue=false;reunionLight=0;nextAlleyDust=nextDistantStep=0;if(reunionFootsteps)reunionFootsteps.Stop();Shader.SetGlobalFloat("_ReunionMood",0);if(reunionScore){reunionScore.Stop();reunionScore.volume=0;}voiceUntil=0;cueUntil=0;interactionCue="";lastObjective="";lastTextLevel=lastHealth=-1;objectiveOpacity=vitalityOpacity=0;signingReminder=fightBark=false;fightDelay=6f;
            Player.ReleaseHands();Player.CancelSlow();if(dustPool)dustPool.Clear();stepTravel=0;if(world){world.gameObject.SetActive(false);Destroy(world.gameObject);}
            rig=null;writing=null;opponent=null;bag=null;purseGrip=null;equipment=null;bagDetached=false;bagRecoveryAt=0;purseNeedsRecovery=false;PlayerHealth=1;damageAt=0;
            var root=new GameObject(title?"Title screen / Pacific overlook":alley?"Chapter I / Flashback town":"Chapter I / Registration square");root.transform.SetParent(transform,false);world=root.AddComponent<CampaignWorld>();yield return world.BuildStages(alley,title,presentation.Report);presentation.Report(.95f,"Preparing player and chapter interactions");yield return null;
            if(areaAmbience){areaAmbience.Stop();areaAmbience.clip=alley?townBed:coastBed;areaAmbience.transform.position=alley?new Vector3(1,2.2f,10):new Vector3(-12,1,5);areaAmbience.volume=0;areaAmbience.Play();}
            Player.SetCampaignBounds(title?new Rect(-11,-5,22,21):CampaignWorld.FrontierBounds);Player.TeleportCampaign(title?Vector3.zero:CampaignWorld.FrontierPoint(alley?"flashback_spawn":"race_spawn"),Quaternion.identity);Player.SetCampaignOutfit(alley);lastStepPosition=Head;
            if(title){if(ambience){ambience.pitch=1.04f;ambience.volume=transition?0:.10f;}Physics.SyncTransforms();yield break;}
            world.TrackContact(Player.HeadTransform,.74f,.63f);
            var waist=new GameObject("Player left hip equipment");waist.transform.SetParent(root.transform,false);equipment=waist.AddComponent<CampaignWaistEquipment>();equipment.Setup(this,Player,world.Leather,world.Dark,world.Canvas);
            if(!alley){
                var sheet=new GameObject("Secured registration document");sheet.transform.SetParent(root.transform,false);sheet.transform.position=new Vector3(-.10f,1.034f,4.83f);
                writing=sheet.AddComponent<CampaignWriting>();writing.Build(hands,new Vector3(.24f,1.055f,4.84f),world.Wood,world.Iron);
                
            }else{
                var npc=new GameObject("Old friend / alley encounter");npc.transform.SetParent(root.transform,false);rig=npc.AddComponent<EuphoriaRig>();rig.enableSelectiveSelfCollision=false;rig.muscleStrength=.95f;Vector3 anchorPoint=CampaignWorld.FrontierPoint("stranger");reunionAnchor=anchorPoint;Shader.SetGlobalVector("_ReunionAnchor",anchorPoint);Vector3 feet=new Vector3(anchorPoint.x,EuphoriaRig.SpawnOriginY(anchorPoint.y),anchorPoint.z);rig.Build(feet,"Stranger");
                // Rotate all bodies together before simulation, retaining the existing local joint frames.
                var rot=Quaternion.Euler(0,135,0);foreach(var rb in npc.GetComponentsInChildren<Rigidbody>()){rb.position=feet+rot*(rb.position-feet);rb.rotation=rot*rb.rotation;}
                Physics.SyncTransforms();rig.ResumeMuscles();rig.Balance.AutoGetUp=true;
                var skin=rig.GetComponentInChildren<EuphoriaSmoothHuman>();if(skin)skin.SetWesternPalette(true,true);
                var headBone=rig.transform.Find("Head");if(headBone&&(!skin||!skin.IsApprovedCast)){
                    CampaignWorld.Visual(headBone,PrimitiveType.Cylinder,"Dusty hat brim",Vector3.up*.105f,new Vector3(.37f,.018f,.31f),world.Leather,Quaternion.identity);
                    CampaignWorld.Visual(headBone,PrimitiveType.Cylinder,"Hat crown",Vector3.up*.16f,new Vector3(.23f,.06f,.21f),world.Leather,Quaternion.identity);
                    CampaignWorld.Visual(headBone,PrimitiveType.Cylinder,"Hat band",Vector3.up*.125f,new Vector3(.24f,.015f,.22f),world.Dark,Quaternion.identity);
                }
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
            bool dressed=CampaignApprovedArt.Dress(g.transform,"leather_mission_purse",Vector3.zero,new Vector3(.14f,.17f,.10f),Quaternion.identity);
            if(!dressed){CampaignWorld.Visual(g.transform,PrimitiveType.Sphere,"Leather pouch",Vector3.zero,new Vector3(.14f,.18f,.10f),world.Leather,Quaternion.identity);
            CampaignWorld.Visual(g.transform,PrimitiveType.Cylinder,"Drawstring",Vector3.up*.075f,new Vector3(.075f,.009f,.06f),world.Dark,Quaternion.identity);
            for(int i=0;i<7;i++)CampaignWorld.Visual(g.transform,PrimitiveType.Sphere,"Saddle stitch",new Vector3(-.045f+i*.015f,-.055f,-.041f),Vector3.one*.008f,world.Canvas,Quaternion.identity);
            }
            purseGrip=g.AddComponent<CampaignPencilGrip>();purseGrip.Purse=true;purseGrip.Equipment=equipment;purseGrip.InteractionLocked=true;purseGrip.MountOn(rig.pelvis.transform,new Vector3(.235f,-.045f,0));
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
            var shader=Resources.Load<Shader>("CampaignDialogue");
            if(shader&&shader.isSupported){
                hudPaper=new Material(shader){renderQueue=3210};hudPaper.SetFloat("_ZTest",8);hudPaper.SetFloat("_Rounded",1);
                hudInk=new Material(shader){renderQueue=3211};hudInk.SetFloat("_ZTest",8);
                var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");if(font)hudInk.mainTexture=font.material.mainTexture;
            }
            objectivePanel=new GameObject("Objective / contextual guides");objectivePanel.transform.SetParent(h,false);objectivePanel.transform.localPosition=new Vector3(-.26f,.37f,1.65f);
            if(hudPaper)objectiveBacking=new[]{HudTile(objectivePanel.transform,"Objective backing",new Vector3(0,-.025f,.014f),new Vector3(.88f,.28f,1),CampaignInterfaceStyle.Charcoal).GetComponent<Renderer>()};
            objectiveHud=CampaignWorld.Text(objectivePanel.transform,"",new Vector3(0,.025f,0),.0025f,CampaignInterfaceStyle.Ivory,Quaternion.identity);
            objectiveHud.fontStyle=FontStyle.Bold;
            guideHud=CampaignWorld.Text(objectivePanel.transform,"",new Vector3(0,-.104f,0),.0021f,CampaignInterfaceStyle.Gold,Quaternion.identity);
            vitalityPanel=new GameObject("Vitality / compact lower HUD");vitalityPanel.transform.SetParent(h,false);vitalityPanel.transform.localPosition=new Vector3(.38f,-.32f,1.65f);
            if(hudPaper){var backing=HudTile(vitalityPanel.transform,"Vitality backing",new Vector3(0,0,.014f),new Vector3(.36f,.13f,1),CampaignInterfaceStyle.Charcoal);var track=HudTile(vitalityPanel.transform,"Vitality track",new Vector3(0,-.032f,.008f),new Vector3(.29f,.012f,1),CampaignInterfaceStyle.Tile);vitalityFill=HudTile(vitalityPanel.transform,"Vitality fill",new Vector3(0,-.032f,.004f),new Vector3(.29f,.012f,1),CampaignInterfaceStyle.Gold);vitalityBacking=new[]{backing.GetComponent<Renderer>(),track.GetComponent<Renderer>(),vitalityFill.GetComponent<Renderer>()};}
            healthHud=CampaignWorld.Text(vitalityPanel.transform,"",new Vector3(0,.013f,0),.0023f,CampaignInterfaceStyle.Ivory,Quaternion.identity);
            if(hudInk)foreach(var label in new[]{objectiveHud,guideHud,healthHud})label.GetComponent<Renderer>().sharedMaterial=hudInk;
            objectivePanel.SetActive(false);vitalityPanel.SetActive(false);
        }
        Transform HudTile(Transform parent,string name,Vector3 position,Vector3 size,Color color){
            var tile=CampaignWorld.Visual(parent,PrimitiveType.Quad,name,position,size,hudPaper,Quaternion.identity);
            var block=new MaterialPropertyBlock();block.SetColor("_Color",color);tile.GetComponent<Renderer>().SetPropertyBlock(block);return tile.transform;
        }
        void HudOpacity(Renderer[] targets,float amount,ref float previous){if(targets==null||Mathf.Approximately(previous,amount))return;previous=amount;foreach(var r in targets)if(r){hudBlock.Clear();r.GetPropertyBlock(hudBlock);hudBlock.SetFloat("_DialogueOpacity",amount);r.SetPropertyBlock(hudBlock);}}
        string ContextGuide(){
            if(Time.unscaledTime<cueUntil)return interactionCue;
            if(!CampaignInterfaceStyle.Guides)return "";
            switch(State){
                case Phase.Arrival:return "LEFT STICK: MOVE   /   B OR Y: MENU";
                case Phase.Signing:return DialogueActive?"RIGHT STICK: SELECT   /   A: REPLY":"GRIP THE PENCIL AND SIGN THE PAPER";
                case Phase.Registered:return "REGISTRATION COMPLETE  /  EXPLORE TOWN";
                case Phase.Argument:return DialogueActive?"RIGHT STICK: SELECT   /   A: REPLY":"APPROACH TO HEAR YOUR OLD FRIEND";
                case Phase.Fight:return "GRIP TO GRAB   /   PHYSICAL PUNCHES";
                case Phase.Retrieve:return "GRIP PURSE, RELEASE AT LEFT HIP";
                default:return "";
            }
        }
        void UpdateFrontierHud(){
            if(!objectivePanel||!vitalityPanel)return;
            bool show=!IsMenu&&!Paused&&!transition&&!DialogueActive;
            int textLevel=CampaignInterfaceStyle.TextLevel;float scale=textLevel==0?1:textLevel==1?1.12f:1.24f;
            if(lastObjective!=Objective||lastTextLevel!=textLevel){if(lastObjective!=Objective)objectiveOpacity=0;lastObjective=Objective;lastTextLevel=textLevel;wrappedObjective=CampaignInterfaceStyle.WrapLines(Objective,scale>1.2f?30:36);}
            bool important=State==Phase.Signing||State==Phase.Retrieve;
            bool objectiveVisible=show&&(CampaignInterfaceStyle.PersistentObjective||Age<8f||important||Time.unscaledTime<cueUntil);
            bool healthVisible=show&&State==Phase.Fight;
            // Hide instantly for menu, tracking loss and dialogue; avoid stacked overlays.
            float dt=Mathf.Min(Time.unscaledDeltaTime,.05f);
            objectiveOpacity=!show?0:Mathf.MoveTowards(objectiveOpacity,objectiveVisible?1:0,dt*5);
            vitalityOpacity=!show?0:Mathf.MoveTowards(vitalityOpacity,healthVisible?1:0,dt*5);
            if(objectivePanel.activeSelf!=(objectiveOpacity>.01f))objectivePanel.SetActive(objectiveOpacity>.01f);if(vitalityPanel.activeSelf!=(vitalityOpacity>.01f))vitalityPanel.SetActive(vitalityOpacity>.01f);
            HudOpacity(objectiveBacking,objectiveOpacity,ref appliedObjectiveOpacity);HudOpacity(vitalityBacking,vitalityOpacity,ref appliedVitalityOpacity);
            if(objectivePanel.activeSelf){
                if(objectiveHud.text!=wrappedObjective)objectiveHud.text=wrappedObjective;
                string guide=ContextGuide();if(guideHud.text!=guide)guideHud.text=guide;
                objectiveHud.characterSize=.0025f*scale;guideHud.characterSize=.0021f*scale;
                var textColor=CampaignInterfaceStyle.Ivory;textColor.a=objectiveOpacity;objectiveHud.color=textColor;
                var accent=CampaignInterfaceStyle.Gold;accent.a=objectiveOpacity;guideHud.color=accent;
            }
            if(vitalityPanel.activeSelf){
                float fraction=Mathf.Clamp01(PlayerHealth);
                int percent=Mathf.RoundToInt(fraction*100);if(lastHealth!=percent){lastHealth=percent;healthHud.text="VITALITY  /  "+percent+"%";}
                healthHud.characterSize=.0023f*scale;var color=fraction<.35f?CampaignInterfaceStyle.Danger:CampaignInterfaceStyle.Ivory;color.a=vitalityOpacity;healthHud.color=color;
                if(vitalityFill){vitalityFill.localScale=new Vector3(Mathf.Max(.001f,.29f*fraction),.012f,1);vitalityFill.localPosition=new Vector3(-.145f+.145f*fraction,-.032f,.004f);}
            }
            if(hudInk&&objectiveHud.font)hudInk.mainTexture=objectiveHud.font.material.mainTexture;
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
            while(elapsed<seconds){if(Application.isFocused)elapsed+=Mathf.Min(Time.unscaledDeltaTime,.05f);float u=Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/Mathf.Max(.01f,seconds)));fadeMaterial.SetFloat("_InkMotion",CampaignInterfaceStyle.ReducedMotion?0:1);fadeMaterial.SetFloat("_Alpha",Mathf.Lerp(initial,target,u));if(ambience)ambience.volume=Mathf.Lerp(startVolume,endVolume,u);yield return null;}
            fadeMaterial.SetFloat("_Alpha",target);if(ambience)ambience.volume=endVolume;overlay.enabled=target>.001f;
        }
        bool VoiceFinished=>Time.unscaledTime>=voiceUntil&&(!dialogue||!dialogue.Playing);
        void StopVoice(){if(dialogue)dialogue.Cancel();voiceUntil=0;}
        float Say(string id,string text,float duration){
            Transform speaker=null;
            if(text.StartsWith("Clerk:")&&world&&world.OfficerHead)speaker=world.OfficerHead;
            else if(text.StartsWith("Old friend:")&&rig)speaker=rig.transform.Find("Head");
            float length=dialogue?dialogue.Play(id,text,speaker,duration):duration;
            voiceUntil=Time.unscaledTime+length;
            if(text.StartsWith("Clerk:")&&world&&world.OfficerHead){var actor=world.OfficerHead.parent.GetComponent<CampaignTownMotion>();if(actor)actor.SpeakFor(length);}
            if(text.StartsWith("Old friend:")&&opponent)opponent.SpeakFor(length);
            return length;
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
        AudioClip ReunionTheme(){
            const int rate=22050;const float duration=12f;var data=new float[(int)(rate*duration)];
            // Original restrained minor motif with long rests; no sampled music or voice acting.
            int[] notes={50,0,57,53,0,48,0,45};
            for(int i=0;i<data.Length;i++){float time=i/(float)rate;int slot=Mathf.Min(7,(int)(time/1.5f));float age=time-slot*1.5f;float note=0;
                if(notes[slot]>0){float hz=440*Mathf.Pow(2,(notes[slot]-69)/12f);note=(Mathf.Sin(time*hz*2*Mathf.PI)+.20f*Mathf.Sin(time*hz*4*Mathf.PI))*(1-Mathf.Exp(-age*18f))*Mathf.Exp(-age*2.7f);}
                float drone=(Mathf.Sin(time*2*Mathf.PI*55)+.4f*Mathf.Sin(time*2*Mathf.PI*82.4f))*.075f;
                data[i]=(note*.16f+drone)*Mathf.Clamp01(Mathf.Min(time,duration-time)*2);
            }
            var clip=AudioClip.Create("Original alley reunion motif",data.Length,1,rate,false);clip.SetData(data,0);clips.Add(clip);return clip;
        }
        AudioClip PunchSound(bool blocked){const int rate=44100;var data=new float[(int)(rate*.19f)];var rng=new System.Random(blocked?419:733);float low=0;for(int j=0;j<data.Length;j++){float time=j/(float)rate,noise=(float)(rng.NextDouble()*2-1);low=Mathf.Lerp(low,noise,.12f);float attack=(1-Mathf.Exp(-time*1500f));float thump=Mathf.Sin(time*2*Mathf.PI*(blocked?118f:84f))*Mathf.Exp(-time*(blocked?45f:29f));float snap=(noise-low)*Mathf.Exp(-time*135f);data[j]=Mathf.Clamp(attack*(thump*(blocked?.38f:.58f)+snap*(blocked?.43f:.50f)+low*.34f*Mathf.Exp(-time*35f)),-.95f,.95f);}var clip=AudioClip.Create(blocked?"Forearm block / muted impact":"Punch / body thump and crack",data.Length,1,rate,false);clip.SetData(data,0);clips.Add(clip);return clip;}
        AudioClip InterfaceClick(){const int rate=44100;var samples=new float[(int)(rate*.105f)];for(int j=0;j<samples.Length;j++){float time=j/(float)rate;float ring=Mathf.Sin(time*2*Mathf.PI*820)*.29f+Mathf.Sin(time*2*Mathf.PI*1310)*.14f;float tap=Mathf.Sin(time*2*Mathf.PI*190)*.33f*Mathf.Exp(-time*90);samples[j]=(1-Mathf.Exp(-time*1800))*(ring*Mathf.Exp(-time*48)+tap);}var clip=AudioClip.Create("Brass editorial selector",samples.Length,1,rate,false);clip.SetData(samples,0);clips.Add(clip);return clip;}
        void BuildAudio(){
            wind=Noise("Desert wind",8,0);hit=PunchSound(false);blockHit=PunchSound(true);sting=Noise("Original minor chord",2,3);
            AudioListener.volume=Mathf.Clamp01(PlayerPrefs.GetFloat("Euphoria.MasterVolume",1));
            ambience=gameObject.AddComponent<AudioSource>();ambience.clip=wind;ambience.loop=true;ambience.volume=.1f;ambience.Play();
            coastBed=EnvironmentBed(true);townBed=EnvironmentBed(false);var soundBed=new GameObject("Location ambience");soundBed.transform.SetParent(transform,false);areaAmbience=soundBed.AddComponent<AudioSource>();areaAmbience.loop=true;areaAmbience.spatialBlend=.8f;areaAmbience.minDistance=3;areaAmbience.maxDistance=30;areaAmbience.playOnAwake=false;
            music=gameObject.AddComponent<AudioSource>();music.playOnAwake=false;music.clip=Resources.Load<AudioClip>("CampaignMusic/01_Startup_Menu");if(!music.clip)Debug.LogError("Required Track 01 missing; no procedural music fallback.");music.loop=true;music.spatialBlend=0;music.dopplerLevel=0;music.volume=0;if(music.clip)music.Play();
            openingMusic=gameObject.AddComponent<AudioSource>();openingMusic.playOnAwake=false;openingMusic.clip=Resources.Load<AudioClip>("CampaignMusic/02_Chapter_One_Opening");openingMusic.loop=false;openingMusic.spatialBlend=0;openingMusic.dopplerLevel=0;openingMusic.volume=0;
            chapterLoopMusic=gameObject.AddComponent<AudioSource>();chapterLoopMusic.playOnAwake=false;chapterLoopMusic.clip=Resources.Load<AudioClip>("CampaignMusic/03_Chapter_One_Loop");chapterLoopMusic.loop=true;chapterLoopMusic.spatialBlend=0;chapterLoopMusic.dopplerLevel=0;chapterLoopMusic.volume=0;
            flashbackMusic=gameObject.AddComponent<AudioSource>();flashbackMusic.playOnAwake=false;flashbackMusic.clip=Resources.Load<AudioClip>("CampaignMusic/04_Flashback_Loop");flashbackMusic.loop=true;flashbackMusic.spatialBlend=0;flashbackMusic.dopplerLevel=0;flashbackMusic.volume=0;
            firstPunchMusic=gameObject.AddComponent<AudioSource>();firstPunchMusic.playOnAwake=false;firstPunchMusic.clip=Resources.Load<AudioClip>("CampaignMusic/05_First_Punch");firstPunchMusic.loop=false;firstPunchMusic.spatialBlend=0;firstPunchMusic.dopplerLevel=0;firstPunchMusic.volume=0;
            SoundtrackCount=0;foreach(var source in new[]{music,openingMusic,chapterLoopMusic,flashbackMusic,firstPunchMusic}){if(source.clip){SoundtrackCount++;Debug.Log("Custom soundtrack loaded: "+source.clip.name+" / "+source.clip.length.ToString("F2")+" s");}else Debug.LogError("Required custom soundtrack clip not loaded.");}
            Debug.Log("Euphoria build "+Application.version+" / "+SoundtrackStatus);
            menuSound=gameObject.AddComponent<AudioSource>();menuSound.spatialBlend=0;uiTick=InterfaceClick();
            reunionTheme=ReunionTheme();var reunionAudio=new GameObject("Alley reunion score");reunionAudio.transform.SetParent(transform,false);reunionScore=reunionAudio.AddComponent<AudioSource>();reunionScore.clip=reunionTheme;reunionScore.loop=true;reunionScore.playOnAwake=false;reunionScore.spatialBlend=0;reunionScore.volume=0;
            var distantSteps=new GameObject("Distant alley footsteps");distantSteps.transform.SetParent(transform,false);reunionFootsteps=distantSteps.AddComponent<AudioSource>();reunionFootsteps.spatialBlend=1;reunionFootsteps.minDistance=1.5f;reunionFootsteps.maxDistance=22;reunionFootsteps.playOnAwake=false;
            cinematicCue=gameObject.AddComponent<AudioSource>();cinematicCue.spatialBlend=0;cinematicCue.playOnAwake=false;cinematicCue.volume=.8f;
            var s=new GameObject("Spatial chapter cues");s.transform.SetParent(transform,false);cues=s.AddComponent<AudioSource>();cues.spatialBlend=.75f;cues.minDistance=2;cues.maxDistance=25;
            for(int i=0;i<3;i++){dirtSteps[i]=StepClip(false,i);woodSteps[i]=StepClip(true,i);}
            var feet=new GameObject("Surface footsteps");feet.transform.SetParent(transform,false);footsteps=feet.AddComponent<AudioSource>();footsteps.spatialBlend=.5f;footsteps.minDistance=.6f;footsteps.maxDistance=5;
            BuildDust();
            var punch=new GameObject("Contact-local punch audio");punch.transform.SetParent(transform,false);punchCues=punch.AddComponent<AudioSource>();punchCues.spatialBlend=.85f;punchCues.minDistance=.75f;punchCues.maxDistance=10;
        }
        void OnDestroy(){if(Player){Player.SetCampaignLock(false);Player.CancelSlow();}Shader.SetGlobalFloat("_ReunionMood",0);if(dustMaterial)Destroy(dustMaterial);foreach(var c in clips)if(c)Destroy(c);if(fadeMaterial)Destroy(fadeMaterial);if(titleMaterial)Destroy(titleMaterial);if(overlayRoot)Destroy(overlayRoot);if(objectivePanel)Destroy(objectivePanel);if(vitalityPanel)Destroy(vitalityPanel);if(hudPaper)Destroy(hudPaper);if(hudInk)Destroy(hudInk);}
    }
}
