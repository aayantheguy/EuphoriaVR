using UnityEngine;
using UnityEngine.XR;

namespace EuphoriaVR {
    // A force-driven palm with 14 articulated, contact-limited finger segments.
    // Controller poses remain independent of physics; no force is applied to the headset.
    [DefaultExecutionOrder(-40)]
    public sealed class EuphoriaPhysicalHand : MonoBehaviour {
        public XRNode node; public Transform target; public bool Ready, Suspended;
        public Rigidbody Body {get;private set;}
        public float Grip {get;private set;} public float Trigger {get;private set;}
        public bool Available {get;private set;}
        public bool FistIntent=>Grip>.65f&&Trigger>.65f&&(!Grab||!Grab.Holding);
        float nextPunch,slowFistTime;bool punchArmed=true;Vector3 punchOrigin,punchDirection;
        public bool ConsumePunch(float speed,float impulse){
            if(!Available||Suspended||!FistIntent||!punchArmed||speed<1.35f||impulse<.30f||Time.time<nextPunch)return false;
            nextPunch=Time.time+.17f;punchArmed=false;slowFistTime=0;punchOrigin=Body.position;punchDirection=Body.linearVelocity.normalized;return true;
        }
        void RearmPunch(){
            if(punchArmed)return;if(!FistIntent){punchArmed=true;return;}
            float speed=Body.linearVelocity.magnitude;slowFistTime=speed<.65f?slowFistTime+Time.fixedDeltaTime:0;
            if(Time.time>=nextPunch&&(Vector3.Dot(Body.position-punchOrigin,punchDirection)<-.085f||slowFistTime>.11f))punchArmed=true;
        }
        public void SetCampaignStyle(){
            if(campaignMaterial||renderers==null)return;var shader=Resources.Load<Shader>("CampaignSurface");if(!shader||!shader.isSupported)return;
            campaignMaterial=new Material(shader);campaignMaterial.color=new Color(.89f,.62f,.45f);campaignMaterial.SetFloat("_Glossiness",.18f);
            foreach(var r in renderers){r.SetPropertyBlock(null);r.sharedMaterial=campaignMaterial;}
        }
        public Vector3 GrabPoint=>Body.position+Body.rotation*new Vector3(0,-.018f,.049f);
        public EuphoriaGrab Grab {get;set;}
        readonly Transform[,] bones=new Transform[5,3]; readonly Collider[,] colliders=new Collider[5,3];
        readonly float[] curl=new float[5]; readonly float[] length={.037f,.041f,.045f,.041f,.032f};
        readonly Collider[] query=new Collider[24]; readonly RaycastHit[] prediction=new RaycastHit[16];
        readonly float[] segmentScale={1f,.72f,.56f};
        Collider palm; Renderer[] renderers; PhysicsMaterial contact; Material campaignMaterial; bool placed,lightMode; float nextHaptic;
        static readonly Color Skin=new Color(.62f,.39f,.25f);
        public void Setup(Transform tracked,XRNode hand){
            target=tracked;node=hand;gameObject.layer=EuphoriaBodyProxy.Layer;
            Body=gameObject.AddComponent<Rigidbody>();Body.mass=.55f;Body.useGravity=false;
            Body.interpolation=RigidbodyInterpolation.Interpolate;Body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            Body.maxAngularVelocity=24;Body.maxDepenetrationVelocity=1.5f;Body.solverIterations=10;Body.solverVelocityIterations=4;
            contact=new PhysicsMaterial("Hand contact"){dynamicFriction=.55f,staticFriction=.65f,bounciness=0};
            var pc=gameObject.AddComponent<BoxCollider>();pc.center=new Vector3(0,0,.015f);pc.size=new Vector3(.080f,.031f,.081f);pc.sharedMaterial=contact;palm=pc;
            Shape(transform,"Palm",PrimitiveType.Sphere,new Vector3(0,0,.015f),new Vector3(.087f,.040f,.091f));
            for(int f=0;f<5;f++)for(int j=0;j<Count(f);j++){
                var part=new GameObject((f==0?"Thumb":f==1?"Index":f==2?"Middle":f==3?"Ring":"Little")+" "+j);part.layer=gameObject.layer;
                part.transform.SetParent(transform,false);bones[f,j]=part.transform;
                float len=Len(f,j),rad=Radius(f,j);
                var capsule=part.AddComponent<CapsuleCollider>();capsule.direction=2;capsule.center=new Vector3(0,0,len*.5f);capsule.radius=rad;capsule.height=len+rad*1.65f;capsule.sharedMaterial=contact;colliders[f,j]=capsule;
                var vis=Shape(part.transform,"Finger surface",PrimitiveType.Capsule,new Vector3(0,0,len*.5f),new Vector3(rad*2,(len+rad*1.65f)*.5f,rad*2));vis.localRotation=Quaternion.Euler(90,0,0);
            }
            renderers=GetComponentsInChildren<Renderer>();for(int f=0;f<5;f++)Pose(f,0,true);SetAvailable(false);
        }
        Transform Shape(Transform parent,string name,PrimitiveType type,Vector3 p,Vector3 s){
            var go=GameObject.CreatePrimitive(type);go.name=name;go.layer=gameObject.layer;go.transform.SetParent(parent,false);go.transform.localPosition=p;go.transform.localScale=s;
            var c=go.GetComponent<Collider>();c.enabled=false;Destroy(c);var block=new MaterialPropertyBlock();block.SetColor("_Color",Skin);block.SetColor("_BaseColor",Skin);go.GetComponent<Renderer>().SetPropertyBlock(block);return go.transform;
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
                if(n>=query.Length||n>0)return false;p=end;
            }
            return true;
        }
        static float Axis(InputDevice d,InputFeatureUsage<float> a,InputFeatureUsage<bool> b){if(d.TryGetFeatureValue(a,out float v))return (float.IsNaN(v)||float.IsInfinity(v))?0:Mathf.Clamp01(v);return d.TryGetFeatureValue(b,out bool pressed)&&pressed?1:0;}
        void SetAvailable(bool active){Available=active;Body.detectCollisions=active&&!Suspended;bool kinematic=!active||Suspended;if(kinematic)Body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;Body.isKinematic=kinematic;if(!kinematic)Body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            if(!active&&Grab)Grab.Release(false);foreach(var r in renderers)r.enabled=active;}
        public void ResetPose(){placed=false;lightMode=false;Grip=Trigger=0;nextPunch=Time.time+.10f;punchArmed=true;slowFistTime=0;if(Grab)Grab.CancelUntilRelease();if(Body&&renderers!=null)SetAvailable(false);}
        void FixedUpdate(){
            if(!Body||!target)return;var d=InputDevices.GetDeviceAtXRNode(node);
            if(!Ready||!d.isValid||(d.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked)&&!tracked)||!Application.isFocused){Grip=Trigger=0;if(placed||Available||!Body.isKinematic)ResetPose();else foreach(var r in renderers)r.enabled=false;return;}
            Grip=Axis(d,CommonUsages.grip,CommonUsages.gripButton);Trigger=Axis(d,CommonUsages.trigger,CommonUsages.triggerButton);
            Vector3 goal=target.position;Quaternion rotation=target.rotation;
            if(Suspended){lightMode=false;if(Grab)Grab.CancelUntilRelease();Body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;Body.isKinematic=true;Body.detectCollisions=false;Body.position=goal;Body.rotation=rotation;placed=false;Available=false;foreach(var r in renderers)r.enabled=true;}
            else if(Grab&&Grab.HoldingLightProp){
                if(!lightMode){Body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;Body.isKinematic=true;Body.detectCollisions=false;lightMode=true;}
                var prop=Grab.HeldBody?Grab.HeldBody.GetComponent<CampaignPencilGrip>():null;
                Body.position=goal+(prop?prop.VisualCorrection:Vector3.zero);Body.rotation=rotation;Available=true;foreach(var r in renderers)r.enabled=true;
            }
            else if(lightMode){lightMode=false;placed=false;SetAvailable(false);}
            else if(!placed){
                if(Physics.CheckSphere(goal,.065f,~(1<<EuphoriaBodyProxy.Layer),QueryTriggerInteraction.Ignore)){SetAvailable(false);return;}
                Body.position=goal;Body.rotation=rotation;SetAvailable(true);Body.linearVelocity=Body.angularVelocity=Vector3.zero;placed=true;
            } else {
                bool holding=Grab&&Grab.Holding&&!Grab.HoldingLightProp;Vector3 delta=goal-Body.position;if(delta.magnitude>(holding?.85f:.65f)){ResetPose();return;}
                // Limit speed and force even if tracking jumps or slow motion is enabled.
                Vector3 desired=Vector3.ClampMagnitude(delta*(FistIntent?28f:22f),FistIntent?8f:6f);
                if(holding){float maxForce=Grab.SharedLoad?470f:290f;float load=Mathf.Clamp(Grab.LoadMass,1f,60f);float gain=Mathf.Lerp(180f,780f,load/60f);Body.AddForce(Vector3.ClampMagnitude(delta*gain-Body.linearVelocity*24f,maxForce),ForceMode.Force);}
                else Body.AddForce(Vector3.ClampMagnitude((desired-Body.linearVelocity)*Body.mass*(FistIntent?32f:24f),FistIntent?125f:85f),ForceMode.Force);
                RearmPunch();if(FistIntent)Predict();
                Quaternion error=rotation*Quaternion.Inverse(Body.rotation);if(error.w<0)error=new Quaternion(-error.x,-error.y,-error.z,-error.w);error.ToAngleAxis(out float angle,out Vector3 axis);
                if(angle>.01f&&axis.sqrMagnitude>.5f)Body.AddTorque(Vector3.ClampMagnitude(axis*angle*Mathf.Deg2Rad*2.5f-Body.angularVelocity*.13f,5f),ForceMode.Force);
            }
            for(int f=0;f<5;f++){
                float desired=f==1?Trigger:f==0?Mathf.Max(Grip*.85f,Trigger*.55f):Grip;
                if(Grab&&Grab.Holding&&f==1)desired=Mathf.Max(desired,.23f);
                if(Grab&&Grab.HoldingPencil)desired=f==0?.70f:f==1?.44f:f==2?.56f:.78f;
                float next=Mathf.MoveTowards(curl[f],desired,Time.fixedUnscaledDeltaTime*8f);
                if(Mathf.Abs(next-curl[f])>.0001f){
                    if(next>curl[f]&&!Suspended&&!(Grab&&Grab.HoldingLightProp)&&!CanClose(f,next)){
                        // Refine the contact-limited angle instead of visibly stopping one full step early.
                        float low=curl[f],high=next;for(int k=0;k<3;k++){float mid=(low+high)*.5f;if(CanClose(f,mid))low=mid;else high=mid;}next=low;
                    }
                    if(Mathf.Abs(next-curl[f])>.0001f){curl[f]=next;Pose(f,next,true);}
                }
            }
        }
        void Predict(){
            Vector3 velocity=Body.linearVelocity;if(velocity.sqrMagnitude<1.4f)return;
            int count=Physics.SphereCastNonAlloc(Body.position,.055f,velocity.normalized,prediction,Mathf.Min(.35f,velocity.magnitude*.13f),~(1<<EuphoriaBodyProxy.Layer),QueryTriggerInteraction.Ignore);
            if(count==prediction.Length)return;int best=-1;float dist=float.MaxValue;
            for(int i=0;i<count;i++)if(prediction[i].collider&&prediction[i].distance<dist){best=i;dist=prediction[i].distance;}
            if(best<0)return;var hit=prediction[best];if(!hit.rigidbody)return;var rig=hit.rigidbody.GetComponentInParent<EuphoriaRig>();if(rig&&rig.Balance)rig.Balance.WarnIncoming(hit.rigidbody,hit.point,velocity);
        }
        void OnCollisionEnter(Collision c){if(!Available||Suspended||Time.unscaledTime<nextHaptic||c.relativeVelocity.magnitude<.25f)return;
            nextHaptic=Time.unscaledTime+.08f;var d=InputDevices.GetDeviceAtXRNode(node);if(EuphoriaQuestPlayer.HapticsOn&&d.TryGetHapticCapabilities(out var h)&&h.supportsImpulse)d.SendHapticImpulse(0,FistIntent?Mathf.Clamp(c.impulse.magnitude*.19f,.20f,.80f):Mathf.Clamp(c.impulse.magnitude*.12f,.08f,.65f),FistIntent?.065f:.045f);}
        void OnDisable(){if(Body)ResetPose();}
        void OnDestroy(){if(contact)Destroy(contact);if(campaignMaterial)Destroy(campaignMaterial);}
    }
}
