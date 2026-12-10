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
        AudioSource reunionFootsteps;Vector3 reunionAnchor;
        Rigidbody bag,entryMedalBody;CampaignWaistEquipment equipment;CampaignPencilGrip purseGrip,entryMedalGrip;EuphoriaRig rig;EuphoriaGrab[] hands;
        bool bagDetached,checkpointAlley,transition,initialMenu;
        CampaignCinematicPresentation presentation;
        public bool RegistrationRecorded=>PlayerPrefs.GetInt("Euphoria.EntryRegistered",0)!=0;
        public string CheckpointStamp=>PlayerPrefs.GetString("Euphoria.CheckpointStamp","No checkpoint saved");
        float stateAt,damageAt,voiceUntil,bagRecoveryAt;bool purseNeedsRecovery;
        TextMesh overlayText,titleKicker,titleDate,objectiveHud,healthHud,guideHud;Renderer overlay;Material fadeMaterial,titleMaterial,hudPaper,hudInk;GameObject overlayRoot,objectivePanel,vitalityPanel;
        Transform vitalityFill;Renderer[] objectiveBacking,vitalityBacking;readonly MaterialPropertyBlock hudBlock=new();float objectiveOpacity,vitalityOpacity,appliedObjectiveOpacity=-1,appliedVitalityOpacity=-1;float cueUntil;string interactionCue="";string lastObjective="",wrappedObjective="";int lastTextLevel=-1,lastHealth=-1;
        AudioSource cinematicCue;
        AudioSource ambience,cues,punchCues,music,menuSound,footsteps,areaAmbience;
        const float MusicGain=.55f;bool musicStarted,musicEnding;
        public int SoundtrackCount {get;private set;}
        public string SoundtrackStatus=>SoundtrackCount==1?"CUSTOM MUSIC 1/1":"MUSIC MISSING 0/1";
        AudioClip wind,hit,blockHit,uiTick,coastBed,townBed;readonly AudioClip[] dirtSteps=new AudioClip[3],woodSteps=new AudioClip[3];
        ParticleSystem dustPool;Material dustMaterial;Vector3 lastStepPosition;float stepTravel;int stepIndex;readonly List<AudioClip> clips=new();
        static CampaignChapter activeFootstepChapter;
        readonly List<AudioClip> sandSteps=new();
        readonly List<AudioClip> punchSamples=new();
        readonly AudioSource[] punchVoices=new AudioSource[6];
        int lastPunch=-1;
        readonly AudioSource[] stepVoices=new AudioSource[8];
        readonly RaycastHit[] footHits=new RaycastHit[16];
        int lastSand=-1,lastWood=-1,lastDirt=-1;bool warnedMissingSand;
        public static void FootPlanted(Vector3 ankle,float soleHeight,float speed,bool player){
            var chapter=activeFootstepChapter;if(chapter)chapter.PlayFootContact(ankle,soleHeight,speed,player);
        }
        void PlayFootContact(Vector3 ankle,float soleHeight,float speed,bool player){
            if(GameplayPaused||!world||!Player||!Player.HeadTransform||!EuphoriaRig.Finite(ankle)||!EuphoriaRig.Finite(speed)||!EuphoriaRig.Finite(soleHeight))return;
            float listenerDistance=(Player.HeadTransform.position-ankle).sqrMagnitude;
            if(!player&&listenerDistance>144f)return;
            int mask=~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer));
            int count=Physics.RaycastNonAlloc(ankle+Vector3.up*.08f,Vector3.down,footHits,soleHeight+.24f,mask,QueryTriggerInteraction.Ignore);
            int best=-1;float nearest=float.PositiveInfinity;
            for(int i=0;i<count;i++){var hit=footHits[i];if(!hit.collider||hit.rigidbody||hit.normal.y<.60f||Mathf.Abs(ankle.y-soleHeight-hit.point.y)>.13f)continue;if(hit.distance<nearest){nearest=hit.distance;best=i;}}
            if(best<0)return;var ground=footHits[best];Vector3 pos=ground.point;
            string name=ground.collider.name;
            bool wood=name.IndexOf("plank",System.StringComparison.OrdinalIgnoreCase)>=0||name.IndexOf("boardwalk",System.StringComparison.OrdinalIgnoreCase)>=0||name.IndexOf("wood",System.StringComparison.OrdinalIgnoreCase)>=0;
            // Archived camp collision uses one mesh for multiple surfaces; classify its office footprint only.
            wood|=world.CompactCampActive&&pos.z>3.18f&&pos.z<7.90f&&Mathf.Abs(pos.x)<2.65f&&pos.y>.015f;
            AudioSource voice=null;foreach(var v in stepVoices)if(v&&!v.isPlaying){voice=v;break;}
            // Do not consume the no-repeat history for a step which cannot play.
            if(!voice)return;
            AudioClip clip=null;int selected=-1;bool sand=!wood&&world.CompactCampActive&&sandSteps.Count>0;
            if(sand){selected=NextStepVariant(sandSteps.Count,lastSand);clip=sandSteps[selected];}
            else{var set=wood?woodSteps:dirtSteps;selected=NextStepVariant(set.Length,wood?lastWood:lastDirt);clip=set[selected];}
            if(!clip)return;
            voice.transform.position=pos+Vector3.up*.025f;voice.pitch=Random.Range(.94f,1.06f)*Mathf.Lerp(.96f,1.06f,Mathf.Clamp01(speed/2.5f));
            voice.volume=Mathf.Lerp(.20f,.47f,Mathf.Clamp01(speed/2.5f))*(player?1f:.78f);
            voice.clip=clip;voice.Play();if(sand)lastSand=selected;else if(wood)lastWood=selected;else lastDirt=selected;
        }
        static int NextStepVariant(int count,int previous){if(count<=1)return 0;if(previous<0||previous>=count)return Random.Range(0,count);int i=Random.Range(0,count-1);return i>=previous?i+1:i;}
        readonly Color ink=new Color(.98f,.86f,.65f);
        public void Setup(EuphoriaQuestPlayer player){
            Player=player;if(PlayerPrefs.GetInt("Euphoria.Chapter1Checkpoint",0)>1)PlayerPrefs.SetInt("Euphoria.Chapter1Checkpoint",1);PlayerPrefs.DeleteKey("Euphoria.Chapter1Flashback");PlayerPrefs.Save();Performance=gameObject.AddComponent<CampaignPerformance>();hands=player.CampaignHands;
            BuildAudio();StrikeFocus=gameObject.AddComponent<CampaignStrikeFocus>();StrikeFocus.Setup(this,ambience.gameObject,areaAmbience.gameObject,footsteps.gameObject);BuildOverlay();presentation=gameObject.AddComponent<CampaignCinematicPresentation>();presentation.Setup(player.HeadTransform);dialogue=gameObject.AddComponent<CampaignDialogue>();dialogue.Setup(player,this);Enter(Phase.Menu,"CHAPTER I  •  A BORROWED FUTURE");StartCoroutine(BootPresentation());
        }
        IEnumerator BootPresentation(){
            transition=true;Player.SetCampaignLock(true);overlay.enabled=true;fadeMaterial.SetFloat("_Alpha",1);yield return null;
            while(!Player.HeadReady||!Application.isFocused)yield return null;
            presentation.Begin(true,"EUPHORIA VR","Preparing the frontier");yield return null;yield return LoadArea(false,true);presentation.Report(1,"Ready");yield return null;
            StartContinuousMusic();presentation.RevealLogo();float elapsed=0,duration=CampaignInterfaceStyle.ReducedMotion?1.2f:3.6f;
            while(elapsed<duration){if(Application.isFocused&&Player.HeadReady)elapsed+=Time.unscaledDeltaTime;float revealTime=music&&music.isPlaying?Mathf.Min(duration,music.time):elapsed;presentation.LogoProgress(revealTime/duration);yield return null;}
            presentation.Hide();yield return Fade(0,.85f);transition=false;Player.SetCampaignLock(false);initialMenu=true;if(!Player.MenuOpen)Player.OpenCampaignMenu();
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
            if(presentation&&presentation.DateVisible&&!transition&&Player.MenuOpen)presentation.Hide();
            UpdateFrontierHud();
            UpdateReunionAtmosphere();
            if(transition)return;
            if(!initialMenu&&Player.HeadReady){initialMenu=true;if(IsMenu&&!Player.MenuOpen)Player.OpenCampaignMenu();}
            if(Paused){voiceUntil+=Time.unscaledDeltaTime;lastStepPosition=Head;stepTravel=0;stateAt+=Time.unscaledDeltaTime;return;}
            if(IsMenu){if(!Player.MenuOpen&&Age>1f)Player.OpenCampaignMenu();return;}
            // Footstep audio is driven by gait landings, never by head travel.
            if(Head.y<CampaignWorld.FrontierHeight(Head.x,Head.z)-.25f||!world.ContainsPlayable(Head,1.0f)){RestartCheckpoint();return;}
            if((State==Phase.Arrival||State==Phase.Signing)&&!writing){Debug.LogError("Registration document missing; restoring checkpoint");RestartCheckpoint();return;}
            if(State==Phase.Arrival&&Head.z>3.45f&&Head.z<4.9f&&Mathf.Abs(Head.x)<1.5f){
                Enter(Phase.Signing,"Sign the registration document");
                Say("clerk_01_registration","Clerk: Twelve hundred dollars, and a name for the record. Sign here, if you please.",5.5f);
                // Linear registration: present the paper and pencil without a dialogue selection.
                if(writing){if(world.OfficerHead)writing.SetClerk(world.OfficerHead.parent.GetComponent<CampaignTownMotion>());writing.Present();}
            }
            if(State==Phase.Signing&&!DialogueActive&&writing&&!writing.Signed&&!signingReminder&&Age>20f&&!writing.AnyPencilHeld&&Head.z>3.5f&&Head.z<5f&&Mathf.Abs(Head.x)<1.5f){signingReminder=true;Say("clerk_02_reminder","Clerk: On the line at the bottom, if you please.",4.5f);}
            if(State==Phase.Signing&&writing&&writing.Signed&&Time.unscaledTime-writing.LastMark>.85f&&!writing.AnyPencilHeld){
                dialogue.CancelChoices();writing.Stamp();world.IssueEntryItems();PlayerPrefs.SetInt("Euphoria.EntryRegistered",1);PlayerPrefs.Save();Enter(Phase.Registered,"Wait for the clerk to present your medal");
                Say("clerk_03_registered","Clerk: Number 369. Keep that medal. I hope to see you in New York.",5.5f);
            }
            // Finish only after the physical medal is secured and the player leaves the office.
            if(State==Phase.Registered){UpdateRegistrationMedal();if(entryMedalGrip&&equipment&&entryMedalGrip.Settled&&equipment.Contains(entryMedalGrip)&&Head.z<2.65f){StartCoroutine(Finish(true,true));return;}}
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
        void UpdateRegistrationMedal(){
            if(!entryMedalBody||!entryMedalGrip||!equipment){RestartCheckpoint();return;}
            if(!world.EntryItemsReady){if(Age>12f&&!world.EntryPresentationRunning)world.IssueEntryItems();return;}
            bool secured=entryMedalGrip.Settled&&equipment.Contains(entryMedalGrip);
            string objective=secured?"Leave the registration office":Held(entryMedalBody)?"Place the medal in your left hip satchel":"Pick up the medal and place it in your left satchel";
            if(Objective!=objective){Objective=objective;stateAt=Time.unscaledTime;}
            if(secured||entryMedalGrip.Stowed||Held(entryMedalBody))return;
            Vector3 p=entryMedalBody.position;
            if(float.IsNaN(p.sqrMagnitude)||float.IsInfinity(p.sqrMagnitude)||p.y<CampaignWorld.FrontierHeight(p.x,p.z)-.25f||!world.ContainsPlayable(p,.25f)||Vector3.Distance(p,CampaignWorld.EntryMedalRest)>3.5f){
                // Recover the same object at its original counter location, never spawn a duplicate.
                if(!entryMedalBody.isKinematic){entryMedalBody.linearVelocity=Vector3.zero;entryMedalBody.angularVelocity=Vector3.zero;}
                entryMedalBody.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;entryMedalBody.isKinematic=true;
                entryMedalBody.interpolation=RigidbodyInterpolation.None;entryMedalBody.position=CampaignWorld.EntryMedalRest;entryMedalBody.rotation=Quaternion.identity;Physics.SyncTransforms();
                InterfaceCue("MEDAL RETURNED TO THE COUNTER");
            }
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
                if(distance<5.2f){Beat(ReunionBeat.Notice);opponent.SetReunionAct(1);if(!recognitionCue)recognitionCue=true;}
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
            if(GameplayPaused||float.IsNaN(point.sqrMagnitude)||float.IsInfinity(point.sqrMagnitude)||float.IsNaN(strength)||float.IsInfinity(strength)||strength<=0)return;
            // Both verified player fist impacts and accepted NPC strike contacts use this callback.
            AudioSource voice=null;foreach(var candidate in punchVoices)if(candidate&&!candidate.isPlaying){voice=candidate;break;}
            // Bounded independent emitters preserve earlier contacts' spatial position and pitch.
            if(!voice)return;
            AudioClip clip=blocked&&blockHit?blockHit:hit;int selected=-1;
            if(!blocked&&punchSamples.Count>0){selected=NextStepVariant(punchSamples.Count,lastPunch);clip=punchSamples[selected];}
            if(!clip)return;
            float power=Mathf.InverseLerp(1.5f,9f,strength);
            voice.transform.position=point;
            voice.pitch=Mathf.Lerp(1.06f,.94f,power)+Random.Range(-.025f,.025f);
            voice.volume=Mathf.Lerp(.30f,.92f,power);
            voice.clip=clip;voice.Play();
            // Only an audible scheduled punch advances the exclusion history.
            if(selected>=0)lastPunch=selected;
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
        public void ReceiveHit(float severity){
            if(State!=Phase.Fight||Paused||Time.unscaledTime<damageAt)return;
            damageAt=Time.unscaledTime+.8f;PlayerHealth=Mathf.Clamp01(PlayerHealth-Mathf.Clamp(severity,.04f,.13f));
        }
        public void PreparePause(){if(equipment)equipment.RefreshPose();}
        public void BeginChapter(){if(!transition){PlayerPrefs.SetInt("Euphoria.EntryRegistered",0);PlayerPrefs.Save();StartCoroutine(StartFrom(false,true));}}
        void StartContinuousMusic(){
            if(musicStarted||!music||!music.clip)return;
            musicStarted=true;music.volume=0;music.Play();
        }
        void UpdateCampaignMusic(){
            // One campaign-owned loop, never restarted on scene changes, punches or pauses.
            if(musicStarted&&music)music.volume=Mathf.MoveTowards(music.volume,musicEnding?0:MusicVolume*MusicGain,Time.unscaledDeltaTime*1.6f);
        }
        void SaveCheckpoint(bool alley){PlayerPrefs.SetString("Euphoria.CheckpointStamp",System.DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm")+" UTC");PlayerPrefs.SetInt("Euphoria.Chapter1Checkpoint",alley?2:1);if(alley)PlayerPrefs.SetInt("Euphoria.Chapter1Flashback",1);PlayerPrefs.Save();}
        public void RestartCheckpoint(){if(!transition)StartCoroutine(StartFrom(false,IsMenu));}
        public void ReturnToMenu(){if(!transition)StartCoroutine(ToMenu());}
        IEnumerator ToMenu(){
            transition=true;Player.SetCampaignLock(true);presentation.Hide();StopVoice();Player.CloseMenu();yield return Fade(1,.5f);presentation.Begin(true,"RETURN TO THE FRONTIER","Preparing title scene");yield return LoadArea(false,true);presentation.Report(1,"Ready");yield return null;presentation.Hide();Enter(Phase.Menu,"CHAPTER I  •  A BORROWED FUTURE");checkpointAlley=false;yield return Fade(0,.45f);transition=false;Player.SetCampaignLock(false);Player.OpenCampaignMenu();
        }
        IEnumerator StartFrom(bool alley,bool playOpening=false){
            alley=false; // Retired scene cannot be loaded through the campaign entry point.
            bool fromTitle=IsMenu;transition=true;Player.SetCampaignLock(true);presentation.Hide();StopVoice();Player.CloseMenu();yield return Fade(1,.65f);if(alley){if(cinematicCue)cinematicCue.Stop();}presentation.Begin(false,"A BORROWED FUTURE","SAN DIEGO  /  SEPTEMBER 23, 1890");
            yield return null;yield return LoadArea(alley);checkpointAlley=alley;SaveCheckpoint(alley);presentation.Report(1,"The frontier awaits");yield return null;yield return presentation.CompleteHold();presentation.Hide();
            Enter(alley?Phase.Approach:Phase.Arrival,alley?"Follow the service lane north":"Follow the race boulevard to the entry office");SetTitle("");
            // No date card over the player's view. Keep the black-to-world fade.
            yield return Fade(0,fromTitle?.90f:.65f,false);
            transition=false;Player.SetCampaignLock(false);
        }
        IEnumerator Flashback(){
            transition=true;Player.SetCampaignLock(true);StopVoice();yield return Fade(1,1.35f);if(cinematicCue)cinematicCue.Stop();SetTitle("THREE MONTHS EARLIER\nJUNE 1890");yield return TitleHold(3.4f);
            yield return LoadArea(true);checkpointAlley=true;SaveCheckpoint(true);Enter(Phase.Approach,"Follow the service lane north");yield return null;SetTitle("");yield return Fade(0,1.1f);transition=false;Player.SetCampaignLock(false);
        }
        IEnumerator Finish(bool success,bool registration=false){
            transition=true;Player.SetCampaignLock(true);presentation.Hide();StopVoice();
            if(success){PlayerPrefs.SetInt("Euphoria.Chapter1Complete",1);PlayerPrefs.DeleteKey("Euphoria.Chapter1Checkpoint");PlayerPrefs.Save();}
            if(registration){musicEnding=true;Player.CloseMenu();}
            yield return Fade(1,.9f,!registration);if(cinematicCue)cinematicCue.Stop();
            if(registration&&music){music.Stop();musicStarted=false;music.volume=0;}
            if(!success){SetTitle("CHECKPOINT FAILED");yield return TitleHold(2.8f);}
            if(!registration)presentation.Begin(true,"RETURN TO THE FRONTIER","Preparing title scene");yield return LoadArea(false,true);presentation.Report(1,"Ready");yield return null;presentation.Hide();SetTitle("");Enter(registration?Phase.Menu:success?Phase.Complete:Phase.Failed,registration?"CHAPTER I  •  A BORROWED FUTURE":success?"Chapter I complete.":"Try the checkpoint again.");
            if(registration){musicEnding=false;StartContinuousMusic();}
            yield return Fade(0,.5f,false);transition=false;Player.SetCampaignLock(false);Player.OpenCampaignMenu();
        }
        IEnumerator LoadArea(bool alley,bool title=false){
            presentation.Report(.04f,"Releasing previous scene");
            if(StrikeFocus)StrikeFocus.Abort();StopVoice();Beat(ReunionBeat.Distant);recognitionCue=false;reunionLight=0;nextAlleyDust=nextDistantStep=0;if(reunionFootsteps)reunionFootsteps.Stop();Shader.SetGlobalFloat("_ReunionMood",0);voiceUntil=0;cueUntil=0;interactionCue="";lastObjective="";lastTextLevel=lastHealth=-1;objectiveOpacity=vitalityOpacity=0;signingReminder=fightBark=false;fightDelay=6f;
            Player.ReleaseHands();Player.CancelSlow();if(dustPool)dustPool.Clear();foreach(var voice in stepVoices)if(voice)voice.Stop();foreach(var voice in punchVoices)if(voice)voice.Stop();stepTravel=0;if(world){world.gameObject.SetActive(false);Destroy(world.gameObject);}
            rig=null;writing=null;opponent=null;bag=null;entryMedalBody=null;entryMedalGrip=null;purseGrip=null;equipment=null;bagDetached=false;bagRecoveryAt=0;purseNeedsRecovery=false;PlayerHealth=1;damageAt=0;
            var root=new GameObject(title?"Title screen / Pacific overlook":alley?"Chapter I / Flashback town":"Chapter I / Registration square");root.transform.SetParent(transform,false);world=root.AddComponent<CampaignWorld>();yield return world.BuildStages(alley,title,presentation.Report);presentation.Report(.95f,"Preparing player and chapter interactions");yield return null;
            if(areaAmbience){areaAmbience.Stop();areaAmbience.clip=alley?townBed:coastBed;areaAmbience.transform.position=alley?new Vector3(1,2.2f,10):new Vector3(-12,1,5);areaAmbience.volume=0;areaAmbience.Play();}
            Player.SetCampaignBounds(title?new Rect(-11,-5,22,21):world.PlayableBounds);Player.TeleportCampaign(title?Vector3.zero:world.CompactCampActive?new Vector3(0,0,-3f):CampaignWorld.FrontierPoint(alley?"flashback_spawn":"race_spawn"),Quaternion.identity);Player.SetCampaignOutfit(alley);lastStepPosition=Head;
            if(title){if(ambience){ambience.pitch=1.04f;ambience.volume=transition?0:.10f;}Physics.SyncTransforms();yield break;}
            world.TrackContact(Player.HeadTransform,.74f,.63f);
            var waist=new GameObject("Player left hip equipment");waist.transform.SetParent(root.transform,false);equipment=waist.AddComponent<CampaignWaistEquipment>();equipment.Setup(this,Player,world.Leather,world.Dark,world.Canvas);
            if(!alley){
                var sheet=new GameObject("Secured registration document");sheet.transform.SetParent(root.transform,false);sheet.transform.position=world.OnRegistrationDesk(-.10f,4.83f,.004f);
                writing=sheet.AddComponent<CampaignWriting>();writing.Build(hands,world.OnRegistrationDesk(.24f,4.84f,.024f),world.Wood,world.Iron);
                if(world.EntryMedal){entryMedalBody=world.EntryMedal.GetComponent<Rigidbody>();entryMedalGrip=world.EntryMedal.GetComponent<CampaignPencilGrip>();if(entryMedalGrip)entryMedalGrip.Equipment=equipment;}
                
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
                case Phase.Signing:return "GRIP THE PENCIL AND SIGN THE PAPER";
                case Phase.Registered:return !world.EntryItemsReady?"THE CLERK IS PREPARING YOUR MEDAL":entryMedalGrip&&equipment&&equipment.Contains(entryMedalGrip)?"WALK OUT OF THE OFFICE":"GRIP MEDAL, RELEASE AT LEFT HIP";
                case Phase.Argument:return DialogueActive?"RIGHT STICK: SELECT   /   A: REPLY":"APPROACH TO HEAR YOUR OLD FRIEND";
                case Phase.Fight:return "GRIP TO GRAB   /   PHYSICAL PUNCHES";
                case Phase.Retrieve:return "GRIP PURSE, RELEASE AT LEFT HIP";
                default:return "";
            }
        }
        void UpdateFrontierHud(){
            // Immersive campaign: no head-locked objectives, hints or health text.
            if(objectivePanel&&objectivePanel.activeSelf)objectivePanel.SetActive(false);
            if(vitalityPanel&&vitalityPanel.activeSelf)vitalityPanel.SetActive(false);
        }
        void SetTitle(string s){
            // Fade is a separate renderer; suppress only the on-screen lettering.
            if(overlayText)overlayText.text="";
            if(titleKicker)titleKicker.text="";
            if(titleDate)titleDate.text="";
        }
        void TitleOpacity(float a){if(overlayText)overlayText.color=new Color(.96f,.87f,.72f,a);if(titleKicker)titleKicker.color=new Color(.87f,.66f,.36f,a);if(titleDate)titleDate.color=new Color(.87f,.84f,.76f,a);}
        IEnumerator TitleHold(float duration){float t=0;TitleOpacity(0);while(t<duration){if(Application.isFocused)t+=Mathf.Min(Time.unscaledDeltaTime,.05f);float a=Mathf.Min(Mathf.Clamp01(t/.45f),Mathf.Clamp01((duration-t)/.45f));TitleOpacity(CampaignApprovedActor.Ease(a));yield return null;}SetTitle("");}
        IEnumerator Fade(float target,float seconds,bool inkEffect=true){
            Player.SetCampaignLock(true);float initial=fadeMaterial.GetFloat("_Alpha");float elapsed=0;overlay.enabled=true;
            float startVolume=ambience?ambience.volume:0,endVolume=target>.5f?0:(ambience&&ambience.pitch<.9f?.13f:.10f);
            while(elapsed<seconds){if(Application.isFocused)elapsed+=Mathf.Min(Time.unscaledDeltaTime,.05f);float u=CampaignApprovedActor.Ease(elapsed/Mathf.Max(.01f,seconds));fadeMaterial.SetFloat("_InkMotion",inkEffect&&!CampaignInterfaceStyle.ReducedMotion?1:0);fadeMaterial.SetFloat("_Alpha",Mathf.Lerp(initial,target,u));if(ambience)ambience.volume=Mathf.Lerp(startVolume,endVolume,u);yield return null;}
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
        AudioClip PunchSound(bool blocked){const int rate=44100;var data=new float[(int)(rate*.19f)];var rng=new System.Random(blocked?419:733);float low=0;for(int j=0;j<data.Length;j++){float time=j/(float)rate,noise=(float)(rng.NextDouble()*2-1);low=Mathf.Lerp(low,noise,.12f);float attack=(1-Mathf.Exp(-time*1500f));float thump=Mathf.Sin(time*2*Mathf.PI*(blocked?118f:84f))*Mathf.Exp(-time*(blocked?45f:29f));float snap=(noise-low)*Mathf.Exp(-time*135f);data[j]=Mathf.Clamp(attack*(thump*(blocked?.38f:.58f)+snap*(blocked?.43f:.50f)+low*.34f*Mathf.Exp(-time*35f)),-.95f,.95f);}var clip=AudioClip.Create(blocked?"Forearm block / muted impact":"Punch / body thump and crack",data.Length,1,rate,false);clip.SetData(data,0);clips.Add(clip);return clip;}
        AudioClip InterfaceClick(){const int rate=44100;var samples=new float[(int)(rate*.105f)];for(int j=0;j<samples.Length;j++){float time=j/(float)rate;float ring=Mathf.Sin(time*2*Mathf.PI*820)*.29f+Mathf.Sin(time*2*Mathf.PI*1310)*.14f;float tap=Mathf.Sin(time*2*Mathf.PI*190)*.33f*Mathf.Exp(-time*90);samples[j]=(1-Mathf.Exp(-time*1800))*(ring*Mathf.Exp(-time*48)+tap);}var clip=AudioClip.Create("Brass editorial selector",samples.Length,1,rate,false);clip.SetData(samples,0);clips.Add(clip);return clip;}
        void BuildAudio(){
            wind=Noise("Desert wind",8,0);hit=PunchSound(false);blockHit=PunchSound(true);
            AudioListener.volume=Mathf.Clamp01(PlayerPrefs.GetFloat("Euphoria.MasterVolume",1));
            ambience=gameObject.AddComponent<AudioSource>();ambience.clip=wind;ambience.loop=true;ambience.volume=.1f;ambience.Play();
            coastBed=EnvironmentBed(true);townBed=EnvironmentBed(false);var soundBed=new GameObject("Location ambience");soundBed.transform.SetParent(transform,false);areaAmbience=soundBed.AddComponent<AudioSource>();areaAmbience.loop=true;areaAmbience.spatialBlend=.8f;areaAmbience.minDistance=3;areaAmbience.maxDistance=30;areaAmbience.playOnAwake=false;
            music=gameObject.AddComponent<AudioSource>();music.playOnAwake=false;music.clip=Resources.Load<AudioClip>("CampaignMusic/Dance_with_STEEL_BALL_RUN_2");music.loop=true;music.spatialBlend=0;music.dopplerLevel=0;music.volume=0;music.priority=24;
            SoundtrackCount=music.clip?1:0;if(music.clip)Debug.Log("Continuous custom soundtrack loaded: "+music.clip.name+" / "+music.clip.length.ToString("F2")+" s");else Debug.LogError("Required continuous soundtrack missing; no fallback music.");
            Debug.Log("Euphoria build "+Application.version+" / "+SoundtrackStatus);
            menuSound=gameObject.AddComponent<AudioSource>();menuSound.spatialBlend=0;uiTick=InterfaceClick();
            var distantSteps=new GameObject("Distant alley footsteps");distantSteps.transform.SetParent(transform,false);reunionFootsteps=distantSteps.AddComponent<AudioSource>();reunionFootsteps.spatialBlend=1;reunionFootsteps.minDistance=1.5f;reunionFootsteps.maxDistance=22;reunionFootsteps.playOnAwake=false;
            cinematicCue=gameObject.AddComponent<AudioSource>();cinematicCue.spatialBlend=0;cinematicCue.playOnAwake=false;cinematicCue.volume=.8f;
            var s=new GameObject("Spatial chapter cues");s.transform.SetParent(transform,false);cues=s.AddComponent<AudioSource>();cues.spatialBlend=.75f;cues.minDistance=2;cues.maxDistance=25;
            for(int i=0;i<3;i++){dirtSteps[i]=StepClip(false,i);woodSteps[i]=StepClip(true,i);}
            var feet=new GameObject("Surface footsteps");feet.transform.SetParent(transform,false);footsteps=feet.AddComponent<AudioSource>();footsteps.spatialBlend=1;footsteps.minDistance=.7f;footsteps.maxDistance=12;footsteps.playOnAwake=false;
            activeFootstepChapter=this;
            for(int i=1;i<=8;i++){var sample=Resources.Load<AudioClip>("CampaignFootsteps/Sand_Footstep_"+i.ToString("00"));if(sample)sandSteps.Add(sample);}
            if(sandSteps.Count!=8&&!warnedMissingSand){warnedMissingSand=true;Debug.LogWarning("Sand footsteps: loaded "+sandSteps.Count+"/8 supplied samples; synthesized dirt fallback remains available.");}
            stepVoices[0]=footsteps;for(int i=1;i<stepVoices.Length;i++){var emitter=new GameObject("Footstep voice "+i);emitter.transform.SetParent(transform,false);var voice=emitter.AddComponent<AudioSource>();voice.playOnAwake=false;voice.spatialBlend=1;voice.minDistance=.7f;voice.maxDistance=12;stepVoices[i]=voice;}
            foreach(var voice in stepVoices){voice.dopplerLevel=0;voice.rolloffMode=AudioRolloffMode.Logarithmic;voice.priority=144;}
            BuildDust();
            for(int i=1;i<=4;i++){var sample=Resources.Load<AudioClip>("CampaignPunches/Punch_"+i.ToString("00"));if(sample)punchSamples.Add(sample);}
            if(punchSamples.Count!=4)Debug.LogWarning("Punch SFX: loaded "+punchSamples.Count+"/4 supplied recordings; synthesized impact fallback available.");
            for(int i=0;i<punchVoices.Length;i++){
                var punch=new GameObject("Contact-local punch audio "+i);punch.transform.SetParent(transform,false);
                var voice=punch.AddComponent<AudioSource>();voice.playOnAwake=false;voice.spatialBlend=.90f;voice.minDistance=.75f;voice.maxDistance=12;voice.dopplerLevel=0;voice.priority=96;voice.rolloffMode=AudioRolloffMode.Logarithmic;punchVoices[i]=voice;
            }
            punchCues=punchVoices[0];
        }
        void OnDestroy(){if(activeFootstepChapter==this)activeFootstepChapter=null;if(Player){Player.SetCampaignLock(false);Player.CancelSlow();}Shader.SetGlobalFloat("_ReunionMood",0);if(dustMaterial)Destroy(dustMaterial);foreach(var c in clips)if(c)Destroy(c);if(fadeMaterial)Destroy(fadeMaterial);if(titleMaterial)Destroy(titleMaterial);if(overlayRoot)Destroy(overlayRoot);if(objectivePanel)Destroy(objectivePanel);if(vitalityPanel)Destroy(vitalityPanel);if(hudPaper)Destroy(hudPaper);if(hudInk)Destroy(hudInk);}
    }
}
