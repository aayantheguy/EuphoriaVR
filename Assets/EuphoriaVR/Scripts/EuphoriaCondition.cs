using UnityEngine;

namespace EuphoriaVR {
    // Abstract game-only distress / stability state. Not a biomechanical injury model.
    public sealed class EuphoriaCondition : MonoBehaviour {
        [Range(0,1)] public float collapseThreshold=.92f;
        public float Fatigue {get;private set;}
        public float Endurance=>1f-Fatigue;
        float effortUntil;
        public void Exert(float amount){Fatigue=Mathf.Clamp01(Fatigue+Mathf.Clamp(amount,0,.15f));effortUntil=Time.time+1.2f;}
        public float Severity {get; private set;}
        public bool Incapacitated {get; private set;}
        public float StrengthScale => Incapacitated ? .30f : Mathf.Lerp(1f,campaignFight?.86f:.72f,Severity)*Mathf.Lerp(1f,campaignFight?.84f:.75f,Fatigue);
        public float FightProgress=>fightProgress;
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
        bool campaignFight;float fightProgress,pendingFightPunch,punchClusterUntil;
        public void ConfigureCampaignFight(){campaignFight=true;fightProgress=pendingFightPunch=0;}
        // Fictional game balance: a clean punch contributes between 1/7 and 1/4 of a knockout.
        public static float CampaignPunchProgress(float severity){return severity<.060f?Mathf.Clamp(severity*1.4f,.025f,.084f):Mathf.Lerp(.145f,.25f,Mathf.InverseLerp(.060f,.15f,severity));}
        public bool CampaignFight=>campaignFight;
        public void LockDown(){lockedDown=true;Incapacitated=true;Severity=1f;}
        void Awake(){born=Time.time;}
        float pendingCollision;
        const float MaxSeverityPerCollision=.18f;
        Rigidbody pendingBody;
        Vector3 pendingPoint;
        public Vector3 GuardPoint => AffectedBody != null ? AffectedBody.transform.TransformPoint(localContact) : transform.position;
        public string AffectedRegion => AffectedBody != null ? AffectedBody.name : "None";
        public void RegisterImpact(Rigidbody body,Vector3 point,float magnitude){
            if(body==null || magnitude<=0 || float.IsNaN(magnitude) || float.IsInfinity(magnitude))return;
            // Tunable fictional gameplay units; no special body-region damage multipliers.
            Add(body,point,Mathf.Clamp(magnitude*.012f,0,.24f));
        }
        public static float PunchSeverity(float speed,float impulse)=>Mathf.Clamp(.025f+Mathf.Max(0,speed-1.35f)*.020f+Mathf.Clamp(impulse,0,12f)*.003f,.025f,.15f);
        public void QueuePunch(Rigidbody body,Vector3 point,float speed,float impulse){
            if(!body||lockedDown||float.IsNaN(speed)||float.IsInfinity(speed)||float.IsNaN(impulse)||float.IsInfinity(impulse))return;
            float amount=PunchSeverity(speed,impulse);
            if(campaignFight){pendingFightPunch=Mathf.Max(pendingFightPunch,CampaignPunchProgress(amount));punchClusterUntil=Time.time+1.2f;}
            if(amount>pendingCollision){pendingCollision=amount;pendingBody=body;pendingPoint=point;}
        }
        public void QueueCollision(Rigidbody body,Vector3 point,float speed,float impulse){
            if(lockedDown||body==null || Time.time<nextCollision || (Time.time-born<.75f&&speed<4.5f) || speed<3.1f || impulse<3f || float.IsNaN(speed) || float.IsNaN(impulse) || float.IsInfinity(speed) || float.IsInfinity(impulse))return;
            if(campaignFight&&Time.time<punchClusterUntil)return;
            float amount=Mathf.Clamp((speed-3.1f)*.038f+Mathf.Clamp(impulse,0,25f)*.0015f,0,MaxSeverityPerCollision);
            if(Time.time<quietUntil&&Severity>.25f&&speed<4.2f)amount*=.45f;
            // Use the largest contact in a short collision cluster, not every touching limb.
            if(amount>pendingCollision){pendingCollision=amount;pendingBody=body;pendingPoint=point;}
        }
        void Add(Rigidbody body,Vector3 point,float amount,bool visual=true){
            if(!body||lockedDown||amount<.01f||float.IsNaN(point.sqrMagnitude)||float.IsInfinity(point.sqrMagnitude))return;
            if(visual&&amount>=.10f){var surface=GetComponentInChildren<EuphoriaSurfaceBlood>();if(surface&&surface.Quality>0)surface.Hit(body,point,amount);}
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
            Severity=Mathf.Clamp01(Severity+amount);Fatigue=Mathf.Clamp01(Fatigue+amount*.28f);effortUntil=Time.time+1.2f;quietUntil=Time.time+6f;
            if(campaignFight){Severity=Mathf.Min(Severity,collapseThreshold-.025f);if(fightProgress>=.9999f){Severity=1;Incapacitated=true;}}
            else if(Severity>=collapseThreshold)Incapacitated=true;
        }
        void FixedUpdate(){
            if(Time.time>effortUntil&&!lockedDown)Fatigue=Mathf.MoveTowards(Fatigue,0,Time.fixedDeltaTime*.045f);
            if(pendingCollision>0){if(campaignFight&&!Incapacitated)fightProgress=Mathf.Clamp01(fightProgress+pendingFightPunch);Add(pendingBody,pendingPoint,pendingCollision);pendingCollision=0;pendingFightPunch=0;pendingBody=null;nextCollision=Time.time+.16f;}
            // Distress fades after a quiet period, permitting procedural recovery attempts.
            if(!lockedDown&&Time.time>quietUntil){Severity=Mathf.MoveTowards(Severity,0,Time.fixedDeltaTime*(Incapacitated?.065f:.022f));if(campaignFight&&!Incapacitated)fightProgress=Mathf.MoveTowards(fightProgress,0,Time.fixedDeltaTime*.028f);if(Severity<.44f){if(Incapacitated&&campaignFight)fightProgress=0;Incapacitated=false;}woundStrength=Mathf.MoveTowards(woundStrength,0,Time.fixedDeltaTime*.035f);if(Severity<=.001f){AffectedBody=null;woundStrength=0;}}
        }
        public void ResetCondition(){lockedDown=false;Severity=0;Fatigue=0;effortUntil=0;Incapacitated=false;AffectedBody=null;localContact=localNormal=Vector3.zero;woundStrength=0;protectionPeak=protectionStart=protectionEnd=0;pendingCollision=0;pendingFightPunch=fightProgress=punchClusterUntil=0;pendingBody=null;quietUntil=0;nextCollision=0;}
        public void PreviewDowned(Rigidbody body){if(body==null)return; Add(body,body.worldCenterOfMass,1,false);}
    }
}
