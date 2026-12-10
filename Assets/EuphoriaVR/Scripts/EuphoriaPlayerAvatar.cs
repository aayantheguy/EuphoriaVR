using UnityEngine;

namespace EuphoriaVR {
    // Three tracked points + inferred torso and legs. Visual IK, not a second simulated ragdoll.
    [DefaultExecutionOrder(150)]
    public sealed class EuphoriaPlayerAvatar : MonoBehaviour {
        Transform head,leftHand,rightHand,floor;
        EuphoriaHeightMenu menu;
        Transform root,hips,chest,neck,headVisual;
        readonly Limb[] arms=new Limb[2];
        readonly float[] armUpperLength=new float[2],armLowerLength=new float[2];
        readonly EuphoriaPhysicalHand[] physicalHands=new EuphoriaPhysicalHand[2];
        readonly Vector3[] solvedWrists=new Vector3[2];readonly Quaternion[] solvedHandRotations=new Quaternion[2];
        Vector3 lastShoulder,lastArmHead;float lastArmScale=1;bool lastTorsoVisible;
        readonly Transform[] wristLiners=new Transform[2],cuffs=new Transform[2];
        Transform chestLiner,hipLiner,collarLiner;
        Mesh closedLinerMesh;Material linerMaterial,cuffMaterial;
        Renderer[] proxyRenderers;SkinnedMeshRenderer playerSkinRenderer;
        readonly Vector3[] armElbows=new Vector3[2],armStarts=new Vector3[2];
        readonly Mesh[] sleeveMeshes=new Mesh[2];readonly MeshRenderer[] sleeveRenderers=new MeshRenderer[2];
        readonly Vector3[][] sleeveVertices=new Vector3[2][];Material sleeveMaterial;
        readonly Limb[] legs=new Limb[2];
        readonly Vector3[] plants=new Vector3[2];
        readonly Quaternion[] plantRot=new Quaternion[2];
        bool headTracked,leftTracked,rightTracked,initialized,showBody=true,waistReady;
        Quaternion previousOriginRotation;
        public event System.Action WaistUpdated;
        public bool TryWaistPose(out Vector3 position,out Quaternion rotation,out float scale){
            position=Vector3.zero;rotation=Quaternion.identity;scale=1;if(!head||!floor||!headTracked)return false;
            scale=Mathf.Clamp((menu?menu.targetEyeHeight:EuphoriaRig.NominalEyeHeight)/1.68f,.75f,1.3f);
            Vector3 direction=waistReady?forward:Flat(head.forward).normalized;if(direction.sqrMagnitude<.01f)direction=floor.forward;
            rotation=Quaternion.LookRotation(direction,Vector3.up);position=head.position-direction*(.095f*scale)-Vector3.up*(.73f*scale);
            position.y=Mathf.Clamp(position.y,floor.position.y+.30f*scale,floor.position.y+.96f*scale);return true;
        }
        Vector3 forward=Vector3.forward,lastHead,stepStart,stepEnd;
        Quaternion stepStartRot,stepEndRot;
        int stepping=-1,lastStep=1;
        float stepClock,lastOffset;
        const float StepDuration=.23f;
        sealed class Limb { public Transform upper,lower,end; }
        readonly Color clothing=new Color(.13f,.21f,.30f), trim=new Color(.23f,.34f,.45f), shoes=new Color(.09f,.10f,.12f);
        MaterialPropertyBlock colors;
        Transform westernRoot;EuphoriaSmoothHuman westernSkin;readonly Transform[] skinBones=new Transform[15];bool western,flashback;
        public Transform VisualRoot=>root;
        public void SetWesternOutfit(bool flash){
            western=true;flashback=flash;if(!westernRoot)BuildWesternSkin();
            if(westernSkin)westernSkin.SetWesternPalette(flash);
            if(cuffMaterial)cuffMaterial.color=new Color(.63f,.61f,.55f);if(sleeveMaterial)sleeveMaterial.color=flash?new Color(.24f,.15f,.10f):new Color(.14f,.15f,.17f);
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
                Bone(k,n+"Upper Arm",shoulder,elbow);Bone(k+1,n+"Forearm",elbow,wrist);Bone(k+2,n+"Hand",wrist,wrist+new Vector3(0,-.15f,.02f));armUpperLength[i]=Vector3.Distance(shoulder,elbow);armLowerLength[i]=Vector3.Distance(elbow,wrist);
                Bone(k+3,n+"Thigh",hip,knee);Bone(k+4,n+"Shin",knee,ankle);Bone(k+5,n+"Foot",ankle,new Vector3(s*.14f,.085f,.19f),true);
            }
            if(EuphoriaSmoothHuman.Attach(westernRoot,feet,true,false,"Rider"))westernSkin=westernRoot.GetComponentInChildren<EuphoriaSmoothHuman>(true);
            if(westernSkin){playerSkinRenderer=westernSkin.GetComponent<SkinnedMeshRenderer>();if(playerSkinRenderer){playerSkinRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;playerSkinRenderer.receiveShadows=false;playerSkinRenderer.updateWhenOffscreen=true;playerSkinRenderer.localBounds=new Bounds(Vector3.up*.9f,new Vector3(5,5,5));}}
            westernRoot.gameObject.SetActive(false);
        }
        void UpdateWesternSkin(bool visible,Quaternion facing){
            if(!westernRoot)return;
            bool use=visible&&westernSkin;
            if(westernRoot.gameObject.activeSelf!=use)westernRoot.gameObject.SetActive(use);
            foreach(var renderer in proxyRenderers)renderer.enabled=!use;
            if(!use)return;
            void Copy(int index,Transform t){skinBones[index].SetPositionAndRotation(t.position,t.rotation);}
            skinBones[0].SetPositionAndRotation(hips.position,facing);skinBones[1].SetPositionAndRotation(chest.position,Quaternion.LookRotation(facing*Vector3.forward,chest.up));
            skinBones[2].SetPositionAndRotation(head.position,head.rotation);
            for(int i=0;i<2;i++){int k=3+i*6;Copy(k+3,legs[i].upper);Copy(k+4,legs[i].lower);
                skinBones[k+5].SetPositionAndRotation(legs[i].end.position,legs[i].end.rotation*Quaternion.FromToRotation(Vector3.up,Vector3.forward));
            }
            UpdateArmSkin();
        }
        public const float WristSeat=-.045f;
        public static Vector3 WristAnchor(Transform hand)=>hand.TransformPoint(new Vector3(0,0,WristSeat));
        public static Vector3 SleeveOverlap(Vector3 wrist,Vector3 handForward)=>wrist+handForward*.014f;
        public static float ArmReachScale(float distance,float nominal)=>Mathf.Max(1f,(distance+.004f)/Mathf.Max(.01f,nominal));
        void UpdateArmSkin(){
            if(!westernRoot||!westernRoot.gameObject.activeSelf)return;
            for(int i=0;i<2;i++){
                int k=3+i*6;var hand=i==0?leftHand:rightHand;if(!hand)continue;
                var upper=arms[i].upper;var lower=arms[i].lower;
                skinBones[k].SetPositionAndRotation(upper.position,upper.rotation);
                skinBones[k+1].SetPositionAndRotation(lower.position,lower.rotation);
                skinBones[k].localScale=new Vector3(lastArmScale,upper.localScale.y*2/Mathf.Max(.01f,armUpperLength[i]),lastArmScale);
                skinBones[k+1].localScale=new Vector3(lastArmScale,lower.localScale.y*2/Mathf.Max(.01f,armLowerLength[i]),lastArmScale);
                Vector3 wrist=solvedWrists[i];Quaternion handRotation=solvedHandRotations[i];
                skinBones[k+2].SetPositionAndRotation(wrist+handRotation*Vector3.forward*(.0757f*lastArmScale),handRotation*Quaternion.FromToRotation(Vector3.up,Vector3.forward));
                skinBones[k+2].localScale=Vector3.one*lastArmScale;
            }
        }
        void SolveArms(Vector3 shoulder,Vector3 side,float scale,bool torsoVisible){
            for(int i=0;i<2;i++){
                float s=i==0?-1:1;var hand=i==0?leftHand:rightHand;Limb arm=arms[i];if(!hand)continue;
                Vector3 a=shoulder+side*s*.18f*scale;
                bool hasPose=physicalHands[i]&&physicalHands[i].HasVisualPose;
                Quaternion handRotation=hasPose?hand.rotation:Quaternion.LookRotation(-Vector3.up+forward*.15f,side*s);
                Vector3 wrist=hasPose?WristAnchor(hand):a+(-Vector3.up*.49f+side*s*.10f+forward*.07f)*scale;
                solvedWrists[i]=wrist;solvedHandRotations[i]=handRotation;
                Vector3 end=hasPose?SleeveOverlap(wrist,handRotation*Vector3.forward):wrist;
                float stretch=ArmReachScale(Vector3.Distance(a,end),.59f*scale);
                Vector3 exact=end,elbow=Bend(a,ref end,.30f*scale*stretch,.29f*scale*stretch,side*s*.6f-Vector3.up-forward*.25f);
                armStarts[i]=a;armElbows[i]=elbow;Segment(arm.upper,a,elbow,.105f*scale);Segment(arm.lower,elbow,exact,.088f*scale);
                UpdateWristClosure(i,hasPose,scale);
            }
        }
        public void RefreshRenderArms(){
            if(!root||!root.gameObject.activeSelf||!headTracked||!head)return;
            Vector3 shift=Vector3.ClampMagnitude(head.position-lastArmHead,.12f);
            SolveArms(lastShoulder+shift,Vector3.Cross(Vector3.up,forward).normalized,lastArmScale,lastTorsoVisible);
            UpdateArmSkin();
        }
        public bool HeadTracked=>headTracked;
        public void Setup(Transform origin,Transform h,Transform l,Transform r,EuphoriaHeightMenu calibration){
            floor=origin;head=h;leftHand=l;rightHand=r;menu=calibration;physicalHands[0]=l.GetComponent<EuphoriaPhysicalHand>();physicalHands[1]=r.GetComponent<EuphoriaPhysicalHand>();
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
            proxyRenderers=new Renderer[]{hips.GetComponent<Renderer>(),chest.GetComponent<Renderer>(),arms[0].upper.GetComponent<Renderer>(),arms[0].lower.GetComponent<Renderer>(),arms[1].upper.GetComponent<Renderer>(),arms[1].lower.GetComponent<Renderer>(),legs[0].upper.GetComponent<Renderer>(),legs[0].lower.GetComponent<Renderer>(),legs[0].end.GetComponent<Renderer>(),legs[1].upper.GetComponent<Renderer>(),legs[1].lower.GetComponent<Renderer>(),legs[1].end.GetComponent<Renderer>()};
            BuildClothingClosure();root.gameObject.SetActive(false);
        }
        // Closed elliptical inner garment / cuff mesh. Three rings and both end caps; no physics colliders.
        public static Mesh ClosedGarmentMesh(){
            const int n=16;var vertices=new Vector3[n*3+2];var uv=new Vector2[vertices.Length];var indices=new System.Collections.Generic.List<int>(n*18);
            for(int ring=0;ring<3;ring++){float y=ring*.5f-.5f,rad=ring==1?.5f:.43f;for(int k=0;k<n;k++){float angle=k*2*Mathf.PI/n;int i=ring*n+k;vertices[i]=new Vector3(Mathf.Cos(angle)*rad,y,Mathf.Sin(angle)*rad);uv[i]=new Vector2((float)k/n,ring*.5f);}}
            int bottom=n*3,top=bottom+1;vertices[bottom]=Vector3.down*.5f;vertices[top]=Vector3.up*.5f;uv[bottom]=uv[top]=new Vector2(.5f,.5f);
            for(int k=0;k<n;k++){int next=(k+1)%n;for(int ring=0;ring<2;ring++){int a=ring*n+k,b=ring*n+next,c=(ring+1)*n+next,d=(ring+1)*n+k;indices.AddRange(new[]{a,d,c,a,c,b});}indices.AddRange(new[]{bottom,k,next,top,n*2+next,n*2+k});}
            var mesh=new Mesh{name="Closed first-person garment lining"};mesh.vertices=vertices;mesh.uv=uv;mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        Transform Closure(string name,Material material){var go=new GameObject(name);go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=closedLinerMesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;return go.transform;}
        void BuildClothingClosure(){
            closedLinerMesh=ClosedGarmentMesh();var shader=Resources.Load<Shader>("CampaignSurface");if(!shader||!shader.isSupported)shader=Shader.Find("Standard");if(!shader)shader=hips.GetComponent<Renderer>().sharedMaterial.shader;
            linerMaterial=new Material(shader){color=new Color(.24f,.22f,.19f)};cuffMaterial=new Material(shader){color=new Color(.18f,.28f,.30f)};
            foreach(var m in new[]{linerMaterial,cuffMaterial}){if(m.HasProperty("_FocusActor"))m.SetFloat("_FocusActor",1);if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",.04f);}
            chestLiner=Closure("Closed undershirt lining",linerMaterial);hipLiner=Closure("Closed waist lining",linerMaterial);collarLiner=Closure("Closed collar lining",linerMaterial);
            for(int i=0;i<2;i++){wristLiners[i]=Closure("Closed wrist lining",linerMaterial);cuffs[i]=Closure("Overlapping sleeve cuff",cuffMaterial);BuildSleeve(i,shader);}
        }
        static void FitClosure(Transform t,Vector3 start,Vector3 end,float width,float depth){Vector3 d=end-start;t.SetPositionAndRotation((start+end)*.5f,Quaternion.FromToRotation(Vector3.up,d.sqrMagnitude>1e-8f?d:Vector3.up));t.localScale=new Vector3(width,Mathf.Max(.005f,d.magnitude),depth);}
        const int SleeveSides=12,SleeveRings=7;
        void BuildSleeve(int i,Shader shader){
            if(!sleeveMaterial){sleeveMaterial=new Material(shader){name="Continuous tailored Western sleeve",color=new Color(.14f,.15f,.17f)};if(sleeveMaterial.HasProperty("_FocusActor"))sleeveMaterial.SetFloat("_FocusActor",1);if(sleeveMaterial.HasProperty("_Glossiness"))sleeveMaterial.SetFloat("_Glossiness",.08f);}
            var go=new GameObject("Continuous shoulder to wrist sleeve");go.transform.SetParent(root,false);var mesh=new Mesh{name="Dynamic closed tailored sleeve"};mesh.MarkDynamic();sleeveMeshes[i]=mesh;
            var verts=new Vector3[SleeveSides*SleeveRings+2];sleeveVertices[i]=verts;var uv=new Vector2[verts.Length];var triangles=new System.Collections.Generic.List<int>();
            for(int j=0;j<SleeveRings;j++)for(int k=0;k<SleeveSides;k++)uv[j*SleeveSides+k]=new Vector2(k/(float)SleeveSides,j/(float)(SleeveRings-1));
            for(int j=0;j<SleeveRings-1;j++)for(int k=0;k<SleeveSides;k++){int a=j*SleeveSides+k,b=j*SleeveSides+(k+1)%SleeveSides,c=b+SleeveSides,d=a+SleeveSides;triangles.AddRange(new[]{a,b,c,a,c,d});}
            int bottom=verts.Length-2,top=bottom+1,last=(SleeveRings-1)*SleeveSides;for(int k=0;k<SleeveSides;k++){int n=(k+1)%SleeveSides;triangles.AddRange(new[]{bottom,n,k,top,last+k,last+n});}
            mesh.vertices=verts;mesh.uv=uv;mesh.SetTriangles(triangles,0);go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=sleeveMaterial;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;r.enabled=false;sleeveRenderers[i]=r;
        }
        void UpdateSleeve(int i,float scale){
            var mesh=sleeveMeshes[i];var verts=sleeveVertices[i];var r=sleeveRenderers[i];if(!mesh||!r)return;
            Vector3 a=armStarts[i],b=armElbows[i],wrist=solvedWrists[i],f=solvedHandRotations[i]*Vector3.forward;
            Vector3 upper=(b-a).normalized,lower=(wrist-b).normalized;if(upper.sqrMagnitude<.01f)upper=lower;if(lower.sqrMagnitude<.01f)lower=f;
            Vector3 start=a-upper*.055f*scale,end=wrist+f*.007f;
            Vector3 bend=(upper+lower).normalized;if(bend.sqrMagnitude<.01f)bend=lower;
            Vector3 reference=solvedHandRotations[i]*Vector3.right;
            for(int j=0;j<SleeveRings;j++){
                Vector3 center,axis;float radius;
                if(j==0){center=start;axis=upper;radius=.065f;}else if(j==1){center=Vector3.Lerp(a,b,.22f);axis=upper;radius=.063f;}else if(j==2){center=Vector3.Lerp(a,b,.78f);axis=upper;radius=.057f;}else if(j==3){center=b;axis=bend;radius=.056f;}else if(j==4){center=Vector3.Lerp(b,wrist,.32f);axis=lower;radius=.050f;}else if(j==5){center=Vector3.Lerp(b,wrist,.80f);axis=lower;radius=.040f;}else{center=end;axis=f;radius=.034f;}
                Vector3 x=Vector3.ProjectOnPlane(reference,axis).normalized;if(x.sqrMagnitude<.01f)x=Vector3.ProjectOnPlane(Vector3.up,axis).normalized;if(x.sqrMagnitude<.01f)x=Vector3.ProjectOnPlane(Vector3.right,axis).normalized;Vector3 y=Vector3.Cross(axis,x).normalized;
                for(int k=0;k<SleeveSides;k++){float angle=k*2*Mathf.PI/SleeveSides;float fold=1+.025f*Mathf.Sin(k*2.1f+j*1.9f);verts[j*SleeveSides+k]=root.InverseTransformPoint(center+(x*Mathf.Cos(angle)+y*Mathf.Sin(angle)*.86f)*(radius*scale*fold));}
            }
            verts[verts.Length-2]=root.InverseTransformPoint(start);verts[verts.Length-1]=root.InverseTransformPoint(end);mesh.vertices=verts;mesh.RecalculateNormals();mesh.RecalculateBounds();
        }
        void UpdateWristClosure(int i,bool hasPose,float scale){
            if(!cuffs[i])return;bool show=hasPose&&western&&westernSkin&&showBody;wristLiners[i].gameObject.SetActive(false);cuffs[i].gameObject.SetActive(false);if(sleeveRenderers[i])sleeveRenderers[i].enabled=show;if(!show)return;UpdateSleeve(i,scale);
            Vector3 wrist=solvedWrists[i],direction=solvedHandRotations[i]*Vector3.forward,forearm=(wrist-armElbows[i]).normalized;
            if(forearm.sqrMagnitude<.01f)forearm=direction;
            // Extend under the sleeve and into the closed physical hand without stretching either mesh.
            cuffs[i].gameObject.SetActive(true);FitClosure(cuffs[i],wrist-direction*.025f,wrist+direction*.009f,.068f*scale,.052f*scale);
        }
        void OnDestroy(){if(closedLinerMesh)Destroy(closedLinerMesh);if(linerMaterial)Destroy(linerMaterial);if(cuffMaterial)Destroy(cuffMaterial);if(sleeveMaterial)Destroy(sleeveMaterial);foreach(var m in sleeveMeshes)if(m)Destroy(m);}
        Transform Part(string label,PrimitiveType type,Color color){
            var go=GameObject.CreatePrimitive(type);go.name=label;go.transform.SetParent(root,false);
            var col=go.GetComponent<Collider>();col.enabled=false;Destroy(col);
            var renderer=go.GetComponent<Renderer>();colors.Clear();colors.SetColor("_Color",color);colors.SetColor("_BaseColor",color);renderer.SetPropertyBlock(colors);
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
            return go.transform;
        }
        public void SetTracking(bool h,bool l,bool r,bool bodyVisible=true){headTracked=h;leftTracked=l;rightTracked=r;showBody=bodyVisible;if(!h){initialized=false;waistReady=false;}}
        public void ResetFeet(){initialized=false;waistReady=false;stepping=-1;}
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
        Vector3 FootTarget(Vector3 hip,Vector3 side,float s,Vector3 ahead){
            // Lab floor is planar; avoid placing avatar feet on NPCs. Future terrain needs a ground probe.
            Vector3 p=hip+side*(s*.145f)+ahead;p.y=floor.position.y+.065f;return p;
        }
        void LateUpdate(){
            if(!root||!head)return;
            bool visible=headTracked&&showBody;
            if(root.gameObject.activeSelf!=visible)root.gameObject.SetActive(visible);
            if(!headTracked){waistReady=false;initialized=false;stepping=-1;WaistUpdated?.Invoke();return;}
            float dt=Mathf.Clamp(Time.unscaledDeltaTime,.001f,.05f);
            float offset=menu?menu.AppliedOffset:0;
            Vector3 h=head.position;
            Vector3 heading=Flat(head.forward);
            if(heading.sqrMagnitude>.03f)heading.Normalize();else heading=forward;
            if(!waistReady){forward=heading;waistReady=true;}
            else{
                // Preserve torso direction during ordinary head glances; artificial turning rotates the body too.
                forward=Flat((floor.rotation*Quaternion.Inverse(previousOriginRotation))*forward).normalized;
                if(forward.sqrMagnitude<.01f)forward=heading;
                float angle=Vector3.SignedAngle(forward,heading,Vector3.up);
                Vector3 desired=Quaternion.AngleAxis(Mathf.Sign(angle)*Mathf.Max(0,Mathf.Abs(angle)-48f),Vector3.up)*forward;
                if(leftTracked&&rightTracked&&leftHand&&rightHand){
                    Vector3 across=Flat(rightHand.position-leftHand.position);
                    if(across.magnitude>.32f&&Vector3.Dot(across.normalized,Vector3.Cross(Vector3.up,forward))>.55f&&Mathf.Abs(leftHand.position.y-rightHand.position.y)<.36f){
                        Vector3 handFacing=Vector3.Cross(across.normalized,Vector3.up);
                        if(Vector3.Angle(handFacing,heading)<65f)desired=Vector3.Slerp(desired,handFacing,.35f);
                    }
                }
                forward=Vector3.RotateTowards(forward,desired,dt*2.4f,0).normalized;
            }
            previousOriginRotation=floor.rotation;
            WaistUpdated?.Invoke();
            if(!Application.isFocused){initialized=false;stepping=-1;return;}
            Vector3 side=Vector3.Cross(Vector3.up,forward).normalized;
            // Calibrated avatar proportions stay constant while physically crouching.
            float scale=Mathf.Clamp((menu?menu.targetEyeHeight:EuphoriaRig.NominalEyeHeight)/1.68f,.75f,1.3f);
            float eye=Mathf.Max(.25f,h.y-floor.position.y);
            Vector3 hip=h-forward*(.095f*scale)-Vector3.up*(.73f*scale);
            hip.y=Mathf.Clamp(hip.y,floor.position.y+.30f*scale,floor.position.y+.96f*scale);
            Quaternion facing=Quaternion.LookRotation(forward,Vector3.up);
            Vector3 velocity=initialized?Flat(h-lastHead)/dt:Vector3.zero;
            bool replant=!initialized||Mathf.Abs(lastOffset-offset)>.001f||Flat(h-lastHead).magnitude>.45f;
            if(replant){for(int i=0;i<2;i++){plants[i]=FootTarget(hip,side,i==0?-1:1,Vector3.zero);plantRot[i]=facing;}stepping=-1;velocity=Vector3.zero;initialized=true;}
            lastHead=h;lastOffset=offset;
            Vector3 lead=Vector3.ClampMagnitude(velocity*.10f,.18f*scale);
            if(stepping<0){
                int chosen=-1;float best=0;
                for(int i=0;i<2;i++){
                    Vector3 desired=FootTarget(hip,side,i==0?-1:1,lead);
                    float error=Vector3.Distance(desired,plants[i]);float yaw=Quaternion.Angle(plantRot[i],facing);
                    float score=Mathf.Max(error/(.20f*scale),yaw/48f)+(i!=lastStep?.08f:0);
                    if((error>.20f*scale||yaw>48f)&&score>best){best=score;chosen=i;}
                }
                if(chosen>=0){stepping=chosen;stepClock=0;stepStart=plants[chosen];stepStartRot=plantRot[chosen];stepEnd=FootTarget(hip,side,chosen==0?-1:1,lead);stepEndRot=facing;}
            }
            if(stepping>=0){stepClock+=dt;float t=Mathf.Clamp01(stepClock/StepDuration);float eased=t*t*(3-2*t);plants[stepping]=Vector3.Lerp(stepStart,stepEnd,eased)+Vector3.up*Mathf.Sin(t*Mathf.PI)*.085f*scale;plantRot[stepping]=Quaternion.Slerp(stepStartRot,stepEndRot,eased);if(t>=1){lastStep=stepping;CampaignChapter.FootPlanted(stepEnd,.065f,Mathf.Max(velocity.magnitude,Flat(stepEnd-stepStart).magnitude/StepDuration),true);stepping=-1;}}
            if(!visible)return;
            // Prevent near-camera torso clipping while crouching; hide neck/chest in extreme low pose.
            Vector3 shoulder=h-forward*(.09f*scale)-Vector3.up*(.24f*scale);
            shoulder.y=Mathf.Max(hip.y+.12f*scale,shoulder.y);
            // Keep upper body geometry below the eye even at extreme crouch height; never disable the arm solver.
            shoulder.y=Mathf.Min(shoulder.y,h.y-.20f*scale);
            if(hip.y>shoulder.y-.12f*scale)hip.y=shoulder.y-.12f*scale;
            bool torsoVisible=eye>.25f*scale;
            chest.gameObject.SetActive(torsoVisible);neck.gameObject.SetActive(false);
            Segment(hips,hip-Vector3.up*.09f*scale,hip+Vector3.up*.12f*scale,.29f*scale);
            Segment(chest,hip+Vector3.up*.08f*scale,shoulder,.33f*scale);
            headVisual.position=h;headVisual.localScale=Vector3.one*.22f*scale;
            lastShoulder=shoulder;lastArmHead=h;lastArmScale=scale;lastTorsoVisible=torsoVisible;
            for(int i=0;i<2;i++){arms[i].upper.gameObject.SetActive(true);arms[i].lower.gameObject.SetActive(true);}
            SolveArms(shoulder,side,scale,torsoVisible);
            for(int i=0;i<2;i++){
                Limb leg=legs[i];Vector3 a=hip+side*(i==0?-.105f:.105f)*scale;
                Vector3 ankle=plants[i];
                // Keep foot endpoints connected even if a long stride exceeds nominal reach.
                float reach=Mathf.Clamp(Vector3.Distance(a,ankle)/(.88f*scale),1,1.20f);
                Vector3 knee=Bend(a,ref ankle,.45f*scale*reach,.43f*scale*reach,forward);
                Segment(leg.upper,a,knee,.14f*scale);Segment(leg.lower,knee,ankle,.11f*scale);
                leg.end.SetPositionAndRotation(ankle+plantRot[i]*new Vector3(0,-.025f*scale,.065f*scale),plantRot[i]);leg.end.localScale=new Vector3(.125f,.08f,.245f)*scale;
            }
            if(western)UpdateWesternSkin(visible,facing);
            bool lined=western&&westernSkin&&visible;
            chestLiner.gameObject.SetActive(lined&&torsoVisible);hipLiner.gameObject.SetActive(lined);collarLiner.gameObject.SetActive(lined&&torsoVisible);
            if(lined){FitClosure(chestLiner,hip+Vector3.up*.06f*scale,shoulder-Vector3.up*.025f*scale,.245f*scale,.18f*scale);FitClosure(hipLiner,hip-Vector3.up*.095f*scale,hip+Vector3.up*.13f*scale,.25f*scale,.17f*scale);FitClosure(collarLiner,shoulder-Vector3.up*.075f*scale,shoulder+Vector3.up*.055f*scale,.135f*scale,.11f*scale);}
        }
    }
}
