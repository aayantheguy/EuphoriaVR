using UnityEngine;
using UnityEngine.XR;

namespace EuphoriaVR {
    // Swept virtual contact sensor; no solid hands or force feedback.
    public sealed class EuphoriaPunch : MonoBehaviour {
        public Transform trackedHand, trackingOrigin, playerCollisionRoot;
        public XRNode handNode=XRNode.RightHand;
        public bool requireGrip=true;
        public LayerMask contactMask=~0;
        public float radius=.065f, minimumSpeed=1.2f, impulseScale=1.2f, maximumImpulse=12f, cooldown=.2f;
        Vector3 previousLocal,previousWorld;
        Quaternion previousOriginRotation;
        bool initialized, latched, requireRelease;
        float nextHit;
        public bool TrackingReady=true; public bool GrabBlocked;
        public double SampleTime=-1;
        double previousSampleTime=-1;
        bool hasExternalSamples=>SampleTime>=0;
        readonly Collider[] overlaps=new Collider[32];
        readonly RaycastHit[] sweep=new RaycastHit[32];
        void OnEnable()=>ResetTracking();
        public void ResetTracking(){initialized=false;latched=false;requireRelease=requireGrip;previousSampleTime=-1;}
        bool Ignore(Collider c){
            if(!c)return true;
            Transform root=playerCollisionRoot?playerCollisionRoot:(trackingOrigin?trackingOrigin.root:trackedHand.root);
            return c.transform==root || c.transform.IsChildOf(root);
        }
        void PredictContact(Vector3 origin,Vector3 velocity){
            // Short swept prediction; closest solid obstacle blocks warnings behind it.
            float reach=Mathf.Min(.40f,velocity.magnitude*.12f);
            int n=Physics.SphereCastNonAlloc(origin,radius,velocity.normalized,sweep,reach,contactMask,QueryTriggerInteraction.Ignore);
            if(n==sweep.Length)return;
            int nearest=-1;float distance=float.PositiveInfinity;
            for(int i=0;i<n;i++)if(!Ignore(sweep[i].collider) && sweep[i].distance<distance){nearest=i;distance=sweep[i].distance;}
            if(nearest<0)return;
            var h=sweep[nearest];var body=h.rigidbody;if(!body)return;
            var rig=body.GetComponentInParent<EuphoriaRig>();
            if(rig!=null && rig.Balance!=null)rig.Balance.WarnIncoming(body,h.point,velocity);
        }
        void FixedUpdate(){
            if(GrabBlocked || !trackedHand || !TrackingReady || !Application.isFocused){ResetTracking();return;}
            var device=InputDevices.GetDeviceAtXRNode(handNode);
            if(!device.isValid || (device.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked) && !tracked)) {ResetTracking();return;}
            bool grip=device.TryGetFeatureValue(CommonUsages.gripButton,out bool held) && held;
            if(requireGrip && !grip){initialized=false;latched=false;requireRelease=false;return;}
            if(requireRelease)return;
            double sample=hasExternalSamples?SampleTime:Time.fixedUnscaledTimeAsDouble;
            if(initialized && sample<=previousSampleTime)return;
            float dt=(float)(sample-previousSampleTime);previousSampleTime=sample;
            Vector3 world=trackedHand.position;
            Vector3 local=trackingOrigin?trackingOrigin.InverseTransformPoint(world):world;
            Quaternion rotation=trackingOrigin?trackingOrigin.rotation:Quaternion.identity;
            if(!initialized){previousLocal=local;previousWorld=world;previousOriginRotation=rotation;initialized=true;return;}
            // Reconstruct last hand position in the CURRENT tracking frame: exclude locomotion and snap turn.
            Vector3 start=trackingOrigin?trackingOrigin.TransformPoint(previousLocal):previousLocal;
            Vector3 delta=world-start;
            float worldJump=Vector3.Distance(world,previousWorld);
            float turn=Quaternion.Angle(rotation,previousOriginRotation);
            previousLocal=local;previousWorld=world;previousOriginRotation=rotation;
            if(worldJump>.45f || delta.magnitude>.35f || turn>15f || dt<=0 || dt>.10f){latched=false;return;}
            Vector3 velocity=delta/dt;
            // No repeated hit during a persistent overlap. Starting inside a solid object is blocked.
            int count=Physics.OverlapSphereNonAlloc(start,radius,overlaps,contactMask,QueryTriggerInteraction.Ignore);
            if(count==overlaps.Length){latched=true;return;}
            bool startsTouching=false;
            for(int i=0;i<count;i++)if(!Ignore(overlaps[i])){startsTouching=true;break;}
            if(startsTouching){latched=true;return;}
            if(latched)latched=false;
            if(Time.time<nextHit || velocity.magnitude<minimumSpeed || delta.sqrMagnitude<.000001f)return;
            count=Physics.SphereCastNonAlloc(start,radius,delta.normalized,sweep,delta.magnitude,contactMask,QueryTriggerInteraction.Ignore);
            // A saturated nonalloc buffer is unordered and may omit an obstacle: fail closed.
            if(count==sweep.Length)return;
            int nearest=-1;float distance=float.PositiveInfinity;
            for(int i=0;i<count;i++){
                var h=sweep[i];if(Ignore(h.collider)||h.distance>=distance)continue;
                nearest=i;distance=h.distance;
            }
            if(nearest<0){PredictContact(world,velocity);return;}
            var hit=sweep[nearest];var limb=hit.rigidbody;
            if(!limb)return;
            var rig=limb.GetComponentInParent<EuphoriaRig>();if(!rig)return;
            Vector3 relative=velocity-limb.GetPointVelocity(hit.point);
            Vector3 inward=-hit.normal;
            if(inward.sqrMagnitude<.01f)return;
            float approach=Vector3.Dot(relative,inward.normalized);
            if(approach<minimumSpeed)return;
            float magnitude=Mathf.Min(Mathf.Max(0,maximumImpulse),approach*Mathf.Max(0,impulseScale));
            if(magnitude<=0)return;
            // Blending normal and relative direction avoids extreme tangential kicks on glancing hits.
            Vector3 direction=Vector3.Lerp(inward.normalized,relative.normalized,.65f).normalized;
            rig.Impact(limb,hit.point,direction*magnitude);
            nextHit=Time.time+Mathf.Max(.05f,cooldown);latched=true;
            if(device.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                device.SendHapticImpulse(0,Mathf.Clamp01(magnitude/Mathf.Max(.01f,maximumImpulse)),.07f);
        }
    }
}
