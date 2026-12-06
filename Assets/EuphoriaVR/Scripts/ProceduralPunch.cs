using UnityEngine;
namespace EuphoriaVR {
    // Target-relative motor plan. All points are joint targets, never rigidbody teleports.
    public static class ProceduralPunch {
        public static int PickArm(float lateral,int previous,bool leftBusy,bool rightBusy){
            if(leftBusy&&rightBusy)return -1;
            if(leftBusy)return 1;if(rightBusy)return 0;
            if(lateral>.16f)return 1;if(lateral<-.16f)return 0;
            return previous==0?1:0;
        }
        public static float Peak(int style)=>style==0?.45f:style==2?.56f:.53f;
        static float Ease(float t)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(t));
        static Vector3 Curve(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t){
            float u=1-t;return u*u*u*a+3*u*u*t*b+3*u*t*t*c+t*t*t*d;
        }
        public static Vector3 FlatDirection(Vector3 d,Vector3 fallback){
            d.y=0;if(d.sqrMagnitude>.0001f)return d.normalized;
            fallback.y=0;return fallback.sqrMagnitude>.0001f?fallback.normalized:Vector3.forward;
        }
        public static Vector3 ContactPoint(Vector3 eye,Vector3 actor,int style){
            Vector3 f=FlatDirection(eye-actor,Vector3.forward);
            // The player's tracked body capsule, not an invisible head-only hitbox.
            return eye-Vector3.up*(style==3?.48f:style==4?.22f:.29f)-f*.14f;
        }
        public static float HipYaw(int arm,int style,float phase){
            float wind=CampaignOpponent.StrikeWindup(style),peak=Peak(style),side=arm==0?-1:1;
            float power=style==0?18:style==1?34:style==2?39:style==3?28:34;
            // Right shoulder advances under negative yaw; opposite for left.
            float load=Ease(phase/Mathf.Max(.01f,wind*.72f));
            if(phase<wind*.72f)return side*power*.46f*load;
            if(phase<peak)return Mathf.Lerp(side*power*.46f,-side*power,Ease((phase-wind*.72f)/(peak-wind*.72f)));
            return -side*power*(1-Ease((phase-peak)/Mathf.Max(.01f,1-peak)));
        }
        public static float Drive(int style,float phase){
            float wind=CampaignOpponent.StrikeWindup(style),peak=Peak(style);
            if(phase<wind*.65f||phase>=peak+.10f)return 0;
            return phase<peak?Ease((phase-wind*.65f)/(peak-wind*.65f)):1-Ease((phase-peak)/.10f);
        }
        public static Vector3 Wrist(Vector3 shoulder,Vector3 guard,Vector3 contact,Vector3 heading,int arm,int style,float phase,float reach){
            Vector3 f=FlatDirection(heading,contact-shoulder),r=Vector3.Cross(Vector3.up,f),u=Vector3.up;
            float side=arm==0?-1:1,wind=CampaignOpponent.StrikeWindup(style),peak=Peak(style);
            bool hook=style==2,upper=style==4,body=style==3;
            Vector3 chamber=shoulder+f*(hook?.035f:.10f)+r*side*(hook?.23f:.13f)+u*(upper?-.32f:body?-.19f:-.075f);
            Vector3 target=contact-FlatDirection(contact-shoulder,f)*.065f;
            Vector3 exit=target+f*.045f-r*side*(hook?.09f:.012f)+u*(upper?.045f:0);
            Vector3 goal;
            if(phase<=0||phase>=1)goal=guard;
            else if(phase<wind)goal=Curve(guard,guard+u*.025f,chamber+f*.06f,chamber,Ease(phase/wind));
            else if(phase<peak){
                float q=Mathf.Clamp01((phase-wind)/(peak-wind));q=q*q*(2-q);
                Vector3 c1=chamber+f*(hook?.17f:.12f)+r*side*(hook?.19f:.025f)+u*(upper?-.06f:0);
                Vector3 c2=target-f*(hook?.04f:.18f)+r*side*(hook?.22f:.035f)+u*(upper?-.18f:body?-.025f:0);
                goal=Curve(chamber,c1,c2,target,q);
            }else if(phase<peak+.07f)goal=Vector3.Lerp(target,exit,Ease((phase-peak)/.07f));
            else goal=Curve(exit,exit-f*.07f-r*side*(hook?.04f:0),guard-f*.04f-u*.025f,guard,Ease((phase-peak-.07f)/(1-peak-.07f)));
            return shoulder+Vector3.ClampMagnitude(goal-shoulder,Mathf.Max(.08f,reach-.018f));
        }
        public static Vector3 ElbowPole(Vector3 heading,int arm,int style,float phase){
            Vector3 f=FlatDirection(heading,Vector3.forward),r=Vector3.Cross(Vector3.up,f);
            float side=arm==0?-1:1,arc=Drive(style,phase);
            return r*side*(style==2?1.2f:.72f)-Vector3.up*(style==2?Mathf.Lerp(.55f,.10f,arc):style==4?.85f:.55f)+f*.10f;
        }
    }
}
