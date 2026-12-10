using UnityEngine;
using System.Collections.Generic;

namespace EuphoriaVR {
    // Active ragdoll: bounded force-based stance and recovery assistance, no Animator or pose teleportation.
    // Foot trajectories are generated at runtime from the capture point and terrain.
    public sealed class EuphoriaBalance : MonoBehaviour {
        public string State {get; private set;} = "Initializing";
        public float CaptureMargin=.10f, MaxStep=.43f, StepHeight=.15f;
        Vector3 awarenessPoint;float awarenessTarget,awarenessWeight,awarenessUntil,breathingPhase,breathingRate=1f,breathingWeight;
        public void SetAwareness(Vector3 point,float weight){if(float.IsNaN(point.sqrMagnitude)||float.IsInfinity(point.sqrMagnitude))return;awarenessPoint=point;awarenessTarget=Mathf.Clamp01(weight);awarenessUntil=Time.time+.15f;}
        public static float AttentionYaw(float yaw,float weight)=>Mathf.Clamp(yaw,-48f,48f)*Mathf.Clamp01(weight);
        public float StepTime=.30f, BraceTilt=32f;
        public LayerMask terrainMask=~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer));
        public float SupportError {get; private set;}
        public int RecoverySteps {get; private set;}
        public int SupportedFeet {get; private set;}
        readonly RaycastHit[] rayBuffer=new RaycastHit[32];
        float nextStepAt, initialStepTime;
        bool resumePending=true;
        EuphoriaRig rig;
        Rigidbody pelvis,chest,head;
        EuphoriaFootContact pelvisSupport,chestSupport;
        Rigidbody[] bodies;
        readonly Dictionary<Rigidbody,Muscle> muscles=new();
        Leg[] legs;
        Arm[] arms;
        Vector3 forward=Vector3.forward, right=Vector3.right, filteredVelocity, lastImpact;
        float threat, airTime, landing, downTime, airborneDownSpeed;
        Vector3 impactGive, impactTwist, headGive;
        float reactionEnergy, braceWeight;
        Vector3 giveRate,twistRate,headRate;
        float supportCompression;
        // Falling uses live body-space muscle targets, not a keyframed animation or world-space catch.
        bool fallPoseActive;
        float fallAge,fallPhase,fallCover,fallImpactUntil,fallProbeAt,fallEta=float.PositiveInfinity,fallVariation;
        public static float FallTimeToContact(float gap,float downSpeed,float gravity){
            if(!EuphoriaRig.Finite(gap)||!EuphoriaRig.Finite(downSpeed)||!EuphoriaRig.Finite(gravity))return float.PositiveInfinity;
            if(gap<=0)return 0;
            float g=Mathf.Max(.1f,gravity);
            return (Mathf.Sqrt(downSpeed*downSpeed+2f*g*gap)-downSpeed)/g;
        }
        public static float FallCoverWeight(float eta){
            if(float.IsNaN(eta))return 0;
            return 1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.48f,eta));
        }
        public static bool UncontrolledFall(bool feetSupported,bool bodySupported,bool recovering,float airAge,float tilt,float verticalSpeed,float torsoVerticalSpeed){
            if(bodySupported||recovering)return false;
            if(!feetSupported)return airAge>.085f&&(verticalSpeed<-.45f||airAge>.24f&&verticalSpeed<.10f);
            // A tipping body can begin shielding its head while a foot still touches the floor.
            return tilt>48f&&verticalSpeed<-.35f&&torsoVerticalSpeed<-.55f;
        }
        // Exact damped-oscillator update: continuous overshoot and settling, stable even at variable physics rates.
        public static void RecoilSpring(ref Vector3 position,ref Vector3 velocity,float frequency,float damping,float dt,float limit){
            if(!EuphoriaRig.Finite(position)||!EuphoriaRig.Finite(velocity)){position=velocity=Vector3.zero;return;}
            if(!EuphoriaRig.Finite(dt)||!EuphoriaRig.Finite(frequency)||!EuphoriaRig.Finite(damping)||!EuphoriaRig.Finite(limit)||dt<=0||limit<=0)return;float w=Mathf.Clamp(frequency,1f,40f),z=Mathf.Clamp(damping,.2f,.95f),d=w*Mathf.Sqrt(1-z*z);
            float e=Mathf.Exp(-z*w*dt),cs=Mathf.Cos(d*dt),sn=Mathf.Sin(d*dt);
            Vector3 x=position,v=velocity;
            position=Vector3.ClampMagnitude(e*(x*cs+(v+z*w*x)*(sn/d)),limit);
            velocity=Vector3.ClampMagnitude(e*(v*cs-(z*w*v+w*w*x)*(sn/d)),limit*w*2f);
            if(position.sqrMagnitude<1e-7f&&velocity.sqrMagnitude<1e-6f){position=velocity=Vector3.zero;}
        }
        public static float SupportCapacity(int contacts,float tilt,float reserve,float shock){
            float baseLoad=contacts>=2?.84f:contacts==1?.58f:0f;
            return baseLoad*Mathf.Lerp(.62f,1f,Mathf.Clamp01(reserve))*Mathf.Lerp(1f,.58f,Mathf.InverseLerp(12f,50f,tilt))*Mathf.Lerp(1f,.74f,Mathf.Clamp01(shock));
        }
        public static float PredictedFall(float tilt,float angularSpeed,float verticalSpeed,float supportError){
            return Mathf.Clamp01(Mathf.InverseLerp(18f,58f,tilt+Mathf.Min(24f,angularSpeed*6f))*.62f+Mathf.InverseLerp(.15f,1.9f,-verticalSpeed)*.25f+Mathf.InverseLerp(.12f,.45f,supportError)*.35f);
        }
        readonly Vector3[] braceLocal=new Vector3[2];
        readonly Collider[] braceSurfaces=new Collider[2];
        readonly float[] nextBraceProbe=new float[2];
        public float BalanceReserve => rig&&rig.Condition?RecoveryReserve(rig.Condition.Fatigue,rig.Condition.Severity):1f;
        public static float RecoveryReserve(float fatigue,float severity)=>Mathf.Clamp(1f-.34f*Mathf.Clamp01(fatigue)-.20f*Mathf.Clamp01(severity),.46f,1f);
        public static float ImpactResponse(float magnitude)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(.8f,9f,magnitude));
        public static Vector3 CapturePoint(Vector3 center,Vector3 velocity,float height)=>Flat(center)+Flat(velocity)*Mathf.Sqrt(Mathf.Clamp(height,.35f,1.3f)/9.81f);
        float assistWeight, recoveryAssistWeight, assistBlockedUntil;
        float lastRecoveryContact=-100f,recoveryStableTime,riseProgress;
        int recoveryPose,recoveryAttempts;Vector3 riseHeading;
        float recoveryBestHeight,recoveryBestTilt,recoveryProgressAt;bool knockoutStumbling,knockoutSeen;
        Vector3 knockoutDirection;
        public static float KnockoutSupport(float age)=>Mathf.Lerp(.82f,.06f,Mathf.SmoothStep(0,1,Mathf.Clamp01(age/1.35f)));
        public static bool CanStagger(float age,bool grounded,float tilt,float height)=>age<1.35f&&grounded&&tilt<58f&&height>.51f;
        public static bool RecoveryStalled(float age,float sinceProgress)=>age>2.4f&&sinceProgress>2.2f;
        public bool StableForCombat=>rig&&pelvis&&SupportedFeet>0&&!Recovering&&!rig.Condition.Incapacitated&&downTime<.25f&&!rig.fallen&&SupportError<.24f&&Vector3.Angle(pelvis.rotation*Vector3.up,Vector3.up)<32f;
        public bool Recovering=>recoveryStart>=0;
        public bool StandingAssist {get;set;}=true;
        public float AssistWeight=>assistWeight;
        Rigidbody reflexBody;
        Vector3 reflexLocalPoint, reflexSource;
        enum DefenseZone { Head, UpperTorso, LowerTorso, Limb }
        DefenseZone defenseZone;
        int leadGuard;
        float guardPeak, secondaryGuard, attackPressure, lastDefensiveImpact=-100f;
        bool predictedGuard;
        readonly Vector3[] guardLocal=new Vector3[2];
        readonly bool[] guardInitialized=new bool[2];
        public string DefensePhase {get;private set;}="Idle";
        float guardUntil, guardStarts, guardWeight, recoilUntil, recoilStrength, nextWarningAt;
        float lastStepSide, filteredSupportError;
        readonly float[] woundBlend=new float[2];
        readonly Vector3[] woundLocalTargets=new Vector3[2],candidateWoundTargets=new Vector3[2];
        readonly Rigidbody[] woundAnchorBodies=new Rigidbody[2];
        int primaryCover=-1; Rigidbody coverBody;
        readonly bool[] woundReachable=new bool[2];
        CampaignApprovedActor.MotionBank motionReference;float impactAt;
        // Authored data is a bounded reference for the same IK and joint drives as the procedural rig.
        // No animation writes a live rigidbody transform, root motion or planted contact.
        readonly Vector3[] motionOffsets=new Vector3[15];
        readonly Quaternion[] motionRotations=new Quaternion[15];
        string authoredStrike;float authoredStrikePhase,motionClock,motionWeight;
        bool motionReady;readonly Vector3[] sampledOffsets=new Vector3[15];readonly Quaternion[] sampledRotations=new Quaternion[15];
        public void SetMotionReference(CampaignApprovedActor.MotionBank bank){motionReference=bank;ClearAuthoredPose();}
        public void SetCombatMotion(string strike,float phase){
            authoredStrike=strike;authoredStrikePhase=Mathf.Clamp01(phase);
        }
        void ClearAuthoredPose(){motionWeight=0;motionReady=false;authoredStrike=null;authoredStrikePhase=0;motionClock=0;}
        void RefreshAuthoredPose(bool safe,float dt){
            if(!safe||motionReference==null){motionWeight=Mathf.MoveTowards(motionWeight,0,dt*9f);if(motionWeight<=.001f){motionWeight=0;motionReady=false;}return;}
            bool strike=motionReference.HasClip(authoredStrike);
            string clip=strike?authoredStrike:combatMove.sqrMagnitude>.09f?"Walk":"Guard_Bounce";
            if(!motionReference.HasClip(clip)){motionWeight=0;motionReady=false;return;}
            motionClock+=dt*Mathf.Lerp(.8f,1.3f,Mathf.Clamp01(combatMove.magnitude));
            float phase=strike?authoredStrikePhase*motionReference.Duration(clip):motionClock;
            float blend=motionReady?1-Mathf.Exp(-dt*18f):1f;
            if(!motionReference.SamplePose(clip,phase,!strike,sampledOffsets,sampledRotations)){motionWeight=0;motionReady=false;return;}
            for(int i=0;i<15;i++){
                motionOffsets[i]=Vector3.Lerp(motionReady?motionOffsets[i]:Vector3.zero,sampledOffsets[i],blend);
                motionRotations[i]=Quaternion.Slerp(motionReady?motionRotations[i]:Quaternion.identity,sampledRotations[i],blend);
            }
            motionReady=true;motionWeight=Mathf.MoveTowards(motionWeight,1f,dt*5f);
        }
        Vector3 AuthoredOffset(int bone,int relative,float limit){
            if(!motionReady||motionWeight<=0)return Vector3.zero;
            return Quaternion.LookRotation(forward)*Vector3.ClampMagnitude(motionOffsets[bone]-motionOffsets[relative],limit)*motionWeight;
        }
        Vector3 AuthoredUp(int bone,float limit){
            if(!motionReady||motionWeight<=0)return Vector3.zero;
            return Quaternion.LookRotation(forward)*Vector3.ClampMagnitude(motionRotations[bone]*Vector3.up-Vector3.up,limit)*motionWeight;
        }
        Vector3 ReferenceOffset(string clip,float phase,int bone,int relative,Vector3 front,float limit){
            if(motionReference==null||!motionReference.Sample(clip,phase,false,bone,out var p,out _)||!motionReference.Sample(clip,phase,false,relative,out var origin,out _))return Vector3.zero;
            return Quaternion.LookRotation(front)*Vector3.ClampMagnitude(p-origin,limit);
        }
        Vector3 MotionLean(string clip,float phase,bool loop,Vector3 front){
            if(motionReference==null||!motionReference.Sample(clip,phase,loop,1,out _,out var q))return Vector3.zero;
            Vector3 local=q*Vector3.up-Vector3.up;return Quaternion.LookRotation(front)*Vector3.ClampMagnitude(local,.28f)*.30f;
        }
        public int CoveringHands {get;private set;}
        public bool IsArmCovering(int i)=>i>=0&&i<2&&(woundBlend[i]>.06f||(primaryCover==i&&woundReachable[i]));
        Vector3 reflexDirection3D;
        public bool Guarding => guardWeight>.15f;
        public float ReflexWeight => guardWeight;
        int swing=-1;
        float elapsed, duration;
        float nextShift, shiftUntil, shiftSide;
        bool downedPoseActive; float recoveryStart=-1,retryAt; public bool AutoGetUp=true;
        Vector3 stepStart,stepEnd,stepHeadingStart,stepHeadingEnd;
        bool wasGrounded;
        // Clamp rest-relative rotation in the joint's own twist/swing frame before a motor fights its limits.
        public static Quaternion LimitJointDelta(Quaternion delta,float minTwist,float maxTwist,float swingY,float swingZ){
            if(delta.w<0)delta=new Quaternion(-delta.x,-delta.y,-delta.z,-delta.w);
            float norm=Mathf.Sqrt(delta.x*delta.x+delta.w*delta.w);
            Quaternion twist=norm>.00001f?new Quaternion(delta.x/norm,0,0,delta.w/norm):Quaternion.identity;
            float angle=Mathf.DeltaAngle(0,2f*Mathf.Atan2(twist.x,twist.w)*Mathf.Rad2Deg);
            Quaternion swing=delta*Quaternion.Inverse(twist);
            if(swing.w<0)swing=new Quaternion(-swing.x,-swing.y,-swing.z,-swing.w);
            swing.ToAngleAxis(out float bend,out Vector3 axis);
            Vector2 v=axis.sqrMagnitude>.001f&&bend>.001f?new Vector2(axis.y,axis.z)*bend:Vector2.zero;
            if(float.IsNaN(v.sqrMagnitude)||float.IsInfinity(v.sqrMagnitude))v=Vector2.zero;
            float sy=v.x/Mathf.Max(.5f,swingY),sz=v.y/Mathf.Max(.5f,swingZ);float ellipse=Mathf.Sqrt(sy*sy+sz*sz);
            if(ellipse>1)v/=ellipse;
            Quaternion limited=v.sqrMagnitude>.00001f?Quaternion.AngleAxis(v.magnitude,new Vector3(0,v.x,v.y).normalized):Quaternion.identity;
            return limited*Quaternion.AngleAxis(Mathf.Clamp(angle,minTwist,maxTwist),Vector3.right);
        }
        public Quaternion ConstrainHandoffRotation(Rigidbody body,Quaternion rotation){
            return muscles.TryGetValue(body,out var muscle)?muscle.ConstrainWorld(rotation):rotation;
        }
        public void SeedCurrentPose(){
            foreach(var muscle in muscles.Values)muscle.Capture();
            if(pelvis)filteredVelocity=pelvis.linearVelocity;
        }
        // Keep each IK bend plane continuous near full extension and collinear pole vectors.
        static Vector3 StablePole(Vector3 axis,Vector3 wanted,ref Vector3 previous,float dt){
            Vector3 desired=Vector3.ProjectOnPlane(wanted,axis),old=Vector3.ProjectOnPlane(previous,axis);
            if(desired.sqrMagnitude<.0025f)desired=old;
            if(desired.sqrMagnitude<.0025f)desired=Vector3.ProjectOnPlane(Mathf.Abs(axis.x)<.8f?Vector3.right:Vector3.forward,axis);
            desired.Normalize();
            if(old.sqrMagnitude>.0025f){
                old.Normalize();float turn=Vector3.SignedAngle(old,desired,axis);
                desired=Quaternion.AngleAxis(Mathf.Clamp(turn,-dt*540f,dt*540f),axis)*old;
            }
            previous=desired;return desired;
        }
        sealed class Muscle {
            public ConfigurableJoint j;
            public Quaternion rest, basis, frameCorrection;
            Quaternion previousTarget=Quaternion.identity;readonly Rigidbody body;readonly float minTwist,maxTwist,swingY,swingZ,safeCos;
            public Muscle(Rigidbody body){
                this.body=body;j=body.GetComponent<ConfigurableJoint>();
                minTwist=j.lowAngularXLimit.limit;maxTwist=j.highAngularXLimit.limit;swingY=j.angularYLimit.limit;swingZ=j.angularZLimit.limit;
                safeCos=Mathf.Cos(Mathf.Max(0,Mathf.Min(Mathf.Min(-minTwist,maxTwist),Mathf.Min(swingY,swingZ)))*.5f*Mathf.Deg2Rad);
                rest=Quaternion.Inverse(j.connectedBody.rotation)*body.rotation;
                Vector3 x=j.axis.normalized, z=Vector3.Cross(x,j.secondaryAxis).normalized;
                basis=Quaternion.LookRotation(z,Vector3.Cross(z,x));
                Vector3 reference=body.name.Contains("Thigh")||body.name.Contains("Shin")||body.name.Contains("Foot")?Vector3.right:Vector3.forward;
                frameCorrection=Quaternion.Inverse(Along(body.rotation*Vector3.up,reference))*body.rotation;
            }
            Quaternion Delta(Quaternion world)=>Quaternion.Inverse(basis)*Quaternion.Inverse(rest)*Quaternion.Inverse(j.connectedBody.rotation)*world*basis;
            Quaternion Limit(Quaternion delta)=>Mathf.Abs(delta.w)>=safeCos?delta:LimitJointDelta(delta,minTwist,maxTwist,swingY,swingZ);
            public Quaternion ConstrainWorld(Quaternion world)=>j.connectedBody.rotation*rest*basis*Limit(Delta(world))*Quaternion.Inverse(basis);
            public void Capture(){previousTarget=Quaternion.Inverse(Delta(body.rotation));j.targetRotation=previousTarget;}
            public void Aim(Quaternion world){
                Quaternion desired=Quaternion.Inverse(Limit(Delta(world*frameCorrection)));
                // Exponential response plus a maximum angular slew rate, independent of the physics tick.
                float dt=Time.fixedDeltaTime;
                Quaternion filtered=Quaternion.Slerp(previousTarget,desired,1-Mathf.Exp(-dt*28f));
                previousTarget=Quaternion.RotateTowards(previousTarget,filtered,900f*dt);
                j.targetRotation=previousTarget;
            }
            public void Rest(){float dt=Time.fixedDeltaTime;previousTarget=Quaternion.RotateTowards(previousTarget,Quaternion.Slerp(previousTarget,Quaternion.identity,1-Mathf.Exp(-dt*16f)),720f*dt);j.targetRotation=previousTarget;}
        }
        sealed class Leg {
            public Rigidbody upper,lower,foot;
            public EuphoriaFootContact contact;
            public Vector3 ankleLocal,hipLocal,plant,soleNormal=Vector3.up,plantForward=Vector3.forward,kneePlane;
            public float a,b,side;
            public bool wasContact;
            public float nextFootSound,airborneSince=-1f;
            public Vector3 Ankle=>foot.transform.TransformPoint(ankleLocal);
        }
        sealed class Arm {
            public Rigidbody upper,lower,hand;
            public Vector3 shoulderLocal,elbowPlane; public EuphoriaFootContact contact;
            public float a,b,side;
        }
        Rigidbody Body(string n)=>transform.Find(n).GetComponent<Rigidbody>();
        public void Initialize(EuphoriaRig owner){
            rig=owner;fallVariation=Mathf.Repeat(Mathf.Abs((float)GetInstanceID())*.618034f,1f); initialStepTime=Time.time+.30f; pelvis=owner.pelvis; chest=Body("Chest"); head=Body("Head");
            bodies=GetComponentsInChildren<Rigidbody>();
            pelvisSupport=pelvis.gameObject.AddComponent<EuphoriaFootContact>();
            chestSupport=chest.gameObject.AddComponent<EuphoriaFootContact>();
            foreach(var b in bodies) if(b!=pelvis) muscles.Add(b,new Muscle(b));
            legs=new Leg[2]; arms=new Arm[2];
            for(int i=0;i<2;i++){
                string s=i==0?"Left ":"Right ";
                var u=Body(s+"Thigh"); var l=Body(s+"Shin"); var f=Body(s+"Foot");
                var uj=muscles[u].j; var lj=muscles[l].j; var fj=muscles[f].j;
                var leg=new Leg{upper=u,lower=l,foot=f,side=i==0?-1:1,hipLocal=uj.connectedAnchor,ankleLocal=fj.anchor,
                    a=Vector3.Distance(u.transform.TransformPoint(uj.anchor),l.transform.TransformPoint(lj.anchor)),
                    b=Vector3.Distance(l.transform.TransformPoint(lj.anchor),f.transform.TransformPoint(fj.anchor)),
                    contact=f.gameObject.AddComponent<EuphoriaFootContact>()};
                leg.plant=leg.Ankle;Vector3 initialHeading=Flat(pelvis.transform.forward);leg.plantForward=initialHeading.sqrMagnitude>.01f?initialHeading.normalized:Vector3.forward;legs[i]=leg;
                u=Body(s+"Upper Arm"); l=Body(s+"Forearm"); f=Body(s+"Hand"); uj=muscles[u].j; lj=muscles[l].j; fj=muscles[f].j;
                arms[i]=new Arm{upper=u,lower=l,hand=f,side=leg.side,shoulderLocal=uj.connectedAnchor,contact=f.gameObject.AddComponent<EuphoriaFootContact>(),
                    a=Vector3.Distance(u.transform.TransformPoint(uj.anchor),l.transform.TransformPoint(lj.anchor)),
                    b=Vector3.Distance(l.transform.TransformPoint(lj.anchor),f.transform.TransformPoint(fj.anchor))};
            }
        }
        public void ResetTransientState(){
            awarenessWeight=awarenessTarget=breathingWeight=0;awarenessUntil=0;breathingRate=1f;
            ClearAuthoredPose();SetDefenseIntent(Vector3.zero,0,0,0);SetReunionPerformance(false,0,0);strikeDrive=0;boxingPhase=boxingWeight=boxingHeight=0;boxingWaist=Vector3.zero;swing=-1; downTime=0; recoveryStart=-1;retryAt=0; airTime=0; landing=0; airborneDownSpeed=0;
            threat=0; lastImpact=Vector3.zero; filteredVelocity=Vector3.zero;assistWeight=0;recoveryAssistWeight=0;assistBlockedUntil=0;lastRecoveryContact=-100f;recoveryStableTime=riseProgress=0;initialStepTime=Time.time+.30f;
            wasGrounded=false; downedPoseActive=false;knockoutSeen=knockoutStumbling=false;knockoutDirection=Vector3.zero;recoveryAttempts=0;recoveryProgressAt=0;recoveryBestHeight=0;recoveryBestTilt=180f; nextStepAt=initialStepTime; resumePending=true;
            Vector3 heading=Flat(pelvis.transform.forward);if(heading.sqrMagnitude>.01f){forward=heading.normalized;right=Vector3.Cross(Vector3.up,forward);}
            primaryCover=-1;coverBody=null;CoveringHands=0;woundBlend[0]=woundBlend[1]=0;woundReachable[0]=woundReachable[1]=false;woundAnchorBodies[0]=woundAnchorBodies[1]=null;
            reflexBody=null; reflexLocalPoint=reflexSource=Vector3.zero;
            impactGive=impactTwist=headGive=giveRate=twistRate=headRate=Vector3.zero;reactionEnergy=braceWeight=supportCompression=0;fallPoseActive=false;fallAge=fallPhase=fallCover=fallImpactUntil=fallProbeAt=0;fallEta=float.PositiveInfinity;for(int i=0;i<2;i++){braceSurfaces[i]=null;nextBraceProbe[i]=0;}rig.SetBalanceLoad(0);
            guardPeak=secondaryGuard=attackPressure=0;lastDefensiveImpact=-100f;predictedGuard=false;leadGuard=0;guardInitialized[0]=guardInitialized[1]=false;DefensePhase="Idle";
            guardUntil=guardStarts=guardWeight=recoilUntil=recoilStrength=nextWarningAt=0;lastStepSide=0;filteredSupportError=0;reflexDirection3D=Vector3.zero;rig.SetReflexCompliance(0);foreach(var l in legs){l.kneePlane=Vector3.zero;l.airborneSince=-1f;l.nextFootSound=Time.time+.18f;l.contact.Invalidate();}foreach(var a in arms){a.elbowPlane=Vector3.zero;a.contact.Invalidate();}pelvisSupport.Invalidate();chestSupport.Invalidate();SeedCurrentPose();
        }
        // A defense is a joint target, never a damage cancellation or an invisible shield.
        DefenseZone ClassifyDefense(Rigidbody body,Vector3 point){
            if(body==head)return DefenseZone.Head;
            Vector3 local=chest.transform.InverseTransformPoint(point);
            if(body==chest || body==pelvis)return local.y<-.12f?DefenseZone.LowerTorso:DefenseZone.UpperTorso;
            return DefenseZone.Limb;
        }
        void SetDefense(Rigidbody body,Vector3 point,Vector3 source,float intensity,bool predicted){
            reflexBody=body;reflexLocalPoint=body.transform.InverseTransformPoint(point);
            reflexSource=source.sqrMagnitude>.001f?source.normalized:chest.transform.forward;
            defenseZone=ClassifyDefense(body,point);predictedGuard=predicted;
            Vector3 local=chest.transform.InverseTransformPoint(point);
            float lateral=local.x+Vector3.Dot(reflexSource,chest.transform.right)*.16f;
            leadGuard=Mathf.Abs(lateral)>.045f?(lateral<0?0:1):Random.Range(0,2);
            if(body==arms[leadGuard].upper||body==arms[leadGuard].lower||body==arms[leadGuard].hand)leadGuard=1-leadGuard;
            guardPeak=Mathf.Clamp01(Mathf.Lerp(.16f,.96f,intensity)+attackPressure*.10f);
            secondaryGuard=defenseZone==DefenseZone.Head?Mathf.Lerp(.48f,.88f,intensity):defenseZone==DefenseZone.Limb?.16f:Mathf.Lerp(.20f,.58f,intensity);
        }
        public void NotifyImpact(Rigidbody body,Vector3 point,Vector3 impulse){
            if(!body||!rig||rig.fallen||float.IsNaN(impulse.sqrMagnitude)||float.IsInfinity(impulse.sqrMagnitude)||float.IsNaN(point.sqrMagnitude)||float.IsInfinity(point.sqrMagnitude))return;
            float magnitude=impulse.magnitude;
            float response=ImpactResponse(magnitude);
            if(response<=.001f)return;
            Vector3 axis=impulse/magnitude;
            lastImpact=Vector3.ClampMagnitude(lastImpact*.55f+axis*response,1f);
            Vector3 lever=Vector3.ClampMagnitude(point-chest.worldCenterOfMass,.65f);
            Vector3 spin=Vector3.Cross(lever,axis)*response;
            float alignment=Vector3.Dot(Flat(filteredVelocity),Flat(axis));
            float follow=Mathf.Clamp(1f+alignment*.16f,.65f,1.35f);
            impactGive=Vector3.ClampMagnitude(impactGive+axis*response*.24f*follow,.31f);
            impactTwist=Vector3.ClampMagnitude(impactTwist+spin,.75f);
            reactionEnergy=Mathf.Clamp01(reactionEnergy+response*.85f);
            giveRate=Vector3.ClampMagnitude(giveRate+axis*response*.72f,2.2f);twistRate=Vector3.ClampMagnitude(twistRate+spin*2.2f,4f);headRate=Vector3.ClampMagnitude(headRate+axis*response*(body==head?.85f:.24f),2.6f);
            headGive=Vector3.ClampMagnitude(headGive+axis*response*(body==head?.32f:body==chest?.13f:.055f),.38f);
            if(response>.12f)nextStepAt=Mathf.Min(nextStepAt,Time.time+.035f);
            if(response>.20f)initialStepTime=Mathf.Min(initialStepTime,Time.time+.045f);
            rig.RegisterMuscleImpact(body,response);
            if(magnitude>11f&&Recovering){recoveryStart=-1;retryAt=Time.time+.65f;assistBlockedUntil=Time.time+.10f;assistWeight*=.80f;recoveryAssistWeight=0;}
            threat=Mathf.Max(threat,response);
            recoilStrength=Mathf.Clamp01((Time.time<recoilUntil?recoilStrength*.82f:0)+response*.85f);
            recoilUntil=Mathf.Max(recoilUntil,Time.time+.10f+response*.32f);
            // Closely spaced contacts still apply real recoil, but do not restart the arm pose every tick.
            if(response<.045f)return;
            // Keep the existing reflex phase during a rapid combination; momentum and local softness still accumulate.
            if(Time.time-lastDefensiveImpact<.075f)return;
            lastDefensiveImpact=Time.time;attackPressure=Mathf.Clamp01(attackPressure+.28f);
            float intensity=response;
            SetDefense(body,point,-impulse,intensity,false);
            guardStarts=Time.time+Random.Range(.045f,.11f);
            guardUntil=Time.time+Mathf.Lerp(.32f,.86f,intensity)+attackPressure*.18f;
            nextWarningAt=Time.time+.20f;DefensePhase="Impact / flinch";
        }
        // Pure timing/awareness functions are shared with editor preflight checks.
        public static float DefenseChance(float visibility,float fatigue,float pressure){
            if(visibility<.15f)return 0;
            return Mathf.Clamp01(Mathf.Lerp(.38f,.72f,Mathf.InverseLerp(.15f,1f,visibility))-.30f*Mathf.Clamp01(fatigue)-.16f*Mathf.Clamp01(pressure));
        }
        public static float DefenseLatency(float sample,float fatigue,float pressure)=>
            Mathf.Lerp(.12f,.23f,Mathf.Clamp01(sample))+.10f*Mathf.Clamp01(fatigue)+.055f*Mathf.Clamp01(pressure);
        public static float DefenseEnvelope(float now,float start,float end,float peak)=>
            now>=start&&now<end?Mathf.Clamp01(peak):0f;
        // Optional lead time comes from the actual swept fist, not the input button.
        public void WarnIncoming(Rigidbody body,Vector3 point,Vector3 incoming,float leadTime=.13f){
            if(campaignHostile)return;
            if(!body||!rig||rig.fallen||!isActiveAndEnabled||body.isKinematic||rig.GrabCount>0||Recovering||
                (rig.Condition!=null&&rig.Condition.Incapacitated)||Time.time<nextWarningAt||Time.time<recoilUntil||Time.time<guardUntil)return;
            if(incoming.sqrMagnitude<2.25f)return;
            Vector3 source=-incoming.normalized;
            float visibility=Vector3.Dot(chest.transform.forward,source);
            if(visibility<.15f)return;
            float fatigue=rig.Condition?rig.Condition.Fatigue:0;
            float chance=DefenseChance(visibility,fatigue,attackPressure);
            nextWarningAt=Time.time+Random.Range(.22f,.38f);
            if(Random.value>chance)return;
            float latency=DefenseLatency(Random.value,fatigue,attackPressure);
            if(leadTime<latency)return;
            SetDefense(body,point,source,Mathf.InverseLerp(1.5f,7f,incoming.magnitude),true);
            guardStarts=Time.time+latency;guardUntil=guardStarts+Random.Range(.22f,.40f);
            DefensePhase="Anticipating";
        }
        float ArmDefenseWeight(Arm a)=>guardWeight*(a==arms[leadGuard]?1f:secondaryGuard);
        Vector3 DefenseTarget(Arm a,Vector3 fallback){
            int i=a==arms[0]?0:1;float amount=ArmDefenseWeight(a);
            if(amount<.001f||!reflexBody)return fallback;
            Vector3 center=chest.worldCenterOfMass,up=chest.transform.up,front=chest.transform.forward,side=chest.transform.right;
            Vector3 contact=reflexBody.transform.TransformPoint(reflexLocalPoint);
            float lateral=Mathf.Clamp(Vector3.Dot(contact-center,side),-.18f,.18f);
            float sourceSide=Mathf.Clamp(Vector3.Dot(reflexSource,side),-.85f,.85f);
            bool primary=i==leadGuard;
            // Head targets follow the actual head, not a torso-height clamp.
            // Maintain an outside clearance and separate left/right hand lanes.
            Vector3 target;
            if(defenseZone==DefenseZone.Head){
                target=head.worldCenterOfMass+up*(primary?.015f:-.045f)+front*.19f+side*(a.side*.145f+sourceSide*.035f);
            }else if(defenseZone==DefenseZone.LowerTorso){
                target=center-up*(primary?.22f:.07f)+front*.25f+side*(a.side*.12f+lateral*.30f+sourceSide*.035f);
            }else if(defenseZone==DefenseZone.UpperTorso){
                float h=Mathf.Clamp(Vector3.Dot(contact-center,up),-.10f,.22f);
                target=center+up*(primary?h:.15f)+front*.25f+side*(a.side*.12f+lateral*.30f+sourceSide*.04f);
            }else{
                float h=Mathf.Clamp(Vector3.Dot(contact-center,up),-.25f,.24f);
                target=center+up*(primary?h:.16f)+front*.25f+side*(a.side*.13f+lateral*.25f);
            }
            Vector3 local=chest.transform.InverseTransformPoint(target);
            if(!guardInitialized[i]){guardLocal[i]=local;guardInitialized[i]=true;}
            else guardLocal[i]=Vector3.MoveTowards(guardLocal[i],local,Time.fixedDeltaTime*1.8f);
            Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);
            target=chest.transform.TransformPoint(guardLocal[i]);
            target=shoulder+Vector3.ClampMagnitude(target-shoulder,a.a+a.b-.035f);
            return Vector3.Lerp(fallback,target,amount);
        }
        void ReflexGuard(Arm a,Vector3 fallback){
            Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);
            Vector3 relaxed=shoulder+fallback.normalized*(a.a+a.b-.035f);
            Vector3 pole=chest.transform.right*a.side-chest.transform.up*(defenseZone==DefenseZone.Head?-.12f:.36f);
            ArmReach(a,DefenseTarget(a,relaxed),pole,chest.transform.forward);
        }
        static Vector3 Flat(Vector3 v)=>Vector3.ProjectOnPlane(v,Vector3.up);
        bool Terrain(Vector3 p,out RaycastHit best){
            best=default; float distance=float.PositiveInfinity;
            int count=Physics.RaycastNonAlloc(p+Vector3.up*.18f,Vector3.down,rayBuffer,2.1f,terrainMask,QueryTriggerInteraction.Ignore);
            var hits=rayBuffer;
            if(count==rayBuffer.Length)return false;
            for(int i=0;i<count;i++){
                var h=hits[i];
                if(!h.collider||h.rigidbody||h.normal.y<.65f || h.distance>=distance) continue;
                best=h; distance=h.distance;
            }
            return distance<float.PositiveInfinity;
        }
        bool TryGroundGoal(Vector3 p,float clearance,out Vector3 goal){goal=p;if(!Terrain(p,out var h))return false;goal.y=h.point.y+clearance;return true;}
        Vector3 GroundAnkle(Vector3 p,Vector3 fallback){return TryGroundGoal(p,EuphoriaRig.AnkleAboveGround,out var goal)?goal:fallback;}
        static Quaternion Along(Vector3 dir,Vector3 reference){
            Vector3 y=dir.normalized; if(y.sqrMagnitude<.01f)return Quaternion.identity;
            Vector3 z=Vector3.ProjectOnPlane(reference,y); if(z.sqrMagnitude<.001f) z=Vector3.ProjectOnPlane(Mathf.Abs(y.x)<.8f?Vector3.right:Vector3.forward,y);
            return Quaternion.LookRotation(z.normalized,y);
        }
        // Analytical two-link IK used only to generate torque targets, not to move bodies.
        static Vector3 Bend(Vector3 root,ref Vector3 end,float a,float b,Vector3 pole){
            Vector3 delta=end-root; Vector3 axis=delta.sqrMagnitude>.00001f?delta.normalized:Vector3.down;
            float d=Mathf.Clamp(delta.magnitude,Mathf.Abs(a-b)+.015f,a+b-.008f);
            end=root+axis*d;
            float x=(a*a-b*b+d*d)/(2*d), y=Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
            Vector3 bend=Vector3.ProjectOnPlane(pole,axis); if(bend.sqrMagnitude<.001f)bend=Vector3.ProjectOnPlane(Mathf.Abs(axis.x)<.8f?Vector3.right:Vector3.forward,axis);
            return root+axis*x+bend.normalized*y;
        }
        void LegAim(Leg l,Vector3 target,Vector3? footHeading=null,bool authoredSwing=false){
            Vector3 hip=pelvis.transform.TransformPoint(l.hipLocal), ankle=target;
            Vector3 bodyFront=forward,bodyRight=right;
            // Upright/recovery knee direction is horizontal, not the potentially inverted pelvis frame.
            if(Vector3.Dot(pelvis.rotation*Vector3.up,Vector3.up)>.45f&&ankle.y>hip.y-.09f)ankle.y=hip.y-.09f;
            Vector3 kneePole=Vector3.ProjectOnPlane(bodyFront,ankle-hip);
            if(kneePole.sqrMagnitude<.01f)kneePole=Vector3.ProjectOnPlane(forward,ankle-hip);
            // Knee direction remains anatomically forward; small source offsets only shape a free swing.
            if(authoredSwing){
                int thigh=l.side<0?6:12;
                Vector3 hint=AuthoredOffset(thigh+1,thigh,.075f);
                hint=Vector3.ProjectOnPlane(hint,ankle-hip);
                if(kneePole.sqrMagnitude>.01f)kneePole=kneePole.normalized+hint*2f;
            }
            kneePole=StablePole((ankle-hip).sqrMagnitude>.0001f?(ankle-hip).normalized:Vector3.down,kneePole,ref l.kneePlane,Time.fixedDeltaTime);
            Vector3 knee=Bend(hip,ref ankle,l.a,l.b,kneePole);
            // Primitive segments use local +Y from proximal toward distal anchor.
            muscles[l.upper].Aim(Along(knee-hip,bodyRight));
            muscles[l.lower].Aim(Along(ankle-knee,bodyRight));
            Vector3 desiredHeading=footHeading??forward;
            Vector3 groundForward=Vector3.ProjectOnPlane(desiredHeading,l.soleNormal).normalized;
            if(groundForward.sqrMagnitude<.001f)groundForward=forward;
            Vector3 soleRight=Vector3.Cross(l.soleNormal,groundForward).normalized;
            if(soleRight.sqrMagnitude<.001f)soleRight=right;
            muscles[l.foot].Aim(Along(groundForward,soleRight));
        }
        Vector3 campaignTarget,combatMove;int campaignArm=-1,combatStyle;float campaignExtension,combatTwist;bool campaignHostile;
        Vector3 defenseLean;float defenseCrouch,defenseGuard,defenseParry,strikeDrive;
        float boxingPhase,boxingWeight,boxingHeight;Vector3 boxingWaist;
        bool reunionPerformance;float reunionGuard,reunionGesture;
        public void SetReunionPerformance(bool active,float guard,float gesture){reunionPerformance=active;reunionGuard=active?Mathf.Clamp01(guard):0;reunionGesture=active?Mathf.Clamp01(gesture):0;}
        public void SetDefenseIntent(Vector3 lean,float crouch,float guard,float parry){defenseLean=Vector3.ClampMagnitude(Flat(lean),.22f);defenseCrouch=Mathf.Clamp(crouch,0,.10f);defenseGuard=Mathf.Clamp01(guard);defenseParry=Mathf.Clamp(parry,-1,1);}
        public void SetStrikeDrive(float power){strikeDrive=Mathf.Clamp(power,0,1.12f);}
        public void SetCampaignCombat(Vector3 target,int arm,float extension,bool hostile){SetCombatIntent(target,arm,extension,hostile,Vector3.zero,0,0);}
        public void SetCombatIntent(Vector3 target,int arm,float extension,bool hostile,Vector3 movement,float twist,int style){campaignTarget=target;campaignArm=arm;campaignExtension=Mathf.Clamp(extension,-.35f,1f);campaignHostile=hostile;combatMove=hostile?Vector3.ClampMagnitude(Flat(movement),.95f):Vector3.zero;combatTwist=hostile?Mathf.Lerp(combatTwist,Mathf.Clamp(twist,-30,30),1-Mathf.Exp(-Time.fixedDeltaTime*20f)):0;combatStyle=style;if(!hostile)ClearAuthoredPose();if(!hostile){SetDefenseIntent(Vector3.zero,0,0,0);strikeDrive=0;SetReunionPerformance(false,0,0);}}
        void ArmAim(Arm a,Vector3 direction){
            Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);
            ArmReach(a,shoulder+direction.normalized*(a.a+a.b-.035f),right*a.side-Vector3.up*.4f,forward);
        }
        void ArmReach(Arm a,Vector3 target,Vector3 pole,Vector3 reference){
            Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal), end=target;
            pole=StablePole((end-shoulder).sqrMagnitude>.0001f?(end-shoulder).normalized:Vector3.down,pole,ref a.elbowPlane,Time.fixedDeltaTime);
            Vector3 elbow=Bend(shoulder,ref end,a.a,a.b,pole);
            muscles[a.upper].Aim(Along(elbow-shoulder,reference));
            muscles[a.lower].Aim(Along(end-elbow,reference));
            muscles[a.hand].Aim(Along(end-elbow,reference));
        }
        // Choose reachable hands from the live contact location. No teleportation or attachments.
        void PlanWoundCover(bool allowed,bool downed){
            var c=rig.Condition;var body=c?c.AffectedBody:null;
            float weight=c?c.ProtectionWeight:0;
            bool active=allowed&&body&&weight>.015f&&rig.GrabCount==0;
            if(body!=coverBody){primaryCover=-1;coverBody=body;}
            int best=-1;float bestScore=float.PositiveInfinity;
            for(int i=0;i<2;i++){
                var a=arms[i];Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);
                bool own=body==a.upper||body==a.lower||body==a.hand;
                Vector3 point=active?c.GuardPoint:shoulder;
                Vector3 normal=active?c.GuardNormal:forward;
                if(normal.sqrMagnitude<.001f)normal=forward;
                Vector3 offset=Vector3.ProjectOnPlane(chest.transform.right,normal);
                if(offset.sqrMagnitude>.001f)offset=offset.normalized*a.side*.035f;
                // A live surface-relative wrist target; no fixed eye, stomach or limb animation.
                Vector3 target=point+normal*.085f+offset;
                float dist=Vector3.Distance(shoulder,target);
                bool valid=active&&!own&&dist<a.a+a.b-.015f&&!a.contact.Grounded&&!a.contact.WallSupported;
                woundReachable[i]=valid;
                if(valid){
                    // Prefer the existing hand, then the nearest free hand; never swap hands every frame.
                    float score=dist+Vector3.Distance(a.hand.position,target)*.25f-(primaryCover==i?.11f:0);
                    if(score<bestScore){bestScore=score;best=i;}
                    candidateWoundTargets[i]=target;
                }
            }
            // If the preferred hand changes, release the old hand before reserving the next.
            if(best>=0&&woundBlend[1-best]>.06f)best=-1;
            primaryCover=best;
            if(best>=0){
                var previous=woundAnchorBodies[best];
                Vector3 target=candidateWoundTargets[best];
                // Re-express the previous target in the new body's local frame for a continuous retarget.
                Vector3 oldWorld=previous?previous.transform.TransformPoint(woundLocalTargets[best]):target;
                Vector3 local=body.transform.InverseTransformPoint(target);
                woundLocalTargets[best]=woundBlend[best]>.015f?Vector3.Lerp(body.transform.InverseTransformPoint(oldWorld),local,1-Mathf.Exp(-Time.fixedDeltaTime*24f)):local;
                woundAnchorBodies[best]=body;
            }
            CoveringHands=0;
            for(int i=0;i<2;i++){
                float desired=i==best?weight:0;
                float rate=desired>woundBlend[i]?3.8f:allowed?1.65f:8f;
                woundBlend[i]=Mathf.MoveTowards(woundBlend[i],desired,Time.fixedDeltaTime*rate);
                if(woundBlend[i]<=.001f&&i!=best)woundAnchorBodies[i]=null;
                if(IsArmCovering(i))CoveringHands++;
            }
        }
        Vector3 BlendCoverTarget(Arm a,Vector3 fallback){
            int i=a==arms[0]?0:1;
            var anchor=woundAnchorBodies[i];
            if(woundBlend[i]<.015f||!anchor||anchor==a.upper||anchor==a.lower||anchor==a.hand||a.contact.Grounded||a.contact.WallSupported)return fallback;
            // Track the moving surface even as protection fades; suppress an unreachable target rather than stretch.
            Vector3 target=anchor.transform.TransformPoint(woundLocalTargets[i]);
            Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);
            float reach=a.a+a.b;
            float feasible=1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(reach-.015f,reach+.09f,Vector3.Distance(shoulder,target)));
            return Vector3.Lerp(fallback,target,Mathf.SmoothStep(0,1,woundBlend[i])*feasible);
        }
        bool Cover(Arm a,Vector3 fallback){
            int i=a==arms[0]?0:1;
            var anchor=woundAnchorBodies[i];
            if(woundBlend[i]<.015f||!anchor||anchor==a.upper||anchor==a.lower||anchor==a.hand||a.contact.Grounded||a.contact.WallSupported)return false;
            Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);
            Vector3 rest=shoulder+fallback.normalized*(a.a+a.b-.045f);
            Vector3 end=BlendCoverTarget(a,rest);
            ArmReach(a,end,chest.transform.right*a.side-chest.transform.up*.40f,chest.transform.forward);return true;
        }
        void Guard(Arm a,float amount){
            Vector3 front=chest.rotation*Vector3.forward, up=chest.rotation*Vector3.up, side=chest.rotation*Vector3.right;
            Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);
            Vector3 guard=chest.worldCenterOfMass+front*.21f+side*a.side*.08f;
            // The non-covering hand protects the upper body instead of duplicating wound coverage.
            Vector3 relaxed=shoulder-up*.28f+side*a.side*.10f+front*.07f;
            ArmReach(a,Vector3.Lerp(relaxed,guard,Mathf.Clamp01(amount)),side*a.side-up*.35f,front);
        }
        void DownedPose(bool grounded){
            float severity=rig.Condition!=null?rig.Condition.Severity:0;
            if(!downedPoseActive){downedPoseActive=true;nextShift=Time.time+Random.Range(1.2f,3.1f);shiftUntil=0;shiftSide=Random.value<.5f?-1:1;}
            Vector3 bodyUp=pelvis.rotation*Vector3.up, bodyFront=pelvis.rotation*Vector3.forward, bodyRight=pelvis.rotation*Vector3.right;
            float curl=Mathf.Lerp(.45f,.85f,severity);
            // Recompute targets from the moving physical torso, not from stored keyframes.
            foreach(var l in legs){
                Vector3 hip=pelvis.transform.TransformPoint(l.hipLocal);
                Vector3 ankle=hip-bodyUp*(.32f-curl*.13f)+bodyFront*(.18f+curl*.22f)+bodyRight*l.side*.10f;
                Vector3 knee=Bend(hip,ref ankle,l.a,l.b,bodyFront);
                muscles[l.upper].Aim(Along(knee-hip,bodyRight));
                muscles[l.lower].Aim(Along(ankle-knee,bodyRight));
                muscles[l.foot].Aim(Along(bodyFront-bodyUp*.15f,bodyRight));
            }
            PlanWoundCover(true,true);foreach(var a in arms)if(!Cover(a,bodyFront-bodyUp*.55f+bodyRight*a.side*.25f))Guard(a,.72f+severity*.28f);
            if(grounded && Time.time>=nextShift && Time.time>=shiftUntil){
                shiftSide=-shiftSide;shiftUntil=Time.time+Random.Range(.55f,1.0f);nextShift=shiftUntil+Random.Range(1.8f,4.5f);
            }
            bool shifting=grounded && Time.time<shiftUntil;
            // Small, opposing torso/hip torque: no translation or floor teleportation.
            // Contact and friction determine whether this becomes a roll or just a weight shift.
            float effort=shifting ? shiftSide*Mathf.Lerp(3f,10f,severity)*rig.EffectiveStrength : 0;
            Vector3 rollAxis=bodyUp;
            if(shifting){Vector3 torque=rollAxis*effort;chest.AddTorque(torque,ForceMode.Force);pelvis.AddTorque(-torque,ForceMode.Force);}
            Vector3 chestUp=(bodyUp+bodyFront*curl*.43f+bodyRight*(shifting?shiftSide*.20f:0)).normalized;
            muscles[chest].Aim(Along(chestUp,bodyFront));
            muscles[head].Aim(Along(chestUp+bodyFront*.18f,bodyFront));
            State=shifting?"Downed / shifting weight":"Downed / guarding";
        }
        // Probe only fixed upward-facing terrain near the current foot, not the original spawn point.
        bool NearSole(Leg l,out RaycastHit hit){
            if(!Terrain(l.foot.worldCenterOfMass,out hit)||hit.rigidbody)return false;
            float gap=l.foot.worldCenterOfMass.y-hit.point.y;
            return gap>=-.025f&&gap<=.17f;
        }
        public static float ImpactResistance(float energy)=>Mathf.Lerp(1f,.24f,Mathf.SmoothStep(0,1,Mathf.Clamp01(energy)));
        float StandAssist(float mass,Vector3 com,Vector3 velocity,float tilt,bool left,bool rightFoot){
            bool leftSupport=!rig.LegCaptured(0)&&left,rightSupport=!rig.LegCaptured(1)&&rightFoot;
            int contacts=(leftSupport?1:0)+(rightSupport?1:0);
            // At least one foot must be close to fixed ground, and the pelvis must already be upright enough.
            bool floor=Terrain(pelvis.position,out var ground)&&!ground.rigidbody;
            float height=floor?pelvis.position.y-ground.point.y:0;
            bool eligible=StandingAssist&&floor&&(leftSupport||rightSupport)&&rig.GrabCount==0&&Time.time>=assistBlockedUntil&&
                tilt<52f&&height>.56f&&height<1.14f&&velocity.y> -1.8f&&Flat(velocity).magnitude<2.0f&&(!rig.Condition.Incapacitated||knockoutStumbling);
            assistWeight=Mathf.MoveTowards(assistWeight,eligible?1f:0f,Time.fixedDeltaTime*(eligible?9f:15f));
            if(!eligible||assistWeight<.001f)return 0;
            float strength=Mathf.Clamp01(rig.EffectiveStrength/.82f);
            float weight=assistWeight*strength*SupportCapacity(contacts,tilt,BalanceReserve,reactionEnergy);
            if(knockoutStumbling)weight*=KnockoutSupport(rig.Condition.KnockoutAge);
            // Feed-forward body weight + damped vertical correction. The feet still collide normally.
            float acceleration=Mathf.Clamp(Mathf.Abs(Physics.gravity.y)+(.96f+boxingHeight-(campaignHostile&&guardWeight<.25f&&Time.time>=recoilUntil?defenseCrouch:0)-height)*28f-pelvis.linearVelocity.y*9f,0f,15f);
            // Maintain vertical support while temporarily yielding horizontal and angular correction.
            float resistance=ImpactResistance(reactionEnergy)*(knockoutStumbling?.38f:1f);
            Vector3 lift=Vector3.up*(mass*acceleration*weight);
            pelvis.AddForce(lift*.65f,ForceMode.Force);chest.AddForce(lift*.35f,ForceMode.Force);
            Vector3 support=leftSupport&&rightSupport?(legs[0].Ankle+legs[1].Ankle)*.5f:leftSupport?legs[0].Ankle:legs[1].Ankle;
            Vector3 delta=Flat(support+forward*.045f+boxingWaist-com);
            Vector3 move=campaignHostile&&rig.GrabCount==0?combatMove:Vector3.zero;
            Vector3 horizontal=Vector3.ClampMagnitude((delta+move*.12f)*12f+(move-Flat(velocity))*4.0f,3.8f);
            pelvis.AddForce(horizontal*mass*weight*resistance,ForceMode.Force);
            Vector3 axis=Vector3.Cross(pelvis.rotation*Vector3.up,Vector3.up);
            pelvis.AddTorque(Vector3.ClampMagnitude(axis*260f-Vector3.ProjectOnPlane(pelvis.angularVelocity,Vector3.up)*44f,155f)*weight*resistance,ForceMode.Force);
            Vector3 upperAxis=Vector3.Cross(chest.rotation*Vector3.up,Vector3.up);
            chest.AddTorque(Vector3.ClampMagnitude(upperAxis*120f-Vector3.ProjectOnPlane(chest.angularVelocity,Vector3.up)*18f,65f)*weight*resistance,ForceMode.Force);
            return weight;
        }
        void RiseAssist(float age,bool contact,int plantedFeet){
            if(contact)lastRecoveryContact=Time.time;
            if(!StandingAssist||Time.time-lastRecoveryContact>.24f||rig.GrabCount>0||!Terrain(pelvis.position,out var ground)||ground.rigidbody){recoveryAssistWeight=0;return;}
            float height=pelvis.position.y-ground.point.y;
            if(height<-.03f||height>1.1f){recoveryAssistWeight=0;return;}
            recoveryAssistWeight=Mathf.MoveTowards(recoveryAssistWeight,1f,Time.fixedDeltaTime*2.2f);
            float scale=recoveryAssistWeight*Mathf.Clamp01(rig.EffectiveStrength/.82f)*Mathf.Lerp(.65f,1f,BalanceReserve);
            // First roll and plant, then extend toward a crouch, then stand. No instantaneous pose reset.
            float target=Mathf.Lerp(.40f,.95f,Mathf.SmoothStep(0f,1f,riseProgress));
            float a=Mathf.Clamp(Mathf.Abs(Physics.gravity.y)+(target-height)*30f-pelvis.linearVelocity.y*9f,0f,19f);
            float lift=age<.40f?0:Mathf.Lerp(.32f,1f,riseProgress);
            int planted=plantedFeet+(arms[0].contact.Grounded?1:0)+(arms[1].contact.Grounded?1:0);
            if(planted==0)lift=0;if(plantedFeet==0)lift=Mathf.Min(lift,planted>=2?.42f:.27f);
            Vector3 force=Vector3.up*rig.TotalMass*a*scale*lift;
            pelvis.AddForce(force*.72f,ForceMode.Force);chest.AddForce(force*.28f,ForceMode.Force);
            Vector3 up=Vector3.Cross(pelvis.rotation*Vector3.up,Vector3.up);
            // Cross product vanishes when exactly inverted; use a deterministic roll axis in that case.
            if(up.sqrMagnitude<.0025f&&Vector3.Dot(pelvis.rotation*Vector3.up,Vector3.up)<0)up=right;
            pelvis.AddTorque(Vector3.ClampMagnitude(up*220f-Vector3.ProjectOnPlane(pelvis.angularVelocity,Vector3.up)*32f,125f)*scale,ForceMode.Force);
            Vector3 upper=Vector3.Cross(chest.rotation*Vector3.up,Vector3.up);
            chest.AddTorque(Vector3.ClampMagnitude(upper*135f-chest.angularVelocity*14f,75f)*scale,ForceMode.Force);
        }
        // Floor-relative recovery: classify orientation, roll, plant, transfer weight, then extend.
        // A timer alone never certifies a stand; actual contacts and upright alignment are required.
        // Probe several local support targets on retry; never teleport a limb or pass it through scenery.
        Vector3 RecoveryGoal(Vector3 root,Vector3 desired,Vector3 side,Vector3 front,float clearance,float reach,Vector3 fallback){
            for(int j=0;j<5;j++){
                int k=(j+recoveryAttempts)%5;
                Vector3 candidate=desired+(k==1?side*.14f:k==2?-side*.14f:k==3?front*.15f:k==4?-front*.15f:Vector3.zero);
                if(!TryGroundGoal(candidate,clearance,out var goal)||Vector3.Distance(root,goal)>reach)continue;
                Vector3 delta=goal-root;
                if(delta.sqrMagnitude>.0025f&&Physics.SphereCast(root,.045f,delta.normalized,out _,Mathf.Max(0,delta.magnitude-.10f),terrainMask,QueryTriggerInteraction.Ignore))continue;
                return goal;
            }
            return fallback;
        }
        bool TryRise(bool contact,float tilt){
            if(!AutoGetUp||rig.GrabCount>0||rig.Condition.Incapacitated||Time.time<retryAt||Flat(filteredVelocity).magnitude>2.3f||(recoveryStart<0&&(downTime<Mathf.Lerp(1.30f,.70f,BalanceReserve)||!contact||filteredVelocity.magnitude>1.25f))){recoveryStart=-1;recoveryAssistWeight=0;recoveryStableTime=riseProgress=0;return false;}
            if(!Terrain(pelvis.position,out var ground)){recoveryStart=-1;recoveryAssistWeight=0;return false;}
            if(recoveryStart<0){
                recoveryStart=Time.time;lastRecoveryContact=Time.time;recoveryStableTime=riseProgress=0;recoveryProgressAt=Time.time;recoveryBestHeight=pelvis.position.y-ground.point.y;recoveryBestTilt=tilt;
                foreach(var b in bodies)b.WakeUp();
                float facing=Vector3.Dot(pelvis.rotation*Vector3.forward,Vector3.up);
                recoveryPose=tilt<40f?3:facing>.48f?0:facing<-.48f?1:2;
                riseHeading=Flat(forward);if(riseHeading.sqrMagnitude<.01f)riseHeading=Vector3.forward;riseHeading.Normalize();
                if(recoveryAttempts>0){float angle=(recoveryAttempts%2==0?-1f:1f)*Mathf.Min(90f,35f+recoveryAttempts*15f);riseHeading=Quaternion.AngleAxis(angle,Vector3.up)*riseHeading;}
            }
            float age=Time.time-recoveryStart;
            float currentHeight=pelvis.position.y-ground.point.y;
            if(currentHeight>recoveryBestHeight+.045f||tilt<recoveryBestTilt-8f){recoveryProgressAt=Time.time;recoveryBestHeight=Mathf.Max(recoveryBestHeight,currentHeight);recoveryBestTilt=Mathf.Min(recoveryBestTilt,tilt);}
            if(age>10f||RecoveryStalled(age,Time.time-recoveryProgressAt)){recoveryAttempts=(recoveryAttempts+1)%8;recoveryStart=-1;recoveryAssistWeight=0;recoveryStableTime=riseProgress=0;retryAt=Time.time+.55f;downTime=Mathf.Max(downTime,.75f);return false;}
            Vector3 front=riseHeading,side=Vector3.Cross(Vector3.up,front);
            forward=front;right=side;
            float height=pelvis.position.y-ground.point.y;
            
            int plantedFeet=0;
            foreach(var l in legs){Vector3 hip=pelvis.transform.TransformPoint(l.hipLocal);if(l.contact.Grounded&&hip.y-l.Ankle.y>.13f)plantedFeet++;}
            // Supine actors first roll toward a side. Prone actors push from the palms.
            bool rolling=recoveryPose!=3&&age<.85f&&tilt>55f;
            if(rolling&&contact){
                Vector3 roll=pelvis.rotation*Vector3.up;
                float sign=Vector3.Dot(pelvis.transform.right,Vector3.up)>0?-1f:1f;if(recoveryAttempts%2==1)sign=-sign;
                if(recoveryPose==0)pelvis.AddTorque(roll*sign*36f*rig.EffectiveStrength,ForceMode.Force);
                chest.AddTorque(roll*sign*20f*rig.EffectiveStrength,ForceMode.Force);
            }
            bool readyToExtend=!rolling&&plantedFeet>=1&&tilt<55f&&height>.27f;
            riseProgress=Mathf.MoveTowards(riseProgress,readyToExtend?1f:Mathf.Min(riseProgress,.25f),Time.fixedDeltaTime*(readyToExtend?(plantedFeet==2?.65f:.31f)*Mathf.Lerp(.60f,1f,BalanceReserve):.7f));
            if(!rolling)RiseAssist(age,contact,plantedFeet);
            float plantBlend=Mathf.SmoothStep(0,1,Mathf.Clamp01((age-.20f)/.75f));
            for(int i=0;i<2;i++){
                var l=legs[i];Vector3 hip=pelvis.transform.TransformPoint(l.hipLocal);
                Vector3 desired=pelvis.position+side*l.side*.18f+front*(recoveryPose==0?.10f:-.10f);
                if(l.contact.Grounded&&hip.y-l.Ankle.y>.16f&&Flat(l.Ankle-hip).magnitude<.30f)desired=l.Ankle;
                Vector3 goal=l.contact.Grounded&&desired==l.Ankle?l.Ankle:RecoveryGoal(hip,desired,side,front,EuphoriaRig.AnkleAboveGround,l.a+l.b-.015f,l.Ankle);goal=Vector3.Lerp(l.Ankle,goal,plantBlend);
                LegAim(l,goal);
                if(l.contact.Grounded&&readyToExtend){
                    Vector3 sep=hip-l.Ankle;float len=sep.magnitude;
                    if(len>.22f&&sep.y>.15f){
                        Vector3 axis=sep/len;float desiredLength=Mathf.Lerp(.49f,l.a+l.b-.035f,riseProgress);
                        float force=Mathf.Clamp((desiredLength-len)*1250f-Vector3.Dot(pelvis.GetPointVelocity(hip)-l.foot.GetPointVelocity(l.Ankle),axis)*115f,0,430f)*rig.EffectiveStrength*(1f-.55f*recoveryAssistWeight);
                        pelvis.AddForceAtPosition(axis*force,hip);l.foot.AddForceAtPosition(-axis*force,l.Ankle);
                    }
                }
            }
            foreach(var a in arms){
                Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);
                Vector3 rest=shoulder-Vector3.up*.37f+front*.12f;
                Vector3 probe=chest.position+side*a.side*.23f+front*(recoveryPose==0?.05f:.23f);
                Vector3 goal=RecoveryGoal(shoulder,probe,side,front,.11f,a.a+a.b-.015f,rest);
                if(a.contact.Grounded&&riseProgress<.65f)goal=a.hand.position;
                float release=plantedFeet==2&&height>.64f&&tilt<35f?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,.95f,riseProgress)):0;
                Vector3 recoveryHand=Vector3.Lerp(goal,rest,release);
                if(!a.contact.Grounded&&release>.01f&&motionReference!=null){
                    int upper=a.side<0?3:9;
                    recoveryHand+=ReferenceOffset("Crouch_Recovery",riseProgress*motionReference.Duration("Crouch_Recovery"),upper+2,upper,front,.09f)*release*.45f;
                }
                ArmReach(a,recoveryHand,side*a.side-Vector3.up*.25f,front);
                if(a.contact.Grounded&&release<.8f){
                    Vector3 sep=shoulder-a.hand.position;float len=sep.magnitude;
                    if(len>.13f&&sep.y>.05f){Vector3 force=sep.normalized*Mathf.Clamp((.48f-len)*620f,0,155f)*rig.EffectiveStrength;chest.AddForceAtPosition(force,shoulder);a.hand.AddForce(-force);}
                }
            }
            Vector3 upright=Vector3.Cross(pelvis.rotation*Vector3.up,Vector3.up);
            if(upright.sqrMagnitude<.0025f&&Vector3.Dot(pelvis.transform.up,Vector3.up)<0)upright=side;
            if(contact)pelvis.AddTorque(Vector3.ClampMagnitude(upright*100f-Vector3.ProjectOnPlane(pelvis.angularVelocity,Vector3.up)*15f,75f)*rig.EffectiveStrength*(1f-.5f*recoveryAssistWeight),ForceMode.Force);
            Vector3 riseLean=motionReference==null?Vector3.zero:MotionLean("Crouch_Recovery",riseProgress*motionReference.Duration("Crouch_Recovery"),false,front);
            muscles[chest].Aim(Along(Vector3.up+front*Mathf.Lerp(.35f,.06f,riseProgress)+riseLean,front));muscles[head].Aim(Along(Vector3.up,front));
            State=rolling?(recoveryPose==0?"Recovery / rolling from back":"Recovery / turning from side"):plantedFeet==0?"Recovery / planting feet":riseProgress<.55f?"Recovery / supported kneel":"Recovery / extending legs";
            return true;
        }
        void BeginStep(int i,Vector3 desired,float speed,Vector3? heading=null){
            Leg l=legs[i]; Vector3 hip=pelvis.transform.TransformPoint(l.hipLocal);
            Vector3 target=hip+Vector3.ClampMagnitude(Flat(desired-hip),MaxStep);
            target.y=l.Ankle.y;
            if(!Terrain(target,out var hit))return;
            target.y=hit.point.y+EuphoriaRig.AnkleAboveGround;
            if(Mathf.Abs(target.y-l.Ankle.y)>.24f)return;
            // Avoid stepping across the other foot.
            Vector3 other=legs[1-i].plant;
            float spacing=Vector3.Dot(target-other,right)*l.side;
            if(spacing<.14f){target+=right*l.side*(.14f-spacing);if(!Terrain(target,out hit))return;target.y=hit.point.y+EuphoriaRig.AnkleAboveGround;}
            if(Vector3.Distance(target,l.Ankle)<.065f || Mathf.Abs(target.y-l.Ankle.y)>.28f || Flat(target-l.Ankle).magnitude>MaxStep+.10f)return;
            Vector3 stepDelta=Flat(target-l.Ankle);if(stepDelta.sqrMagnitude>.0025f&&Physics.SphereCast(l.Ankle+Vector3.up*.12f,.075f,stepDelta.normalized,out _,stepDelta.magnitude,terrainMask,QueryTriggerInteraction.Ignore))return;
            l.soleNormal=hit.normal;lastStepSide=l.side;swing=i; RecoverySteps++; stepStart=l.Ankle; stepEnd=target; elapsed=0;
            stepHeadingStart=l.plantForward.sqrMagnitude>.01f?l.plantForward:forward;
            stepHeadingEnd=heading??forward;
            duration=Mathf.Clamp(StepTime-speed*.045f+(1f-BalanceReserve)*.15f,.17f,.46f);
        }
        Vector3? FindBrace(Arm a,Vector3 fallDir,float tilt){
            int i=a==arms[0]?0:1;
            Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);
            float reach=a.a+a.b-.025f;
            if(a.contact.WallSupported||a.contact.Grounded)return a.hand.position;
            if(Time.time>=nextBraceProbe[i]){
                nextBraceProbe[i]=Time.time+.075f;
                Collider best=null;Vector3 bestPoint=Vector3.zero;float score=float.PositiveInfinity;
                for(int j=0;j<4;j++){
                    Vector3 ray=j==0?fallDir+right*a.side*.28f-Vector3.up*.15f:j==1?fallDir+right*a.side*.65f-Vector3.up*.55f:j==2?right*a.side*.65f+fallDir*.30f-Vector3.up*.40f:fallDir*.35f+right*a.side*.22f-Vector3.up;
                    if(j==3&&tilt<24f&&airTime<.12f&&pelvis.linearVelocity.y>-.65f)continue;
                    ray.Normalize();
                    int n=Physics.SphereCastNonAlloc(shoulder,.035f,ray,rayBuffer,reach,terrainMask,QueryTriggerInteraction.Ignore);
                    if(n==rayBuffer.Length)continue;
                    int nearest=-1;float distance=float.PositiveInfinity;
                    for(int k=0;k<n;k++)if(rayBuffer[k].collider&&rayBuffer[k].distance<distance){nearest=k;distance=rayBuffer[k].distance;}
                    if(nearest<0)continue;
                    var hit=rayBuffer[nearest];
                    if(!EuphoriaFootContact.StableSurface(hit.collider)||hit.normal.y<-.20f||Vector3.Dot(hit.normal,ray)>-.18f)continue;
                    Vector3 target=hit.point+hit.normal*.055f;
                    if(Vector3.Distance(target,shoulder)>reach)continue;
                    float value=distance+j*.035f+(CampaignPhysicalProp.SupportsBrace(hit.rigidbody)?0:.10f);
                    if(hit.collider==braceSurfaces[i])value-=.08f;
                    if(value<score){score=value;best=hit.collider;bestPoint=target;}
                }
                braceSurfaces[i]=best;
                if(best)braceLocal[i]=best.transform.InverseTransformPoint(bestPoint);
            }
            var surface=braceSurfaces[i];
            if(!EuphoriaFootContact.StableSurface(surface)){braceSurfaces[i]=null;return null;}
            Vector3 goal=surface.transform.TransformPoint(braceLocal[i]);
            return Vector3.Distance(shoulder,goal)<=reach+.025f?goal:(Vector3?)null;
        }
        float FallProbe(Vector3 position,Vector3 velocity,float radius){
            // Look ahead along the existing travel, and only count stable, upward-facing scenery.
            Vector3 origin=position+Vector3.up*.06f+Vector3.ClampMagnitude(Flat(velocity)*.15f,1.25f);
            int count=Physics.RaycastNonAlloc(origin,Vector3.down,rayBuffer,32f,terrainMask,QueryTriggerInteraction.Ignore);
            if(count==rayBuffer.Length)return float.PositiveInfinity;
            float best=float.PositiveInfinity;
            for(int i=0;i<count;i++){var hit=rayBuffer[i];if(!EuphoriaFootContact.StableSurface(hit.collider)||hit.normal.y<.60f)continue;
                float gap=position.y-hit.point.y-radius;
                if(gap<-.18f)continue;
                best=Mathf.Min(best,FallTimeToContact(Mathf.Max(0,gap),-velocity.y,Mathf.Abs(Physics.gravity.y)));
            }
            return best;
        }
        bool UpdateFallPose(bool grounded,bool bodyContact,float tilt,Vector3 velocity,float dt){
            bool falling=UncontrolledFall(grounded,bodyContact,Recovering,airTime,tilt,velocity.y,chest.linearVelocity.y);
            if(rig.GrabCount>0&&velocity.y>-.85f)falling=false;
            if(falling){
                if(!fallPoseActive){fallAge=0;fallPhase=fallVariation*6.283185f;fallCover=0;fallProbeAt=0;fallImpactUntil=0;fallEta=float.PositiveInfinity;}
                fallPoseActive=true;fallAge+=dt;
                if(Time.time>=fallProbeAt){
                    fallProbeAt=Time.time+.065f;
                    fallEta=Mathf.Min(FallProbe(head.worldCenterOfMass,head.linearVelocity,.12f),FallProbe(pelvis.worldCenterOfMass,pelvis.linearVelocity,.16f));
                    if(!grounded){var low=legs[0].Ankle.y<legs[1].Ankle.y?legs[0]:legs[1];fallEta=Mathf.Min(fallEta,FallProbe(low.Ankle,low.foot.linearVelocity,.065f));}
                }else if(EuphoriaRig.Finite(fallEta))fallEta=Mathf.Max(0,fallEta-dt);
                // Once the protective response begins, don't oscillate between flailing and guarding.
                fallCover=Mathf.MoveTowards(fallCover,Mathf.Max(fallCover,FallCoverWeight(fallEta)),dt*9f);
            }else{
                if(fallPoseActive){fallPoseActive=false;fallImpactUntil=bodyContact||grounded&&tilt>45f?Time.time+.16f:0;}
                if(Time.time>=fallImpactUntil||Recovering||rig.GrabCount>0||grounded&&tilt<30f){fallCover=0;fallImpactUntil=0;return false;}
                fallCover=Mathf.MoveTowards(fallCover,1f,dt*9f);
            }
            // All targets stay relative to the tumbling torso. No translation, anti-gravity, or added fall impulses.
            motionReady=false;motionWeight=0;assistWeight=recoveryAssistWeight=0;braceWeight=0;supportCompression=0;swing=-1;
            rig.SetBalanceLoad(0);rig.SetReflexCompliance(Mathf.Lerp(.30f,.12f,fallCover));
            PlanWoundCover(false,false);
            Vector3 up=pelvis.rotation*Vector3.up,front=pelvis.rotation*Vector3.forward,side=pelvis.rotation*Vector3.right;
            Vector3 cu=chest.rotation*Vector3.up,cf=chest.rotation*Vector3.forward,cs=chest.rotation*Vector3.right;
            float spin=Mathf.Clamp(chest.angularVelocity.magnitude,0,8f);
            float panic=Mathf.Lerp(.65f,1f,Mathf.Clamp01(-velocity.y/4f+spin*.05f));
            fallPhase=Mathf.Repeat(fallPhase+dt*(5.3f+fallVariation*2f+spin*.30f),Mathf.PI*2f);
            float curl=Mathf.SmoothStep(0,1,fallCover);
            // Asynchronous arm sweeps respond to tumble direction; no synchronized windmill loop.
            foreach(var a in arms){
                if(rig.IsLimbHeld(a.upper)||rig.IsLimbHeld(a.lower)||rig.IsLimbHeld(a.hand))continue;
                float phase=fallPhase+a.side*1.24f+fallVariation*1.1f;
                float wave=Mathf.Sin(phase),reachWave=Mathf.Cos(phase*.83f+a.side);
                Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);
                float twist=Mathf.Clamp(Vector3.Dot(chest.angularVelocity,cf)*.09f,-.45f,.45f);
                Vector3 sweep=(cs*a.side*(.72f+.18f*reachWave)+cu*(.60f*wave+twist*a.side)+cf*(.35f+Mathf.Sin(phase+1.1f)*.42f)).normalized;
                Vector3 flail=shoulder+sweep*(a.a+a.b)*Mathf.Lerp(.73f,.94f,panic);
                // Hands beside the temples, forearms in front of the face; targets remain outside the head collider.
                Vector3 guard=head.worldCenterOfMass+cs*a.side*.165f+cf*.105f+cu*.055f;
                Vector3 target=Vector3.Lerp(flail,guard,curl);
                target=shoulder+Vector3.ClampMagnitude(target-shoulder,a.a+a.b-.025f);
                ArmReach(a,target,cs*a.side-cu*Mathf.Lerp(.10f,.48f,curl),cf);
            }
            foreach(var l in legs){
                l.wasContact=l.contact.Grounded;l.airborneSince=-1f;
                if(rig.LegCaptured(l.side<0?0:1)||rig.IsLimbHeld(l.upper)||rig.IsLimbHeld(l.lower)||rig.IsLimbHeld(l.foot)||l.contact.Grounded)continue;
                float phase=fallPhase*.76f+l.side*1.4f;
                Vector3 hip=pelvis.transform.TransformPoint(l.hipLocal);
                float length=l.a+l.b;
                Vector3 loose=hip-up*length*(.68f+.10f*Mathf.Cos(phase))+front*length*(.12f+.15f*Mathf.Sin(phase))+side*l.side*.13f;
                Vector3 tucked=hip-up*length*.46f+front*length*.35f+side*l.side*.10f;
                Vector3 ankle=Vector3.Lerp(loose,tucked,curl*.85f);
                Vector3 knee=Bend(hip,ref ankle,l.a,l.b,front);
                muscles[l.upper].Aim(Along(knee-hip,side));muscles[l.lower].Aim(Along(ankle-knee,side));muscles[l.foot].Aim(Along(front-up*.12f,side));
            }
            if(!rig.IsLimbHeld(chest))muscles[chest].Aim(Along(up+front*curl*.30f+side*Mathf.Sin(fallPhase)*.06f*(1-curl),front));
            if(!rig.IsLimbHeld(head))muscles[head].Aim(Along(cu+cf*curl*.30f,cf));
            State=curl>.45f?"Falling / shielding head":"Falling / scrambling";
            return true;
        }
        void FixedUpdate(){
            if(!rig||!pelvis||!chest||!head||!rig.Condition||pelvis.isKinematic)return;
            float dt=Time.fixedDeltaTime;
            awarenessWeight=CampaignApprovedActor.Damp(awarenessWeight,Time.time<awarenessUntil?awarenessTarget:0,5f,dt);
            breathingRate=CampaignApprovedActor.Damp(breathingRate,1f+rig.Condition.Fatigue*.9f+reactionEnergy*.4f,2f,dt);
            breathingPhase=Mathf.Repeat(breathingPhase+dt*2.2f*breathingRate,Mathf.PI*2f);
            if(rig.fallen || rig.EffectiveStrength<.025f){assistWeight=recoveryAssistWeight=0;rig.SetReflexCompliance(0);rig.SetBalanceLoad(0);State="Limp"; if(!resumePending)ResetTransientState(); SupportedFeet=0;SupportError=0;return;}
            if(resumePending){Vector3 heading=Flat(pelvis.transform.forward);foreach(var l in legs){l.plant=l.Ankle;l.wasContact=l.contact.Grounded;l.plantForward=heading.sqrMagnitude>.01f?heading.normalized:forward;}resumePending=false;}
            // Use full body mass-weighted center and velocity, not a fixed spawn anchor.
            Vector3 com=Vector3.zero,v=Vector3.zero; float mass=0;
            foreach(var b in bodies){if(!b||!EuphoriaRig.Finite(b.worldCenterOfMass)||!EuphoriaRig.Finite(b.linearVelocity)||!EuphoriaRig.Finite(b.angularVelocity)){rig.SetBalanceLoad(0);rig.SetReflexCompliance(1);assistWeight=recoveryAssistWeight=0;return;}com+=b.worldCenterOfMass*b.mass;v+=b.linearVelocity*b.mass;mass+=b.mass;}
            if(mass<.01f)return;com/=mass; v/=mass;
            filteredVelocity=Vector3.Lerp(filteredVelocity,v,1-Mathf.Exp(-dt*16));
            reactionEnergy=Mathf.MoveTowards(reactionEnergy,0,dt*Mathf.Lerp(.95f,1.8f,BalanceReserve));
            RecoilSpring(ref impactGive,ref giveRate,Mathf.Lerp(7f,10f,BalanceReserve),.72f,dt,.34f);
            RecoilSpring(ref impactTwist,ref twistRate,9f,.68f,dt,.75f);
            RecoilSpring(ref headGive,ref headRate,12f,.78f,dt,.38f);
            bool leftCaptured=rig.LegCaptured(0),rightCaptured=rig.LegCaptured(1);
            bool left=legs[0].contact.Grounded,rightFoot=legs[1].contact.Grounded, grounded=left||rightFoot;
            // Keep genuine contacts for airborne detection, but do not treat a controlled leg as a reliable stance foot.
            if(swing>=0&&rig.LegCaptured(swing)){legs[swing].plant=legs[swing].Ankle;swing=-1;nextStepAt=Time.time+.12f;}
            SupportedFeet=(left?1:0)+(rightFoot?1:0);
            float tilt=Vector3.Angle(pelvis.rotation*Vector3.up,Vector3.up);
            Vector3 f=Flat(pelvis.rotation*Vector3.forward); if(f.sqrMagnitude>.05f){forward=Vector3.Slerp(forward,f.normalized,dt*4).normalized;right=Vector3.Cross(Vector3.up,forward).normalized;}
            if(!grounded){airTime+=dt; airborneDownSpeed=Mathf.Max(airborneDownSpeed,-v.y);} else {if(!wasGrounded && airTime>.06f)landing=Mathf.Clamp01(airborneDownSpeed/2f+.25f);airTime=0;airborneDownSpeed=0;}
            attackPressure=Mathf.MoveTowards(attackPressure,0,dt*.40f);
            bool defenseAllowed=rig.GrabCount==0&&!Recovering&&grounded&&tilt<35f&&!rig.Condition.Incapacitated;
            bool pending=defenseAllowed&&reflexBody&&Time.time<guardUntil;
            float desiredGuard=pending?DefenseEnvelope(Time.time,guardStarts,guardUntil,guardPeak):0f;
            guardWeight=Mathf.MoveTowards(guardWeight,desiredGuard,dt*(desiredGuard>guardWeight?(predictedGuard?4.8f:6.5f):3.1f));
            if(!defenseAllowed){guardUntil=0;guardWeight=0;DefensePhase="Idle";}
            else if(pending)DefensePhase=Time.time<guardStarts?(predictedGuard?"Anticipating":"Impact / flinch"):(predictedGuard?"Attempting guard":"Protecting after impact");
            else DefensePhase=guardWeight>.015f?"Recovering guard":Time.time<recoilUntil?"Impact / flinch":"Idle";
            if(guardWeight<=.001f&&!pending){guardInitialized[0]=guardInitialized[1]=false;}
            wasGrounded=grounded; landing=Mathf.MoveTowards(landing,0,dt*2.5f); threat=Mathf.MoveTowards(threat,0,dt*1.4f);
            // Ground proximity and body contact are separate from upright foot support.
            bool nearFloor=Terrain(pelvis.position,out var floor) && pelvis.position.y-floor.point.y>=-.03f && pelvis.position.y-floor.point.y<.58f;
            bool torsoNearFloor=Terrain(chest.position,out var chestFloor) && chest.position.y-chestFloor.point.y>=-.03f && chest.position.y-chestFloor.point.y<.38f;
            if((nearFloor || torsoNearFloor) && (tilt>50 || pelvisSupport.Grounded || chestSupport.Grounded || (nearFloor&&grounded&&Mathf.Abs(v.y)<.6f) || (rig.Condition!=null && rig.Condition.Incapacitated)))downTime+=dt; else downTime=Mathf.Max(0,downTime-dt*2);
            // Falling takes priority over standing, combat, wound-cover and ground-reaching behavior.
            if(UpdateFallPose(grounded,pelvisSupport.Grounded||chestSupport.Grounded,tilt,v,dt))return;
            // A knockout is immediate for combat AI but physical collapse has a brief supported stagger.
            if(!rig.Condition.Incapacitated){knockoutSeen=knockoutStumbling=false;}
            else if(!knockoutSeen){knockoutSeen=true;Vector3 travel=Flat(v);knockoutDirection=travel.sqrMagnitude>.035f?travel.normalized:Flat(lastImpact).normalized;}
            knockoutStumbling=rig.Condition.Incapacitated&&!rig.Condition.LockedDown&&downTime<.25f&&rig.GrabCount==0&&CanStagger(rig.Condition.KnockoutAge,grounded,tilt,floor.collider?pelvis.position.y-floor.point.y:0f);
            // Maintain recovery until a stable upright pose, rather than losing the state when the pelvis rises.
            bool bodySupported=pelvisSupport.Grounded||chestSupport.Grounded||grounded||arms[0].contact.Grounded||arms[1].contact.Grounded;
            // Low, nearly stationary bodies may start searching for support even if resting on a knee or shoulder.
            bool recoveryContact=bodySupported||((nearFloor||torsoNearFloor)&&tilt>45f&&v.sqrMagnitude<.12f);
            if(recoveryStart>=0){
                bool upright=SupportedFeet==2&&tilt<27f&&Terrain(pelvis.position,out var standFloor)&&pelvis.position.y-standFloor.point.y>.80f&&Mathf.Abs(v.y)<.40f&&Flat(v).magnitude<.55f;
                if(!upright&&SupportedFeet==1&&tilt<22f&&Terrain(pelvis.position,out var stableFloor)&&pelvis.position.y-stableFloor.point.y>.83f&&Mathf.Abs(v.y)<.25f&&Flat(v).magnitude<.30f)upright=NearSole(legs[left?1:0],out _);
                recoveryStableTime=upright?recoveryStableTime+dt:0;
                if(recoveryStableTime>.35f){recoveryStart=-1;recoveryAssistWeight=0;downTime=0;recoveryStableTime=0;recoveryAttempts=0;downedPoseActive=false;nextStepAt=Time.time+.30f;foreach(var l in legs){l.plant=l.Ankle;l.wasContact=l.contact.Grounded;l.plantForward=forward;}}
            }
            if(downTime>.25f||recoveryStart>=0){
                motionReady=false;motionWeight=0;assistWeight=0;rig.SetReflexCompliance(0);rig.SetBalanceLoad(0);braceWeight=0;SupportError=0;swing=-1;
                supportCompression=0;foreach(var leg in legs){leg.wasContact=leg.contact.Grounded;leg.airborneSince=-1f;}
                if(TryRise(recoveryContact,tilt)){PlanWoundCover(false,false);return;}
                if(downTime>.25f){DownedPose(bodySupported);return;}
            }
            downedPoseActive=false;recoveryAssistWeight=0;
            if(rig.Condition!=null && rig.Condition.Incapacitated&&!knockoutStumbling){
                // Stop upright assistance and stepping. Reduced drive strength allows gravity to collapse the rig.
                motionReady=false;motionWeight=0;assistWeight=0;rig.SetReflexCompliance(0);rig.SetBalanceLoad(0);braceWeight=0;SupportError=0;swing=-1;State="Overwhelmed / collapsing";
                supportCompression=0;foreach(var leg in legs){leg.wasContact=leg.contact.Grounded;leg.airborneSince=-1f;}
                foreach(var m in muscles.Values)m.Rest();
                // Collapse begins with free protective motion; the falling controller takes over once descent is established.
                Vector3 fall=Flat(v);if(fall.sqrMagnitude<.01f)fall=knockoutDirection;if(fall.sqrMagnitude<.01f)fall=forward;
                PlanWoundCover(false,false);foreach(var a in arms){if(rig.IsLimbHeld(a.upper)||rig.IsLimbHeld(a.lower)||rig.IsLimbHeld(a.hand))continue;ArmAim(a,fall.normalized*.25f+right*a.side*.85f+Vector3.up*.18f);}
                return;
            }
            bool leftStance=left&&!leftCaptured,rightStance=rightFoot&&!rightCaptured;
            bool hasStance=leftStance||rightStance;
            bool defenseSafe=campaignHostile&&hasStance&&rig.GrabCount==0&&tilt<25f&&guardWeight<.25f&&Time.time>=recoilUntil&&SupportError<.22f;
            // Ground-supported boxing sway: actual knee compression and lateral weight transfer, no root animation.
            bool boxingSafe=defenseSafe&&leftStance&&rightStance&&grounded&&!reunionPerformance&&!rig.Condition.Incapacitated;
            boxingWeight=Mathf.MoveTowards(boxingWeight,boxingSafe?1f:0f,dt*(boxingSafe?4.5f:12f));
            boxingPhase=Mathf.Repeat(boxingPhase+dt*7.4f,Mathf.PI*2f);
            float quiet=1-Mathf.Clamp01(Mathf.Abs(campaignExtension)+defenseLean.magnitude*4f+combatMove.magnitude*.8f+defenseGuard*.65f);
            float heightTarget=boxingWeight*(-.027f+Mathf.Sin(boxingPhase*2f)*.013f*quiet);
            Vector3 waistTarget=boxingWeight*(right*Mathf.Sin(boxingPhase)*.035f*quiet+defenseLean*.40f+forward*Mathf.Max(0,campaignExtension)*.025f);
            boxingHeight=Mathf.Lerp(boxingHeight,heightTarget,1-Mathf.Exp(-dt*14f));boxingWaist=Vector3.Lerp(boxingWaist,Vector3.ClampMagnitude(waistTarget,.095f),1-Mathf.Exp(-dt*14f));
            if(!boxingSafe&&(!campaignHostile||rig.GrabCount>0||!grounded||tilt>30f)){boxingWaist=Vector3.zero;boxingHeight=0;boxingWeight=0;}
            float assistance=StandAssist(mass,com,v,tilt,left,rightFoot);
            Vector3 support=leftStance&&rightStance?(legs[0].Ankle+legs[1].Ankle)*.5f:leftStance?legs[0].Ankle:rightStance?legs[1].Ankle:(legs[0].Ankle+legs[1].Ankle)*.5f;
            float h=Mathf.Clamp(com.y-support.y,.35f,1.3f);
            Vector3 capture=CapturePoint(com,filteredVelocity,h);
            // Distance outside the segment connecting the actual supporting ankles.
            // Approximate the physical sole by a forward-extended support capsule instead of point feet.
            Vector3 aSupport=Flat(legs[0].Ankle)+forward*.07f, bSupport=Flat(legs[1].Ankle)+forward*.07f;
            Vector3 span=bSupport-aSupport;
            Vector3 closest=leftStance&&rightStance && span.sqrMagnitude>.0001f?aSupport+span*Mathf.Clamp01(Vector3.Dot(capture-aSupport,span)/span.sqrMagnitude):Flat(support);
            if(!(leftStance&&rightStance))closest=Flat(support)+forward*.07f;
            Vector3 error=capture-closest;
            float fError=Vector3.Dot(error,forward),sError=Vector3.Dot(error,right);
            error=forward*(Mathf.Sign(fError)*Mathf.Max(0,Mathf.Abs(fError)-.085f))+right*(Mathf.Sign(sError)*Mathf.Max(0,Mathf.Abs(sError)-.055f));
            filteredSupportError=Mathf.Lerp(filteredSupportError,error.magnitude,1-Mathf.Exp(-dt*18));
            SupportError=filteredSupportError;
            float speed=Flat(filteredVelocity).magnitude;
            float reserve=BalanceReserve;
            float speedError=campaignHostile?Flat(filteredVelocity-combatMove).magnitude:speed;
            bool unstable=SupportError>(CaptureMargin+(assistance>.4f?.055f:0f))*Mathf.Lerp(.82f,1f,reserve)||speedError>(assistance>.4f?.72f:.48f)*Mathf.Lerp(.75f,1f,reserve)||tilt>(assistance>.4f?23f:17f)*Mathf.Lerp(.85f,1f,reserve);
            float demand=Mathf.Clamp01(SupportError/.26f+tilt/65f+reactionEnergy*.30f);
            // Recovery steps are driven by the live capture point, never by hit strength alone.
            if(reactionEnergy>.18f&&SupportError>.055f&&speed>.22f)unstable=true;
            if(knockoutStumbling&&(speed>.13f||SupportError>.045f||tilt>10f)){unstable=true;nextStepAt=Mathf.Min(nextStepAt,Time.time+.02f);initialStepTime=Mathf.Min(initialStepTime,Time.time+.02f);}
            rig.SetBalanceLoad(hasStance&&rig.GrabCount==0?demand:0);
            if(hasStance&&rig.GrabCount==0&&unstable&&demand>.42f&&(campaignHostile||reactionEnergy>.10f))rig.Condition.Exert(dt*.035f*demand);
            if(rig.GrabCount>0&&hasStance&&speed>.18f)rig.Condition.Exert(dt*.018f*Mathf.Clamp01(speed));
            float fallRisk=PredictedFall(tilt,Vector3.ProjectOnPlane(pelvis.angularVelocity,Vector3.up).magnitude,v.y,SupportError);
            bool brace=tilt>BraceTilt || airTime>.13f || error.magnitude>.34f || (threat>.65f && tilt>20f)||fallRisk>.62f;
            braceWeight=Mathf.MoveTowards(braceWeight,brace?1f:0f,dt*(brace?9f:4f));
            defenseSafe=defenseSafe&&!brace&&SupportError<.22f;
            // Contact, recoil, injury and capture override authored motion immediately.
            RefreshAuthoredPose(campaignHostile&&hasStance&&grounded&&rig.GrabCount==0&&!leftCaptured&&!rightCaptured
                &&!brace&&tilt<25f&&SupportError<.23f&&guardWeight<.25f&&Time.time>=recoilUntil&&!rig.Condition.Incapacitated,dt);
            Vector3 pursuit=Flat(campaignTarget-pelvis.position);
            if(campaignHostile&&hasStance&&rig.GrabCount==0&&tilt<28f&&pursuit.sqrMagnitude>.08f&&Time.time>=recoilUntil){
                // Ground-supported hip rotation leads the chest, with the existing bounded torque and damping.
                float hipDrive=guardWeight<.25f&&Time.time>=recoilUntil&&!brace&&!IsArmCovering(campaignArm)?combatTwist*.45f+8f:0;
                float yaw=(Vector3.SignedAngle(forward,pursuit.normalized,Vector3.up)+hipDrive)*Mathf.Deg2Rad;
                float turn=Mathf.Clamp(yaw*65f-pelvis.angularVelocity.y*20f,-42f,42f)*rig.EffectiveStrength;
                pelvis.AddTorque(Vector3.up*turn,ForceMode.Force);
            }
            float turnError=pursuit.sqrMagnitude>.04f?Vector3.SignedAngle(forward,pursuit.normalized,Vector3.up):0;
            bool advance=campaignHostile&&Time.time>=recoilUntil&&rig.GrabCount==0&&tilt<27f&&guardWeight<.35f&&pursuit.magnitude<5f&&(combatMove.sqrMagnitude>.025f||Mathf.Abs(turnError)>18f);
            if(hasStance&&swing<0&&advance&&!unstable&&SupportError<.25f&&Time.time>=Mathf.Max(nextStepAt,initialStepTime)){
                int i=leftStance&&rightStance?(lastStepSide>0?0:1):leftStance?1:0;
                Vector3 nextFront=Quaternion.AngleAxis(Mathf.Clamp(turnError,-35f,35f),Vector3.up)*forward;
                Vector3 nextRight=Vector3.Cross(Vector3.up,nextFront);
                Vector3 stepGoal=Flat(pelvis.position)+combatMove*.30f+nextRight*legs[i].side*.185f+nextFront*(i==0?.16f:-.13f);
                if(!rig.LegCaptured(i))BeginStep(i,stepGoal,combatMove.magnitude,nextFront);
            }
            if(hasStance && swing<0 && unstable && Time.time>=Mathf.Max(nextStepAt,initialStepTime)){
                int i=left&&!rightFoot?1:rightFoot&&!left?0:Mathf.Abs(Vector3.Dot(error,right))>.065f?(Vector3.Dot(error,right)>=0?1:0):(lastStepSide>0?0:1);
                // Never ask the captured leg to step against the player's grips.
                if(rig.LegCaptured(i))i=1-i;
                bool otherSupports=i==0?rightStance:leftStance;
                if(!rig.LegCaptured(i)&&otherSupports){int before=RecoverySteps;Vector3 goal=capture+right*legs[i].side*.12f;if(knockoutStumbling)goal+=knockoutDirection*Mathf.Min(.13f,speed*.16f);BeginStep(i,goal,speed);if(RecoverySteps==before)BeginStep(i,Vector3.Lerp(Flat(pelvis.position),goal,.62f)+right*legs[i].side*.06f,speed);if(RecoverySteps!=before)rig.Condition.Exert(.012f+.012f*demand);}
            }
            for(int i=0;i<2;i++){
                Leg l=legs[i]; bool contact=l.contact.Grounded;
                if(rig.LegCaptured(i)){l.plant=l.Ankle;l.wasContact=contact;l.airborneSince=-1f;LegAim(l,l.Ankle);continue;}
                if(i==swing){
                    elapsed+=dt; float t=Mathf.Clamp01(elapsed/duration);
                    // Early swing can accommodate a new impact without resetting its phase or teleporting the foot.
                    if(t<.55f&&reactionEnergy>.20f&&unstable){
                        Vector3 hip=pelvis.transform.TransformPoint(l.hipLocal);
                        Vector3 revised=hip+Vector3.ClampMagnitude(Flat(capture+right*l.side*.12f-hip),MaxStep);
                        revised.y=stepEnd.y;
                        if(Vector3.Dot(revised-legs[1-i].plant,right)*l.side>=.14f&&Terrain(revised,out var landingHit)){
                            revised.y=landingHit.point.y+EuphoriaRig.AnkleAboveGround;
                            Vector3 travel=Flat(revised-l.Ankle);
                            if(Mathf.Abs(revised.y-l.Ankle.y)<.24f&&travel.magnitude<=MaxStep+.10f&&(travel.sqrMagnitude<.0025f||!Physics.SphereCast(l.Ankle+Vector3.up*.12f,.075f,travel.normalized,out _,travel.magnitude,terrainMask,QueryTriggerInteraction.Ignore)))stepEnd=Vector3.MoveTowards(stepEnd,revised,dt*.75f);
                        }
                    }
                    float ease=CampaignApprovedActor.Ease(t),arc=CampaignApprovedActor.StepLift(t);
                    int thigh=l.side<0?6:12;
                    float lift=StepHeight+Mathf.Clamp(AuthoredOffset(thigh+2,thigh,.06f).y,-.025f,.035f);
                    Vector3 target=Vector3.Lerp(stepStart,stepEnd,ease)+Vector3.up*arc*lift;
                    // Rotate the lifted foot during the step, never force planted soles to follow pelvis yaw.
                    l.plantForward=Quaternion.AngleAxis(Vector3.SignedAngle(stepHeadingStart,stepHeadingEnd,Vector3.up)*ease,Vector3.up)*stepHeadingStart;
                    LegAim(l,target,l.plantForward,true);
                    if((t>.65f && contact && Vector3.Distance(l.Ankle,stepEnd)<.16f) || elapsed>=duration+.15f){
                        l.plant=l.Ankle;swing=-1;nextStepAt=Time.time+(contact?.09f:.17f)+(1f-BalanceReserve)*.07f;
                    }
                }else{
                    if(contact){
                        l.soleNormal=Vector3.Slerp(l.soleNormal,l.contact.Normal,dt*12);
                        // Hold a planted target; re-anchor only after substantial actual slip.
                        if(!l.wasContact){l.plant=l.Ankle;l.plantForward=forward;}else if(Vector3.Distance(l.plant,l.Ankle)>.18f)l.plant=l.Ankle;
                    }else if(swing<0) l.plant=GroundAnkle(pelvis.transform.TransformPoint(l.hipLocal)+Flat(filteredVelocity)*.12f,l.Ankle);
                    // Landing compliance is applied to stance effort, not by lifting planted targets.
                    LegAim(l,l.plant,l.plantForward);
                }
                if(!contact&&l.airborneSince<0)l.airborneSince=Time.time;
                if(contact&&!l.wasContact&&!rig.LegCaptured(i)&&l.airborneSince>=0&&Time.time-l.airborneSince>=.055f&&Time.time>=l.nextFootSound){
                    CampaignChapter.FootPlanted(l.Ankle,EuphoriaRig.AnkleAboveGround,Mathf.Max(Flat(l.foot.linearVelocity).magnitude,Flat(filteredVelocity).magnitude),false);l.nextFootSound=Time.time+.14f;
                }
                if(contact)l.airborneSince=-1f;l.wasContact=contact;
            }
            // Ground-supported internal torque couple; never pin pelvis to its spawn point.
            supportCompression=Mathf.MoveTowards(supportCompression,Mathf.Max(landing*.85f,Mathf.Clamp01(reactionEnergy*fallRisk)*.55f),dt*(landing>.1f?6f:2.5f));
            if(grounded){
                // Ground-contact-only internal leg extension: equal and opposite forces, no root spring to world.
                // Reduced effort on landing allows a soft knee compression instead of an upward kick.
                for(int i=0;i<2;i++){
                    var l=legs[i];if(i==swing || !l.contact.Grounded||rig.LegCaptured(i))continue;
                    Vector3 hip=pelvis.transform.TransformPoint(l.hipLocal), ankle=l.Ankle;
                    Vector3 separation=hip-ankle;float length=separation.magnitude;
                    if(length<.20f)continue;
                    Vector3 axisLeg=separation/length;
                    float rate=Vector3.Dot(pelvis.GetPointVelocity(hip)-l.foot.GetPointVelocity(ankle),axisLeg);
                    // Subtle source hip compression modulates extension, not a synthetic vertical root bounce.
                    float hipCompression=motionReady?Mathf.Clamp(motionOffsets[0].y,-.022f,.012f)*motionWeight:0;
                    float pulse=boxingHeight*.65f;
                    float buckle=knockoutStumbling?.14f*(1f-KnockoutSupport(rig.Condition.KnockoutAge)):0f;
                    float rest=(l.a+l.b)*(.975f-.075f*landing-.065f*supportCompression-buckle)+hipCompression+pulse-(defenseSafe?defenseCrouch*.55f:0);
                    float supportWeight=0,ownWeight=0;
                    for(int k=0;k<2;k++)if(k!=swing&&legs[k].contact.Grounded&&!rig.LegCaptured(k)){
                        float distance=Flat(com-legs[k].Ankle).magnitude;
                        float weight=Mathf.Lerp(.45f,1.25f,1-Mathf.InverseLerp(.10f,.55f,distance))*Mathf.Lerp(1f,.22f,rig.LegCompliance(k));
                        supportWeight+=weight;if(k==i)ownWeight=weight;
                    }
                    float load=mass*Mathf.Abs(Physics.gravity.y)*ownWeight/Mathf.Max(.35f,supportWeight);
                    float strengthScale=Mathf.Clamp01(rig.EffectiveStrength/.82f)*(rig.GrabCount>0?.60f:1f)*Mathf.Lerp(1f,.22f,rig.LegCompliance(i))*(knockoutStumbling?KnockoutSupport(rig.Condition.KnockoutAge):1f);
                    float effort=Mathf.Clamp(load*.92f+(rest-length)*Mathf.Lerp(1150f,1750f,reserve)-rate*165f,0,load*1.65f)*strengthScale;
                    effort*=Mathf.Lerp(.70f,1f,Mathf.Clamp01(Vector3.Dot(axisLeg,Vector3.up)));
                    Vector3 force=axisLeg*effort*(1f-assistance);
                    pelvis.AddForceAtPosition(force,hip);l.foot.AddForceAtPosition(-force,ankle);
                }
                Vector3 axis=Vector3.Cross(pelvis.rotation*Vector3.up,Vector3.up);
                Vector3 torque=Vector3.ClampMagnitude(axis*150-Vector3.ProjectOnPlane(pelvis.angularVelocity,Vector3.up)*22,105)*rig.EffectiveStrength;
                if(hasStance)pelvis.AddTorque(torque*(rig.SingleLegGrip?.72f:1f)*(1f-assistance)*ImpactResistance(reactionEnergy),ForceMode.Force);
                // Let contact friction resist the pelvis torque rather than twisting a tiny planted foot.
                Vector3 movement=campaignHostile&&rig.GrabCount==0?combatMove:Vector3.zero;
                Vector3 horizontal=Vector3.ClampMagnitude((-error+boxingWaist)*mass*7f+(movement-Flat(filteredVelocity))*mass*2.8f,mass*2.8f)*Mathf.Clamp01(rig.EffectiveStrength/.82f);
                if(hasStance&&tilt<45 && error.magnitude<.45f){pelvis.AddForce(horizontal*(rig.SingleLegGrip?.5f:1f)*(1f-assistance)*ImpactResistance(reactionEnergy),ForceMode.Force);}
            }
            // The upper body counter-leans against momentum, arms protect / reach toward the fall direction.
            Vector3 lean=Vector3.ClampMagnitude(-Flat(filteredVelocity)*.13f,.26f);
            float recoil=recoilUntil>Time.time?Mathf.Clamp01((recoilUntil-Time.time)/.20f)*recoilStrength:0;
            // Short-lived compliant target in the impact direction; actual displacement is from the impulse.
            rig.SetReflexCompliance(recoil);
            Vector3 give=impactGive;
            // Mild protective posture toward a lower-body contact, only when stance is reliable.
            if(!brace&&grounded&&rig.Condition.NeedsProtection&&rig.Condition.AffectedBody){
                Vector3 wound=rig.Condition.GuardPoint;
                float lower=Mathf.Clamp01((chest.position.y-wound.y-.25f)*1.8f);
                Vector3 toward=Flat(wound-chest.position);
                // Small balance-limited torso accommodation for low contacts; never bend through the ground.
                give+=(Vector3.ClampMagnitude(toward,.10f)+forward*.06f)*lower*rig.Condition.ProtectionWeight;
            }
            Vector3 strikeForward=Quaternion.AngleAxis(combatTwist,Vector3.up)*forward;
            Vector3 driveLean=campaignHostile?combatMove*.12f+forward*Mathf.Max(0,campaignExtension)*.055f:Vector3.zero;
            Vector3 evadeLean=defenseSafe&&!brace?defenseLean+boxingWaist*.45f:Vector3.zero;
            // No discrete stumble or hit clip: momentum, support deficit and angular velocity form the live pose.
            Vector3 reactionLean=Vector3.ClampMagnitude(Vector3.Cross(impactTwist,Vector3.up)*.20f+Flat(chest.linearVelocity-pelvis.linearVelocity)*.025f,.13f);
            float reactionYaw=Mathf.Clamp(Vector3.Dot(impactTwist,Vector3.up)*40f+chest.angularVelocity.y*1.8f,-22f,22f)*Mathf.Clamp01(reactionEnergy+.15f);
            strikeForward=Quaternion.AngleAxis(reactionYaw,Vector3.up)*strikeForward;
            Vector3 sourceChest=brace||unstable?Vector3.zero:AuthoredUp(1,.22f)*(campaignHostile?.08f:.45f);
            Vector3 sourceHead=brace||unstable?Vector3.zero:AuthoredUp(2,.16f)*(campaignHostile?.06f:.35f);
            float protection=!brace&&grounded&&rig.GrabCount==0?guardWeight:0;
            bool highGuard=defenseZone==DefenseZone.Head;float incomingSide=Vector3.Dot(reflexSource,right);
            Vector3 protectiveLean=(-forward*(highGuard?.08f:.025f)-right*incomingSide*.09f)*protection;
            Vector3 headTuck=(forward*(highGuard?.18f:.065f)-right*incomingSide*.12f)*protection;
            float calm=(!brace&&grounded&&!unstable&&!campaignHostile)?1f:0f;
            breathingWeight=CampaignApprovedActor.Damp(breathingWeight,calm,4f,dt);
            float breath=Mathf.Sin(breathingPhase)*.012f*breathingWeight;
            Vector3 attention=awarenessPoint-head.position,attentionFlat=Flat(attention);
            float gazeYaw=attentionFlat.sqrMagnitude>.01f?AttentionYaw(Vector3.SignedAngle(forward,attentionFlat,Vector3.up),awarenessWeight):0;
            float gazePitch=Mathf.Clamp(Mathf.Atan2(attention.y,Mathf.Max(.25f,attentionFlat.magnitude))*Mathf.Rad2Deg,-20f,18f)*awarenessWeight;
            float attentionGate=!brace&&grounded?1f-Mathf.Clamp01(protection+reactionEnergy*.8f):0;
            Vector3 headFacing=Quaternion.AngleAxis(-incomingSide*protection*(highGuard?18f:8f)+gazeYaw*attentionGate,Vector3.up)*forward;
            headTuck-=forward*Mathf.Tan(gazePitch*Mathf.Deg2Rad)*attentionGate*.35f;
            muscles[chest].Aim(Along(Vector3.up+lean+give+driveLean+reactionLean+sourceChest+evadeLean+protectiveLean+forward*breath,strikeForward));
            muscles[head].Aim(Along(Vector3.up+give*.55f+headGive+sourceHead+evadeLean*.65f+headTuck,headFacing));
            Vector3 fallVector=error+Flat(filteredVelocity-combatMove)*.13f+Flat(impactGive)*.50f;
            Vector3 fallDir=fallVector.sqrMagnitude>.005f?fallVector.normalized:Flat(chest.transform.up).normalized;
            if(fallDir.sqrMagnitude<.01f)fallDir=forward;
            bool coverSafe=!brace&&hasStance&&grounded&&tilt<29f&&SupportError<.24f&&guardWeight<.35f&&rig.GrabCount==0;
            PlanWoundCover(coverSafe,false);
            foreach(var a in arms){
                Vector3 dir=brace?fallDir+right*a.side*.45f-Vector3.up*(tilt>35?.8f:.1f):unstable?right*a.side*.8f-Vector3.up*.65f-lean:Vector3.down+right*a.side*.3f;
                bool armHeld=rig.IsLimbHeld(a.upper)||rig.IsLimbHeld(a.lower)||rig.IsLimbHeld(a.hand);
                if(armHeld){ArmReach(a,a.hand.position,right*a.side-Vector3.up*.35f,forward);continue;}
                Vector3? braceTarget=rig.GrabCount==0&&braceWeight>.05f?FindBrace(a,fallDir,tilt):null;
                if(rig.GrabCount>0&&braceWeight>.18f)braceTarget=FindBrace(a,fallDir,tilt);
                if(braceTarget.HasValue){
                    Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);
                    Vector3 rest=shoulder+dir.normalized*(a.a+a.b-.035f);
                    ArmReach(a,Vector3.Lerp(rest,braceTarget.Value,braceWeight),right*a.side-Vector3.up*.35f,forward);
                    if(brace&&(a.contact.WallSupported||a.contact.Grounded)){
                        Vector3 normal=a.contact.WallSupported?a.contact.WallNormal:a.contact.Normal;if(normal.sqrMagnitude<.5f)continue;
                        float load=Mathf.Clamp(18f+Mathf.Max(0,-Vector3.Dot(chest.GetPointVelocity(shoulder)-a.hand.linearVelocity,normal))*48f,0,110f)*rig.EffectiveStrength*Mathf.Lerp(.6f,1f,BalanceReserve);
                        chest.AddForceAtPosition(normal*load,shoulder);a.hand.AddForce(-normal*load);
                    }
                    continue;
                }
                if(!brace&&(!unstable||coverSafe||Mathf.Abs(campaignExtension)>.1f)&&campaignHostile&&rig.GrabCount==0&&!rig.Condition.Incapacitated){
                    Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);
                    Vector3 toward=Flat(campaignTarget-shoulder);
                    if(toward.sqrMagnitude<.01f)toward=forward;
                    toward.Normalize();
                    // Compact cheek-height guard: lead fist slightly ahead, rear fist tucked near jaw, elbows down.
                    float lead=a.side<0?1f:0f;Vector3 headCenter=head.worldCenterOfMass;
                    Vector3 guard=headCenter+toward*(.17f+lead*.12f)+right*a.side*(.105f+lead*.025f)-Vector3.up*(.09f-lead*.035f-(defenseSafe?defenseGuard*.06f:0));
                    // High shell: fists above the eyebrows, elbows in front of the cheeks, forearms between incoming contact and head.
                    if(defenseSafe&&defenseGuard>.01f){Vector3 block=headCenter+toward*.18f+right*a.side*.105f+Vector3.up*.105f;guard=Vector3.Lerp(guard,block,defenseGuard);}
                    if(reunionPerformance){
                        Vector3 relaxed=shoulder+Vector3.down*.38f+toward*.065f+right*a.side*.12f;
                        if(a.side>0)relaxed+=Vector3.up*(reunionGesture*.23f)+toward*(reunionGesture*.18f);
                        guard=Vector3.Lerp(relaxed,guard,reunionGuard);
                    }
                    int armIndex=a==arms[0]?0:1;
                    float extend=campaignArm==armIndex&&!IsArmCovering(armIndex)?campaignExtension*(1f-ArmDefenseWeight(a)):0;
                    Vector3 strikeGoal=campaignTarget; // Committed target; only an actual contact scores damage.
                    float progress=Mathf.Clamp01(extend);
                    Vector3 end=extend<0?guard+toward*extend*.17f+right*a.side*(-extend)*.07f:Vector3.Lerp(guard,strikeGoal,progress);
                    // Source wrist and elbow motion refine the live target, without pulling the actual hit away at extension.
                    int upper=a.side<0?3:9;
                    float reachPriority=reunionPerformance?.32f*(1f-.90f*Mathf.Clamp01(extend)):0f;
                    float freeWeight=1f-Mathf.SmoothStep(0,1,woundBlend[armIndex]);
                    end+=AuthoredOffset(upper+2,upper,.15f)*(.65f*reachPriority*freeWeight*(reunionPerformance?reunionGuard:1));
                    Vector3 elbowPole=Vector3.down*.85f+right*a.side*.45f+AuthoredOffset(upper+1,upper,.10f)*(.15f*freeWeight*(reunionPerformance?1f:0f));
                    if(defenseSafe&&defenseGuard>.01f)elbowPole=Vector3.Lerp(elbowPole,toward*.85f-Vector3.up*.55f-right*a.side*.25f,defenseGuard);
                    if(coverSafe)end=BlendCoverTarget(a,end);
                    if(guardWeight>.001f&&rig.GrabCount==0){end=DefenseTarget(a,end);elbowPole=Vector3.Lerp(elbowPole,chest.transform.right*a.side+chest.transform.up*(defenseZone==DefenseZone.Head?.12f:-.36f),ArmDefenseWeight(a));}
                    end=shoulder+Vector3.ClampMagnitude(end-shoulder,a.a+a.b-.025f);
                    // Drive the existing dynamic hand toward the IK target only during the live strike window.
                    // Equal/opposite chest force, no root teleport, no synthetic damage or world-anchored fist.
                    if(defenseSafe&&armIndex==campaignArm&&extend>.12f&&strikeDrive>0&&!IsArmCovering(armIndex)&&!a.contact.Grounded&&!a.contact.WallSupported){
                        Vector3 reach=end-a.hand.position;
                        if(reach.sqrMagnitude>.0009f&&!Physics.SphereCast(a.hand.position,.045f,reach.normalized,out _,Mathf.Min(reach.magnitude,.18f),terrainMask,QueryTriggerInteraction.Ignore)){
                            Vector3 impulseDirection=reach.normalized;float desiredSpeed=Mathf.Min(3.8f,reach.magnitude*15f);
                            float effort=Mathf.Clamp((desiredSpeed-Vector3.Dot(a.hand.linearVelocity-chest.linearVelocity,impulseDirection))*a.hand.mass*16f,0,42f)*strikeDrive*rig.EffectiveStrength;
                            Vector3 force=impulseDirection*effort;a.hand.AddForce(force,ForceMode.Force);chest.AddForce(-force,ForceMode.Force);
                        }
                    }
                    ArmReach(a,end,elbowPole,forward);
                }
                else if(coverSafe&&Cover(a,dir))continue;
                else if(!brace&&grounded&&rig.GrabCount==0&&SupportError<.28f&&guardWeight>.001f)ReflexGuard(a,dir);
                else if(rig.GrabCount>0&&!brace&&grounded&&awarenessWeight>.05f){Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);Vector3 toward=Vector3.ClampMagnitude(awarenessPoint-shoulder,.36f);Vector3 relaxed=shoulder+dir.normalized*(a.a+a.b-.04f);ArmReach(a,Vector3.Lerp(relaxed,shoulder+toward+right*a.side*.10f,awarenessWeight*.55f),right*a.side-Vector3.up*.4f,forward);}
                else ArmAim(a,dir);
            }
            State=knockoutStumbling?(swing>=0?"Knockout / desperate recovery step":"Knockout / losing balance"):rig.SingleLegGrip?"Single-leg grip / balancing":rig.GrabCount>0?"Held / balancing":!grounded?"Airborne / bracing":landing>.1f?"Landing recovery":swing>=0?"Procedural recovery step":brace?"Bracing":DefensePhase!="Idle"?DefensePhase:CoveringHands>0?"Covering injury / "+CoveringHands+" hand(s)":recoil>.05f?"Recoil":unstable?"Balancing":"Standing";
        }
    }
}
