using UnityEngine;
using UnityEngine.XR;
namespace EuphoriaVR {
    [DefaultExecutionOrder(-30)]
    public sealed class EuphoriaGrab : MonoBehaviour {
        public XRNode node;public Transform playerRoot;public bool TrackingReady;public EuphoriaPhysicalHand hand;public EuphoriaGrab Other;
        Rigidbody held;ConfigurableJoint joint;EuphoriaRig heldRig;bool armed,pressed,acquired;float nextRetry,stretchTime,poseMissing,heldFor;
        Vector3 initialPalmAnchor,desiredPalmAnchor;
        int heldLeg=-1; EuphoriaSpawnTool heldTool; CampaignPencilGrip heldPencil;CampaignPhysicalProp heldEnvironment;
        public CampaignPhysicalProp HeldEnvironment=>Holding?heldEnvironment:null;
        public bool HoldingPurse=>Holding&&heldPencil&&heldPencil.Purse;
        public bool HoldingPencil=>Holding&&heldPencil&&!heldPencil.Purse;
        public bool HoldingLightProp=>Holding&&heldPencil;
        public Rigidbody HeldBody=>Holding?held:null;
        public bool Holding=>acquired&&held&&held.gameObject.activeInHierarchy&&((heldPencil&&heldPencil.IsHeldBy(this))||(joint&&joint.connectedBody==held&&!held.isKinematic));
        public bool SharedLoad=>Holding&&Other&&Other.Holding&&(Other.held==held||(heldRig&&Other.heldRig==heldRig));
        public float LoadMass=>Holding?(heldRig?heldRig.TotalMass:held.mass):0;
        public bool HoldingFixture=>Holding&&heldEnvironment&&heldEnvironment.Fixture;
        public bool HoldingActor=>Holding&&heldRig;
        public static float GripSeat(float age)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(age/.12f));
        public static float HoldForce(float mass,bool shared,bool fixture)=>fixture?220f:Mathf.Lerp(185f,shared?880f:680f,Mathf.Sqrt(Mathf.Clamp01(mass/55f)));
        public static float LiftFraction(bool actor,bool shared)=>actor?(shared?.66f:.44f):(shared?.48f:.32f);
        public void AssistLift(float intent){if(!Holding||HoldingFixture||HoldingLightProp||!EuphoriaRig.Finite(intent))return;float amount=LiftFraction(HoldingActor,SharedLoad)*Mathf.Clamp01(intent)*(SharedLoad?.5f:1f);if(heldRig)heldRig.ApplyGripLift(amount);else if(!held.isKinematic)held.AddForce(-Physics.gravity*held.mass*amount,ForceMode.Force);}
        readonly Collider[] hits=new Collider[48];readonly RaycastHit[] ray=new RaycastHit[24];
        public void Release(bool throwProp=true){
            if(joint){joint.xDrive=joint.yDrive=joint.zDrive=new JointDrive();joint.slerpDrive=new JointDrive();joint.xMotion=joint.yMotion=joint.zMotion=ConfigurableJointMotion.Free;joint.angularXMotion=joint.angularYMotion=joint.angularZMotion=ConfigurableJointMotion.Free;joint.connectedBody=null;Destroy(joint);}
            if(heldEnvironment)heldEnvironment.EndHold(this);heldEnvironment=null;if(heldTool)heldTool.Detach(this);heldTool=null;if(heldPencil)heldPencil.Detach(this,throwProp);heldPencil=null;
            if(acquired&&heldRig){heldRig.ReleaseHeldLimb(held);heldRig.EndGrab(heldLeg);}acquired=false;joint=null;held=null;heldRig=null;heldLeg=-1;stretchTime=0;heldFor=0;
        }
        public void CancelUntilRelease(){Release(false);armed=false;pressed=false;nextRetry=0;}
        void OnDisable()=>CancelUntilRelease();
        void OnDestroy()=>Release();
        void FixedUpdate(){
            if(!TrackingReady||!hand||!hand.Available||hand.Suspended||!Application.isFocused){CancelUntilRelease();return;}
            if(!hand.PoseFresh){poseMissing+=Time.fixedUnscaledDeltaTime;if(poseMissing>.20f)CancelUntilRelease();return;}poseMissing=0;
            if(hand.Grip<.30f){Release();armed=true;pressed=false;return;}
            if(!armed)return;
            bool freshPress=false;if(!pressed&&(hand.Grip>=.58f||(hand.Grip>.43f&&hand.Trigger>.25f))){pressed=true;freshPress=true;nextRetry=0;}
            if(!pressed)return;
            if(!Holding){
                if(acquired||joint||held||heldRig){CancelUntilRelease();return;}
                if(Time.unscaledTime>=nextRetry){nextRetry=Time.unscaledTime+.08f;TryGrab(hand.FistIntent||hand.Grip<.58f,freshPress);}
                return;
            }
            if(heldEnvironment&&heldEnvironment.Broken){CancelUntilRelease();return;}
            if(heldPencil){stretchTime=heldPencil.Blocked?stretchTime+Time.fixedUnscaledDeltaTime:0;if(stretchTime>.25f)CancelUntilRelease();return;}
            heldFor+=Time.fixedUnscaledDeltaTime;
            if(!HoldingFixture&&heldFor<=.12f+Time.fixedUnscaledDeltaTime)joint.anchor=Vector3.Lerp(initialPalmAnchor,desiredPalmAnchor,GripSeat(heldFor));
            float stretch=Vector3.Distance(hand.Body.transform.TransformPoint(joint.anchor),held.transform.TransformPoint(joint.connectedAnchor));
            float tolerance=HoldingFixture?.36f:.48f;
            stretchTime=heldFor>.12f&&stretch>tolerance?stretchTime+Time.fixedUnscaledDeltaTime:0;
            if(!EuphoriaRig.Finite(stretch)||stretch>1.0f||stretchTime>.36f){CancelUntilRelease();return;}
            UpdateDrive();
        }
        void UpdateDrive(){
            if(!Holding)return;
            if(heldPencil||!joint)return;
            if(heldTool){joint.xDrive=joint.yDrive=joint.zDrive=new JointDrive();joint.slerpDrive=new JointDrive{positionSpring=65f,positionDamper=7f,maximumForce=28f};return;}
            if(HoldingFixture){
                float mass=held.mass;float cap=CampaignEnvironmentPhysics.GripForce(mass,SharedLoad,heldEnvironment.Fixture);
                joint.xDrive=joint.yDrive=joint.zDrive=new JointDrive{positionSpring=520f,positionDamper=48f,maximumForce=cap};
                joint.slerpDrive=new JointDrive{positionSpring=0,positionDamper=2f,maximumForce=5f};return;
            }
            // Locked translation is solved by the constraint, not a spring that visibly stretches.
            // Keep rotation compliant on living limbs and on shared grips to avoid fighting two controllers.
            joint.xDrive=joint.yDrive=joint.zDrive=new JointDrive();
            bool actor=heldRig,shared=SharedLoad;
            joint.slerpDrive=new JointDrive{positionSpring=actor?(shared?4f:10f):(shared?18f:52f),positionDamper=actor?2.5f:5f,maximumForce=actor?12f:35f};
        }
        void TryGrab(bool precisionOnly,bool freshPress){
            Vector3 p=hand.GrabPoint;int mask=~(1<<EuphoriaBodyProxy.Layer);
            Vector3 pinch=CampaignPencilGrip.PrecisionPoint(hand.target,node);
            // Precision pickup follows the tracked pinch only while the physical palm remains nearby.
            Vector3 queryPoint=precisionOnly&&Vector3.Distance(p,pinch)<.16f?Vector3.Lerp(p,pinch,.65f):p;
            int n=Physics.OverlapSphereNonAlloc(queryPoint,.15f,hits,mask,QueryTriggerInteraction.Collide);if(n==hits.Length)return;
            float best=float.PositiveInfinity;Rigidbody body=null;Vector3 point=Vector3.zero;
            for(int i=0;i<n;i++){
                var c=hits[i];if(!c)continue;var b=c.attachedRigidbody;if(!b||b.transform.IsChildOf(playerRoot))continue;
                var env=b.GetComponent<CampaignPhysicalProp>();if(env&&!env.CanGrab)continue;
                var actor=b.GetComponentInParent<CampaignOpponent>();var civilian=b.GetComponent<CampaignCivilianContact>();if(b.isKinematic&&(!env||!env.DistanceDormant)&&!b.GetComponent<CampaignPencilGrip>()&&(!actor||!actor.Animated)&&(!civilian||!civilian.CanBecomePhysical||precisionOnly))continue;
                var tool=b.GetComponent<EuphoriaSpawnTool>();if(tool&&!tool.CanAttach(this))continue;
                var pencil=b.GetComponent<CampaignPencilGrip>();if(c.isTrigger&&(!pencil||!pencil.Stowed))continue;if(pencil&&pencil.Stowed&&!freshPress)continue;if(pencil&&!pencil.CanAttach(this))continue;if(precisionOnly&&(!pencil||pencil.Purse))continue;
                Vector3 origin=pencil&&!pencil.Purse&&Vector3.Distance(p,pinch)<.16f?pinch:p;
                Vector3 q=tool?tool.GripPosition:pencil?pencil.GripPointNear(origin):c.ClosestPoint(p);float dist=Vector3.Distance(q,origin);if(dist>(pencil&&!pencil.Purse?.115f:.13f))continue;
                // Prefer actual palm proximity; line-of-sight prevents grabbing through scenery.
                float score=dist+(pencil&&!pencil.Purse?-.018f:0)+(Other&&Other.Holding&&Other.held==b&&Other.joint&&Vector3.Distance(Other.joint.connectedBody.transform.TransformPoint(Other.joint.connectedAnchor),q)<.045f?.04f:0);
                if(score>=best)continue;
                if(dist>.005f){int count=Physics.RaycastNonAlloc(origin,(q-origin)/dist,ray,dist+.005f,mask,QueryTriggerInteraction.Ignore);bool blocked=count==ray.Length;
                    for(int k=0;k<count;k++)if(ray[k].collider&&ray[k].rigidbody!=b&&(!playerRoot||!ray[k].collider.transform.IsChildOf(playerRoot))&&ray[k].distance<dist-.004f)blocked=true;if(blocked)continue;}
                best=score;body=b;point=q;
            }
            if(!body||!EuphoriaRig.Finite(point)||(!body.GetComponent<CampaignPencilGrip>()&&hand.Body.linearVelocity.sqrMagnitude>36f))return;
            if(body.GetComponent<EuphoriaPhysicalHand>()||body.GetComponent<EuphoriaBodyProxy>())return;
            var contactActor=body.GetComponent<CampaignCivilianContact>();if(contactActor){body=contactActor.AcquirePhysicalBody(point,false);if(!body)return;}
            held=body;heldEnvironment=body.GetComponent<CampaignPhysicalProp>();if(heldEnvironment)heldEnvironment.Wake();heldPencil=body.GetComponent<CampaignPencilGrip>();if(heldPencil){acquired=true;heldPencil.Attach(this);if(!heldPencil.IsHeldBy(this)){Release();return;}Feedback();return;}
            var opponent=body.GetComponentInParent<CampaignOpponent>();if(opponent)opponent.EnterPhysics();
            heldRig=body.GetComponentInParent<EuphoriaRig>();heldLeg=heldRig?EuphoriaRig.LegIndex(body.name):-1;
            if(body.isKinematic){Release(false);return;}
            // Conversion can replace the original collider; rebind the contact to the actual physical limb.
            var contactCollider=body.GetComponent<Collider>();if(contactActor&&contactCollider)point=contactCollider.ClosestPoint(point);
            joint=hand.Body.gameObject.AddComponent<ConfigurableJoint>();joint.connectedBody=body;joint.autoConfigureConnectedAnchor=false;
            initialPalmAnchor=hand.Body.transform.InverseTransformPoint(point);desiredPalmAnchor=hand.Body.transform.InverseTransformPoint(hand.GrabPoint);
            joint.anchor=initialPalmAnchor;joint.connectedAnchor=body.transform.InverseTransformPoint(point);
            bool fixture=heldEnvironment&&heldEnvironment.Fixture;
            if(fixture)joint.anchor=desiredPalmAnchor;
            joint.xMotion=joint.yMotion=joint.zMotion=fixture?ConfigurableJointMotion.Free:ConfigurableJointMotion.Locked;
            // Local solver mass weighting improves the hand/limb mass ratio without changing the object's real mass.
            joint.massScale=fixture?1f:.55f;joint.connectedMassScale=fixture?1f:1.35f;joint.projectionMode=JointProjectionMode.None;
            joint.angularXMotion=joint.angularYMotion=joint.angularZMotion=ConfigurableJointMotion.Free;
            joint.rotationDriveMode=RotationDriveMode.Slerp;joint.targetRotation=Quaternion.identity;
            heldTool=body.GetComponent<EuphoriaSpawnTool>();if(heldTool){initialPalmAnchor=hand.Body.transform.InverseTransformPoint(heldTool.GripPosition);joint.anchor=initialPalmAnchor;joint.connectedAnchor=body.transform.InverseTransformPoint(heldTool.GripPosition);joint.targetRotation=Quaternion.Inverse(body.rotation)*hand.Body.rotation;}
            joint.enableCollision=false;joint.breakForce=fixture?850f:2200f;joint.breakTorque=fixture?75f:180f;heldFor=stretchTime=0;acquired=true;if(heldRig){heldRig.BeginGrab(heldLeg);heldRig.RegisterHeldLimb(held);}if(heldEnvironment)heldEnvironment.BeginHold(this);if(heldTool)heldTool.Attach(this);UpdateDrive();body.WakeUp();
            Feedback();
        }
        void Feedback(){var d=InputDevices.GetDeviceAtXRNode(node);if(EuphoriaQuestPlayer.HapticsOn&&d.TryGetHapticCapabilities(out var h)&&h.supportsImpulse)d.SendHapticImpulse(0,.25f,.06f);
        }
    }
}
