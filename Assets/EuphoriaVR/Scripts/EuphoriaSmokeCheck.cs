using System.Collections;
using UnityEngine;
namespace EuphoriaVR {
    // Explicit desktop-only smoke check; never auto-runs in the headset.
    public sealed class EuphoriaSmokeCheck : MonoBehaviour {
        public void Run(EuphoriaLab lab){StartCoroutine(Check(lab));}
        static void Require(bool ok,string message){if(!ok)throw new System.Exception("Euphoria smoke FAIL: "+message);}
        IEnumerator Check(EuphoriaLab lab){
            lab.ResetNPC();yield return null;yield return new WaitForFixedUpdate();
            var rig=lab.PrimaryBot;
            if(!rig){Debug.LogError("Euphoria smoke FAIL: NPC missing");Destroy(this);yield break;}
            float uprightSeconds=0,observed=0;float previous=Time.time;
            while(observed<60f&&rig){yield return new WaitForFixedUpdate();float dt=Time.time-previous;previous=Time.time;observed+=dt;if(rig.pelvis.position.y>.80f&&Vector3.Angle(rig.pelvis.rotation*Vector3.up,Vector3.up)<35f)uprightSeconds+=dt;}
            if(!rig||uprightSeconds<57f){Debug.LogError($"Euphoria smoke FAIL: idle standing {uprightSeconds:F1}/60 seconds (57 required)");Destroy(this);yield break;}
            Debug.Log($"Euphoria standing PASS: {uprightSeconds:F1}/60 seconds upright.");
            rig.Impact(rig.pelvis,rig.pelvis.worldCenterOfMass,Vector3.right*28f);
            yield return new WaitForSeconds(2f);lab.RecoverBots();
            float recovered=0,deadline=Time.time+15f;
            while(rig&&Time.time<deadline&&recovered<1f){yield return new WaitForFixedUpdate();if(!rig)break;bool standing=rig.pelvis.position.y>.80f&&Vector3.Angle(rig.pelvis.rotation*Vector3.up,Vector3.up)<35f&&rig.Balance.SupportedFeet>0;recovered=standing?recovered+Time.fixedDeltaTime:0;}
            if(!rig||recovered<1f){Debug.LogError("Euphoria smoke FAIL: did not regain stable stance after disturbance");Destroy(this);yield break;}
            Debug.Log("Euphoria disturbance recovery PASS.");
            bool failed=false;
            try{
                Require(rig.GetComponentsInChildren<Rigidbody>().Length==15,"body count");
                Require(rig.Balance&&rig.Condition&&rig.pelvis,"rig initialization");
                rig.BeginGrab(0);rig.BeginGrab(0);Require(rig.LegCaptured(0),"double grip");
                rig.EndGrab(0);rig.EndGrab(0);Require(!rig.SingleLegGrip&&rig.GrabCount==0,"release");
            }catch(System.Exception e){Debug.LogException(e);failed=true;}
            if(failed){Destroy(this);yield break;}
            var surface=rig.GetComponentInChildren<EuphoriaSurfaceBlood>();
            if(!surface){Debug.LogError("Euphoria smoke FAIL: continuous mesh surface unavailable");Destroy(this);yield break;}
            int quality=surface.Quality;surface.Quality=1;surface.Hit(rig.pelvis,rig.pelvis.position,.2f,false);
            yield return new WaitForSeconds(.45f);
            try{Require(surface.HasStains,"surface paint");surface.Clear();Require(!surface.HasStains,"surface clear");}catch(System.Exception e){Debug.LogException(e);failed=true;}
            surface.Quality=quality;if(failed){Destroy(this);yield break;}
            bool spawned=lab.SpawnBot();yield return null;
            try{
                Require(spawned&&lab.BotCount==2,"spawn second bot");
                Require(lab.RemoveBot()&&lab.BotCount==1,"remove bot");
                foreach(var b in rig.GetComponentsInChildren<Rigidbody>())Require(!float.IsNaN(b.position.sqrMagnitude)&&!float.IsInfinity(b.position.sqrMagnitude),"nonfinite physics position");
                Debug.Log("Euphoria smoke PASS: rig, grip bookkeeping, surface painting/clear, spawn/remove, finite positions. Headset and long-duration balance still untested.");
            }catch(System.Exception e){Debug.LogException(e);}
            lab.ResetNPC();Destroy(this);
        }
    }
}
