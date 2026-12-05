using UnityEngine;
namespace EuphoriaVR {
    public sealed class CampaignPencilGrip:MonoBehaviour {
        EuphoriaGrab owner;
        public Vector3 GripPosition=>transform.TransformPoint(new Vector3(0,0,.020f));
        public bool CanAttach(EuphoriaGrab grab)=>!owner||owner==grab;
        public void Attach(EuphoriaGrab grab)=>owner=grab;
        public void Detach(EuphoriaGrab grab){if(owner==grab)owner=null;}
    }
}
