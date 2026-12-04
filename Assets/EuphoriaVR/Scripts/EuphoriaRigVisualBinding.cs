using System;
using UnityEngine;
namespace EuphoriaVR {
    // Optional replacement skin. Bind a model in the same initial world pose as its driver.
    // Mapping is explicit: imported character bone axes and proportions cannot be assumed.
    [DefaultExecutionOrder(200)]
    public sealed class EuphoriaRigVisualBinding : MonoBehaviour {
        [Serializable] public sealed class Link {
            public Transform driver;
            public Transform modelBone;
            public bool copyPosition;
            [NonSerialized] public Quaternion rotationOffset;
            [NonSerialized] public Vector3 positionOffset;
        }
        public Link[] links;
        public Animator modelAnimator;
        bool bound;
        static int Depth(Transform t){int depth=0;while(t.parent){t=t.parent;depth++;}return depth;}
        // Set links with pelvis copyPosition=true, other bones normally rotation-only.
        // Call after generating the physics/visual driver and fitting the imported model.
        public bool Bind(){
            if(links==null||links.Length==0)return false;
            foreach(var link in links)if(link==null||!link.driver||!link.modelBone||link.driver==link.modelBone||link.driver.IsChildOf(link.modelBone))return false;
            Array.Sort(links,(a,b)=>Depth(a.modelBone).CompareTo(Depth(b.modelBone)));
            if(modelAnimator)modelAnimator.enabled=false;
            foreach(var link in links){link.rotationOffset=Quaternion.Inverse(link.driver.rotation)*link.modelBone.rotation;link.positionOffset=Quaternion.Inverse(link.driver.rotation)*(link.modelBone.position-link.driver.position);}
            bound=true;return true;
        }
        void LateUpdate(){if(!bound)return;foreach(var link in links){if(!link.driver||!link.modelBone)continue;if(link.copyPosition)link.modelBone.position=link.driver.position+link.driver.rotation*link.positionOffset;link.modelBone.rotation=link.driver.rotation*link.rotationOffset;}}
    }
}
