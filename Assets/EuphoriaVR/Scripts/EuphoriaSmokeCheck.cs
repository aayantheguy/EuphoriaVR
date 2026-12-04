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
