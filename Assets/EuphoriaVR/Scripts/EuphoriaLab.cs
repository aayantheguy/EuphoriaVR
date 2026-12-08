using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Rendering;

namespace EuphoriaVR {
    // Add to an empty scene object. Desktop camera and buttons are optional.
    public sealed class EuphoriaLab : MonoBehaviour {
        public bool desktopTest=true;
        public bool createFloor=true;
        public bool selectiveSelfCollision=true;
        public Vector3 npcFeet=new Vector3(0,.045f,2);
        [Range(0,1)] public float strength=.82f;
        EuphoriaRig rig;
        readonly List<EuphoriaRig> bots=new();
        public const int MaxBots=3;
        public int BotCount{get{bots.RemoveAll(bot=>!bot);if(!rig&&bots.Count>0)rig=bots[0];return bots.Count;}}
        public string GripStatus{get{foreach(var bot in bots)if(bot&&bot.SingleLegGrip)return "SINGLE LEG";foreach(var bot in bots)if(bot&&bot.GrabCount>0)return "HELD";return "FREE";}}
        EuphoriaBloodWorld bloodWorld; EuphoriaSpawnTool spawnTool;
        public void RecallSpawnTool(){if(spawnTool){spawnTool.ReturnToTable();return;}if(createFloor)spawnTool=EuphoriaSpawnTool.Create(transform,this);}
        public int BloodQuality {get;private set;}=1;
        public string BloodLabel=>BloodQuality==0?"OFF":BloodQuality==1?"BALANCED":"HIGH";
        public void ClearBlood(){if(bloodWorld)bloodWorld.Clear();foreach(var bot in bots)if(bot){var s=bot.GetComponentInChildren<EuphoriaSurfaceBlood>();if(s)s.Clear();}}
        public void CycleBloodQuality(){BloodQuality=(BloodQuality+1)%3;ApplyBloodQuality();}
        void ApplyBloodQuality(){if(bloodWorld)bloodWorld.Quality=BloodQuality;foreach(var bot in bots)if(bot){var s=bot.GetComponentInChildren<EuphoriaSurfaceBlood>();if(s)s.Quality=BloodQuality;}if(BloodQuality==0)ClearBlood();PlayerPrefs.SetInt("Euphoria.BloodQuality",BloodQuality);PlayerPrefs.Save();}
        public bool RemoveBot(){bots.RemoveAll(b=>!b);if(bots.Count<=1)return false;var bot=bots[bots.Count-1];bots.RemoveAt(bots.Count-1);bot.gameObject.SetActive(false);Destroy(bot.gameObject);return true;}
        public void ResetSettings(){ChangeStrength(.82f-strength);if(!AutoGetUp)ToggleGetUp();if(!StandAssistEnabled)ToggleStandAssist();BloodQuality=1;ApplyBloodQuality();}
        bool highQuality; public bool AutoGetUp {get;private set;}=true;
        public string Status=>rig?rig.State:"No bot";
        public bool StandAssistEnabled {get;private set;}=true;
        public void ToggleStandAssist(){StandAssistEnabled=!StandAssistEnabled;foreach(var bot in bots)if(bot&&bot.Balance)bot.Balance.StandingAssist=StandAssistEnabled;PlayerPrefs.SetInt("Euphoria.StandAssist",StandAssistEnabled?1:0);PlayerPrefs.Save();}
        public void RecoverBots(){foreach(var bot in bots)if(bot){bot.Condition.ResetCondition();bot.ResumeMuscles();}}
        public void ChangeStrength(float delta){strength=Mathf.Clamp(strength+delta,.15f,1);foreach(var bot in bots)if(bot)bot.muscleStrength=strength;PlayerPrefs.SetFloat("Euphoria.Strength",strength);PlayerPrefs.Save();}
        public void ToggleGetUp(){AutoGetUp=!AutoGetUp;foreach(var bot in bots)if(bot&&bot.Balance)bot.Balance.AutoGetUp=AutoGetUp;PlayerPrefs.SetInt("Euphoria.Recovery",AutoGetUp?1:0);PlayerPrefs.Save();}
        public void ResetArena(){if(bloodWorld)bloodWorld.Clear();foreach(Transform child in transform){if(child.name=="Foundation"&&child.gameObject.activeSelf)continue;child.gameObject.SetActive(false);Destroy(child.gameObject);}if(createFloor){EuphoriaArena.Build(transform);spawnTool=EuphoriaSpawnTool.Create(transform,this);}Physics.SyncTransforms();Spawn();}
        void OnDestroy(){ClearBots();}
        public EuphoriaRig PrimaryBot=>rig;
        public void ResetNPC()=>Spawn();
        void Start(){
            if(!desktopTest){if(PlayerPrefs.GetInt("Euphoria.BalanceRevision",0)<1){PlayerPrefs.SetFloat("Euphoria.Strength",.82f);PlayerPrefs.SetInt("Euphoria.BalanceRevision",1);PlayerPrefs.Save();}strength=Mathf.Clamp(PlayerPrefs.GetFloat("Euphoria.Strength",strength),.15f,1);AutoGetUp=PlayerPrefs.GetInt("Euphoria.Recovery",1)!=0;}
            StandAssistEnabled=PlayerPrefs.GetInt("Euphoria.StandAssist",1)!=0;bloodWorld=gameObject.AddComponent<EuphoriaBloodWorld>();BloodQuality=Mathf.Clamp(PlayerPrefs.GetInt("Euphoria.BloodQuality",1),0,2);bloodWorld.Quality=BloodQuality;
            if(createFloor){try{EuphoriaArena.Build(transform);spawnTool=EuphoriaSpawnTool.Create(transform,this);Debug.Log("Euphoria: arena initialized.");}catch(System.Exception e){Debug.LogException(e,this);}}
            Physics.SyncTransforms();
            if(desktopTest && Camera.main==null){var cam=new GameObject("Test Camera"); cam.tag="MainCamera"; cam.AddComponent<Camera>(); cam.transform.position=new Vector3(2.8f,2.2f,-2); cam.transform.LookAt(npcFeet+Vector3.up*.9f);}
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.78f,.82f,.88f);RenderSettings.ambientIntensity=1f;
            var key=new GameObject("Lab Key Light").AddComponent<Light>();key.type=LightType.Directional;key.transform.rotation=Quaternion.Euler(48,-35,0);key.intensity=.95f;key.shadows=LightShadows.None;key.color=new Color(1f,.97f,.91f);
            var fill=new GameObject("Lab Fill Light").AddComponent<Light>();fill.type=LightType.Directional;fill.transform.rotation=Quaternion.Euler(35,145,0);fill.intensity=.55f;fill.shadows=LightShadows.None;fill.color=new Color(.82f,.91f,1f);
            QualitySettings.pixelLightCount=2;
            if(CampaignInkCast.Available){Shader.SetGlobalVector("_CampaignSunDirection",-key.transform.forward);Shader.SetGlobalColor("_CampaignShadowTint",new Color(.54f,.59f,.66f));Shader.SetGlobalVector("_CampaignAtmosphere",Vector4.zero);Shader.SetGlobalVector("_CampaignInterior",Vector4.zero);Shader.SetGlobalFloat("_CampaignDetailQuality",.65f);Shader.SetGlobalFloat("_CampaignDialogueFocus",0);}
            Spawn();
        }
        void ClearBots(){foreach(var bot in bots)if(bot){bot.gameObject.SetActive(false);Destroy(bot.gameObject);}bots.Clear();rig=null;}
        void Spawn(){ClearBots();Physics.SyncTransforms();if(!TrySpawnClear())Debug.LogWarning("Euphoria: no clear NPC spawn; use Spawn Bot when space is available.");}
        public bool SpawnBot(){if(BotCount>=MaxBots)return false;return TrySpawnClear();}
        bool TrySpawnClear(){
            Vector3[] spots={npcFeet,npcFeet+Vector3.right*1.65f,npcFeet-Vector3.right*1.65f,npcFeet+Vector3.forward*1.65f,npcFeet-Vector3.forward*1.35f,npcFeet+new Vector3(2.2f,0,2.2f),npcFeet+new Vector3(-2.2f,0,2.2f)};
            Physics.SyncTransforms();
            foreach(var spot in spots){
                Vector3 feet=spot;
                if(!Physics.Raycast(spot+Vector3.up*.25f,Vector3.down,out var ground,.65f,~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer)),QueryTriggerInteraction.Ignore)||ground.rigidbody||ground.normal.y<.85f)continue;
                feet.y=EuphoriaRig.SpawnOriginY(ground.point.y);
                if(!CanSpawnAt(feet))continue;
                return SpawnAt(feet);
            }
            return false;
        }
        public bool CanSpawnAt(Vector3 feet){
            if(BotCount>=MaxBots||float.IsNaN(feet.sqrMagnitude)||float.IsInfinity(feet.sqrMagnitude))return false;
            if(feet.x< -7.23f||feet.x>7.23f||feet.z< -4.20f||feet.z>10.20f||feet.y< -.03f||feet.y>3.45f)return false;
            var camera=Camera.main;if(!desktopTest&&camera&&Vector3.ProjectOnPlane(camera.transform.position-feet,Vector3.up).magnitude<.85f&&Mathf.Abs(camera.transform.position.y-(feet.y+.9f))<1.6f)return false;
            // Conservative full-body envelope including arms and foot length; bottom is just above the sole.
            return !Physics.CheckBox(feet+new Vector3(0,.95f,.045f),new Vector3(.48f,.919f,.34f),Quaternion.identity,Physics.AllLayers,QueryTriggerInteraction.Ignore);
        }
        public bool SpawnAtAim(Vector3 feet){Physics.SyncTransforms();return CanSpawnAt(feet)&&SpawnAt(feet);}
        bool SpawnAt(Vector3 feet){
            var root=new GameObject("Euphoria NPC "+(bots.Count+1));
            try{
                var bot=root.AddComponent<EuphoriaRig>();bot.muscleStrength=strength;bot.enableSelectiveSelfCollision=selectiveSelfCollision;
                bot.Build(feet);bot.ResumeMuscles();bot.SetQuality(highQuality);if(bot.Balance){bot.Balance.AutoGetUp=AutoGetUp;bot.Balance.StandingAssist=StandAssistEnabled;}
                var surface=bot.GetComponentInChildren<EuphoriaSurfaceBlood>();if(surface){surface.World=bloodWorld;surface.Quality=BloodQuality;}
                bots.Add(bot);if(!rig)rig=bot;Debug.Log("Euphoria: NPC spawn finished.");return true;
            }catch(System.Exception e){root.SetActive(false);Destroy(root);Debug.LogException(e,this);return false;}
        }
        void OnGUI(){
            if(!desktopTest || rig==null) return;
            GUILayout.BeginArea(new Rect(12,12,360,600),GUI.skin.box);
            GUILayout.Label("EUPHORIA | Desktop physics test");
            GUILayout.Label("Muscle strength: "+Mathf.RoundToInt(strength*100)+"%");
            strength=GUILayout.HorizontalSlider(strength,0,1);foreach(var bot in bots)if(bot)bot.muscleStrength=strength;
            GUILayout.Label("State: "+rig.State);
            bool high=GUILayout.Toggle(highQuality,"High solver quality (desktop comparison)");if(high!=highQuality){highQuality=high;foreach(var bot in bots)if(bot)bot.SetQuality(high);}
            GUILayout.Label($"Frame interval: {Time.unscaledDeltaTime*1000f:F1} ms (not XR GPU time)");
            if(rig.Balance!=null)GUILayout.Label($"Feet: {rig.Balance.SupportedFeet} | Steps: {rig.Balance.RecoverySteps} | Error: {rig.Balance.SupportError:F2} m");
            selectiveSelfCollision=GUILayout.Toggle(selectiveSelfCollision,"Selective self collision (applies on reset)");
            if(GUILayout.Button("Light test impulse")) TestImpulse(3);
            if(GUILayout.Button("Strong test impulse")) TestImpulse(11);
            if(GUILayout.Button("Side impulse")) TestImpulse(7,Vector3.right);
            GUILayout.Label("Distress: "+Mathf.RoundToInt(rig.Condition.Severity*100)+"% | "+rig.Condition.AffectedRegion);
            if(GUILayout.Button("Preview downed state")) rig.Condition.PreviewDowned(rig.transform.Find("Chest").GetComponent<Rigidbody>());
            if(GUILayout.Button("Clear distress / recover bots"))RecoverBots();
            GUILayout.Label($"Standing assist: {rig.Balance.AssistWeight:P0}");
            if(GUILayout.Button("Toggle standing assist"))ToggleStandAssist();
            if(GUILayout.Button("Resume muscles")) rig.ResumeMuscles();
            if(GUILayout.Button("Disable muscles")) rig.Fall();
            if(GUILayout.Button("Reset NPCs")) Spawn();
            if(GUILayout.Button("Spawn Bot ("+BotCount+"/"+MaxBots+")"))SpawnBot();
            if(GUILayout.Button("Run desktop smoke checks")){if(!GetComponent<EuphoriaSmokeCheck>())gameObject.AddComponent<EuphoriaSmokeCheck>().Run(this);}
            GUILayout.EndArea();
        }
        void TestImpulse(float magnitude){TestImpulse(magnitude,Vector3.forward);}
        void TestImpulse(float magnitude,Vector3 direction){var chest=rig.transform.Find("Chest").GetComponent<Rigidbody>(); rig.Impact(chest,chest.worldCenterOfMass+Vector3.right*.08f,direction*magnitude);}
    }
}
