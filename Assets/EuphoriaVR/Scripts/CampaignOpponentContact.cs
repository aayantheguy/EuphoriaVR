using UnityEngine;
namespace EuphoriaVR {
    public sealed class CampaignOpponentContact:MonoBehaviour{
        public CampaignOpponent Owner;
        void OnCollisionEnter(Collision c){if(Owner)Owner.Contact(c,gameObject.name.StartsWith("Left ") ? 0 : 1);}
        void OnCollisionStay(Collision c){if(Owner&&Owner.Striking)Owner.Contact(c,gameObject.name.StartsWith("Left ") ? 0 : 1);}
    }
}
