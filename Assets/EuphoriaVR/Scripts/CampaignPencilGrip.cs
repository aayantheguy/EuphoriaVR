using UnityEngine;
using UnityEngine.XR;
namespace EuphoriaVR {
    // Precision grip: one physics sample owns the pen pose and the exact graphite tip contact.
    [DefaultExecutionOrder(-25)]
    public sealed class CampaignPencilGrip:MonoBehaviour {
        public bool Purse,Medal,InteractionLocked;
        public Transform Paper,Mount;
        public Vector3 MountOffset;
        public bool Detached{get;private set;}
        public bool Stowed{get;private set;}
        public bool Blocked{get;private set;}
        public bool TipContact{get;private set;}
        public Vector3 VisualCorrection{get;private set;}
        EuphoriaGrab owner;Rigidbody body;Collider[] colliders;
        public CampaignWaistEquipment Equipment {get;set;}
        float settleAge;Vector3 settleOffset;Quaternion settleRotation;bool settling;
        public bool Settled=>Stowed&&!settling;
        Renderer[] storageRenderers;
        public void RefreshStoredVisual(bool visible){if(!Stowed)return;SetStorageVisibility(visible);if(visible&&Settled)FollowMount();}
        void SetStorageVisibility(bool visible){if(storageRenderers==null)storageRenderers=GetComponentsInChildren<Renderer>(true);foreach(var r in storageRenderers)if(r)r.forceRenderingOff=!visible;}
        void PickupColliders(bool enabled,bool trigger=false){foreach(var c in colliders)if(c){c.isTrigger=trigger;c.enabled=enabled;}}
        readonly RaycastHit[] obstructionHits=new RaycastHit[32];
        readonly Collider[] overlapHits=new Collider[24];
        static readonly float[] ShaftSamples={-.065f,-.030f,.015f,.050f,.078f};
        Vector3 releaseVelocity,releaseAngular,lastPosition,filteredPaperPoint;Quaternion lastRotation;bool sampled,haveFilteredPaperPoint;
        public Vector3 GripPosition=>Purse?transform.position:transform.TransformPoint(Vector3.forward*.02f);
        public Vector3 GripPointNear(Vector3 point){if(Purse){if(Stowed)return transform.position+transform.up*.063f;if(Medal){Vector3 local=transform.InverseTransformPoint(point);return transform.TransformPoint(Mathf.Clamp(local.x,-.026f,.026f),0,Mathf.Clamp(local.z,-.035f,.046f));}return transform.position;}Vector3 p=transform.InverseTransformPoint(point);return transform.TransformPoint(0,0,Mathf.Clamp(p.z,-.038f,.045f));}
        void Ensure(){if(!body)body=GetComponent<Rigidbody>();if(colliders==null)colliders=GetComponents<Collider>();}
        public bool CanAttach(EuphoriaGrab grab)=>!InteractionLocked&&(!owner||owner==grab)&&(!Stowed||!Equipment||Settled&&Equipment.CanRetrieve(this,grab));
        public bool IsHeldBy(EuphoriaGrab grab)=>owner==grab&&owner!=null;
        public float ContextCurl(int f){if(Medal)return f==0?.57f:f==1?.43f:f==2?.34f:f==3?.20f:.16f;if(!Purse)return f==0?.67f:f==1?.43f:f==2?.52f:f==3?.73f:.78f;return f==0?.64f:f==1?.58f:f==2?.70f:f==3?.72f:.69f;}
        void ClearTracking(){sampled=false;haveFilteredPaperPoint=false;releaseVelocity=releaseAngular=Vector3.zero;VisualCorrection=Vector3.zero;Blocked=false;TipContact=false;}
        public void MountOn(Transform mount,Vector3 offset){
            Ensure();if(!body||!mount)return;if(owner)owner.CancelUntilRelease();owner=null;ClearTracking();
            if(Stowed)SetStorageVisibility(true);Mount=mount;MountOffset=offset;Stowed=false;settling=false;SetKinematic(true);PickupColliders(true);FollowMount();
        }
        public void Stow(Transform mount,Vector3 offset){if(!mount)return;MountOn(mount,offset);Stowed=true;PickupColliders(true,Purse);}
        public void StowSmooth(Transform mount){if(!mount||!body)return;Vector3 pos=body.position;Quaternion rot=body.rotation;Stow(mount,Medal?Vector3.down*.07f:Vector3.zero);settleOffset=mount.InverseTransformPoint(pos);settleRotation=Quaternion.Inverse(mount.rotation)*rot;settleAge=0;settling=true;body.position=pos;body.rotation=rot;}
        void SetKinematic(bool value){
            if(!body)return;
            if(value){if(!body.isKinematic)body.linearVelocity=body.angularVelocity=Vector3.zero;body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;body.isKinematic=true;body.interpolation=RigidbodyInterpolation.None;}
            else{body.isKinematic=false;body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;body.interpolation=RigidbodyInterpolation.Interpolate;}
        }
        void FollowMount(){if(!Mount||!body)return;if(settling){settleAge+=Time.fixedUnscaledDeltaTime;float u=Mathf.SmoothStep(0,1,Mathf.Clamp01(settleAge/.14f));body.position=Mount.TransformPoint(Vector3.Lerp(settleOffset,MountOffset,u));body.rotation=Mount.rotation*Quaternion.Slerp(settleRotation,Quaternion.identity,u);if(u>=1)settling=false;}else{body.position=Mount.TransformPoint(MountOffset);body.rotation=Mount.rotation;}}
        public void Attach(EuphoriaGrab grab){
            Ensure();if(!body||!grab||!CanAttach(grab))return;bool fromStorage=Stowed;if(fromStorage)SetStorageVisibility(true);ClearTracking();owner=grab;Mount=null;Stowed=false;settling=false;Detached=true;SetKinematic(true);
            PickupColliders(false);if(fromStorage&&Equipment)Equipment.OnRetrieved(this,grab);Track();
        }
        public void Detach(EuphoriaGrab grab,bool throwProp=true){
            if(owner!=grab)return;owner=null;Ensure();if(!body)return;
            if(Purse&&throwProp&&Equipment&&Equipment.TryStore(this,grab,releaseVelocity)){ClearTracking();return;}
            if(!Purse&&Paper&&throwProp&&releaseVelocity.sqrMagnitude<.5f){var writing=Paper.GetComponent<CampaignWriting>();if(writing&&writing.TryParkPencil(body)){PickupColliders(true);ClearTracking();return;}}
            bool onDesk=false;
            if(!Purse&&Paper){
                Vector3 p=Paper.InverseTransformPoint(body.position);
                if(Mathf.Abs(p.x)<.21f&&Mathf.Abs(p.z)<.20f&&p.y>-.08f&&p.y<.14f){
                    // Keep actual release orientation; only damp a gentle desk release.
                    onDesk=releaseVelocity.sqrMagnitude<.35f;
                }
            }
            SetKinematic(false);PickupColliders(true);
            body.linearVelocity=throwProp&&!onDesk&&sampled?Vector3.ClampMagnitude(releaseVelocity,Purse?3.0f:1.5f):Vector3.zero;
            body.angularVelocity=throwProp&&sampled&&!onDesk?Vector3.ClampMagnitude(releaseAngular,Medal?9f:12f):Vector3.zero;ClearTracking();
        }
        public static Vector3 PrecisionPoint(Transform t,XRNode node){
            float side=node==XRNode.LeftHand?-1f:1f;
            return t.TransformPoint(new Vector3(-side*.022f,-.018f,.057f));
        }
        bool IgnoreObstruction(Collider c){
            return !c||c.attachedRigidbody==body||(!Purse&&Paper&&c.transform.IsChildOf(Paper));
        }
        // Sweep the shaft and graphite separately as the wrist rotates. A center-only
        // sweep misses contacts made by either end of a long, narrow object.
        bool SampleClear(Vector3 from,Vector3 to,float radius,int mask){
            Vector3 delta=to-from;float length=delta.magnitude;
            if(length>.0005f){
                int count=Physics.SphereCastNonAlloc(from,radius,delta/length,obstructionHits,length,mask,QueryTriggerInteraction.Ignore);
                if(count>=obstructionHits.Length)return false;
                for(int i=0;i<count;i++){
                    var hit=obstructionHits[i];
                    if(!IgnoreObstruction(hit.collider)&&Vector3.Dot(hit.normal,delta/length)<-.05f&&hit.distance<length-.0005f)return false;
                }
            }
            // Sphere casts cannot report colliders already overlapping the origin.
            int overlaps=Physics.OverlapSphereNonAlloc(to,radius*.88f,overlapHits,mask,QueryTriggerInteraction.Ignore);
            if(overlaps>=overlapHits.Length)return false;
            for(int i=0;i<overlaps;i++)if(!IgnoreObstruction(overlapHits[i]))return false;
            return true;
        }
        bool ClearPose(Vector3 a,Quaternion qa,Vector3 b,Quaternion qb,int mask){
            if(Medal){
                // The thin medal needs thin sweeps: a 25mm sphere intersects the velvet even when the medal is resting normally.
                for(int i=0;i<6;i++){Vector3 offset=i==0?new Vector3(0,0,.018f):i==1?new Vector3(0,0,-.045f):new Vector3(Mathf.Cos((i-2)*Mathf.PI*.5f)*.029f,0,.018f+Mathf.Sin((i-2)*Mathf.PI*.5f)*.029f);
                    if(!SampleClear(a+qa*offset,b+qb*offset,.006f,mask))return false;}
                return true;
            }
            if(Purse)return SampleClear(a,b,.046f,mask);
            foreach(float offset in ShaftSamples){
                Vector3 axis=Vector3.forward*offset;
                float radius=offset>.07f?.0015f:.0048f;
                if(!SampleClear(a+qa*axis,b+qb*axis,radius,mask))return false;
            }
            return true;
        }
        void Track(){
            if(!owner||!owner.hand||!owner.hand.target||!body)return;
            if(!owner.TrackingReady||!owner.hand.Available||owner.hand.Suspended||!Application.isFocused){ClearTracking();return;}
            var t=owner.hand.target;
            Vector3 pinch=(!Purse||Medal)?PrecisionPoint(t,owner.node):t.TransformPoint(new Vector3(0,-.025f,.055f));
            Quaternion q=t.rotation;
            Vector3 p=pinch;
            if(Medal){
                // Hold the medal near its rim; the front and back stay visible while the wrist turns.
                q=t.rotation*Quaternion.Euler(0,owner.node==XRNode.LeftHand?-18f:18f,0);
                p=pinch-q*new Vector3(owner.node==XRNode.LeftHand?-.021f:.021f,0,.014f);
            }else if(!Purse){
                Vector3 axis=(t.forward*.84f-t.up*.54f).normalized;
                if(axis.sqrMagnitude<.1f)axis=t.forward;
                Vector3 up=Vector3.ProjectOnPlane(t.up,axis);
                if(up.sqrMagnitude<.001f)up=Vector3.ProjectOnPlane(t.right,axis);
                q=Quaternion.LookRotation(axis,up.normalized);
                p=pinch-axis*.020f;
            }
            Vector3 raw=p;
            if(!Purse&&Paper){
                Vector3 tip=Paper.InverseTransformPoint(p+q*Vector3.forward*.080f);
                bool over=CampaignWriting.TryPaperUV(tip,out _);
                // Stabilize only tangential jitter near actual paper contact. Lift and angle remain live.
                if(over&&tip.y>-.035f&&tip.y<.014f&&Vector3.Dot(q*Vector3.forward,Paper.up)<-.10f){
                    Vector3 flat=new Vector3(tip.x,0,tip.z);
                    if(!haveFilteredPaperPoint){filteredPaperPoint=flat;haveFilteredPaperPoint=true;}
                    float speed=(flat-filteredPaperPoint).magnitude/Mathf.Max(.001f,Time.fixedUnscaledDeltaTime);
                    float rate=Mathf.Lerp(35,110,Mathf.Clamp01(speed/.40f));
                    filteredPaperPoint=Vector3.Lerp(filteredPaperPoint,flat,1-Mathf.Exp(-rate*Time.fixedUnscaledDeltaTime));
                    p+=Paper.TransformVector(filteredPaperPoint-flat);
                }else haveFilteredPaperPoint=false;
                if(over&&tip.y<.002f&&tip.y>-.085f&&Vector3.Dot(q*Vector3.forward,Paper.up)<-.10f)p+=Paper.up*(.002f-tip.y);
            }
            Vector3 initial=body.position;Quaternion initialRotation=body.rotation;
            float distance=Vector3.Distance(p,initial);
            if(distance>.42f||float.IsNaN(distance)||float.IsInfinity(distance)){Blocked=true;TipContact=false;sampled=false;releaseVelocity=releaseAngular=Vector3.zero;haveFilteredPaperPoint=false;return;}
            int mask=~((1<<EuphoriaBodyProxy.Layer)|(1<<EuphoriaRig.BodyLayer));
            float angle=Quaternion.Angle(initialRotation,q);
            int steps=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(distance/.025f,angle/12f)),1,12);
            Vector3 accepted=initial;Quaternion acceptedRotation=initialRotation;
            for(int i=1;i<=steps;i++){
                float fraction=i/(float)steps;
                Vector3 next=Vector3.Lerp(initial,p,fraction);Quaternion nextRotation=Quaternion.Slerp(initialRotation,q,fraction);
                if(!ClearPose(accepted,acceptedRotation,next,nextRotation,mask)){
                    // Refine the furthest unobstructed fraction, rather than snapping the pen back.
                    float lo=(i-1)/(float)steps,hi=fraction;
                    for(int j=0;j<4;j++){
                        float mid=(lo+hi)*.5f;Vector3 probe=Vector3.Lerp(initial,p,mid);Quaternion orientation=Quaternion.Slerp(initialRotation,q,mid);
                        if(ClearPose(accepted,acceptedRotation,probe,orientation,mask)){lo=mid;accepted=probe;acceptedRotation=orientation;}else hi=mid;
                    }break;
                }
                accepted=next;acceptedRotation=nextRotation;
            }
            Blocked=Vector3.Distance(accepted,p)>.13f||Quaternion.Angle(acceptedRotation,q)>65f;
            p=accepted;q=acceptedRotation;
            body.position=p;body.rotation=q;VisualCorrection=Vector3.ClampMagnitude(p-raw,.085f);
            TipContact=false;
            if(!Purse&&Paper){
                Vector3 tip=Paper.InverseTransformPoint(p+q*Vector3.forward*.080f);
                TipContact=!Blocked&&tip.y>=-.003f&&tip.y<=.006f&&CampaignWriting.TryPaperUV(tip,out _)&&Vector3.Dot(q*Vector3.forward,Paper.up)<-.10f;
            }
            if(sampled){float dt=Mathf.Max(.001f,Time.fixedUnscaledDeltaTime);Vector3 velocity=(p-lastPosition)/dt;releaseVelocity=Vector3.Lerp(releaseVelocity,Vector3.ClampMagnitude(velocity,4f),.45f);Quaternion delta=q*Quaternion.Inverse(lastRotation);if(delta.w<0)delta=new Quaternion(-delta.x,-delta.y,-delta.z,-delta.w);delta.ToAngleAxis(out float degrees,out Vector3 axis);if(degrees>.01f&&axis.sqrMagnitude>.5f)releaseAngular=Vector3.Lerp(releaseAngular,Vector3.ClampMagnitude(axis*degrees*Mathf.Deg2Rad/dt,12f),.4f);else releaseAngular*=.65f;}
            lastPosition=p;lastRotation=q;sampled=true;
        }
        void FixedUpdate(){if(owner)Track();else if(Mount)FollowMount();}
        void OnDisable(){if(owner)owner.CancelUntilRelease();ClearTracking();}
    }
}
