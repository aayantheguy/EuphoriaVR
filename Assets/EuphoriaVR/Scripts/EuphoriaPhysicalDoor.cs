using UnityEngine;
using UnityEngine.XR;

namespace EuphoriaVR {
    // Reusable physical entrance: a latch owns the closed state; a hinge owns all open motion.
    // No grab joint drives the entire door from the wrist, and no pose is applied to the XR origin.
    [DefaultExecutionOrder(-35)]
    public sealed class EuphoriaPhysicalDoor : MonoBehaviour {
        public bool HasOpened {get;private set;}
        public bool Latched {get;private set;}=true;
        public float OpenFraction=>body?Mathf.Clamp01(OpeningAngle/75f):0f;
        public float OpeningAngle=>body?Mathf.Max(0,Vector3.SignedAngle(closed*Vector3.right,body.rotation*Vector3.right,Vector3.up)):0;
        Rigidbody body;HingeJoint hinge;Transform outer,inner,bolt;Vector3 boltRest;
        Quaternion closed,previousTracked,gripLocalRotation;Vector3 gripLocalOffset;
        EuphoriaGrab owner;Transform activeKnob;float side=-1,spindleSide=-1,turn,requestedTurn,limit=105f,closeAge;
        bool inside;AudioSource effects,creak,room;AudioLowPassFilter roomFilter;AudioClip click,close,creakClip,roomClip;
        const float MaxTwist=52f, ReleaseTwist=32f;
        public void Configure(Rigidbody rb,Transform outside,Transform insideKnob,Transform latch,float maxOpen=105f){
            body=rb;outer=outside;inner=insideKnob;bolt=latch;boltRest=bolt?bolt.localPosition:Vector3.zero;closed=body.rotation;limit=Mathf.Clamp(maxOpen,60,115);
            body.useGravity=false;body.angularDamping=1.35f;body.maxAngularVelocity=3f;body.solverIterations=16;body.solverVelocityIterations=6;body.maxDepenetrationVelocity=.7f;
            hinge=gameObject.AddComponent<HingeJoint>();hinge.axis=Vector3.up;hinge.anchor=Vector3.zero;hinge.autoConfigureConnectedAnchor=false;hinge.connectedAnchor=body.position;hinge.useLimits=true;hinge.limits=new JointLimits{min=-1f,max=limit,bounciness=0,contactDistance=1.5f};hinge.enablePreprocessing=true;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;body.isKinematic=true;
            effects=Source(transform,false);click=MakeClip("Brass latch click",.12f,0);close=MakeClip("Latch seating",.18f,1);
            creak=Source(transform,true);creakClip=MakeClip("Timber hinge creak",2.8f,2);creak.clip=creakClip;creak.volume=0;creak.Play();
            var interior=new GameObject("Filtered registration interior");interior.transform.SetParent(transform.parent,false);interior.transform.position=body.position+closed*new Vector3(.6f,.2f,2.7f);
            room=Source(interior.transform,true);roomClip=MakeClip("Quiet interior timber and paper",5f,3);room.clip=roomClip;room.volume=.018f;room.Play();roomFilter=interior.AddComponent<AudioLowPassFilter>();roomFilter.cutoffFrequency=650f;
        }
        AudioSource Source(Transform at,bool loop){var a=at.gameObject.AddComponent<AudioSource>();a.spatialBlend=1;a.loop=loop;a.playOnAwake=false;a.minDistance=.5f;a.maxDistance=9f;a.dopplerLevel=0;return a;}
        AudioClip MakeClip(string name,float duration,int type){
            const int rate=22050;int n=Mathf.CeilToInt(duration*rate);var samples=new float[n];uint seed=4819;float low=0,previous=0,phase=0;
            for(int i=0;i<n;i++){float t=i/(float)rate;seed=seed*1664525u+1013904223u;float noise=((seed>>8)/16777215f)*2-1;low=Mathf.Lerp(low,noise,.045f);float v;
                if(type<2){float envelope=Mathf.Exp(-t*(type==0?52f:28f));v=envelope*(.28f*Mathf.Sin(t*2*Mathf.PI*(type==0?940f:190f))+.18f*(noise-previous));}
                else if(type==2){float envelope=.35f+.30f*Mathf.Sin(t*2*Mathf.PI*.71f)+.20f*Mathf.Sin(t*2*Mathf.PI*1.43f);phase+=(110f+32f*Mathf.Sin(t*6f)+low*23f)*2*Mathf.PI/rate;v=(Mathf.Sin(phase)*.16f+Mathf.Sin(phase*2.01f)*.065f+low*.18f)*envelope;}
                else{float eventEnvelope=Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*2.1f)),14f);v=low*.13f+(noise-previous)*eventEnvelope*.027f;}
                float fade=type>=2?Mathf.Min(1,Mathf.Min(i,n-1-i)/(.03f*rate)):1; samples[i]=v*fade;previous=noise;
            }var clip=AudioClip.Create(name,n,1,rate,false);clip.SetData(samples,0);return clip;
        }
        Transform Knob(Collider c){if(!c)return null;if(outer&&c.transform.IsChildOf(outer))return outer;if(inner&&c.transform.IsChildOf(inner))return inner;return null;}
        public Vector3 GripCenter(Collider c){var k=Knob(c);return k?k.position:transform.position;}
        public bool CanGrip(EuphoriaGrab grab,Collider c,Vector3 palm){
            var knob=Knob(c);if(!body||!grab||!knob||owner&&owner!=grab)return false;
            float face=knob==outer?-1:1;Vector3 normal=body.rotation*Vector3.forward*face;
            return Vector3.Distance(palm,knob.position)<.115f&&Vector3.Dot(palm-knob.position,normal)>-.012f;
        }
        public bool IsHeldBy(EuphoriaGrab grab)=>owner&&owner==grab;
        Quaternion TrackedLocal(EuphoriaGrab g)=>Quaternion.Inverse(body.rotation)*g.hand.target.rotation;
        public bool Attach(EuphoriaGrab grab,Vector3 point){
            if(!body||!grab||!grab.hand||!grab.hand.target||!grab.hand.Body||owner)return false;
            activeKnob=Vector3.Distance(point,outer.position)<Vector3.Distance(point,inner.position)?outer:inner;
            side=activeKnob==outer?-1:1;owner=grab;previousTracked=TrackedLocal(grab);
            if(spindleSide!=side){turn=0;spindleSide=side;}requestedTurn=turn;
            Quaternion untwist=Quaternion.AngleAxis(-side*turn,Vector3.forward);
            gripLocalRotation=untwist*Quaternion.Inverse(body.rotation)*grab.hand.Body.rotation;
            Vector3 offset=Quaternion.Inverse(body.rotation)*(grab.hand.Body.position-activeKnob.position);
            offset.z=side*Mathf.Max(.047f,side*offset.z);gripLocalOffset=untwist*Vector3.ClampMagnitude(offset,.115f);
            return true;
        }
        public void Detach(EuphoriaGrab grab){if(owner!=grab)return;owner=null;activeKnob=null;requestedTurn=0;}
        public float TrackingSeparation(EuphoriaGrab g){if(!IsHeldBy(g)||!activeKnob)return 0;HandTarget(g,out var p,out _);return Vector3.Distance(g.hand.target.position,p);}
        public void HandTarget(EuphoriaGrab g,out Vector3 p,out Quaternion q){
            p=g.hand.target.position;q=g.hand.target.rotation;if(!IsHeldBy(g)||!activeKnob)return;
            Quaternion twist=Quaternion.AngleAxis(side*turn,Vector3.forward);
            p=activeKnob.position+body.rotation*(twist*gripLocalOffset);
            q=body.rotation*twist*gripLocalRotation;
        }
        static float TwistDelta(Quaternion from,Quaternion to,Vector3 axis){
            Quaternion d=to*Quaternion.Inverse(from);if(d.w<0)d=new Quaternion(-d.x,-d.y,-d.z,-d.w);
            return Mathf.DeltaAngle(0,2f*Mathf.Atan2(Vector3.Dot(new Vector3(d.x,d.y,d.z),axis),d.w)*Mathf.Rad2Deg);
        }
        public void SetListenerInside(bool value)=>inside=value;
        void Unlatch(){
            if(!Latched)return;Latched=false;closeAge=0;body.isKinematic=false;body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;body.WakeUp();effects.PlayOneShot(click,.55f);
            if(owner&&EuphoriaQuestPlayer.HapticsOn){var device=InputDevices.GetDeviceAtXRNode(owner.node);if(device.TryGetHapticCapabilities(out var h)&&h.supportsImpulse)device.SendHapticImpulse(0,.38f,.065f);}
        }
        void FixedUpdate(){
            if(!body||!outer||!inner)return;float dt=Time.fixedUnscaledDeltaTime;
            if(owner&&(!owner.hand||!owner.hand.target||!owner.TrackingReady||owner.hand.Suspended||!Application.isFocused)){owner.CancelUntilRelease();}
            if(owner&&activeKnob){
                Quaternion tracked=TrackedLocal(owner);
                // Measure twist in the moving door frame so swinging the leaf does not turn the latch.
                float delta=TwistDelta(previousTracked,tracked,Vector3.forward*side);previousTracked=tracked;
                requestedTurn=Mathf.Clamp(requestedTurn+Mathf.Clamp(delta,-12f,12f),0,MaxTwist);
            }else requestedTurn=0;
            turn=Mathf.MoveTowards(turn,requestedTurn,dt*(owner?170f:115f));
            float spindle=spindleSide*turn;outer.localRotation=inner.localRotation=Quaternion.AngleAxis(spindle,Vector3.forward);
            if(bolt)bolt.localPosition=boltRest-Vector3.right*(.035f*Mathf.Clamp01(turn/ReleaseTwist));
            if(owner&&turn>=ReleaseTwist)Unlatch();
            if(!Latched&&owner&&activeKnob){
                HandTarget(owner,out var handPosition,out _);
                Vector3 radius=Vector3.ProjectOnPlane(activeKnob.position-body.position,Vector3.up);
                if(radius.sqrMagnitude>.01f){
                    Vector3 tangent=Vector3.Cross(Vector3.up,radius.normalized);
                    float error=Vector3.Dot(owner.hand.target.position-handPosition,tangent);
                    float velocity=Vector3.Dot(body.GetPointVelocity(activeKnob.position),tangent);
                    float force=Mathf.Clamp(error*350f-velocity*43f,-95f,95f);
                    body.AddForceAtPosition(tangent*force,activeKnob.position,ForceMode.Force);
                }
            }
            if(!Latched){
                float angle=OpeningAngle;if(angle>24f)HasOpened=true;
                if(!owner&&angle<1.2f&&Mathf.Abs(body.angularVelocity.y)<.24f){closeAge+=dt;if(closeAge>.15f){body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;body.isKinematic=true;body.rotation=closed;Latched=true;turn=requestedTurn=0;effects.PlayOneShot(close,.34f);}}
                else closeAge=0;
            }
            if(creak){float speed=Mathf.Abs(body.angularVelocity.y);creak.volume=Mathf.MoveTowards(creak.volume,Latched?0:Mathf.Clamp(speed*.11f,0,.18f),dt*.7f);creak.pitch=Mathf.Lerp(.72f,1.2f,Mathf.Clamp01(speed/2f));}
            if(room){float openness=inside?1:OpenFraction;room.volume=Mathf.MoveTowards(room.volume,Mathf.Lerp(.012f,.085f,openness),dt*.12f);roomFilter.cutoffFrequency=Mathf.Lerp(roomFilter.cutoffFrequency,Mathf.Lerp(620f,7200f,openness),dt*5f);}
        }
        void OnDisable(){if(owner)owner.CancelUntilRelease();if(room)room.Stop();if(creak)creak.Stop();}
        void OnDestroy(){if(room)Destroy(room.gameObject);if(click)Destroy(click);if(close)Destroy(close);if(creakClip)Destroy(creakClip);if(roomClip)Destroy(roomClip);}
    }
}
