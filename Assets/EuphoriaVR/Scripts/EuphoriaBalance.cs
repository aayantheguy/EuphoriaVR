using UnityEngine;
using System.Collections.Generic;

namespace EuphoriaVR {
    // Active ragdoll: bounded force-based stance and recovery assistance, no Animator or pose teleportation.
    // Foot trajectories are generated at runtime from the capture point and terrain.
    public sealed class EuphoriaBalance : MonoBehaviour {
        public string State {get; private set;} = "Initializing";
        public float CaptureMargin=.10f, MaxStep=.43f, StepHeight=.15f;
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
        float assistWeight, recoveryAssistWeight, assistBlockedUntil;
        float lastRecoveryContact=-100f,recoveryStableTime;
        public bool Recovering=>recoveryStart>=0;
        public bool StandingAssist {get;set;}=true;
        public float AssistWeight=>assistWeight;
        Rigidbody reflexBody;
        Vector3 reflexLocalPoint, reflexDirection;
        float guardUntil, guardStarts, guardWeight, recoilUntil, recoilStrength, nextWarningAt;
        float lastStepSide, filteredSupportError;
        readonly float[] woundBlend=new float[2];
        readonly Vector3[] woundTargets=new Vector3[2];
        int primaryCover=-1; Rigidbody coverBody;
        readonly bool[] woundReachable=new bool[2];
        public int CoveringHands {get;private set;}
        Vector3 reflexDirection3D;
        public bool Guarding => guardWeight>.15f;
        public float ReflexWeight => guardWeight;
        int swing=-1;
        float elapsed, duration;
        float nextShift, shiftUntil, shiftSide;
        bool downedPoseActive; float recoveryStart=-1,retryAt; public bool AutoGetUp=true;
        Vector3 stepStart,stepEnd;
        bool wasGrounded;
        sealed class Muscle {
            public ConfigurableJoint j;
            public Quaternion rest, basis, frameCorrection;
            Quaternion previousTarget=Quaternion.identity;
            public Muscle(Rigidbody body){
                j=body.GetComponent<ConfigurableJoint>();
                rest=Quaternion.Inverse(j.connectedBody.rotation)*body.rotation;
                Vector3 x=j.axis.normalized, z=Vector3.Cross(x,j.secondaryAxis).normalized;
                basis=Quaternion.LookRotation(z,Vector3.Cross(z,x));
                Vector3 reference=body.name.Contains("Thigh")||body.name.Contains("Shin")||body.name.Contains("Foot")?Vector3.right:Vector3.forward;
                frameCorrection=Quaternion.Inverse(Along(body.rotation*Vector3.up,reference))*body.rotation;
            }
            public void Aim(Quaternion world){
                Quaternion relative=Quaternion.Inverse(j.connectedBody.rotation)*world*frameCorrection;
                var desired=Quaternion.Inverse(basis)*Quaternion.Inverse(relative)*rest*basis;
                // Torque target slew limit reduces snapping between reflexes and balance modes.
                previousTarget=Quaternion.RotateTowards(previousTarget,desired,900f*Time.fixedDeltaTime);
                j.targetRotation=previousTarget;
            }
            public void Rest(){previousTarget=Quaternion.RotateTowards(previousTarget,Quaternion.identity,720f*Time.fixedDeltaTime);j.targetRotation=previousTarget;}
        }
        sealed class Leg {
            public Rigidbody upper,lower,foot;
            public EuphoriaFootContact contact;
            public Vector3 ankleLocal,hipLocal,plant,soleNormal=Vector3.up;
            public float a,b,side;
            public bool wasContact;
            public Vector3 Ankle=>foot.transform.TransformPoint(ankleLocal);
        }
        sealed class Arm {
            public Rigidbody upper,lower,hand;
            public Vector3 shoulderLocal; public EuphoriaFootContact contact;
            public float a,b,side;
        }
        Rigidbody Body(string n)=>transform.Find(n).GetComponent<Rigidbody>();
        public void Initialize(EuphoriaRig owner){
            rig=owner; initialStepTime=Time.time+.30f; pelvis=owner.pelvis; chest=Body("Chest"); head=Body("Head");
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
                leg.plant=leg.Ankle; legs[i]=leg;
                u=Body(s+"Upper Arm"); l=Body(s+"Forearm"); f=Body(s+"Hand"); uj=muscles[u].j; lj=muscles[l].j; fj=muscles[f].j;
                arms[i]=new Arm{upper=u,lower=l,hand=f,side=leg.side,shoulderLocal=uj.connectedAnchor,contact=f.gameObject.AddComponent<EuphoriaFootContact>(),
                    a=Vector3.Distance(u.transform.TransformPoint(uj.anchor),l.transform.TransformPoint(lj.anchor)),
                    b=Vector3.Distance(l.transform.TransformPoint(lj.anchor),f.transform.TransformPoint(fj.anchor))};
            }
        }
        public void ResetTransientState(){
            swing=-1; downTime=0; recoveryStart=-1;retryAt=0; airTime=0; landing=0; airborneDownSpeed=0;
            threat=0; lastImpact=Vector3.zero; filteredVelocity=Vector3.zero;assistWeight=0;recoveryAssistWeight=0;assistBlockedUntil=0;lastRecoveryContact=-100f;recoveryStableTime=0;initialStepTime=Time.time+.30f;
            wasGrounded=false; downedPoseActive=false; nextStepAt=initialStepTime; resumePending=true;
            Vector3 heading=Flat(pelvis.transform.forward);if(heading.sqrMagnitude>.01f){forward=heading.normalized;right=Vector3.Cross(Vector3.up,forward);}
            primaryCover=-1;coverBody=null;CoveringHands=0;woundBlend[0]=woundBlend[1]=0;
            reflexBody=null; reflexLocalPoint=reflexDirection=Vector3.zero;
            guardUntil=guardStarts=guardWeight=recoilUntil=recoilStrength=nextWarningAt=0;lastStepSide=0;filteredSupportError=0;reflexDirection3D=Vector3.zero;rig.SetReflexCompliance(0);
        }
        public void NotifyImpact(Rigidbody body,Vector3 point,Vector3 impulse){
            lastImpact=Vector3.ClampMagnitude(impulse,14);if(impulse.magnitude>3){recoveryStart=-1;retryAt=Time.time+2f;assistBlockedUntil=Time.time+Mathf.Lerp(.30f,1.05f,Mathf.Clamp01(impulse.magnitude/12f));assistWeight=0;recoveryAssistWeight=0;}
            threat=Mathf.Max(threat,Mathf.Clamp01(impulse.magnitude/8f));
            if(!body || rig.fallen)return;
            reflexBody=body; reflexLocalPoint=body.transform.InverseTransformPoint(point);
            reflexDirection=Flat(impulse).normalized;reflexDirection3D=impulse.normalized;
            recoilStrength=Mathf.Clamp01(impulse.magnitude/9f);rig.SetReflexCompliance(recoilStrength);
            recoilUntil=Time.time+.16f+recoilStrength*.12f;
            guardStarts=Time.time+.045f;
            guardUntil=Mathf.Max(guardUntil,Time.time+.50f+recoilStrength*.70f);
            nextWarningAt=Time.time+.18f;
        }
        // A predicted contact is a warning only: no impact, damage, or balance impulse.
        public void WarnIncoming(Rigidbody body,Vector3 point,Vector3 incoming){
            if(!body || rig==null || rig.fallen || (rig.Condition!=null && rig.Condition.Incapacitated) || Time.time<nextWarningAt || Time.time<recoilUntil)return;
            Vector3 towardHand=-incoming.normalized;
            if(Vector3.Dot(chest.transform.forward,towardHand)<.15f)return;
            nextWarningAt=Time.time+.22f;
            reflexBody=body; reflexLocalPoint=body.transform.InverseTransformPoint(point);
            if(Time.time>=guardUntil)guardStarts=Time.time+.06f;
            guardUntil=Mathf.Max(guardUntil,Time.time+.32f);
        }
        void ReflexGuard(Arm a,Vector3 fallback,float amount){
            Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);
            Vector3 front=chest.transform.forward, side=chest.transform.right, up=chest.transform.up;
            Vector3 center=chest.worldCenterOfMass;
            Vector3 target=reflexBody?reflexBody.transform.TransformPoint(reflexLocalPoint):center;
            bool ownArm=reflexBody==a.upper || reflexBody==a.lower || reflexBody==a.hand;
            // Keep a reachable protective space in front of the torso, not inside its collider.
            float height=Mathf.Clamp(Vector3.Dot(target-center,up),-.22f,.29f);
            float lateral=Mathf.Clamp(Vector3.Dot(target-center,side),-.17f,.17f);
            Vector3 guard=center+up*height+front*.26f+side*(lateral*.65f+a.side*.10f);
            if(ownArm)guard=center+up*.12f+front*.24f+side*a.side*.18f;
            Vector3 relaxed=shoulder+fallback.normalized*(a.a+a.b-.035f);
            ArmReach(a,Vector3.Lerp(relaxed,guard,amount),side*a.side-up*.3f,front);
        }
        static Vector3 Flat(Vector3 v)=>Vector3.ProjectOnPlane(v,Vector3.up);
        bool Terrain(Vector3 p,out RaycastHit best){
            best=default; float distance=float.PositiveInfinity;
            int count=Physics.RaycastNonAlloc(p+Vector3.up*.18f,Vector3.down,rayBuffer,2.1f,terrainMask,QueryTriggerInteraction.Ignore);
            var hits=rayBuffer;
            if(count==rayBuffer.Length)return false;
            for(int i=0;i<count;i++){
                var h=hits[i];
                if(h.normal.y<.55f || h.distance>=distance) continue;
                best=h; distance=h.distance;
            }
            return distance<float.PositiveInfinity;
        }
        Vector3 GroundAnkle(Vector3 p){if(Terrain(p,out var h))p.y=h.point.y+EuphoriaRig.AnkleAboveGround; return p;}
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
        void LegAim(Leg l,Vector3 target){
            Vector3 hip=pelvis.transform.TransformPoint(l.hipLocal), ankle=target;
            Vector3 bodyFront=pelvis.transform.forward;Vector3 bodyRight=pelvis.transform.right;
            Vector3 kneePole=Vector3.ProjectOnPlane(bodyFront,ankle-hip);
            if(kneePole.sqrMagnitude<.01f)kneePole=Vector3.ProjectOnPlane(forward,ankle-hip);
            Vector3 knee=Bend(hip,ref ankle,l.a,l.b,kneePole);
            // Primitive segments use local +Y from proximal toward distal anchor.
            muscles[l.upper].Aim(Along(knee-hip,bodyRight));
            muscles[l.lower].Aim(Along(ankle-knee,bodyRight));
            Vector3 groundForward=Vector3.ProjectOnPlane(forward,l.soleNormal).normalized;
            if(groundForward.sqrMagnitude<.001f)groundForward=forward;
            muscles[l.foot].Aim(Along(groundForward,right));
        }
        Vector3 campaignTarget;int campaignArm=-1;float campaignExtension;bool campaignHostile;
        public void SetCampaignCombat(Vector3 target,int arm,float extension,bool hostile){campaignTarget=target;campaignArm=arm;campaignExtension=Mathf.Clamp(extension,-.35f,1f);campaignHostile=hostile;}
        void ArmAim(Arm a,Vector3 direction){
            Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);
            ArmReach(a,shoulder+direction.normalized*(a.a+a.b-.035f),right*a.side-Vector3.up*.4f,forward);
        }
        void ArmReach(Arm a,Vector3 target,Vector3 pole,Vector3 reference){
            Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal), end=target;
            Vector3 elbow=Bend(shoulder,ref end,a.a,a.b,pole);
            muscles[a.upper].Aim(Along(elbow-shoulder,reference));
            muscles[a.lower].Aim(Along(end-elbow,reference));
            muscles[a.hand].Aim(Along(end-elbow,reference));
        }
        // Choose reachable hands from the live contact location. No teleportation or attachments.
        void PlanWoundCover(bool allowed,bool downed){
            var c=rig.Condition;var body=c?c.AffectedBody:null;
            bool active=allowed&&c&&c.NeedsProtection&&rig.GrabCount==0;
            if(body!=coverBody){primaryCover=-1;coverBody=body;woundBlend[0]=woundBlend[1]=0;}
            int best=-1;float bestScore=float.PositiveInfinity;int reachable=0;
            for(int i=0;i<2;i++){
                var a=arms[i];Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);
                bool own=body==a.upper||body==a.lower||body==a.hand;
                Vector3 point=active?c.GuardPoint:shoulder;
                Vector3 normal=active?c.GuardNormal:forward;
                if(normal.sqrMagnitude<.001f)normal=forward;
                Vector3 offset=Vector3.ProjectOnPlane(chest.transform.right,normal);
                if(offset.sqrMagnitude>.001f)offset=offset.normalized*a.side*.045f;
                // Wrist remains outside the surface; palm lies toward the original contact.
                Vector3 target=point+normal*.085f+offset;
                float dist=Vector3.Distance(shoulder,target);
                bool valid=active&&!own&&dist<a.a+a.b+.025f&&(!a.contact.Grounded||downed);
                woundReachable[i]=valid;
                if(valid)woundTargets[i]=target;
                if(valid){reachable|=1<<i;float score=dist-(primaryCover==i?.07f:0);if(score<bestScore){bestScore=score;best=i;}}
            }
            primaryCover=best;bool two=reachable==3&&(c.Severity>.48f||downed&&c.Severity>.26f);
            CoveringHands=0;
            for(int i=0;i<2;i++){
                float desired=best>=0&&(i==best||two)?Mathf.Lerp(.62f,1f,Mathf.Clamp01(c.Severity*1.5f)):0;
                woundBlend[i]=Mathf.MoveTowards(woundBlend[i],desired,Time.fixedDeltaTime*(desired>woundBlend[i]?5f:8f));
                if(desired>0&&woundBlend[i]>.15f)CoveringHands++;
            }
        }
        bool Cover(Arm a,Vector3 fallback){
            int i=a==arms[0]?0:1;if(woundBlend[i]<.015f||!coverBody||coverBody==a.upper||coverBody==a.lower||coverBody==a.hand)return false;
            if(!woundReachable[i]&&woundBlend[i]<.08f)return false;
            Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);
            Vector3 rest=shoulder+fallback.normalized*(a.a+a.b-.045f);
            Vector3 end=Vector3.Lerp(rest,woundTargets[i],woundBlend[i]);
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
        float StandAssist(float mass,Vector3 com,Vector3 velocity,float tilt,bool left,bool rightFoot){
            bool leftNear=NearSole(legs[0],out var lf),rightNear=NearSole(legs[1],out var rf);
            bool leftSupport=!rig.LegCaptured(0)&&(left||leftNear),rightSupport=!rig.LegCaptured(1)&&(rightFoot||rightNear);
            // At least one foot must be close to fixed ground, and the pelvis must already be upright enough.
            bool floor=Terrain(pelvis.position,out var ground)&&!ground.rigidbody;
            float height=floor?pelvis.position.y-ground.point.y:0;
            bool eligible=StandingAssist&&floor&&(leftSupport||rightSupport)&&rig.GrabCount==0&&Time.time>=assistBlockedUntil&&
                tilt<48f&&height>.60f&&height<1.14f&&velocity.y> -1.45f&&Flat(velocity).magnitude<1.45f&&rig.Condition.Severity<.40f;
            assistWeight=Mathf.MoveTowards(assistWeight,eligible?1f:0f,Time.fixedDeltaTime*(eligible?9f:15f));
            if(!eligible||assistWeight<.001f)return 0;
            float strength=Mathf.Clamp01(rig.EffectiveStrength/.82f);
            float weight=assistWeight*strength*.85f;
            // Feed-forward body weight + damped vertical correction. The feet still collide normally.
            float acceleration=Mathf.Clamp(Mathf.Abs(Physics.gravity.y)+(.96f-height)*28f-pelvis.linearVelocity.y*9f,0f,15f);
            Vector3 lift=Vector3.up*(mass*acceleration*weight);
            pelvis.AddForce(lift*.65f,ForceMode.Force);chest.AddForce(lift*.35f,ForceMode.Force);
            Vector3 support=leftSupport&&rightSupport?(legs[0].Ankle+legs[1].Ankle)*.5f:leftSupport?legs[0].Ankle:legs[1].Ankle;
            Vector3 delta=Flat(support+forward*.045f-com);
            Vector3 horizontal=Vector3.ClampMagnitude(delta*14f-Flat(velocity)*5f,3.8f);
            pelvis.AddForce(horizontal*mass*weight,ForceMode.Force);
            Vector3 axis=Vector3.Cross(pelvis.rotation*Vector3.up,Vector3.up);
            pelvis.AddTorque(Vector3.ClampMagnitude(axis*260f-Vector3.ProjectOnPlane(pelvis.angularVelocity,Vector3.up)*44f,155f)*weight,ForceMode.Force);
            Vector3 upperAxis=Vector3.Cross(chest.rotation*Vector3.up,Vector3.up);
            chest.AddTorque(Vector3.ClampMagnitude(upperAxis*120f-Vector3.ProjectOnPlane(chest.angularVelocity,Vector3.up)*18f,65f)*weight,ForceMode.Force);
            return weight;
        }
        void RiseAssist(float age,bool contact){
            if(contact)lastRecoveryContact=Time.time;
            if(!StandingAssist||Time.time-lastRecoveryContact>.24f||rig.GrabCount>0||!Terrain(pelvis.position,out var ground)||ground.rigidbody){recoveryAssistWeight=0;return;}
            float height=pelvis.position.y-ground.point.y;
            if(height<-.03f||height>1.1f){recoveryAssistWeight=0;return;}
            recoveryAssistWeight=Mathf.MoveTowards(recoveryAssistWeight,1f,Time.fixedDeltaTime*2.2f);
            float scale=recoveryAssistWeight*Mathf.Clamp01(rig.EffectiveStrength/.82f);
            // First roll and plant, then extend toward a crouch, then stand. No instantaneous pose reset.
            float target=Mathf.Lerp(.42f,.96f,Mathf.SmoothStep(0f,1f,Mathf.Clamp01((age-.40f)/1.9f)));
            float a=Mathf.Clamp(Mathf.Abs(Physics.gravity.y)+(target-height)*26f-pelvis.linearVelocity.y*9f,0f,17f);
            float lift=age<.4f?.18f:Mathf.Lerp(.25f,1f,Mathf.SmoothStep(0,1,Mathf.Clamp01((age-.4f)/.85f)));
            int planted=SupportedFeet+(arms[0].contact.Grounded?1:0)+(arms[1].contact.Grounded?1:0);
            if(planted==0)lift*=.25f;
            Vector3 force=Vector3.up*rig.TotalMass*a*scale*lift;
            pelvis.AddForce(force*.72f,ForceMode.Force);chest.AddForce(force*.28f,ForceMode.Force);
            Vector3 up=Vector3.Cross(pelvis.rotation*Vector3.up,Vector3.up);
            // Cross product vanishes when exactly inverted; use a deterministic roll axis in that case.
            if(up.sqrMagnitude<.0025f&&Vector3.Dot(pelvis.rotation*Vector3.up,Vector3.up)<0)up=right;
            pelvis.AddTorque(Vector3.ClampMagnitude(up*220f-Vector3.ProjectOnPlane(pelvis.angularVelocity,Vector3.up)*32f,125f)*scale,ForceMode.Force);
            Vector3 upper=Vector3.Cross(chest.rotation*Vector3.up,Vector3.up);
            chest.AddTorque(Vector3.ClampMagnitude(upper*135f-chest.angularVelocity*14f,75f)*scale,ForceMode.Force);
        }
        bool TryRise(bool contact,float tilt){
            if(!AutoGetUp||rig.GrabCount>0||rig.Condition.Incapacitated||rig.Condition.Severity>.5f||Time.time<retryAt||Flat(filteredVelocity).magnitude>2.3f||(recoveryStart<0&&(downTime<.85f||!contact||filteredVelocity.magnitude>1.6f))){recoveryStart=-1;recoveryAssistWeight=0;recoveryStableTime=0;return false;}
            if(recoveryStart<0){recoveryStart=Time.time;lastRecoveryContact=Time.time;recoveryStableTime=0;}
            float age=Time.time-recoveryStart;if(age>6f){recoveryStart=-1;recoveryAssistWeight=0;recoveryStableTime=0;retryAt=Time.time+1.5f;return false;}
            RiseAssist(age,contact);
            Vector3 center=pelvis.position;Vector3 front=forward;
            float plantBlend=Mathf.SmoothStep(0,1,Mathf.Clamp01((age-.2f)/.65f));
            foreach(var l in legs){Vector3 goal=center+right*l.side*.19f-front*.12f;goal=GroundAnkle(goal);goal=Vector3.Lerp(l.Ankle,goal,plantBlend);LegAim(l,goal);
                if(l.contact.Grounded){Vector3 hip=pelvis.transform.TransformPoint(l.hipLocal),ankle=l.Ankle;Vector3 sep=hip-ankle;float len=sep.magnitude;
                    if(len>.16f){Vector3 axis=sep/len;float force=Mathf.Clamp((.82f-len)*1500f-Vector3.Dot(pelvis.GetPointVelocity(hip)-l.foot.GetPointVelocity(ankle),axis)*105f,0,460f)*Mathf.Clamp01(rig.EffectiveStrength/.82f)*(1f-.70f*recoveryAssistWeight);
                        pelvis.AddForceAtPosition(axis*force,hip);l.foot.AddForceAtPosition(-axis*force,ankle);}}
            }
            foreach(var a in arms){Vector3 goal=GroundAnkle(chest.position+right*a.side*.24f+front*.18f);
                if(age>1.45f&&SupportedFeet>0&&tilt<40f){Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);goal=Vector3.Lerp(goal,shoulder-Vector3.up*.30f+front*.15f,Mathf.SmoothStep(0,1,Mathf.Clamp01((age-1.45f)/.7f)));}
                ArmReach(a,goal,right*a.side-Vector3.up*.25f,front);
                if(a.contact.Grounded){Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);Vector3 sep=shoulder-a.hand.position;float len=sep.magnitude;if(len>.10f){Vector3 force=sep.normalized*Mathf.Clamp((.46f-len)*420f,0,110f)*rig.EffectiveStrength;chest.AddForceAtPosition(force,shoulder);a.hand.AddForce(-force);}}}
            Vector3 torque=Vector3.ClampMagnitude(Vector3.Cross(pelvis.rotation*Vector3.up,Vector3.up)*100f-pelvis.angularVelocity*12f,65f)*rig.EffectiveStrength;
            int supports=SupportedFeet+(arms[0].contact.Grounded?1:0)+(arms[1].contact.Grounded?1:0);
            if(supports>0)pelvis.AddTorque(torque*(1f-.65f*recoveryAssistWeight));
            muscles[chest].Aim(Along(Vector3.up+front*.25f,front));muscles[head].Aim(Along(Vector3.up,front));
            State=supports==0?"Recovery / planting hands and feet":"Recovery / pushing upright";return true;
        }
        void BeginStep(int i,Vector3 desired,float speed){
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
            l.soleNormal=hit.normal;lastStepSide=l.side;swing=i; RecoverySteps++; stepStart=l.Ankle; stepEnd=target; elapsed=0;
            duration=Mathf.Clamp(StepTime-speed*.045f,.17f,.38f);
        }
        void FixedUpdate(){
            if(rig==null)return;
            float dt=Time.fixedDeltaTime;
            if(rig.fallen || rig.EffectiveStrength<.025f){assistWeight=recoveryAssistWeight=0;rig.SetReflexCompliance(0);State="Limp"; if(!resumePending)ResetTransientState(); SupportedFeet=0;SupportError=0;return;}
            if(resumePending){foreach(var l in legs){l.plant=l.Ankle;l.wasContact=l.contact.Grounded;}resumePending=false;}
            // Use full body mass-weighted center and velocity, not a fixed spawn anchor.
            Vector3 com=Vector3.zero,v=Vector3.zero; float mass=0;
            foreach(var b in bodies){com+=b.worldCenterOfMass*b.mass;v+=b.linearVelocity*b.mass;mass+=b.mass;}
            if(mass<.01f)return;com/=mass; v/=mass;
            filteredVelocity=Vector3.Lerp(filteredVelocity,v,1-Mathf.Exp(-dt*16));
            bool leftCaptured=rig.LegCaptured(0),rightCaptured=rig.LegCaptured(1);
            bool left=legs[0].contact.Grounded,rightFoot=legs[1].contact.Grounded, grounded=left||rightFoot;
            // Keep genuine contacts for airborne detection, but do not treat a controlled leg as a reliable stance foot.
            if(swing>=0&&rig.LegCaptured(swing)){legs[swing].plant=legs[swing].Ankle;swing=-1;nextStepAt=Time.time+.12f;}
            SupportedFeet=(left?1:0)+(rightFoot?1:0);
            float tilt=Vector3.Angle(pelvis.rotation*Vector3.up,Vector3.up);
            Vector3 f=Flat(pelvis.rotation*Vector3.forward); if(f.sqrMagnitude>.05f){forward=Vector3.Slerp(forward,f.normalized,dt*4).normalized;right=Vector3.Cross(Vector3.up,forward).normalized;}
            if(!grounded){airTime+=dt; airborneDownSpeed=Mathf.Max(airborneDownSpeed,-v.y);} else {if(!wasGrounded && airTime>.06f)landing=Mathf.Clamp01(airborneDownSpeed/2f+.25f);airTime=0;airborneDownSpeed=0;}
            float desiredGuard=Time.time>=guardStarts && Time.time<guardUntil && reflexBody?1f:0f;
            guardWeight=Mathf.MoveTowards(guardWeight,desiredGuard,dt*(desiredGuard>guardWeight?8f:3.5f));
            wasGrounded=grounded; landing=Mathf.MoveTowards(landing,0,dt*2.5f); threat=Mathf.MoveTowards(threat,0,dt*1.4f);
            // Ground proximity and body contact are separate from upright foot support.
            bool nearFloor=Terrain(pelvis.position,out var floor) && pelvis.position.y-floor.point.y>=-.03f && pelvis.position.y-floor.point.y<.58f;
            bool torsoNearFloor=Terrain(chest.position,out var chestFloor) && chest.position.y-chestFloor.point.y>=-.03f && chest.position.y-chestFloor.point.y<.38f;
            if((nearFloor || torsoNearFloor) && (tilt>50 || pelvisSupport.Grounded || chestSupport.Grounded || (nearFloor&&grounded&&Mathf.Abs(v.y)<.6f) || (rig.Condition!=null && rig.Condition.Incapacitated)))downTime+=dt; else downTime=Mathf.Max(0,downTime-dt*2);
            // Maintain recovery until a stable upright pose, rather than losing the state when the pelvis rises.
            bool bodySupported=pelvisSupport.Grounded||chestSupport.Grounded||grounded||arms[0].contact.Grounded||arms[1].contact.Grounded;
            if(recoveryStart>=0){
                bool upright=grounded&&tilt<32f&&Terrain(pelvis.position,out var standFloor)&&pelvis.position.y-standFloor.point.y>.80f&&Mathf.Abs(v.y)<.65f;
                recoveryStableTime=upright?recoveryStableTime+dt:0;
                if(recoveryStableTime>.22f){recoveryStart=-1;recoveryAssistWeight=0;downTime=0;recoveryStableTime=0;downedPoseActive=false;nextStepAt=Time.time+.30f;foreach(var l in legs){l.plant=l.Ankle;l.wasContact=l.contact.Grounded;}}
            }
            if(downTime>.25f||recoveryStart>=0){
                assistWeight=0;rig.SetReflexCompliance(0);SupportError=0;swing=-1;
                if(TryRise(bodySupported,tilt)){PlanWoundCover(false,false);return;}
                if(downTime>.25f){DownedPose(bodySupported);return;}
            }
            downedPoseActive=false;recoveryAssistWeight=0;
            if(rig.Condition!=null && rig.Condition.Incapacitated){
                // Stop upright assistance and stepping. Reduced drive strength allows gravity to collapse the rig.
                assistWeight=0;rig.SetReflexCompliance(0);SupportError=0;swing=-1;State="Overwhelmed / collapsing";
                foreach(var m in muscles.Values)m.Rest();
                foreach(var l in legs){
                    Vector3 hip=pelvis.transform.TransformPoint(l.hipLocal);
                    LegAim(l,hip-Vector3.up*.44f+forward*.13f+right*l.side*.12f);
                }
                PlanWoundCover(false,false);foreach(var a in arms)ArmAim(a,forward+right*a.side*.4f-Vector3.up*.6f);
                return;
            }
            bool leftStance=left&&!leftCaptured,rightStance=rightFoot&&!rightCaptured;
            bool hasStance=leftStance||rightStance;
            float assistance=StandAssist(mass,com,v,tilt,left,rightFoot);
            Vector3 support=leftStance&&rightStance?(legs[0].Ankle+legs[1].Ankle)*.5f:leftStance?legs[0].Ankle:rightStance?legs[1].Ankle:(legs[0].Ankle+legs[1].Ankle)*.5f;
            float h=Mathf.Clamp(com.y-support.y,.35f,1.3f);
            Vector3 capture=Flat(com)+Flat(filteredVelocity)*Mathf.Sqrt(h/9.81f);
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
            bool unstable=SupportError>CaptureMargin+(assistance>.4f?.055f:0f) || speed>(assistance>.4f?.72f:.48f) || tilt>(assistance>.4f?23f:17f);
            Vector3 pursuit=Flat(campaignTarget-pelvis.position);
            if(campaignHostile&&hasStance&&rig.GrabCount==0&&tilt<28f&&pursuit.sqrMagnitude>.08f){
                float yaw=Vector3.SignedAngle(forward,pursuit.normalized,Vector3.up)*Mathf.Deg2Rad;
                float turn=Mathf.Clamp(yaw*65f-pelvis.angularVelocity.y*20f,-42f,42f)*rig.EffectiveStrength;
                pelvis.AddTorque(Vector3.up*turn,ForceMode.Force);
            }
            bool advance=campaignHostile&&rig.GrabCount==0&&!unstable&&tilt<20&&guardWeight<.2f&&pursuit.magnitude>.78f&&pursuit.magnitude<4f;
            if(hasStance&&swing<0&&advance&&Time.time>=Mathf.Max(nextStepAt,initialStepTime)){
                int i=leftStance&&rightStance?(lastStepSide>0?0:1):leftStance?1:0;
                if(!rig.LegCaptured(i))BeginStep(i,Flat(pelvis.position)+pursuit.normalized*.24f+right*legs[i].side*.16f,.25f);
            }
            if(hasStance && swing<0 && unstable && Time.time>=Mathf.Max(nextStepAt,initialStepTime)){
                int i=left&&!rightFoot?1:rightFoot&&!left?0:Mathf.Abs(Vector3.Dot(error,right))>.065f?(Vector3.Dot(error,right)>=0?1:0):(lastStepSide>0?0:1);
                // Never ask the captured leg to step against the player's grips.
                if(rig.LegCaptured(i))i=1-i;
                bool otherSupports=i==0?rightStance:leftStance;
                if(!rig.LegCaptured(i)&&otherSupports)BeginStep(i,capture+right*legs[i].side*.12f,speed);
            }
            for(int i=0;i<2;i++){
                Leg l=legs[i]; bool contact=l.contact.Grounded;
                if(rig.LegCaptured(i)){l.plant=l.Ankle;l.wasContact=false;LegAim(l,l.Ankle);continue;}
                if(i==swing){
                    elapsed+=dt; float t=Mathf.Clamp01(elapsed/duration);
                    Vector3 target=Vector3.Lerp(stepStart,stepEnd,t*t*(3-2*t))+Vector3.up*Mathf.Sin(t*Mathf.PI)*StepHeight;
                    LegAim(l,target);
                    if((t>.65f && contact && Vector3.Distance(l.Ankle,stepEnd)<.16f) || elapsed>=duration+.15f){
                        l.plant=contact?l.Ankle:stepEnd;swing=-1;nextStepAt=Time.time+.09f;
                    }
                }else{
                    if(contact){
                        l.soleNormal=Vector3.Slerp(l.soleNormal,l.contact.Normal,dt*12);
                        // Hold a planted target; re-anchor only after substantial actual slip.
                        if(!l.wasContact || Vector3.Distance(l.plant,l.Ankle)>.18f)l.plant=l.Ankle;
                    }else if(swing<0) l.plant=GroundAnkle(pelvis.transform.TransformPoint(l.hipLocal)+Flat(filteredVelocity)*.12f);
                    // Landing compliance is applied to stance effort, not by lifting planted targets.
                    LegAim(l,l.plant);
                }
                l.wasContact=contact;
            }
            // Ground-supported internal torque couple; never pin pelvis to its spawn point.
            if(grounded){
                // Ground-contact-only internal leg extension: equal and opposite forces, no root spring to world.
                // Reduced effort on landing allows a soft knee compression instead of an upward kick.
                for(int i=0;i<2;i++){
                    var l=legs[i];if(i==swing || !l.contact.Grounded)continue;
                    Vector3 hip=pelvis.transform.TransformPoint(l.hipLocal), ankle=l.Ankle;
                    Vector3 separation=hip-ankle;float length=separation.magnitude;
                    if(length<.20f)continue;
                    Vector3 axisLeg=separation/length;
                    float rate=Vector3.Dot(pelvis.GetPointVelocity(hip)-l.foot.GetPointVelocity(ankle),axisLeg);
                    float rest=(l.a+l.b)*(.975f-.10f*landing);
                    float supportWeight=0;for(int k=0;k<2;k++)if(k!=swing&&legs[k].contact.Grounded)supportWeight+=Mathf.Lerp(1f,.22f,rig.LegCompliance(k));
                    float load=mass*Mathf.Abs(Physics.gravity.y)/Mathf.Max(1f,supportWeight);
                    float strengthScale=Mathf.Clamp01(rig.EffectiveStrength/.82f)*(rig.GrabCount>0?.85f:1f)*Mathf.Lerp(1f,.22f,rig.LegCompliance(i));
                    float effort=Mathf.Clamp(load*.94f+(rest-length)*1800f-rate*150f,0,load*1.85f)*strengthScale;
                    effort*=Mathf.Lerp(.70f,1f,Mathf.Clamp01(Vector3.Dot(axisLeg,Vector3.up)));
                    Vector3 force=axisLeg*effort*(1f-assistance);
                    pelvis.AddForceAtPosition(force,hip);l.foot.AddForceAtPosition(-force,ankle);
                }
                Vector3 axis=Vector3.Cross(pelvis.rotation*Vector3.up,Vector3.up);
                Vector3 torque=Vector3.ClampMagnitude(axis*150-Vector3.ProjectOnPlane(pelvis.angularVelocity,Vector3.up)*22,105)*rig.EffectiveStrength;
                if(hasStance)pelvis.AddTorque(torque*(rig.SingleLegGrip?.72f:1f)*(1f-assistance),ForceMode.Force);
                // Let contact friction resist the pelvis torque rather than twisting a tiny planted foot.
                Vector3 horizontal=Vector3.ClampMagnitude(-error*mass*9f-Flat(filteredVelocity)*mass*2.2f,mass*2.4f)*Mathf.Clamp01(rig.EffectiveStrength/.82f);
                if(hasStance&&tilt<45 && error.magnitude<.45f){pelvis.AddForce(horizontal*(rig.SingleLegGrip?.5f:1f)*(1f-assistance),ForceMode.Force);}
            }
            // The upper body counter-leans against momentum, arms protect / reach toward the fall direction.
            Vector3 lean=Vector3.ClampMagnitude(-Flat(filteredVelocity)*.13f,.26f);
            float recoil=recoilUntil>Time.time?Mathf.Clamp01((recoilUntil-Time.time)/.20f)*recoilStrength:0;
            // Short-lived compliant target in the impact direction; actual displacement is from the impulse.
            rig.SetReflexCompliance(recoil);
            Vector3 give=Vector3.ClampMagnitude(reflexDirection3D*recoil*.15f,.15f);
            // Mild protective posture toward a lower-body contact, only when stance is reliable.
            if(!unstable&&grounded&&rig.Condition.NeedsProtection&&rig.Condition.AffectedBody){
                Vector3 wound=rig.Condition.GuardPoint;float lower=Mathf.Clamp01((chest.position.y-wound.y-.35f)*1.6f);
                Vector3 toward=Flat(wound-chest.position);give+=Vector3.ClampMagnitude(toward,.14f)*lower*rig.Condition.Severity;
            }
            muscles[chest].Aim(Along(Vector3.up+lean+give,forward));
            muscles[head].Aim(Along(Vector3.up+give*.65f,forward));
            bool brace=tilt>BraceTilt || airTime>.13f || error.magnitude>.34f || (threat>.75f && tilt>20f);
            Vector3 fallDir=error.sqrMagnitude>.005f?error.normalized:Flat(lastImpact).normalized;
            if(fallDir.sqrMagnitude<.01f)fallDir=forward;
            PlanWoundCover(!brace&&!unstable&&grounded&&guardWeight<.35f,false);
            foreach(var a in arms){
                Vector3 dir=brace?fallDir+right*a.side*.45f-Vector3.up*(tilt>35?.8f:.1f):unstable?right*a.side*.8f-Vector3.up*.65f-lean:Vector3.down+right*a.side*.3f;
                // Reach toward nearby scenery in the predicted fall direction, without attaching hands to it.
                Vector3? braceTarget=null;
                if(brace){Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);
                    float nearest=a.a+a.b;
                    int n=Physics.RaycastNonAlloc(shoulder,dir.normalized,rayBuffer,nearest,terrainMask,QueryTriggerInteraction.Ignore);
                    var hits=rayBuffer;
                    if(n==rayBuffer.Length)n=0;
                    for(int k=0;k<n;k++){var hit=hits[k];
                        if(hit.distance<nearest){dir=hit.point-shoulder;nearest=hit.distance;braceTarget=hit.point+hit.normal*.055f;}
                    }
                }
                if(!brace&&!unstable&&grounded&&guardWeight<.35f&&Cover(a,dir))continue;
                if(!brace&&(!unstable||Mathf.Abs(campaignExtension)>.1f)&&campaignHostile&&rig.GrabCount==0&&guardWeight<.30f&&rig.Condition.Severity<.65f){
                    Vector3 shoulder=chest.transform.TransformPoint(a.shoulderLocal);
                    Vector3 toward=Flat(campaignTarget-shoulder);
                    if(toward.sqrMagnitude<.01f)toward=forward;
                    toward.Normalize();
                    Vector3 guard=shoulder+toward*.24f+Vector3.up*.075f+right*a.side*.065f;
                    float extend=(a==arms[campaignArm==1?1:0])?campaignExtension:0;
                    Vector3 end=extend<0?guard+toward*extend*.35f+right*a.side*(-extend)*.12f:Vector3.Lerp(guard,campaignTarget,extend);
                    end=shoulder+Vector3.ClampMagnitude(end-shoulder,a.a+a.b-.025f);
                    ArmReach(a,end,right*a.side-Vector3.up*.4f,forward);
                }
                else if(!brace && guardWeight>.01f)ReflexGuard(a,dir,guardWeight);
                else if(!brace && rig.Condition!=null && rig.Condition.Severity>.30f)Guard(a,rig.Condition.Severity);
                else if(braceTarget.HasValue)ArmReach(a,braceTarget.Value,right*a.side-Vector3.up*.4f,forward);
                else ArmAim(a,dir);
            }
            State=rig.SingleLegGrip?"Single-leg grip / balancing":rig.GrabCount>0?"Held / balancing":!grounded?"Airborne / bracing":landing>.1f?"Landing recovery":swing>=0?"Procedural recovery step":brace?"Bracing":Guarding?"Protective reflex":CoveringHands>0?"Covering injury / "+CoveringHands+" hand(s)":recoil>.05f?"Recoil":unstable?"Balancing":"Standing";
        }
    }
}
