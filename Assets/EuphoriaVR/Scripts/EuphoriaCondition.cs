using UnityEngine;

namespace EuphoriaVR {
    // Abstract game-only distress / stability state. Not a biomechanical injury model.
    public sealed class EuphoriaCondition : MonoBehaviour {
        [Range(0,1)] public float collapseThreshold=.82f;
        public float Severity {get; private set;}
        public bool Incapacitated {get; private set;}
        public float StrengthScale => Incapacitated ? .25f : Mathf.Lerp(1f,.52f,Severity);
        public Rigidbody AffectedBody {get; private set;}
        Vector3 localContact,localNormal;float woundStrength;
        public float WoundStrength=>woundStrength;
        public bool NeedsProtection=>AffectedBody&&Severity>.10f&&woundStrength>.04f;
        public Vector3 GuardNormal=>AffectedBody?AffectedBody.transform.TransformDirection(localNormal):Vector3.forward;
        float quietUntil, nextCollision, born;bool lockedDown;
        public void LockDown(){lockedDown=true;Incapacitated=true;Severity=1f;}
        void Awake(){born=Time.time;}
        float pendingCollision;
        const float MaxSeverityPerCollision=.45f;
        Rigidbody pendingBody;
        Vector3 pendingPoint;
        public Vector3 GuardPoint => AffectedBody != null ? AffectedBody.transform.TransformPoint(localContact) : transform.position;
        public string AffectedRegion => AffectedBody != null ? AffectedBody.name : "None";
        public void RegisterImpact(Rigidbody body,Vector3 point,float magnitude){
            if(body==null || magnitude<=0 || float.IsNaN(magnitude) || float.IsInfinity(magnitude))return;
            // Tunable fictional gameplay units; no special body-region damage multipliers.
            Add(body,point,Mathf.Clamp(magnitude*.025f,0,.32f));
        }
        public static float PunchSeverity(float speed,float impulse)=>Mathf.Clamp(.065f+(speed-1.35f)*.045f+impulse*.006f,.065f,.23f);
        public void QueuePunch(Rigidbody body,Vector3 point,float speed,float impulse){
            if(!body||lockedDown||float.IsNaN(speed)||float.IsInfinity(speed)||float.IsNaN(impulse)||float.IsInfinity(impulse))return;
            float amount=PunchSeverity(speed,impulse);
            if(amount>pendingCollision){pendingCollision=amount;pendingBody=body;pendingPoint=point;}
        }
        public void QueueCollision(Rigidbody body,Vector3 point,float speed,float impulse){
            if(body==null || Time.time<nextCollision || (Time.time-born<.75f&&speed<4.5f) || speed<3.1f || impulse<3f || float.IsNaN(speed) || float.IsNaN(impulse) || float.IsInfinity(speed) || float.IsInfinity(impulse))return;
            float amount=Mathf.Clamp((speed-3.1f)*.075f+impulse*.002f,0,MaxSeverityPerCollision);
            if(Time.time<quietUntil&&Severity>.25f&&speed<4.2f)amount*=.45f;
            // Use the largest contact in a short collision cluster, not every touching limb.
            if(amount>pendingCollision){pendingCollision=amount;pendingBody=body;pendingPoint=point;}
        }
        void Add(Rigidbody body,Vector3 point,float amount,bool visual=true){
            if(!body||lockedDown||amount<.01f||float.IsNaN(point.sqrMagnitude)||float.IsInfinity(point.sqrMagnitude))return;
            if(visual&&amount>=.10f){var surface=GetComponentInChildren<EuphoriaSurfaceBlood>();if(surface&&surface.Quality>0)surface.Hit(body,point,amount);}
            if(!AffectedBody||amount>=Mathf.Max(.06f,woundStrength*.65f)||body==AffectedBody){bool same=body==AffectedBody;AffectedBody=body;localContact=body.transform.InverseTransformPoint(point);Vector3 radial=point-body.worldCenterOfMass;localNormal=body.transform.InverseTransformDirection(radial.sqrMagnitude>.00001f?radial.normalized:body.transform.forward);woundStrength=Mathf.Max(amount,same?woundStrength*.6f:0f);}
            Severity=Mathf.Clamp01(Severity+amount); quietUntil=Time.time+5f;
            if(Severity>=collapseThreshold)Incapacitated=true;
        }
        void FixedUpdate(){
            if(pendingCollision>0){Add(pendingBody,pendingPoint,pendingCollision);pendingCollision=0;pendingBody=null;nextCollision=Time.time+.16f;}
            // Distress fades after a quiet period, permitting procedural recovery attempts.
            if(!lockedDown&&Time.time>quietUntil){Severity=Mathf.MoveTowards(Severity,0,Time.fixedDeltaTime*(Incapacitated?.065f:.022f));if(Severity<.44f)Incapacitated=false;woundStrength=Mathf.MoveTowards(woundStrength,0,Time.fixedDeltaTime*.035f);if(Severity<=.001f){AffectedBody=null;woundStrength=0;}}
        }
        public void ResetCondition(){lockedDown=false;Severity=0;Incapacitated=false;AffectedBody=null;localContact=localNormal=Vector3.zero;woundStrength=0;pendingCollision=0;pendingBody=null;quietUntil=0;nextCollision=0;}
        public void PreviewDowned(Rigidbody body){if(body==null)return; Add(body,body.worldCenterOfMass,1,false);}
    }
}
