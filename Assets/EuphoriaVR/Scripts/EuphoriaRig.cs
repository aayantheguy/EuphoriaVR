using System.Collections.Generic;
using UnityEngine;

namespace EuphoriaVR {
    // Primitive physics rig; world-space dimensions are in metres.
    [DefaultExecutionOrder(20)]
    public sealed class EuphoriaRig : MonoBehaviour {
        // Standing design eye line (head has no modeled eyes yet).
        public const float NominalEyeHeight = 1.68f;
        [Range(0,1)] public float muscleStrength = .90f;
        public bool enableSelectiveSelfCollision = true;
        public const int BodyLayer=8;
        public const float RestSoleY=.0375f, SoleClearance=.012f, AnkleAboveGround=.066f;
        public static float SpawnOriginY(float surfaceY)=>surfaceY-RestSoleY+SoleClearance;
        public float TotalMass {get;private set;}
        public int GrabCount {get;private set;}
        readonly int[] legGrips=new int[2];
        readonly float[] legCompliance=new float[2];
        readonly List<int> jointLegs=new();
        public static int LegIndex(string name){if(!(name.EndsWith("Thigh")||name.EndsWith("Shin")||name.EndsWith("Foot")))return -1;return name.StartsWith("Left ")?0:name.StartsWith("Right ")?1:-1;}
        public void BeginGrab(int leg){GrabCount++;if(leg>=0&&leg<2)legGrips[leg]++;}
        public void EndGrab(int leg){GrabCount=Mathf.Max(0,GrabCount-1);if(leg>=0&&leg<2)legGrips[leg]=Mathf.Max(0,legGrips[leg]-1);}
        public bool LegCaptured(int leg)=>leg>=0&&leg<2&&legGrips[leg]>=2;
        public float LegCompliance(int leg)=>leg>=0&&leg<2?legCompliance[leg]:0f;
        public bool SingleLegGrip=>LegCaptured(0)||LegCaptured(1);
        public void ApplyGripLift(float fraction){if(GrabCount<=0||!Finite(fraction)||fraction<=0)return;fraction=Mathf.Min(.66f,fraction);foreach(var body in rigidBodies)if(body&&!body.isKinematic)body.AddForce(-Physics.gravity*body.mass*fraction,ForceMode.Force);}
        readonly Dictionary<Rigidbody,int> heldLimbs=new();
        public bool IsLimbHeld(Rigidbody limb)=>limb&&heldLimbs.TryGetValue(limb,out int count)&&count>0;
        public void RegisterHeldLimb(Rigidbody limb){if(!limb)return;heldLimbs.TryGetValue(limb,out int count);heldLimbs[limb]=count+1;lastStrength=-1;}
        public void ReleaseHeldLimb(Rigidbody limb){if(!limb||!heldLimbs.TryGetValue(limb,out int count))return;if(count<=1)heldLimbs.Remove(limb);else heldLimbs[limb]=count-1;lastStrength=-1;}
        public bool highQualityPhysics;
        readonly List<Rigidbody> rigidBodies=new();
        readonly List<float> driveWeights=new();
        readonly List<float> driveScales=new();
        float reflexCompliance, balanceLoad, lastBalanceLoad=-1,driveBlend=1f,driveRampRate=4f;bool nearSimulation=true;
        readonly List<float> localCompliance=new(), lastLocalCompliance=new();
        readonly List<Rigidbody> jointBodies=new();
        readonly Dictionary<Rigidbody,int> bodyIndices=new();
        readonly List<int> bodyParents=new();
        readonly List<float> loadStrain=new(),lastLoadStrain=new();
        readonly List<float> gripYield=new(),lastGripYield=new();
        float lastDriveFatigue=-1;
        public static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
        public static bool Finite(Vector3 value)=>Finite(value.x)&&Finite(value.y)&&Finite(value.z);
        public static float GripYieldStep(float current,bool held,float dt)=>Mathf.MoveTowards(Mathf.Clamp01(current),held?1f:0f,Mathf.Clamp(dt,0,.1f)*(held?9f:2.8f));
        float[,] chainWeights;
        // Cache the anatomical graph once. No nested GetComponent queries on rapid impacts.
        void BuildComplianceGraph(){
            chainWeights=new float[rigidBodies.Count,joints.Count];
            for(int a=0;a<rigidBodies.Count;a++)for(int j=0;j<joints.Count;j++){
                int distance=8;int k=0;
                for(int x=a;x>=0;x=bodyParents[x],k++){
                    int l=0;for(int y=bodyIndices[jointBodies[j]];y>=0;y=bodyParents[y],l++)if(x==y){distance=Mathf.Min(distance,k+l);break;}
                }
                chainWeights[a,j]=ChainCompliance(distance);
            }
        }
        public static float LoadYield(float relativeSpeed,float compliance,float fatigue)=>Mathf.Clamp01(Mathf.InverseLerp(2f,11f,relativeSpeed)*Mathf.Lerp(.35f,1f,Mathf.Clamp01(compliance+fatigue*.45f)));
        public static float MuscleDamping(float effort,float strain,float local)=>Mathf.Sqrt(Mathf.Max(0,effort))*Mathf.Lerp(1f,1.28f,Mathf.Clamp01(strain))*Mathf.Lerp(1f,.90f,Mathf.Clamp01(local));
        public void SetBalanceLoad(float value){balanceLoad=Finite(value)?Mathf.Clamp01(value):0;}
        public void RegisterMuscleImpact(Rigidbody body,float amount){
            if(!body||fallen||!Finite(amount))return;
            amount=Mathf.Clamp01(amount);
            if(chainWeights==null||!bodyIndices.TryGetValue(body,out int index))return;
            for(int j=0;j<joints.Count;j++){
                float transfer=chainWeights[index,j];
                localCompliance[j]=Mathf.Clamp01(localCompliance[j]+amount*transfer*(1f-localCompliance[j]*.45f));
            }
        }
        public static float ChainCompliance(int distance)=>distance<=0?1f:distance==1?.66f:distance==2?.40f:distance==3?.22f:distance==4?.12f:0f;
        void ClearReactionDrives(){reflexCompliance=balanceLoad=0;for(int i=0;i<localCompliance.Count;i++){localCompliance[i]=0;loadStrain[i]=0;}lastStrength=-1;}
        public static float ReactionDriveScale(float local,float global,float support,float fatigue,bool leg){
            float softness=Mathf.Clamp01(local)*.64f+Mathf.Clamp01(global)*(leg?.12f:.23f);
            float reinforcement=leg?Mathf.Clamp01(support)*(1f-Mathf.Clamp01(fatigue))*.14f*(1f-Mathf.Clamp01(local)*.8f):0;
            return Mathf.Clamp(1f-softness+reinforcement,.24f,1.14f);
        }
        public void SetReflexCompliance(float amount){reflexCompliance=Finite(amount)?Mathf.Clamp01(amount):0;}
        public void SetQuality(bool high){highQualityPhysics=high;ApplySolverQuality();}
        public void SetSimulationPriority(bool near){if(nearSimulation==near)return;nearSimulation=near;ApplySolverQuality();}
        void ApplySolverQuality(){
            foreach(var b in rigidBodies){
                bool shin=b.name.EndsWith("Shin"),priority=highQualityPhysics||nearSimulation;
                b.solverIterations=highQualityPhysics||priority&&shin?16:priority?12:shin?10:8;
                b.solverVelocityIterations=highQualityPhysics||priority&&shin?6:priority?4:shin?4:3;
            }
        }
        public bool fallen { get; private set; }
        public Rigidbody pelvis { get; private set; }
        public EuphoriaCondition Condition { get; private set; }
        public float EffectiveStrength => fallen ? 0 : muscleStrength*(Condition!=null?Condition.StrengthScale:1f);
        readonly List<ConfigurableJoint> joints = new();
        readonly List<Collider> colliders = new();
        EuphoriaBalance balance;
        public EuphoriaBalance Balance => balance;
        PhysicsMaterial footMaterial, bodyMaterial;
        public string State => fallen ? "Limp" : balance != null ? balance.State : "Initializing";
        float lastStrength = -1, lastCompliance=-1,lastLeftCompliance=-1,lastRightCompliance=-1;

