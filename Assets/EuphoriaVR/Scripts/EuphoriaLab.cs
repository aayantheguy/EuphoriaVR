using UnityEngine;

namespace EuphoriaVR {
    // Add to an empty scene object. Desktop camera and buttons are optional.
    public sealed class EuphoriaLab : MonoBehaviour {
        public bool desktopTest=true;
        public bool createFloor=true;
        public bool selectiveSelfCollision=true;
        public Vector3 npcFeet=new Vector3(0,.09f,2);
        [Range(0,1)] public float strength=.68f;
        EuphoriaRig rig;
        bool highQuality; public bool AutoGetUp {get;private set;}=true;
        public string Status=>rig?rig.State:"Starting";
        public void ChangeStrength(float delta){strength=Mathf.Clamp(strength+delta,.15f,1);if(rig)rig.muscleStrength=strength;PlayerPrefs.SetFloat("Euphoria.Strength",strength);PlayerPrefs.Save();}
        public void ToggleGetUp(){AutoGetUp=!AutoGetUp;if(rig&&rig.Balance)rig.Balance.AutoGetUp=AutoGetUp;PlayerPrefs.SetInt("Euphoria.Recovery",AutoGetUp?1:0);PlayerPrefs.Save();}
        public void ResetArena(){foreach(Transform child in transform){if(child.name=="Foundation"&&child.gameObject.activeSelf)continue;child.gameObject.SetActive(false);Destroy(child.gameObject);}if(createFloor)EuphoriaArena.Build(transform);Physics.SyncTransforms();Spawn();}
        void OnDestroy(){if(rig)Destroy(rig.gameObject);}
        public void ResetNPC()=>Spawn();
        void Start(){
            if(!desktopTest){strength=Mathf.Clamp(PlayerPrefs.GetFloat("Euphoria.Strength",strength),.15f,1);AutoGetUp=PlayerPrefs.GetInt("Euphoria.Recovery",1)!=0;}
            if(createFloor){try{EuphoriaArena.Build(transform);Debug.Log("Euphoria: arena initialized.");}catch(System.Exception e){Debug.LogException(e,this);}}
            Physics.SyncTransforms();
            if(desktopTest && Camera.main==null){var cam=new GameObject("Test Camera"); cam.tag="MainCamera"; cam.AddComponent<Camera>(); cam.transform.position=new Vector3(2.8f,2.2f,-2); cam.transform.LookAt(npcFeet+Vector3.up*.9f);}
            if(FindAnyObjectByType<Light>()==null){var light=new GameObject("Lab Light").AddComponent<Light>(); light.type=LightType.Directional; light.transform.rotation=Quaternion.Euler(45,-35,0);}
            Spawn();
        }
        void Spawn(){
            if(rig!=null){rig.gameObject.SetActive(false); Destroy(rig.gameObject);}
            var root=new GameObject("Euphoria NPC");
            try{rig=root.AddComponent<EuphoriaRig>();rig.muscleStrength=strength;rig.enableSelectiveSelfCollision=selectiveSelfCollision;rig.Build(npcFeet);rig.SetQuality(highQuality);if(rig.Balance)rig.Balance.AutoGetUp=AutoGetUp;Debug.Log("Euphoria: NPC spawn finished.");}
            catch(System.Exception e){root.SetActive(false);Destroy(root);rig=null;Debug.LogException(e,this);}
        }
        void OnGUI(){
            if(!desktopTest || rig==null) return;
            GUILayout.BeginArea(new Rect(12,12,360,600),GUI.skin.box);
            GUILayout.Label("EUPHORIA | Desktop physics test");
            GUILayout.Label("Muscle strength: "+Mathf.RoundToInt(strength*100)+"%");
            strength=GUILayout.HorizontalSlider(strength,0,1); rig.muscleStrength=strength;
            GUILayout.Label("State: "+rig.State);
            bool high=GUILayout.Toggle(highQuality,"High solver quality (desktop comparison)");if(high!=highQuality){highQuality=high;rig.SetQuality(high);}
            GUILayout.Label($"Frame interval: {Time.unscaledDeltaTime*1000f:F1} ms (not XR GPU time)");
            if(rig.Balance!=null)GUILayout.Label($"Feet: {rig.Balance.SupportedFeet} | Steps: {rig.Balance.RecoverySteps} | Error: {rig.Balance.SupportError:F2} m");
            selectiveSelfCollision=GUILayout.Toggle(selectiveSelfCollision,"Selective self collision (applies on reset)");
            if(GUILayout.Button("Light test impulse")) TestImpulse(3);
            if(GUILayout.Button("Strong test impulse")) TestImpulse(11);
            if(GUILayout.Button("Side impulse")) TestImpulse(7,Vector3.right);
            GUILayout.Label("Distress: "+Mathf.RoundToInt(rig.Condition.Severity*100)+"% | "+rig.Condition.AffectedRegion);
            if(GUILayout.Button("Preview downed state")) rig.Condition.PreviewDowned(rig.transform.Find("Chest").GetComponent<Rigidbody>());
            if(GUILayout.Button("Clear distress")){rig.Condition.ResetCondition();rig.Balance.ResetTransientState();}
            if(GUILayout.Button("Resume muscles")) rig.ResumeMuscles();
            if(GUILayout.Button("Disable muscles")) rig.Fall();
            if(GUILayout.Button("Reset NPC")) Spawn();
            GUILayout.EndArea();
        }
        void TestImpulse(float magnitude){TestImpulse(magnitude,Vector3.forward);}
        void TestImpulse(float magnitude,Vector3 direction){var chest=rig.transform.Find("Chest").GetComponent<Rigidbody>(); rig.Impact(chest,chest.worldCenterOfMass+Vector3.right*.08f,direction*magnitude);}
    }
}
