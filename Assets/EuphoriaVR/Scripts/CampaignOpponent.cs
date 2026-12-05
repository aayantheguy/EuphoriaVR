using UnityEngine;
namespace EuphoriaVR {
    // Animation curves request joint poses; collision and recovery stay under the physics solver.
    public sealed class CampaignOpponent : MonoBehaviour {
        public bool Hostile;
        public bool Striking{get;private set;}
        CampaignChapter chapter;EuphoriaRig rig;float nextAttack,attackAt=-100;int arm;bool spent;
        public void Setup(CampaignChapter owner,EuphoriaRig body){
            chapter=owner;rig=body;nextAttack=Time.time+1.4f;
            foreach(var rb in rig.GetComponentsInChildren<Rigidbody>())if(rb.name.EndsWith("Hand")){var c=rb.gameObject.AddComponent<CampaignOpponentContact>();c.Owner=this;}
        }
        public void PlayerPunch(Vector3 point,float strength){
            if(chapter)chapter.PlayPunchCue(point,strength);
            attackAt=-100;Striking=false;spent=true;nextAttack=Time.time+.65f;
        }
        public static float StrikePose(float t)=>t<0||t>.90f?0:t<.22f?-.35f*Mathf.Sin(t/.22f*Mathf.PI*.5f):t<.43f?Mathf.Lerp(-.35f,1f,Mathf.SmoothStep(0,1,(t-.22f)/.21f)):t<.52f?1f:Mathf.Lerp(1,0,Mathf.SmoothStep(0,1,(t-.52f)/.38f));
        void FixedUpdate(){
            if(!rig||!rig.Balance||!chapter||!chapter.Player)return;
            bool active=Hostile&&chapter.State==CampaignChapter.Phase.Fight&&!chapter.Player.MenuOpen&&!chapter.Player.CampaignLocked&&chapter.Player.HeadReady&&!rig.Condition.Incapacitated&&Application.isFocused;
            if(!active){Striking=false;attackAt=-100;rig.Balance.SetCampaignCombat(Vector3.zero,-1,0,false);return;}
            Vector3 target=chapter.Player.HeadTransform.position-Vector3.up*.32f;
            Vector3 d=target-rig.pelvis.position;d.y=0;
            bool stable=rig.Balance.SupportedFeet>0&&!rig.Balance.Recovering&&rig.GrabCount==0&&Vector3.Angle(rig.pelvis.transform.up,Vector3.up)<30f;
            if(!stable){attackAt=-100;Striking=false;nextAttack=Mathf.Max(nextAttack,Time.time+.35f);}
            if(stable&&d.magnitude<.95f&&d.magnitude>.28f&&Vector3.Dot(rig.pelvis.transform.forward,d.normalized)>.45f&&Time.time>=nextAttack){
                attackAt=Time.time;arm=1-arm;nextAttack=Time.time+(arm==0?1.25f:1.6f);spent=false;
            }
            float t=Time.time-attackAt;
            // Wind-up, extension, follow-through, then return to guard.
            float extension=StrikePose(t);
            Striking=stable&&!spent&&t>=.29f&&t<=.57f;
            rig.Balance.SetCampaignCombat(target,arm,extension,true);
        }
        public void Contact(Collision c,int contactArm){
            if(!Striking||spent||contactArm!=arm||c==null||!c.rigidbody||!c.rigidbody.GetComponent<EuphoriaBodyProxy>())return;
            if(c.relativeVelocity.magnitude>.40f){spent=true;Striking=false;chapter.ReceiveHit(.08f);}
        }
    }
}
