using UnityEngine;
namespace EuphoriaVR {
    // Joint target requests, not animation-driven rigidbody teleportation.
    public sealed class CampaignOpponent : MonoBehaviour {
        public bool Hostile;
        public bool Striking{get;private set;}
        CampaignChapter chapter;EuphoriaRig rig;float nextAttack,attackAt=-100;int arm;
        public void Setup(CampaignChapter owner,EuphoriaRig body){
            chapter=owner;rig=body;nextAttack=Time.time+1.7f;
            foreach(var rb in rig.GetComponentsInChildren<Rigidbody>())if(rb.name.EndsWith("Hand")){var c=rb.gameObject.AddComponent<CampaignOpponentContact>();c.Owner=this;}
        }
        void FixedUpdate(){
            if(!rig||!rig.Balance||!chapter||!chapter.Player)return;
            bool active=Hostile&&chapter.State==CampaignChapter.Phase.Fight&&!chapter.Player.MenuOpen&&!chapter.Player.CampaignLocked&&chapter.Player.HeadReady&&!rig.Condition.Incapacitated;
            if(!active){Striking=false;rig.Balance.SetCampaignCombat(Vector3.zero,-1,0,false);return;}
            Vector3 target=chapter.Player.HeadTransform.position-Vector3.up*.28f;
            Vector3 d=target-rig.pelvis.position;d.y=0;
            if(d.magnitude<1.15f&&d.magnitude>.32f&&rig.Balance.SupportedFeet>0&&rig.GrabCount==0&&Time.time>=nextAttack){attackAt=Time.time;arm=1-arm;nextAttack=Time.time+1.65f;}
            float t=Time.time-attackAt;Striking=t>.25f&&t<.56f;
            float extension=t<.25f?0:t<.43f?Mathf.InverseLerp(.25f,.43f,t):t<.72f?1-Mathf.InverseLerp(.43f,.72f,t):0;
            rig.Balance.SetCampaignCombat(target,arm,extension,true);
        }
        public void Contact(Collision c){if(!Striking||c==null||!c.rigidbody||!c.rigidbody.GetComponent<EuphoriaBodyProxy>())return;if(c.relativeVelocity.magnitude>.35f){chapter.ReceiveHit(.08f);Striking=false;}}
    }
    public sealed class CampaignOpponentContact:MonoBehaviour{
        public CampaignOpponent Owner;
        void OnCollisionEnter(Collision c){if(Owner)Owner.Contact(c);}
    }
}