        public void Build(Vector3 feet,string westernRole=null,EuphoriaSmoothHuman existingSkin=null) {
            if (pelvis != null) return;
            Condition=gameObject.AddComponent<EuphoriaCondition>();
            footMaterial=new PhysicsMaterial("Euphoria foot grip"){staticFriction=1.0f,dynamicFriction=.85f,bounciness=0,frictionCombine=PhysicsMaterialCombine.Maximum};
            bodyMaterial=new PhysicsMaterial("Euphoria body"){staticFriction=.45f,dynamicFriction=.35f,bounciness=0,frictionCombine=PhysicsMaterialCombine.Average};
            Rigidbody Part(string n, Vector3 a, Vector3 b, float r, float m, Rigidbody parent = null, float limit = 40) {
                a += feet; b += feet;
                var obj = new GameObject(n); obj.transform.SetParent(transform, false);
                obj.layer=BodyLayer;
                obj.transform.SetPositionAndRotation((a+b)*.5f, Quaternion.FromToRotation(Vector3.up,n.EndsWith("Foot")?Vector3.forward:b-a));
                float len = Mathf.Max((b-a).magnitude, 2*r);
                Collider c;
                if(n.EndsWith("Foot")){
                    var sole=obj.AddComponent<BoxCollider>();sole.size=new Vector3(.155f,.235f,.110f);c=sole;
                }else{var capsule=obj.AddComponent<CapsuleCollider>();capsule.radius=r;capsule.height=len;capsule.direction=1;c=capsule;}
                c.sharedMaterial=n.EndsWith("Foot")?footMaterial:bodyMaterial;
                var rb = obj.AddComponent<Rigidbody>(); rb.mass=m;TotalMass+=m; rb.interpolation=RigidbodyInterpolation.Interpolate;
                bodyIndices.Add(rb,rigidBodies.Count);bodyParents.Add(parent?bodyIndices[parent]:-1);rigidBodies.Add(rb);
                // CCD on the fast extremities and central body; speculative on connected limbs.
                rb.collisionDetectionMode=n.EndsWith("Hand")||n.EndsWith("Foot")||n=="Head"||n=="Chest"||n=="Pelvis"?CollisionDetectionMode.ContinuousDynamic:CollisionDetectionMode.ContinuousSpeculative;
                obj.AddComponent<EuphoriaImpactContact>().Initialize(Condition,rb);
                rb.maxAngularVelocity=14; rb.maxDepenetrationVelocity=3; rb.sleepThreshold=0.005f; rb.solverIterations=12; rb.solverVelocityIterations=4;
                var visual=GameObject.CreatePrimitive(PrimitiveType.Capsule); visual.name="Visual";
                visual.layer=BodyLayer; visual.transform.SetParent(obj.transform,false); visual.transform.localScale=new Vector3(2*r,len/2,2*r);
                var vc=visual.GetComponent<Collider>(); vc.enabled=false; Destroy(vc);
                foreach(var other in colliders) Physics.IgnoreCollision(c,other,true);
                colliders.Add(c);
                if(parent!=null) {
                    var j=obj.AddComponent<ConfigurableJoint>(); j.connectedBody=parent;
                    j.autoConfigureConnectedAnchor=false;
                    j.anchor=obj.transform.InverseTransformPoint(a); j.connectedAnchor=parent.transform.InverseTransformPoint(a);
                    j.xMotion=j.yMotion=j.zMotion=ConfigurableJointMotion.Locked;
                    j.angularXMotion=j.angularYMotion=j.angularZMotion=ConfigurableJointMotion.Limited;
                    j.lowAngularXLimit=new SoftJointLimit{limit=-limit}; j.highAngularXLimit=new SoftJointLimit{limit=limit};
                    j.angularYLimit=new SoftJointLimit{limit=limit}; j.angularZLimit=new SoftJointLimit{limit=limit};
                    // Define a knee flexion axis in world-right at the reference pose. Limit hyperextension and twist.
                    if(n.EndsWith("Shin")){
                        j.axis=obj.transform.InverseTransformDirection(Vector3.right);
                        j.secondaryAxis=obj.transform.InverseTransformDirection(Vector3.up);
                        j.lowAngularXLimit=new SoftJointLimit{limit=-3,contactDistance=2};
                        j.highAngularXLimit=new SoftJointLimit{limit=125,contactDistance=3};
                        j.angularYLimit=new SoftJointLimit{limit=6,contactDistance=2};
                        j.angularZLimit=new SoftJointLimit{limit=6,contactDistance=2};
                        rb.solverIterations=16;rb.solverVelocityIterations=6;
                    }
                    j.projectionMode=JointProjectionMode.PositionAndRotation;j.projectionDistance=.032f;j.projectionAngle=25f;
                    j.rotationDriveMode=RotationDriveMode.Slerp; j.targetRotation=Quaternion.identity;
                    j.enableCollision=false; joints.Add(j);jointLegs.Add(LegIndex(n));
                    driveWeights.Add(Mathf.Clamp(Mathf.Sqrt(m/3f),.4f,2f));
                    jointBodies.Add(rb);localCompliance.Add(0);lastLocalCompliance.Add(-1);loadStrain.Add(0);lastLoadStrain.Add(-1);gripYield.Add(0);lastGripYield.Add(-1);
                    driveScales.Add(n=="Chest"||n=="Head"?1f:n.Contains("Arm")||n.Contains("Forearm")||n.Contains("Hand")?.45f:0f);
                }
                return rb;
            }
            pelvis=Part("Pelvis",new Vector3(0,.89f,0),new Vector3(0,1.11f,0),.15f,10);
            var chest=Part("Chest",new Vector3(0,1.11f,0),new Vector3(0,1.47f,0),.17f,17,pelvis,25);
            Part("Head",new Vector3(0,1.47f,0),new Vector3(0,1.79f,0),.115f,4.5f,chest,35);
            foreach(int s in new[]{-1,1}) {
                string side=s<0?"Left ":"Right ";
                var shoulder=new Vector3(s*.19f,1.43f,0); var elbow=new Vector3(s*.33f,1.16f,0); var wrist=new Vector3(s*.36f,.91f,.025f);
                var upper=Part(side+"Upper Arm",shoulder,elbow,.065f,2.2f,chest,80);
                var lower=Part(side+"Forearm",elbow,wrist,.055f,1.5f,upper,95);
                Part(side+"Hand",wrist,wrist+new Vector3(0,-.15f,.02f),.047f,.5f,lower,35);
                var hip=new Vector3(s*.11f,.96f,0); var knee=new Vector3(s*.13f,.53f,.015f); var ankle=new Vector3(s*.14f,.10f,0);
                var thigh=Part(side+"Thigh",hip,knee,.085f,7,pelvis,95);
                var shin=Part(side+"Shin",knee,ankle,.065f,3.5f,thigh,120);
                Part(side+"Foot",ankle,new Vector3(s*.14f,.085f,.19f),.065f,1,shin,70);
            }
            // Enable only initially separated, non-neighbor body pairs. Keep immediate joints ignored.
            if(enableSelectiveSelfCollision){
                Physics.SyncTransforms();
                for(int i=0;i<colliders.Count;i++) for(int k=i+1;k<colliders.Count;k++){
                    var a=colliders[i]; var b=colliders[k];
                    var ja=a.GetComponent<ConfigurableJoint>(); var jb=b.GetComponent<ConfigurableJoint>();
                    if((ja!=null && ja.connectedBody==b.attachedRigidbody)||(jb!=null && jb.connectedBody==a.attachedRigidbody))continue;
                    if(Physics.ComputePenetration(a,a.transform.position,a.transform.rotation,b,b.transform.position,b.transform.rotation,out _,out _))continue;
                    Physics.IgnoreCollision(a,b,false);
                }
            }
            if((existingSkin&&existingSkin.TransferToPhysicalRig(this))||EuphoriaSmoothHuman.Attach(transform,feet,false,false,westernRole)){foreach(Transform b in transform){var visual=b.Find("Visual");if(visual)visual.gameObject.SetActive(false);}}else EuphoriaHumanVisual.Build(transform,feet);
            var bloodSurface=GetComponentInChildren<EuphoriaSurfaceBlood>();var bloodWorld=GetComponentInParent<EuphoriaBloodWorld>();
            if(bloodSurface&&bloodWorld){bloodSurface.World=bloodWorld;bloodSurface.Quality=bloodWorld.Quality;}
            BuildComplianceGraph();balance=gameObject.AddComponent<EuphoriaBalance>(); balance.Initialize(this); UpdateDrives();
        }
        // Called once during a civilian's transition. Parent-first placement keeps connected joint anchors coincident.
        public void AdoptAnimatedPose(CampaignTownMotion.PhysicalPose pose,Vector3 feet,Quaternion facing){
            if(!pelvis||balance==null)return;
            foreach(var rb in rigidBodies){
                int index=CampaignApprovedActor.BoneIndex(rb.name);
                var sample=pose!=null&&index>=0?pose.bones[index]:default;
                Quaternion q=sample.valid?sample.rotation:facing*rb.rotation;
                var joint=rb.GetComponent<ConfigurableJoint>();
                if(!joint){rb.position=sample.valid?sample.position:feet+facing*(rb.position-feet);rb.rotation=q;}
                else{
                    q=balance.ConstrainHandoffRotation(rb,q);
                    rb.rotation=q;
                    rb.position=joint.connectedBody.position+joint.connectedBody.rotation*joint.connectedAnchor-q*joint.anchor;
                }
                rb.angularVelocity=sample.valid?Vector3.ClampMagnitude(sample.angular,4.5f):Vector3.zero;
            }
            Physics.SyncTransforms();
            foreach(var rb in rigidBodies){
                int index=CampaignApprovedActor.BoneIndex(rb.name);
                var sample=pose!=null&&index>=0?pose.bones[index]:default;
                var joint=rb.GetComponent<ConfigurableJoint>();
                if(!joint)rb.linearVelocity=sample.valid?Vector3.ClampMagnitude(sample.linear,2.4f):pose!=null?pose.velocity:Vector3.zero;
                else{
                    Rigidbody parent=joint.connectedBody;Vector3 anchor=parent.position+parent.rotation*joint.connectedAnchor;
                    rb.linearVelocity=CampaignApprovedActor.AnchorVelocity(parent.linearVelocity,parent.angularVelocity,anchor-parent.worldCenterOfMass,rb.angularVelocity,anchor-rb.worldCenterOfMass);
                }
                rb.WakeUp();
            }
            BeginPoseHandoff();
        }
        void UpdateDrives(){
            float s=EffectiveStrength*driveBlend;s=Finite(s)?Mathf.Clamp01(s):0;
            float fatigue=Condition&&Finite(Condition.Fatigue)?Mathf.Clamp01(Condition.Fatigue):0;
            bool localDirty=false;for(int i=0;i<localCompliance.Count;i++)if(Mathf.Abs(localCompliance[i]-lastLocalCompliance[i])>.015f||Mathf.Abs(loadStrain[i]-lastLoadStrain[i])>.035f||Mathf.Abs(gripYield[i]-lastGripYield[i])>.025f||(gripYield[i]==0&&lastGripYield[i]!=0)||(localCompliance[i]==0&&lastLocalCompliance[i]!=0)){localDirty=true;break;}
            if(!localDirty&&Mathf.Abs(fatigue-lastDriveFatigue)<.015f&&Mathf.Abs(balanceLoad-lastBalanceLoad)<.025f&&Mathf.Abs(s-lastStrength)<.005f && Mathf.Abs(reflexCompliance-lastCompliance)<.025f && Mathf.Abs(legCompliance[0]-lastLeftCompliance)<.01f && Mathf.Abs(legCompliance[1]-lastRightCompliance)<.01f && (legCompliance[0]!=0||lastLeftCompliance==0) && (legCompliance[1]!=0||lastRightCompliance==0) && (legCompliance[0]!=1||lastLeftCompliance==1) && (legCompliance[1]!=1||lastRightCompliance==1) && (s>0)==(lastStrength>0)) return;
            lastStrength=s;lastDriveFatigue=fatigue;lastCompliance=reflexCompliance;lastBalanceLoad=balanceLoad;lastLeftCompliance=legCompliance[0];lastRightCompliance=legCompliance[1];
            for(int i=0;i<joints.Count;i++){var j=joints[i];
                // Scale effort by segment mass, not one identical drive for every joint.
                float weight=driveWeights[i];
                lastLocalCompliance[i]=localCompliance[i];lastLoadStrain[i]=loadStrain[i];lastGripYield[i]=gripYield[i];
                if(!j||!jointBodies[i])continue;
                float heldSoftness=Mathf.Lerp(1f,.48f,gripYield[i]);
                float effort=s*heldSoftness*ReactionDriveScale(localCompliance[i],reflexCompliance*driveScales[i],balanceLoad,fatigue,jointLegs[i]>=0)*Mathf.Lerp(1f,.32f,LegCompliance(jointLegs[i]));
                float stance=jointLegs[i]>=0?1.55f:1.12f;
                float yielding=Mathf.Lerp(1f,.55f,loadStrain[i]);
                // Lower spring and torque during fast relative motion, retain enough damping to avoid flailing.
                j.slerpDrive=new JointDrive{positionSpring=205*effort*weight*stance*yielding,positionDamper=30*MuscleDamping(effort,loadStrain[i],localCompliance[i])*weight*Mathf.Sqrt(stance),maximumForce=265*effort*weight*stance*Mathf.Lerp(1f,.70f,loadStrain[i])};
            }
        }
        void FixedUpdate(){
            if(pelvis==null||pelvis.isKinematic) return;
            if(Condition&&Condition.Incapacitated){if(!fallen)Fall();return;}
            if(!fallen)driveBlend=Mathf.MoveTowards(driveBlend,1f,Time.fixedDeltaTime*driveRampRate);
            for(int i=0;i<2;i++)legCompliance[i]=Mathf.MoveTowards(legCompliance[i],LegCaptured(i)?1f:0f,Time.fixedDeltaTime*(LegCaptured(i)?8f:2.8f));
            float fatigue=Condition?Condition.Fatigue:0,dt=Time.fixedDeltaTime;
            for(int i=0;i<localCompliance.Count;i++){
                var body=jointBodies[i];if(!body||!joints[i])continue;var parent=joints[i].connectedBody;
                gripYield[i]=GripYieldStep(gripYield[i],IsLimbHeld(body),dt);
                float relative=body&&!body.isKinematic&&parent?(body.angularVelocity-parent.angularVelocity).magnitude:0;
                float strain=fallen||!Finite(relative)?0:LoadYield(relative,localCompliance[i],fatigue);
                loadStrain[i]=Mathf.MoveTowards(loadStrain[i],strain,dt*(strain>loadStrain[i]?8f:2.5f));
                localCompliance[i]=Mathf.MoveTowards(localCompliance[i],0,dt*Mathf.Lerp(1.45f,.78f,fatigue)*(1f+localCompliance[i]*.35f));
            }
            UpdateDrives();
        }
        // Manual limp or permanent encounter knockout; neither changes collision or velocity.
        public void Fall(){ fallen=true;driveBlend=0;ClearReactionDrives(); UpdateDrives(); }
        public void BeginPoseHandoff(bool fromLimp=false){
            if(Condition&&Condition.Incapacitated){Fall();return;}
            fallen=false;ClearReactionDrives();driveBlend=fromLimp?.20f:.42f;driveRampRate=fromLimp?2.8f:4.0f;
            if(balance!=null)balance.ResetTransientState();
            UpdateDrives();
        }
        public void ResumeMuscles(){
            if(Condition&&Condition.Incapacitated){Fall();return;}
            if(fallen){BeginPoseHandoff(true);return;}
            ClearReactionDrives();if(balance!=null)balance.ResetTransientState();UpdateDrives();
        }
        void OnDestroy(){if(footMaterial)Destroy(footMaterial);if(bodyMaterial)Destroy(bodyMaterial);}
        public void Impact(Rigidbody limb, Vector3 point, Vector3 impulse){
            if(limb==null || limb.GetComponentInParent<EuphoriaRig>()!=this||limb.isKinematic||float.IsNaN(point.sqrMagnitude)||float.IsInfinity(point.sqrMagnitude)||float.IsNaN(impulse.sqrMagnitude)||float.IsInfinity(impulse.sqrMagnitude)) return;
            // Bound explicit scripted impulses; ordinary solver contacts already carry their physical momentum.
            impulse=Vector3.ClampMagnitude(impulse,Mathf.Min(45f,limb.mass*8f));
            point=limb.worldCenterOfMass+Vector3.ClampMagnitude(point-limb.worldCenterOfMass,.55f);
            if(balance != null) balance.NotifyImpact(limb,point,impulse);
            if(Condition!=null) Condition.RegisterImpact(limb,point,impulse.magnitude);
            limb.AddForceAtPosition(impulse,point,ForceMode.Impulse);
        }
    }
}
