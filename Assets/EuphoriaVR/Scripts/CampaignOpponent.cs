using UnityEngine;
namespace EuphoriaVR {
    // Stable authored locomotion; physical joints take over on real player contact.
    [DefaultExecutionOrder(-10)]
    public sealed class CampaignOpponent : MonoBehaviour {
        public bool Hostile;
        public bool Striking{get;private set;}
        public bool Animated{get;private set;}
        CampaignChapter chapter;EuphoriaRig rig;Rigidbody[] bones;
        Vector3[] local,from;Quaternion[] rotations,fromRot;
        Vector3 center;Quaternion heading;float nextAttack,attackAt=-100,physicalSince,recoveryAt=-1,walk;
        int arm;bool spent;
        public void Setup(CampaignChapter owner,EuphoriaRig body){
            chapter=owner;rig=body;bones=rig.GetComponentsInChildren<Rigidbody>();local=new Vector3[bones.Length];rotations=new Quaternion[bones.Length];from=new Vector3[bones.Length];fromRot=new Quaternion[bones.Length];
            center=rig.pelvis.position-Vector3.up;heading=Quaternion.LookRotation(Vector3.back);
            for(int i=0;i<bones.Length;i++){var b=bones[i];local[i]=Quaternion.Inverse(heading)*(b.position-center);rotations[i]=Quaternion.Inverse(heading)*b.rotation;if(b.name.EndsWith("Hand")){var c=b.gameObject.AddComponent<CampaignOpponentContact>();c.Owner=this;}}
            SetAnimated(true);nextAttack=Time.time+1.4f;
        }
        void SetAnimated(bool value){
            Animated=value;rig.Balance.enabled=!value;
            foreach(var b in bones){
                if(value){if(!b.isKinematic){b.linearVelocity=Vector3.zero;b.angularVelocity=Vector3.zero;}b.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;b.isKinematic=true;}
                else{b.isKinematic=false;b.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;b.WakeUp();}
            }
            if(!value){recoveryAt=-1;physicalSince=Time.time;rig.ResumeMuscles();}
        }
        public void EnterPhysics(){if(Animated)SetAnimated(false);physicalSince=Time.time;Striking=false;attackAt=-100;nextAttack=Time.time+.65f;}
        public void PlayerPunch(Vector3 point,float strength){EnterPhysics();if(chapter)chapter.PlayPunchCue(point,strength);}
        public static float StrikePose(float t)=>t<0||t>.90f?0:t<.22f?-.35f*Mathf.Sin(t/.22f*Mathf.PI*.5f):t<.43f?Mathf.Lerp(-.35f,1f,Mathf.SmoothStep(0,1,(t-.22f)/.21f)):t<.52f?1f:Mathf.Lerp(1,0,Mathf.SmoothStep(0,1,(t-.52f)/.38f));
        void StartRecovery(){
            center=new Vector3(Mathf.Clamp(rig.pelvis.position.x,-1.25f,1.25f),-.0255f,Mathf.Clamp(rig.pelvis.position.z,-2.5f,13.2f));
            Vector3 d=chapter.Player.HeadTransform.position-center;d.y=0;if(d.sqrMagnitude>.01f)heading=Quaternion.LookRotation(d);
            for(int i=0;i<bones.Length;i++){from[i]=bones[i].position;fromRot[i]=bones[i].rotation;}
            SetAnimated(true);recoveryAt=Time.time;nextAttack=Time.time+1.8f;
        }
        void FixedUpdate(){
            if(!rig||!chapter||!chapter.Player)return;
            if(chapter.Player.MenuOpen||chapter.Player.CampaignLocked||!chapter.Player.HeadReady||!Application.isFocused){Striking=false;return;}
            if(rig.Condition.Incapacitated){if(Animated)SetAnimated(false);rig.Balance.AutoGetUp=false;return;}
            if(!Animated){
                if(rig.GrabCount==0&&Time.time-physicalSince>2.1f&&rig.pelvis.linearVelocity.magnitude<1.6f)StartRecovery();
                return;
            }
            Vector3 target=chapter.Player.HeadTransform.position;Vector3 delta=target-center;delta.y=0;
            float dist=delta.magnitude;float dt=Time.fixedDeltaTime;
            bool fighting=Hostile&&chapter.State==CampaignChapter.Phase.Fight;
            if(dist>.05f)heading=Quaternion.RotateTowards(heading,Quaternion.LookRotation(delta),dt*240);
            float recovery=recoveryAt<0?1:Mathf.SmoothStep(0,1,Mathf.Clamp01((Time.time-recoveryAt)/1.3f));
            if(recovery>=1)recoveryAt=-1;
            float speed=0;
            if(fighting&&recovery>=1&&dist>.88f&&Time.time-attackAt>.9f){
                Vector3 movement=delta.normalized*Mathf.Min(dist-.82f,dt*1.25f);
                Vector3 candidate=center+movement;candidate.x=Mathf.Clamp(candidate.x,-1.35f,1.35f);candidate.z=Mathf.Clamp(candidate.z,-2.8f,13.2f);
                if(!Physics.SphereCast(center+Vector3.up*.65f,.23f,movement.normalized,movement.magnitude,~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer)),QueryTriggerInteraction.Ignore)){center=candidate;speed=1.25f;}
            }
            walk+=dt*(speed>0?7.5f:1.4f);
            if(fighting&&recovery>=1&&dist<1.12f&&dist>.28f&&Time.time>=nextAttack){
                attackAt=Time.time;arm=1-arm;spent=false;nextAttack=Time.time+1.55f;
            }
            float t=Time.time-attackAt,extension=fighting?StrikePose(t):0;
            Striking=fighting&&!spent&&t>=.29f&&t<=.57f;
            Vector3 up=Vector3.up,right=heading*Vector3.right,forward=heading*Vector3.forward;
            for(int i=0;i<bones.Length;i++){
                var b=bones[i];Vector3 p=center+heading*local[i];Quaternion q=heading*rotations[i];
                string n=b.name;int side=n.StartsWith("Left ")?-1:1;float cycle=Mathf.Sin(walk+(side<0?0:Mathf.PI))*(speed>0?1:0);
                if(n.EndsWith("Thigh")||n.EndsWith("Shin")||n.EndsWith("Foot")){
                    p+=forward*cycle*(n.EndsWith("Foot")?.11f:.055f)+up*Mathf.Max(0,cycle)*.045f;
                    q=Quaternion.AngleAxis(cycle*(n.EndsWith("Thigh")?12:8),right)*q;
                }
                if(fighting&&(n.EndsWith("Upper Arm")||n.EndsWith("Forearm")||n.EndsWith("Hand"))){
                    float e=(side<0?0:1)==arm?extension:0;
                    Vector3 shoulder=center+up*1.43f+right*side*.19f;
                    Vector3 wrist=center+up*(1.40f+.04f*e)+right*side*(.20f-.07f*Mathf.Max(0,e))+forward*(.28f+.24f*e);
                    Vector3 d=wrist-shoulder;Vector3 elbow=shoulder+d*.47f-up*(.21f-.13f*Mathf.Max(0,e))+right*side*.06f;
                    Vector3 a=n.EndsWith("Upper Arm")?shoulder:n.EndsWith("Forearm")?elbow:wrist;
                    Vector3 end=n.EndsWith("Upper Arm")?elbow:n.EndsWith("Forearm")?wrist:wrist+forward*.09f;
                    p=(a+end)*.5f;q=Quaternion.FromToRotation(Vector3.up,(end-a).normalized);
                }
                if(recovery<1){p=Vector3.Lerp(from[i],p,recovery);q=Quaternion.Slerp(fromRot[i],q,recovery);}
                b.MovePosition(p);b.MoveRotation(q);
            }
        }
        public void Contact(Collision c,int contactArm){
            if(!Striking||spent||contactArm!=arm||c==null||!c.rigidbody||!c.rigidbody.GetComponent<EuphoriaBodyProxy>())return;
            spent=true;Striking=false;chapter.ReceiveHit(.08f);
        }
    }
}
