using UnityEngine;

namespace EuphoriaVR {
    // Abstract game-only distress / stability state. Not a biomechanical injury model.
    [DefaultExecutionOrder(-30)]
    public sealed class EuphoriaCondition : MonoBehaviour {
        [Range(0,1)] public float collapseThreshold=.92f;
        public float Fatigue {get;private set;}
        public float Endurance=>1f-Fatigue;
        float effortUntil;
        public void Exert(float amount){if(!EuphoriaRig.Finite(amount)||amount<=0||lockedDown)return;Fatigue=Mathf.Clamp01(Fatigue+Mathf.Clamp(amount,0,.15f));effortUntil=Mathf.Max(effortUntil,Time.time+1.2f);}
        public float Severity {get; private set;}
        public bool Incapacitated {get; private set;}
        float knockoutAt=-100f;
        public bool LockedDown=>lockedDown;
        public float KnockoutAge=>Incapacitated?Mathf.Max(0,Time.time-knockoutAt):0;
        public static float KnockoutStrength(float age)=>0f; // A true KO never regains active muscle strength.
        public float StrengthScale => Incapacitated ? KnockoutStrength(KnockoutAge) : Mathf.Lerp(1f,.72f,Severity)*Mathf.Lerp(1f,.63f,Fatigue);
        public Rigidbody AffectedBody {get; private set;}
        Vector3 localContact,localNormal;float woundStrength,protectionPeak,protectionStart,protectionEnd;
        public float WoundStrength=>woundStrength;
        // Local protective behavior is separate from accumulated gameplay damage.
        public float ProtectionWeight=>AffectedBody?ProtectionEnvelope(Time.time,protectionStart,protectionEnd,protectionPeak):0;
        public bool NeedsProtection=>ProtectionWeight>.015f;
        public static float ProtectionEnvelope(float now,float start,float end,float peak){
            if(end<=start||now>=end)return 0;
            float release=Mathf.SmoothStep(0,1,Mathf.InverseLerp(start+(end-start)*.52f,end,now));
            return Mathf.Clamp01(peak)*(1-release);
        }
        public Vector3 GuardNormal=>AffectedBody?AffectedBody.transform.TransformDirection(localNormal):Vector3.forward;
        float quietUntil, nextCollision, born;bool lockedDown;
        public void LockDown(){
            if(lockedDown)return;
            knockoutAt=Time.time;lockedDown=true;Incapacitated=true;Severity=1f;
            pendingCollision=0;pendingBody=null;pendingPunch=false;protectionPeak=0;protectionEnd=0;
            // Disable motors, not colliders or momentum. The body remains fully physical and grabbable.
            var rig=GetComponent<EuphoriaRig>();if(rig&&rig.pelvis)rig.Fall();
        }
        void Awake(){born=Time.time;}
        float pendingCollision;bool pendingPunch;
        readonly System.Collections.Generic.Dictionary<Rigidbody,int> visualContacts=new();float lastPunchAt=-100f;
        const float MaxSeverityPerCollision=.18f;
        Rigidbody pendingBody;
        Vector3 pendingPoint;
        public Vector3 GuardPoint => AffectedBody != null ? AffectedBody.transform.TransformPoint(localContact) : transform.position;
        public string AffectedRegion => AffectedBody != null ? AffectedBody.name : "None";
        public void RegisterImpact(Rigidbody body,Vector3 point,float magnitude){
            if(body==null || magnitude<=0 || float.IsNaN(magnitude) || float.IsInfinity(magnitude))return;
            // Tunable fictional gameplay units; no special body-region damage multipliers.
            Add(body,point,Mathf.Clamp(Mathf.Max(0,magnitude-.8f)*.010f,0,.18f));
        }
        public static float PunchSeverity(float speed,float impulse)=>Mathf.Clamp(.012f+Mathf.Max(0,speed-1.35f)*.012f+Mathf.Clamp(impulse,0,12f)*.002f,.012f,.105f);
        public void QueuePunch(Rigidbody body,Vector3 point,float speed,float impulse,float damageScale=1f){
            if(!body||lockedDown||float.IsNaN(speed)||float.IsInfinity(speed)||float.IsNaN(impulse)||float.IsInfinity(impulse))return;
            if(!EuphoriaRig.Finite(damageScale)||!EuphoriaRig.Finite(point))return;
            float amount=PunchSeverity(speed,impulse)*Mathf.Clamp01(damageScale);
            if(!pendingPunch||amount>pendingCollision){pendingCollision=amount;pendingBody=body;pendingPoint=point;pendingPunch=true;}
        }
        public void QueueCollision(Rigidbody body,Vector3 point,float speed,float impulse){
            if(lockedDown||body==null || Time.time<nextCollision || (Time.time-born<.75f&&speed<4.5f) || speed<3.1f || impulse<3f || float.IsNaN(speed) || float.IsNaN(impulse) || float.IsInfinity(speed) || float.IsInfinity(impulse))return;
            float amount=Mathf.Clamp((speed-3.1f)*.038f+Mathf.Clamp(impulse,0,25f)*.0015f,0,MaxSeverityPerCollision);
            if(Time.time<quietUntil&&Severity>.25f&&speed<4.2f)amount*=.45f;
            // Use the largest contact in a short collision cluster, not every touching limb.
            if(Time.time-lastPunchAt<.32f)amount*=.35f;
            if(!pendingPunch&&amount>pendingCollision){pendingCollision=amount;pendingBody=body;pendingPoint=point;}
        }
        void Add(Rigidbody body,Vector3 point,float amount,bool visual=true){
            if(!body||lockedDown||amount<.01f||float.IsNaN(point.sqrMagnitude)||float.IsInfinity(point.sqrMagnitude))return;
            if(visual&&amount>=.032f){var surface=GetComponentInChildren<EuphoriaSurfaceBlood>();if(surface&&surface.Quality>0){
                surface.Bruise(body,point,amount);visualContacts.TryGetValue(body,out int contacts);contacts++;visualContacts[body]=contacts;
                bool head=body.name=="Head";if(amount>=.12f||(head&&contacts>=3&&amount>=.05f))surface.Hit(body,point,amount);
            }}
            // The current contact stays in the affected rigidbody's local frame as the actor moves.
            // A new meaningful contact may replace an older one, but light incidental contacts do not steal it.
            if(amount>=.038f&&(!NeedsProtection||body==AffectedBody||amount>=Mathf.Max(.055f,woundStrength*.70f))){
                bool same=body==AffectedBody;float previous=ProtectionWeight;
                AffectedBody=body;localContact=body.transform.InverseTransformPoint(point);
                Vector3 radial=point-body.worldCenterOfMass;
                localNormal=body.transform.InverseTransformDirection(radial.sqrMagnitude>.00001f?radial.normalized:body.transform.forward);
                woundStrength=Mathf.Max(amount,same?woundStrength*.6f:0f);
                protectionPeak=Mathf.Max(Mathf.Lerp(.78f,1f,Mathf.InverseLerp(.038f,.15f,amount)),same?previous:0);
                protectionStart=Time.time;protectionEnd=Time.time+Mathf.Lerp(1.8f,4.4f,Mathf.InverseLerp(.038f,.18f,amount));
            }
            Severity=Mathf.Clamp01(Severity+amount);Fatigue=Mathf.Clamp01(Fatigue+amount*.66f);effortUntil=Time.time+2.1f;quietUntil=Time.time+6f;
            if(Severity>=collapseThreshold&&!Incapacitated)LockDown();
        }
        void FixedUpdate(){
            if(Time.time>effortUntil&&!lockedDown)Fatigue=Mathf.MoveTowards(Fatigue,0,Time.fixedDeltaTime*Mathf.Lerp(.027f,.038f,1f-Severity));
            if(pendingCollision>0){if(pendingPunch)lastPunchAt=Time.time;Add(pendingBody,pendingPoint,pendingCollision);pendingCollision=0;pendingBody=null;pendingPunch=false;nextCollision=Time.time+.22f;}
            // Only conscious actors recover distress; a KO remains latched until an explicit reset.
            if(!lockedDown&&!Incapacitated&&Time.time>quietUntil){Severity=Mathf.MoveTowards(Severity,0,Time.fixedDeltaTime*.022f);woundStrength=Mathf.MoveTowards(woundStrength,0,Time.fixedDeltaTime*.035f);if(Severity<=.001f){AffectedBody=null;woundStrength=0;}}
        }
        public void ResetCondition(){visualContacts.Clear();knockoutAt=-100f;lockedDown=false;Severity=0;Fatigue=0;effortUntil=0;Incapacitated=false;AffectedBody=null;localContact=localNormal=Vector3.zero;woundStrength=0;protectionPeak=protectionStart=protectionEnd=0;pendingCollision=0;pendingBody=null;pendingPunch=false;lastPunchAt=-100f;quietUntil=0;nextCollision=0;}
        public void PreviewDowned(Rigidbody body){if(body==null)return; Add(body,body.worldCenterOfMass,1,false);}
    }
}
