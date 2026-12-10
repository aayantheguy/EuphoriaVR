using UnityEngine;
using UnityEngine.XR;

namespace EuphoriaVR {
    // A force-driven palm with 14 articulated, contact-limited finger segments.
    // Controller poses remain independent of physics; no force is applied to the headset.
    [DefaultExecutionOrder(-40)]
    public sealed class EuphoriaPhysicalHand : MonoBehaviour {
        public XRNode node; public Transform target; public bool Ready, Suspended;public bool PoseFresh {get;set;}
        public Rigidbody Body {get;private set;}
        public float Grip {get;private set;} public float Trigger {get;private set;}
        public bool Available {get;private set;}
        public bool HasVisualPose=>Body&&placed&&gameObject.activeInHierarchy&&renderers!=null&&System.Array.Exists(renderers,r=>r&&r.enabled);
        public bool FistIntent=>PoseFresh&&Grip>.65f&&Trigger>.65f&&(!Grab||!Grab.Holding);
        float nextPunch,velocitySampleAt=-100;Vector3 incomingVelocity,previousIncoming;
        public Vector3 ImpactTravel {
            get {
                Vector3 v=Body?Body.linearVelocity:Vector3.zero;
                if(Time.time-velocitySampleAt<=.075f){if(incomingVelocity.sqrMagnitude>v.sqrMagnitude)v=incomingVelocity;if(previousIncoming.sqrMagnitude>v.sqrMagnitude)v=previousIncoming;}
                return Vector3.ClampMagnitude(v,9f);
            }
        }
        public bool ConsumePunch(float speed,float impulse,Vector3 toward,out float acceptedSpeed){
            acceptedSpeed=0;if(!Available||Suspended||!FistIntent||!Body||Body.isKinematic||Time.time<nextPunch||toward.sqrMagnitude<.0001f)return false;
            toward.Normalize();float incoming=Mathf.Max(0,Vector3.Dot(Body.linearVelocity,toward));if(Time.time-velocitySampleAt<=.075f)incoming=Mathf.Max(incoming,Mathf.Max(Vector3.Dot(incomingVelocity,toward),Vector3.Dot(previousIncoming,toward)));
            if(incoming<1.15f||impulse<.16f)return false;acceptedSpeed=Mathf.Clamp(Mathf.Max(Mathf.Min(speed,incoming+1f),incoming*.90f),0,9f);if(acceptedSpeed<1.25f)return false;
            nextPunch=Time.time+.19f;incomingVelocity=previousIncoming=Vector3.zero;return true;
        }
        public void PunchFeedback(float speed,bool blocked,float impulse=0){if(!Available||Suspended)return;nextHaptic=Time.unscaledTime+.11f;var device=InputDevices.GetDeviceAtXRNode(node);if(EuphoriaQuestPlayer.HapticsOn&&device.TryGetHapticCapabilities(out var cap)&&cap.supportsImpulse)device.SendHapticImpulse(0,Mathf.Lerp(.18f,.91f,Mathf.Clamp01(Mathf.InverseLerp(1.25f,8f,speed)*.76f+Mathf.InverseLerp(0,12f,impulse)*.24f)),blocked?.04f:Mathf.Lerp(.035f,.085f,Mathf.InverseLerp(1.25f,8f,speed)));}
        public void SetCampaignStyle(){
            if(campaignMaterial||renderers==null)return;var shader=Resources.Load<Shader>("CampaignSurface");if(!shader||!shader.isSupported)return;
            campaignMaterial=new Material(shader);Color tint=new Color(.89f,.62f,.45f);campaignMaterial.color=tint;campaignMaterial.SetFloat("_Glossiness",.18f);campaignMaterial.SetFloat("_FocusActor",1f);
            if(CampaignInkCast.Available){var skin=Resources.Load<Texture2D>("InkActors/PlayerHandSkin");var detail=Resources.Load<Texture2D>("InkActors/PlayerHand_Detail");if(skin){campaignMaterial.mainTexture=skin;campaignMaterial.color=Color.white;campaignMaterial.mainTextureScale=Vector2.one*2f;}if(detail){campaignMaterial.SetTexture("_SurfaceDetail",detail);campaignMaterial.SetFloat("_DetailStrength",.28f);}}
            foreach(var r in renderers)if(r)r.SetPropertyBlock(null);if(visualSkin)visualSkin.SetSurface(campaignMaterial,tint);
        }
        public Vector3 GrabPoint=>Body.position+Body.rotation*new Vector3(0,-.018f,.049f);
        public EuphoriaGrab Grab {get;set;}
        readonly Transform[,] bones=new Transform[5,3]; readonly Collider[,] colliders=new Collider[5,3];
        readonly float[] curl=new float[5],curlVelocity=new float[5]; readonly float[] length={.037f,.041f,.045f,.041f,.032f};
        readonly Collider[] query=new Collider[24]; readonly RaycastHit[] prediction=new RaycastHit[16];
        readonly float[] segmentScale={1f,.72f,.56f};
        Collider palm; Renderer[] renderers; PhysicsMaterial contact; Material campaignMaterial; EuphoriaHandSkin visualSkin; bool placed,lightMode,trackingPaused,hasGoal; float nextHaptic,farFor;Vector3 lastGoal,goalVelocity;
        static readonly Color Skin=new Color(.62f,.39f,.25f);
        public void Setup(Transform tracked,XRNode hand){
            target=tracked;node=hand;gameObject.layer=EuphoriaBodyProxy.Layer;
            Body=gameObject.AddComponent<Rigidbody>();Body.mass=.55f;Body.useGravity=false;
            Body.interpolation=RigidbodyInterpolation.Interpolate;Body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            Body.maxAngularVelocity=24;Body.maxDepenetrationVelocity=1.5f;Body.solverIterations=10;Body.solverVelocityIterations=4;
            contact=new PhysicsMaterial("Hand contact"){dynamicFriction=.55f,staticFriction=.65f,bounciness=0};
            var pc=gameObject.AddComponent<BoxCollider>();pc.center=new Vector3(0,0,.015f);pc.size=new Vector3(.080f,.031f,.081f);pc.sharedMaterial=contact;palm=pc;
            // Keep physics colliders; render a single continuous skinned surface.
            for(int f=0;f<5;f++)for(int j=0;j<Count(f);j++){
                var part=new GameObject((f==0?"Thumb":f==1?"Index":f==2?"Middle":f==3?"Ring":"Little")+" "+j);part.layer=gameObject.layer;
                part.transform.SetParent(transform,false);bones[f,j]=part.transform;
                float len=Len(f,j),rad=Radius(f,j);
                var capsule=part.AddComponent<CapsuleCollider>();capsule.direction=2;capsule.center=new Vector3(0,0,len*.5f);capsule.radius=rad;capsule.height=len+rad*1.65f;capsule.sharedMaterial=contact;colliders[f,j]=capsule;

            }
            for(int f=0;f<5;f++)Pose(f,0,true);
            visualSkin=gameObject.AddComponent<EuphoriaHandSkin>();
            var skinLengths=new float[5,3];var skinRadii=new float[5,3];
            for(int f=0;f<5;f++)for(int j=0;j<Count(f);j++){skinLengths[f,j]=Len(f,j);skinRadii[f,j]=Radius(f,j);}
            visualSkin.Build(bones,skinLengths,skinRadii,Side,Skin);
            renderers=GetComponentsInChildren<Renderer>();SetAvailable(false);
        }
        int Count(int f)=>f==0?2:3;
        float Len(int f,int j)=>length[f]*segmentScale[j];
        float Radius(int f,int j)=>(f==0?.011f:f==4?.0076f:.009f)*(1-j*.13f);
        float Side=>node==XRNode.LeftHand?-1f:1f;
        void Pose(int f,float amount,bool apply){
            Vector3 p=f==0?new Vector3(-Side*.035f,-.006f,.005f):new Vector3(Side*(-.030f+(f-1)*.020f),0,.049f-(f==4?.008f:0));
            Quaternion q=f==0?Quaternion.Euler(8, -Side*(53-35*amount),Side*15):Quaternion.Euler(0,Side*(f-2.5f)*3,0);
            for(int j=0;j<Count(f);j++){
                q*=Quaternion.Euler(amount*(f==0?42:j==0?65:j==1?82:55),0,0);
                if(apply){bones[f,j].localPosition=p;bones[f,j].localRotation=q;}
                p+=q*Vector3.forward*Len(f,j);
            }
        }
        bool CanClose(int f,float amount){
            Vector3 p=f==0?new Vector3(-Side*.035f,-.006f,.005f):new Vector3(Side*(-.030f+(f-1)*.020f),0,.049f-(f==4?.008f:0));
            Quaternion q=f==0?Quaternion.Euler(8,-Side*(53-35*amount),Side*15):Quaternion.Euler(0,Side*(f-2.5f)*3,0);
            for(int j=0;j<Count(f);j++){
                q*=Quaternion.Euler(amount*(f==0?42:j==0?65:j==1?82:55),0,0);
                Vector3 end=p+q*Vector3.forward*Len(f,j);float r=Radius(f,j)*.86f;
                int n=Physics.OverlapCapsuleNonAlloc(Body.position+Body.rotation*p,Body.position+Body.rotation*end,r,query,~(1<<EuphoriaBodyProxy.Layer),QueryTriggerInteraction.Ignore);
                if(n>=query.Length)return false;for(int k=0;k<n;k++){var obstacle=query[k];if(obstacle&&obstacle.attachedRigidbody!=Body&&!obstacle.transform.IsChildOf(transform))return false;}p=end;
            }
            return true;
        }
        static float Axis(InputDevice d,InputFeatureUsage<float> a,InputFeatureUsage<bool> b){if(d.TryGetFeatureValue(a,out float v))return (float.IsNaN(v)||float.IsInfinity(v))?0:Mathf.Clamp01(v);return d.TryGetFeatureValue(b,out bool pressed)&&pressed?1:0;}
        void SetAvailable(bool active){Available=active;Body.detectCollisions=active&&!Suspended;bool kinematic=!active||Suspended;if(kinematic)Body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;Body.isKinematic=kinematic;if(!kinematic)Body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            if(!active&&Grab)Grab.Release(false);foreach(var r in renderers)r.enabled=active;}
        public void ResetPose(){placed=false;lightMode=false;trackingPaused=false;hasGoal=false;farFor=0;goalVelocity=Vector3.zero;Grip=Trigger=0;System.Array.Clear(curlVelocity,0,curlVelocity.Length);nextPunch=Time.time+.10f;incomingVelocity=previousIncoming=Vector3.zero;velocitySampleAt=-100;if(Grab)Grab.CancelUntilRelease();if(Body&&renderers!=null)SetAvailable(false);}
        void FixedUpdate(){
            if(!Body||!target)return;var d=InputDevices.GetDeviceAtXRNode(node);
            if(!Application.isFocused){if(placed||Available||!Body.isKinematic)ResetPose();return;}
            if(!Ready){
                if(!trackingPaused){
                    trackingPaused=true;hasGoal=false;farFor=0;Grip=Trigger=0;incomingVelocity=previousIncoming=Vector3.zero;velocitySampleAt=-100;
                    if(Grab)Grab.CancelUntilRelease();
                    if(!Body.isKinematic)Body.linearVelocity=Body.angularVelocity=Vector3.zero;
                    Body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;Body.isKinematic=true;Body.detectCollisions=false;Available=false;lightMode=false;
                }
                return;
            }
            if(!PoseFresh||!d.isValid){
                hasGoal=false;goalVelocity=Vector3.zero;incomingVelocity=previousIncoming=Vector3.zero;velocitySampleAt=-100;
                if(!Body.isKinematic){Body.AddForce(-Body.linearVelocity*Body.mass*30f,ForceMode.Force);Body.AddTorque(-Body.angularVelocity*.18f,ForceMode.Force);}return;
            }
            Grip=Axis(d,CommonUsages.grip,CommonUsages.gripButton);Trigger=Axis(d,CommonUsages.trigger,CommonUsages.triggerButton);
            Vector3 goal=target.position;Quaternion rotation=target.rotation;
            if(!EuphoriaRig.Finite(goal)||!EuphoriaRig.Finite(rotation.x)||!EuphoriaRig.Finite(rotation.y)||!EuphoriaRig.Finite(rotation.z)||!EuphoriaRig.Finite(rotation.w)){hasGoal=false;goalVelocity=Vector3.zero;if(Grab)Grab.CancelUntilRelease();return;}
            float dt=Mathf.Max(.001f,Time.fixedDeltaTime);Vector3 step=goal-lastGoal;
            Vector3 measured=hasGoal&&step.sqrMagnitude<.20f?Vector3.ClampMagnitude(step/dt,13f):Vector3.zero;
            goalVelocity=Vector3.Lerp(goalVelocity,measured,hasGoal?.72f:1f);lastGoal=goal;hasGoal=true;
            if(trackingPaused){
                // A frozen hand may have been overlapped by moving scenery; do not re-enable collision inside it.
                int mask=~(1<<EuphoriaBodyProxy.Layer);
                if(placed&&Physics.CheckSphere(Body.position,.065f,mask,QueryTriggerInteraction.Ignore)){
                    if(Physics.CheckSphere(goal,.075f,mask,QueryTriggerInteraction.Ignore))return;
                    Body.position=goal;Body.rotation=rotation;
                }
                trackingPaused=false;nextPunch=Time.time+.14f;goalVelocity=Vector3.zero;farFor=0;
                if(placed){SetAvailable(true);Body.linearVelocity=Body.angularVelocity=Vector3.zero;}
            }
            if(Suspended){lightMode=false;if(Grab)Grab.CancelUntilRelease();Body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;Body.isKinematic=true;Body.detectCollisions=false;Body.position=goal;Body.rotation=rotation;placed=false;Available=false;foreach(var r in renderers)r.enabled=true;}
            else if(Grab&&Grab.HoldingLightProp){
                if(!lightMode){Body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;Body.isKinematic=true;Body.detectCollisions=false;lightMode=true;}
                var prop=Grab.HeldBody?Grab.HeldBody.GetComponent<CampaignPencilGrip>():null;
                Body.position=goal+(prop?prop.VisualCorrection:Vector3.zero);Body.rotation=rotation;Available=true;placed=true;foreach(var r in renderers)r.enabled=true;
            }
            else if(lightMode){lightMode=false;placed=true;SetAvailable(true);Body.linearVelocity=Body.angularVelocity=Vector3.zero;nextPunch=Time.time+.10f;}
            else if(!placed){
                if(Physics.CheckSphere(goal,.065f,~(1<<EuphoriaBodyProxy.Layer),QueryTriggerInteraction.Ignore)){Body.detectCollisions=false;return;}
                Body.position=goal;Body.rotation=rotation;SetAvailable(true);Body.linearVelocity=Body.angularVelocity=Vector3.zero;placed=true;
            } else {
                bool holding=Grab&&Grab.Holding&&!Grab.HoldingLightProp;Vector3 delta=goal-Body.position;
                farFor=!holding&&delta.sqrMagnitude>1.44f?farFor+Time.fixedUnscaledDeltaTime:0;
                if(farFor>.28f&&!Physics.CheckSphere(goal,.075f,~(1<<EuphoriaBodyProxy.Layer),QueryTriggerInteraction.Ignore)&&!Physics.SphereCast(Body.position,.055f,delta.normalized,out _,delta.magnitude,~(1<<EuphoriaBodyProxy.Layer),QueryTriggerInteraction.Ignore)){
                    Body.position=goal;Body.rotation=rotation;Body.linearVelocity=Body.angularVelocity=Vector3.zero;farFor=0;nextPunch=Time.time+.14f;incomingVelocity=previousIncoming=Vector3.zero;return;
                }
                // Sample only real, bounded physics-hand velocity before the solver removes it on impact.
                previousIncoming=Time.time-velocitySampleAt<.06f?incomingVelocity:Vector3.zero;incomingVelocity=FistIntent?Vector3.ClampMagnitude(Body.linearVelocity,9f):Vector3.zero;velocitySampleAt=Time.time;
                // Limit speed and force even if tracking jumps or slow motion is enabled.
                Vector3 desired=Vector3.ClampMagnitude(delta*(FistIntent?38f:32f)+goalVelocity*.72f,FistIntent?13f:10f);
                if(holding){
                    float load=Mathf.Clamp(Grab.LoadMass,1f,60f),scale=Mathf.Sqrt(load/60f);float maxForce=EuphoriaGrab.HoldForce(load,Grab.SharedLoad,Grab.HoldingFixture);
                    float gain=Mathf.Lerp(360f,1750f,scale),damping=Mathf.Lerp(18f,52f,scale);
                    // Feed tracked hand velocity into the load controller instead of braking intentional swings.
                    Vector3 follow=delta*gain+(Vector3.ClampMagnitude(goalVelocity,8f)-Body.linearVelocity)*damping;
                    Body.AddForce(Vector3.ClampMagnitude(follow,maxForce),ForceMode.Force);
                    float liftIntent=Mathf.Clamp01(.55f+delta.y*3f+goalVelocity.y*.16f);Grab.AssistLift(liftIntent);
                }
                else Body.AddForce(Vector3.ClampMagnitude((desired-Body.linearVelocity)*Body.mass*(FistIntent?52f:44f),FistIntent?185f:125f),ForceMode.Force);
                if(FistIntent)Predict();
                Quaternion error=rotation*Quaternion.Inverse(Body.rotation);if(error.w<0)error=new Quaternion(-error.x,-error.y,-error.z,-error.w);error.ToAngleAxis(out float angle,out Vector3 axis);
                if(angle>.01f&&axis.sqrMagnitude>.5f)Body.AddTorque(Vector3.ClampMagnitude(axis*angle*Mathf.Deg2Rad*(holding?5.2f:2.5f)-Body.angularVelocity*(holding?.24f:.13f),holding?12f:5f),ForceMode.Force);
            }
            for(int f=0;f<5;f++){
                float desired=f==1?Trigger:f==0?Mathf.Max(Grip*.85f,Trigger*.55f):Mathf.Lerp(.055f+(f-2)*.018f,1f,Grip);
                if(Grab&&Grab.Holding&&f==1)desired=Mathf.Max(desired,.23f);
                if(Grab&&Grab.HoldingLightProp&&Grab.HeldBody){var precision=Grab.HeldBody.GetComponent<CampaignPencilGrip>();if(precision)desired=precision.ContextCurl(f);}
                if(Grab&&Grab.HeldEnvironment){float curlGoal=Grab.HeldEnvironment.GripCurl;desired=f==0?curlGoal*.92f:f==1?curlGoal*.86f:curlGoal;}
                float next=Mathf.SmoothDamp(curl[f],desired,ref curlVelocity[f],desired>curl[f]?.045f:.075f,12f,Time.fixedUnscaledDeltaTime);
                if(Mathf.Abs(next-curl[f])>.0001f){
                    if(next>curl[f]&&!Suspended&&!(Grab&&Grab.HoldingLightProp)&&!CanClose(f,next)){
                        // Refine the contact-limited angle instead of visibly stopping one full step early.
                        float low=curl[f],high=next;for(int k=0;k<3;k++){float mid=(low+high)*.5f;if(CanClose(f,mid))low=mid;else high=mid;}next=low;curlVelocity[f]=0;
                    }
                    if(Mathf.Abs(next-curl[f])>.0001f){curl[f]=next;Pose(f,next,true);}
                }
            }
        }
        void Predict(){
            Vector3 velocity=Body.linearVelocity;if(velocity.sqrMagnitude<1.4f)return;
            int count=Physics.SphereCastNonAlloc(Body.position,.055f,velocity.normalized,prediction,Mathf.Min(.85f,velocity.magnitude*.27f),~(1<<EuphoriaBodyProxy.Layer),QueryTriggerInteraction.Ignore);
            if(count==prediction.Length)return;int best=-1;float dist=float.MaxValue;
            for(int i=0;i<count;i++)if(prediction[i].collider&&prediction[i].distance<dist){best=i;dist=prediction[i].distance;}
            if(best<0)return;var hit=prediction[best];if(!hit.rigidbody)return;var rig=hit.rigidbody.GetComponentInParent<EuphoriaRig>();float lead=dist/Mathf.Max(velocity.magnitude,.01f);if(rig&&rig.Balance)rig.Balance.WarnIncoming(hit.rigidbody,hit.point,velocity,lead);else{var civilian=hit.rigidbody.GetComponent<CampaignCivilianContact>();if(civilian)civilian.WarnIncoming(hit.point,velocity,lead);}
        }
        void OnCollisionEnter(Collision c){if(!Available||Suspended||Time.unscaledTime<nextHaptic||c.relativeVelocity.magnitude<.25f)return;
            if(c.contactCount>0&&(!c.rigidbody||!c.rigidbody.GetComponent<CampaignPhysicalProp>()))CampaignEnvironmentPhysics.HandImpact(c);
            nextHaptic=Time.unscaledTime+.08f;var d=InputDevices.GetDeviceAtXRNode(node);if(EuphoriaQuestPlayer.HapticsOn&&d.TryGetHapticCapabilities(out var h)&&h.supportsImpulse)d.SendHapticImpulse(0,FistIntent?Mathf.Clamp(c.impulse.magnitude*.19f,.20f,.80f):Mathf.Clamp(c.impulse.magnitude*.12f,.08f,.65f),FistIntent?.065f:.045f);}
        void OnDisable(){if(Body)ResetPose();}
        void OnDestroy(){if(contact)Destroy(contact);if(campaignMaterial)Destroy(campaignMaterial);}
    }
}
