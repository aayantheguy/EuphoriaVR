using UnityEngine;
namespace EuphoriaVR {
    public sealed class CampaignOpponentContact:MonoBehaviour{
        public CampaignOpponent Owner;
        Rigidbody hand;
        void Awake(){hand=GetComponent<Rigidbody>();}
        void OnCollisionEnter(Collision c)=>Report(c);
        void OnCollisionStay(Collision c)=>Report(c);
        void Report(Collision c){if(Owner)Owner.Contact(c,gameObject.name.StartsWith("Left ") ? 0 : 1,hand);}
    }
}
