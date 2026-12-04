using UnityEngine;
using UnityEngine.XR;
namespace EuphoriaVR {
    [DefaultExecutionOrder(-10)]
    public sealed class EuphoriaGrab : MonoBehaviour {
        public XRNode node; public Transform playerRoot; public bool TrackingReady; public EuphoriaPhysicalHand hand;
        Rigidbody held;ConfigurableJoint joint;bool armed,pressed;float retryUntil,nextRetry;
        public bool Holding=>joint && held;
        readonly Collider[] hits=new Collider[32];readonly RaycastHit[] ray=new RaycastHit[24];
        public void Release(){if(joint){joint.xDrive=joint.yDrive=joint.zDrive=new JointDrive();joint.slerpDrive=new JointDrive();Destroy(joint);}joint=null;held=null;}
        public void CancelUntilRelease(){Release();armed=false;pressed=false;retryUntil=0;}
        void OnDisable()=>CancelUntilRelease();
        void OnDestroy()=>Release();
        void FixedUpdate(){
            if(!TrackingReady||!hand||!hand.Available||hand.Suspended||!Application.isFocused){Release();armed=false;pressed=false;return;}
            if(hand.Grip<.32f){Release();armed=true;pressed=false;return;}
            if(!armed)return;
            if(!pressed&&hand.Grip>=.62f){pressed=true;retryUntil=float.PositiveInfinity;nextRetry=0;}
            if(!pressed)return;
            if(!Holding){if(joint||held){CancelUntilRelease();return;}if(Time.unscaledTime<=retryUntil&&Time.unscaledTime>=nextRetry){nextRetry=Time.unscaledTime+.10f;TryGrab();}return;}
            if(Vector3.Distance(hand.Body.transform.TransformPoint(joint.anchor),held.transform.TransformPoint(joint.connectedAnchor))>.25f){CancelUntilRelease();}
        }
        void TryGrab(){
            Vector3 p=hand.GrabPoint;int mask=~(1<<EuphoriaBodyProxy.Layer);
            int n=Physics.OverlapSphereNonAlloc(p,.085f,hits,mask,QueryTriggerInteraction.Ignore);if(n==hits.Length)return;
            float best=.085f;Rigidbody body=null;Vector3 point=Vector3.zero;
            for(int i=0;i<n;i++){
                var c=hits[i];var b=c.attachedRigidbody;if(!b||b.isKinematic||b.transform.IsChildOf(playerRoot))continue;
                Vector3 q=c.ClosestPoint(p);float dist=Vector3.Distance(q,p);if(dist>=best)continue;
                if(dist>.005f){int count=Physics.RaycastNonAlloc(p,(q-p)/dist,ray,dist+.005f,mask,QueryTriggerInteraction.Ignore);bool blocked=count==ray.Length;
                    for(int k=0;k<count;k++)if(ray[k].collider&&ray[k].rigidbody!=b&&ray[k].distance<dist-.004f)blocked=true;if(blocked)continue;}
                best=dist;body=b;point=q;
            }
            if(!body)return;
            held=body;joint=hand.Body.gameObject.AddComponent<ConfigurableJoint>();joint.connectedBody=body;joint.autoConfigureConnectedAnchor=false;
            joint.anchor=hand.Body.transform.InverseTransformPoint(point);joint.connectedAnchor=body.transform.InverseTransformPoint(point);
            joint.xMotion=joint.yMotion=joint.zMotion=ConfigurableJointMotion.Free;
            joint.angularXMotion=joint.angularYMotion=joint.angularZMotion=ConfigurableJointMotion.Free;
            joint.xDrive=joint.yDrive=joint.zDrive=new JointDrive{positionSpring=550f,positionDamper=45f,maximumForce=110f};
            joint.rotationDriveMode=RotationDriveMode.Slerp;joint.slerpDrive=new JointDrive{positionSpring=5f,positionDamper=.4f,maximumForce=3f};
            joint.enableCollision=false;joint.breakForce=220f;joint.breakTorque=80f;retryUntil=0;
            var d=InputDevices.GetDeviceAtXRNode(node);if(EuphoriaQuestPlayer.HapticsOn&&d.TryGetHapticCapabilities(out var h)&&h.supportsImpulse)d.SendHapticImpulse(0,.25f,.06f);
        }
    }
}
