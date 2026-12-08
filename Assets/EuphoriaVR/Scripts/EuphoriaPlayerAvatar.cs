using UnityEngine;

namespace EuphoriaVR {
    // Three tracked points + inferred torso and legs. Visual IK, not a second simulated ragdoll.
    [DefaultExecutionOrder(150)]
    public sealed class EuphoriaPlayerAvatar : MonoBehaviour {
        Transform head,leftHand,rightHand,floor;
        EuphoriaHeightMenu menu;
        Transform root,hips,chest,neck,headVisual;
        readonly Limb[] arms=new Limb[2];
        readonly Limb[] legs=new Limb[2];
        readonly Vector3[] plants=new Vector3[2];
        readonly Quaternion[] plantRot=new Quaternion[2];
        bool headTracked,leftTracked,rightTracked,initialized;
        Vector3 forward=Vector3.forward,lastHead,stepStart,stepEnd;
        Quaternion stepStartRot,stepEndRot;
        int stepping=-1,lastStep=1;
        float stepClock,lastOffset,stepDuration=.23f;Vector3 filteredVelocity;
        readonly RaycastHit[] groundHits=new RaycastHit[16];
        static readonly int GroundMask=~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer));
        sealed class Limb { public Transform upper,lower,end; }
        readonly Color clothing=new Color(.13f,.21f,.30f), trim=new Color(.23f,.34f,.45f), shoes=new Color(.09f,.10f,.12f);
        MaterialPropertyBlock colors;
        Transform westernRoot;EuphoriaSmoothHuman westernSkin;readonly Transform[] skinBones=new Transform[15];bool western,flashback;
        public Transform VisualRoot=>root;
        public void SetWesternOutfit(bool flash){
            western=true;flashback=flash;if(!westernRoot)BuildWesternSkin();
            if(westernSkin)westernSkin.SetWesternPalette(flash);
            Color jacket=flash?new Color(.32f,.20f,.13f):new Color(.22f,.36f,.39f);
            Color trousers=new Color(.25f,.23f,.20f);
            Paint(hips,trousers);Paint(chest,jacket);
            for(int i=0;i<2;i++){Paint(arms[i].upper,jacket);Paint(arms[i].lower,jacket);Paint(legs[i].upper,trousers);Paint(legs[i].lower,trousers);Paint(legs[i].end,new Color(.17f,.10f,.06f));}
        }
        void Paint(Transform part,Color color){if(!part)return;var r=part.GetComponent<Renderer>();colors.Clear();colors.SetColor("_Color",color);colors.SetColor("_BaseColor",color);r.SetPropertyBlock(colors);}
        void BuildWesternSkin(){
            westernRoot=new GameObject("Continuous first-person Western body").transform;westernRoot.SetParent(root,false);
            Vector3 feet=westernRoot.position;
            void Bone(int index,string label,Vector3 a,Vector3 b,bool foot=false){
                var t=new GameObject(label).transform;t.SetParent(westernRoot,false);t.SetPositionAndRotation(feet+(a+b)*.5f,Quaternion.FromToRotation(Vector3.up,foot?Vector3.forward:b-a));skinBones[index]=t;
            }
            Bone(0,"Pelvis",new Vector3(0,.89f,0),new Vector3(0,1.11f,0));Bone(1,"Chest",new Vector3(0,1.11f,0),new Vector3(0,1.47f,0));Bone(2,"Head",new Vector3(0,1.47f,0),new Vector3(0,1.79f,0));
            for(int i=0;i<2;i++){int k=3+i*6;float s=i==0?-1:1;string n=i==0?"Left ":"Right ";
                Vector3 shoulder=new Vector3(s*.19f,1.43f,0),elbow=new Vector3(s*.33f,1.16f,0),wrist=new Vector3(s*.36f,.91f,.025f),hip=new Vector3(s*.11f,.96f,0),knee=new Vector3(s*.13f,.53f,.015f),ankle=new Vector3(s*.14f,.10f,0);
                Bone(k,n+"Upper Arm",shoulder,elbow);Bone(k+1,n+"Forearm",elbow,wrist);Bone(k+2,n+"Hand",wrist,wrist+new Vector3(0,-.15f,.02f));
                Bone(k+3,n+"Thigh",hip,knee);Bone(k+4,n+"Shin",knee,ankle);Bone(k+5,n+"Foot",ankle,new Vector3(s*.14f,.085f,.19f),true);
            }
            if(EuphoriaSmoothHuman.Attach(westernRoot,feet,true,false,"Rider"))westernSkin=westernRoot.GetComponentInChildren<EuphoriaSmoothHuman>(true);
            if(westernSkin){var r=westernSkin.GetComponent<SkinnedMeshRenderer>();r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;r.updateWhenOffscreen=false;}
            westernRoot.gameObject.SetActive(false);
        }
        void UpdateWesternSkin(bool visible,Quaternion facing){
            if(!westernRoot)return;
            bool use=visible&&westernSkin&&leftTracked&&rightTracked;
            if(westernRoot.gameObject.activeSelf!=use)westernRoot.gameObject.SetActive(use);
            foreach(Transform t in new[]{hips,chest,arms[0].upper,arms[0].lower,arms[1].upper,arms[1].lower,legs[0].upper,legs[0].lower,legs[0].end,legs[1].upper,legs[1].lower,legs[1].end})t.GetComponent<Renderer>().enabled=!use;
            if(use&&neck)neck.GetComponent<Renderer>().enabled=false;
            if(!use)return;
            void Copy(int index,Transform t){skinBones[index].SetPositionAndRotation(t.position,t.rotation);}
            skinBones[0].SetPositionAndRotation(hips.position,facing);skinBones[1].SetPositionAndRotation(chest.position,Quaternion.LookRotation(facing*Vector3.forward,chest.up));
            skinBones[2].SetPositionAndRotation(head.position,head.rotation);
            for(int i=0;i<2;i++){int k=3+i*6;Copy(k,arms[i].upper);Copy(k+1,arms[i].lower);
                var hand=i==0?leftHand:rightHand;skinBones[k+2].SetPositionAndRotation(hand.position+hand.forward*.05f,hand.rotation*Quaternion.FromToRotation(Vector3.up,Vector3.forward));
                Copy(k+3,legs[i].upper);Copy(k+4,legs[i].lower);
                skinBones[k+5].SetPositionAndRotation(legs[i].end.position,legs[i].end.rotation*Quaternion.FromToRotation(Vector3.up,Vector3.forward));
            }
        }
        public bool HeadTracked=>headTracked;
        public void Setup(Transform origin,Transform h,Transform l,Transform r,EuphoriaHeightMenu calibration){
            floor=origin;head=h;leftHand=l;rightHand=r;menu=calibration;
            colors=new MaterialPropertyBlock();
            root=new GameObject("Player Body | visual IK").transform;root.SetParent(transform,false);
            hips=Part("Pelvis",PrimitiveType.Capsule,clothing);chest=Part("Chest",PrimitiveType.Capsule,trim);
            neck=Part("Neck",PrimitiveType.Capsule,trim);
            // Exists for later external-camera views; intentionally hidden in first person.
            headVisual=Part("Head",PrimitiveType.Sphere,trim);headVisual.GetComponent<Renderer>().enabled=false;
            for(int i=0;i<2;i++){
                string side=i==0?"Left ":"Right ";
                arms[i]=new Limb{upper=Part(side+"Upper Arm",PrimitiveType.Capsule,trim),lower=Part(side+"Forearm",PrimitiveType.Capsule,clothing)};
                legs[i]=new Limb{upper=Part(side+"Thigh",PrimitiveType.Capsule,clothing),lower=Part(side+"Shin",PrimitiveType.Capsule,clothing),end=Part(side+"Foot",PrimitiveType.Sphere,shoes)};
            }
            root.gameObject.SetActive(false);
        }
        Transform Part(string label,PrimitiveType type,Color color){
            var go=GameObject.CreatePrimitive(type);go.name=label;go.transform.SetParent(root,false);
            var col=go.GetComponent<Collider>();col.enabled=false;Destroy(col);
            var renderer=go.GetComponent<Renderer>();colors.Clear();colors.SetColor("_Color",color);colors.SetColor("_BaseColor",color);renderer.SetPropertyBlock(colors);
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
            return go.transform;
        }
        public void SetTracking(bool h,bool l,bool r){headTracked=h;leftTracked=l;rightTracked=r;if(!h)initialized=false;}
        public void ResetFeet(){initialized=false;stepping=-1;}
        static Vector3 Flat(Vector3 v)=>Vector3.ProjectOnPlane(v,Vector3.up);
        static void Segment(Transform t,Vector3 a,Vector3 b,float diameter){
            Vector3 d=b-a;float length=Mathf.Max(.001f,d.magnitude);
            t.SetPositionAndRotation((a+b)*.5f,Quaternion.FromToRotation(Vector3.up,d.sqrMagnitude>1e-8f?d:Vector3.up));
            t.localScale=new Vector3(diameter,Mathf.Max(diameter,length)*.5f,diameter);
        }
        // Analytical two-bone IK. Targets outside reach are clamped; hand visual remains at tracked controller.
        static Vector3 Bend(Vector3 start,ref Vector3 end,float a,float b,Vector3 pole){
            Vector3 d=end-start;float mag=d.magnitude;Vector3 axis=mag>.0001f?d/mag:Vector3.down;
            float len=Mathf.Clamp(mag,Mathf.Abs(a-b)+.005f,a+b-.002f);end=start+axis*len;
            float x=(a*a-b*b+len*len)/(2*len);float y=Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
            Vector3 bend=Vector3.ProjectOnPlane(pole,axis);
            if(bend.sqrMagnitude<.0001f)bend=Vector3.ProjectOnPlane(Vector3.right,axis);
            if(bend.sqrMagnitude<.0001f)bend=Vector3.ProjectOnPlane(Vector3.forward,axis);
            return start+axis*x+bend.normalized*y;
        }
        bool FootTarget(Vector3 hip,Vector3 side,float s,Vector3 ahead,float scale,out Vector3 p,out Quaternion rotation){
            p=hip+side*(s*.145f*scale)+ahead;p.y=floor.position.y+.065f*scale;rotation=Quaternion.LookRotation(forward);
            int count=Physics.RaycastNonAlloc(p+Vector3.up*.48f,Vector3.down,groundHits,1.10f,GroundMask,QueryTriggerInteraction.Ignore);float nearest=float.PositiveInfinity;RaycastHit best=default;
            if(count==groundHits.Length)return false;for(int i=0;i<count;i++){var h=groundHits[i];if(!h.collider||h.rigidbody||h.normal.y<.65f||h.distance>=nearest)continue;nearest=h.distance;best=h;}
            if(nearest==float.PositiveInfinity)return false;p.y=best.point.y+.065f*scale;Vector3 tangent=Vector3.ProjectOnPlane(forward,best.normal);if(tangent.sqrMagnitude>.01f)rotation=Quaternion.LookRotation(tangent,best.normal);return true;
        }
        void LateUpdate(){
            if(!root||!head)return;
            bool visible=headTracked;
            if(root.gameObject.activeSelf!=visible)root.gameObject.SetActive(visible);
            if(!visible)return;
            float dt=Mathf.Clamp(Time.unscaledDeltaTime,.001f,.05f);
            float offset=menu?menu.AppliedOffset:0;
            Vector3 h=head.position;
            Vector3 heading=Flat(head.forward);
            if(heading.sqrMagnitude>.03f){heading.Normalize();if(!initialized)forward=heading;else forward=Vector3.RotateTowards(forward,heading,dt*5,0).normalized;}
            Vector3 side=Vector3.Cross(Vector3.up,forward).normalized;
            // Calibrated avatar proportions stay constant while physically crouching.
            float scale=Mathf.Clamp((menu?menu.targetEyeHeight:EuphoriaRig.NominalEyeHeight)/1.68f,.75f,1.3f);
            float eye=Mathf.Max(.25f,h.y-floor.position.y);
            Vector3 hip=h-forward*(.095f*scale)-Vector3.up*(.73f*scale);
            hip.y=Mathf.Clamp(hip.y,floor.position.y+.30f*scale,floor.position.y+.96f*scale);
            // Prevent near-camera torso clipping while crouching; hide neck/chest in extreme low pose.
            Vector3 shoulder=h-forward*(.09f*scale)-Vector3.up*(.24f*scale);
            shoulder.y=Mathf.Max(hip.y+.12f*scale,shoulder.y);
            bool torsoVisible=eye>.48f*scale && Vector3.Distance(h,shoulder)>.16f;
            chest.gameObject.SetActive(torsoVisible);neck.gameObject.SetActive(false);
            Segment(hips,hip-Vector3.up*.09f*scale,hip+Vector3.up*.12f*scale,.29f*scale);
            Segment(chest,hip+Vector3.up*.08f*scale,shoulder,.33f*scale);
            headVisual.position=h;headVisual.localScale=Vector3.one*.22f*scale;
            for(int i=0;i<2;i++){
                float s=i==0?-1:1;bool tracked=i==0?leftTracked:rightTracked;
                Limb arm=arms[i];arm.upper.gameObject.SetActive(tracked&&torsoVisible);arm.lower.gameObject.SetActive(tracked&&torsoVisible);
                if(!tracked||!torsoVisible)continue;
                Vector3 a=shoulder+side*s*.18f*scale;Vector3 end=(i==0?leftHand:rightHand).position;
                // Allow modest inferred arm-length adjustment to avoid detached hands on different body proportions.
                float stretch=Mathf.Clamp(Vector3.Distance(a,end)/(.59f*scale),1f,1.22f);
                Vector3 elbow=Bend(a,ref end,.30f*scale*stretch,.29f*scale*stretch,side*s*.6f-Vector3.up-forward*.25f);
                Segment(arm.upper,a,elbow,.105f*scale);Segment(arm.lower,elbow,end,.088f*scale);
            }
            Quaternion facing=Quaternion.LookRotation(forward,Vector3.up);
            Vector3 rawVelocity=initialized?Flat(h-lastHead)/dt:Vector3.zero;filteredVelocity=Vector3.Lerp(filteredVelocity,Vector3.ClampMagnitude(rawVelocity,4f),1-Mathf.Exp(-dt*13f));Vector3 velocity=filteredVelocity;
            bool replant=!initialized||Mathf.Abs(lastOffset-offset)>.001f||Flat(h-lastHead).magnitude>.45f;
            if(replant){for(int i=0;i<2;i++){FootTarget(hip,side,i==0?-1:1,Vector3.zero,scale,out plants[i],out plantRot[i]);}stepping=-1;velocity=filteredVelocity=Vector3.zero;initialized=true;}
            lastHead=h;lastOffset=offset;
            Vector3 lead=Vector3.ClampMagnitude(velocity*.15f,.30f*scale);
            if(stepping<0){
                int chosen=-1;float best=0;
                for(int i=0;i<2;i++){
                    if(!FootTarget(hip,side,i==0?-1:1,lead,scale,out var desired,out _))continue;
                    Vector3 travel=Flat(desired-plants[i]);if(Mathf.Abs(desired.y-plants[i].y)>.26f*scale||travel.sqrMagnitude>.003f&&Physics.SphereCast(plants[i]+Vector3.up*.13f*scale,.055f*scale,travel.normalized,out _,travel.magnitude,GroundMask,QueryTriggerInteraction.Ignore))continue;
                    float error=Vector3.Distance(desired,plants[i]);float yaw=Quaternion.Angle(plantRot[i],facing);
                    float score=Mathf.Max(error/(.20f*scale),yaw/48f)+(i!=lastStep?.08f:0);
                    if((error>.20f*scale||yaw>48f)&&score>best){best=score;chosen=i;}
                }
                if(chosen>=0&&FootTarget(hip,side,chosen==0?-1:1,lead,scale,out stepEnd,out stepEndRot)){stepping=chosen;stepClock=0;stepStart=plants[chosen];stepStartRot=plantRot[chosen];stepDuration=Mathf.Lerp(.30f,.15f,Mathf.Clamp01(velocity.magnitude/2.8f));}
            }
            if(stepping>=0){stepClock+=dt;float t=Mathf.Clamp01(stepClock/stepDuration);float eased=t*t*(3-2*t);plants[stepping]=Vector3.Lerp(stepStart,stepEnd,eased)+Vector3.up*Mathf.Sin(t*Mathf.PI)*Mathf.Lerp(.07f,.13f,Mathf.Clamp01(velocity.magnitude/2.8f))*scale;plantRot[stepping]=Quaternion.Slerp(stepStartRot,stepEndRot,eased);if(t>=1){lastStep=stepping;stepping=-1;}}
            for(int i=0;i<2;i++){
                Limb leg=legs[i];Vector3 a=hip+side*(i==0?-.105f:.105f)*scale;
                Vector3 ankle=plants[i];
                // Keep foot endpoints connected even if a long stride exceeds nominal reach.
                float reach=Mathf.Clamp(Vector3.Distance(a,ankle)/(.88f*scale),1,1.20f);
                Vector3 knee=Bend(a,ref ankle,.45f*scale*reach,.43f*scale*reach,forward);
                Segment(leg.upper,a,knee,.14f*scale);Segment(leg.lower,knee,ankle,.11f*scale);
                leg.end.SetPositionAndRotation(ankle+plantRot[i]*new Vector3(0,-.025f*scale,.065f*scale),plantRot[i]);leg.end.localScale=new Vector3(.125f,.08f,.245f)*scale;
            }
            if(western)UpdateWesternSkin(torsoVisible,facing);
        }
    }
}
