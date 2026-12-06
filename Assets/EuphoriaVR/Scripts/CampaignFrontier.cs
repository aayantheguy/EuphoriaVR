using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EuphoriaVR {
    // The frontier is a new authored layout; each part carries its own construction dimensions.
    // Mesh batching is spatial, not one world-sized batch, so Unity can frustum-cull sectors.
    public sealed partial class CampaignWorld {
        [Serializable] sealed class FrontierPart {
            public string n,m; public float x,y,z,a,b,c,rx,ry,rz; public bool solid,hidden;public int shape,phase;
        }
        [Serializable] sealed class FrontierSign {public string t;public float x,y,z,ry,size;public int phase;}
        [Serializable] sealed class FrontierPerson {public float x,z,dx,dz,ry;public int act,phase;}
        [Serializable] sealed class FrontierHorse {public float x,z,ry;public int phase;}
        [Serializable] sealed class FrontierData {
            public float[] bounds;public FrontierPart[] parts;public FrontierSign[] signs;public FrontierPerson[] people;public FrontierHorse[] horses;
        }
        public static Rect FrontierBounds=>new Rect(-47,-24,94,106);
        public static bool OutsideFrontier(Vector3 p,float margin){
            var b=FrontierBounds;return p.x<b.xMin-margin||p.x>b.xMax+margin||p.z<b.yMin-margin||p.z>b.yMax+margin;
        }
        static FrontierData LoadFrontier(){
            var asset=Resources.Load<TextAsset>("FrontierTown");
            if(!asset)throw new InvalidOperationException("Frontier geometry manifest absent");
            var d=JsonUtility.FromJson<FrontierData>(asset.text);
            if(d==null||d.parts==null||d.parts.Length<1000||d.bounds==null||d.bounds.Length!=4||d.bounds[0]!=-47||d.bounds[1]!=-24||d.bounds[2]!=47||d.bounds[3]!=82||d.signs==null||d.people==null||d.horses==null)throw new InvalidOperationException("Frontier geometry manifest invalid");
            return d;
        }
        static readonly string[] FrontierKeys={"wood","dark","floor","trim","green","blue","white","brick","stone","soil","road","rut","mud","rock","roof","roofEdge","canvas","cloth","red","hay","leather","metal","glass","water","ember","sign"};
        public static void ValidateFrontierLayout(){
            ValidateCustomFrontierMeshes();ValidateFrontierArchitecture();var d=LoadFrontier();var known=new HashSet<string>(FrontierKeys);bool counter=false;
            foreach(var p in d.parts){
                if(p==null||string.IsNullOrEmpty(p.n)||!known.Contains(p.m)||p.a<=0||p.b<=0||p.c<=0||p.shape<0||p.shape>=5+CustomFrontierMeshCount||p.phase<0||p.phase>2||float.IsNaN(p.x+p.y+p.z+p.a+p.b+p.c+p.rx+p.ry+p.rz)||float.IsInfinity(p.x+p.y+p.z+p.a+p.b+p.c+p.rx+p.ry+p.rz))throw new InvalidOperationException("Invalid frontier part");
                if(p.n=="Registration / counter top")counter=p.solid&&p.phase==1&&Mathf.Abs(p.y+p.b*.5f-1.03f)<.001f;
            }
            if(!counter)throw new InvalidOperationException("Frontier signature support misplaced");
            Debug.Log("Frontier manifest PASS: "+d.parts.Length+" original geometry parts; registration counter anchor validated.");
        }
        readonly Dictionary<string,Material> frontierPalette=new();
        static readonly Dictionary<int,Texture2D[]> frontierMaps=new();
        FrontierData frontierData;int frontierPhase;Transform[] frontierActors;bool frontierTitle;
        CampaignChapter frontierChapter;FrontierNavigation frontierNavigation;
        public void BindFrontierCombat(CampaignChapter chapter){frontierChapter=chapter;}
        float nextPopulationCheck;
        static bool InPhase(int value,int phase)=>value==0||value==phase;
        Material FrontierMaterial(string name,Color color,int grain){
            var shader=Resources.Load<Shader>("CampaignSurface");
            if(!shader)throw new InvalidOperationException("Missing frontier shader");
            var mat=new Material(shader){name="Frontier / "+name,color=color,enableInstancing=true};
            mats.Add(mat);mat.SetFloat("_FrontierNaturalLight",1);mat.SetFloat("_Glossiness",grain==6?.32f:.08f);mat.SetFloat("_ContactAO",grain==1||grain==3||grain==9?.85f:.25f);
            if(grain==0)return mat;
            if(!frontierMaps.TryGetValue(grain,out var maps)||!maps[0]||!maps[1]){
                var a=Resources.Load<Texture2D>("FrontierTextures/Albedo"+grain);
                var d=Resources.Load<Texture2D>("FrontierTextures/Detail"+grain);
                maps=a&&d?new[]{a,d}:GenerateFrontierMaps(grain,false);
                frontierMaps[grain]=maps;
            }
            mat.mainTexture=maps[0];mat.SetTexture("_SurfaceDetail",maps[1]);
            mat.SetFloat("_WorldTiling",grain==1?.78f:grain==3?.54f:grain==4?.42f:grain==9?.56f:1.0f);
            mat.SetFloat("_DetailStrength",grain==7?.43f:grain==4?.79f:.76f);
            return mat;
        }
        void Palette(){
            void Add(string key,float r,float g,float b,int grain){frontierPalette.Add(key,FrontierMaterial(key,new Color(r,g,b),grain));}
            Add("wood",.70f,.49f,.31f,1);Add("dark",.31f,.22f,.17f,1);Add("floor",.54f,.41f,.29f,1);
            Add("trim",.78f,.69f,.52f,1);Add("green",.39f,.49f,.36f,1);Add("blue",.38f,.48f,.52f,1);
            Add("white",.83f,.78f,.66f,2);Add("brick",.61f,.32f,.24f,3);Add("stone",.62f,.58f,.47f,9);
            Add("soil",.71f,.52f,.36f,4);Add("road",.64f,.47f,.32f,4);Add("rut",.45f,.32f,.23f,4);Add("mud",.36f,.28f,.22f,4);
            Add("rock",.59f,.43f,.29f,9);Add("roof",.30f,.32f,.32f,8);Add("roofEdge",.40f,.41f,.39f,6);
            Add("canvas",.88f,.78f,.59f,7);Add("cloth",.37f,.31f,.36f,7);Add("red",.60f,.27f,.23f,7);
            Add("hay",.80f,.65f,.33f,1);Add("leather",.44f,.29f,.19f,5);Add("metal",.28f,.31f,.30f,6);
            Add("glass",.18f,.28f,.29f,6);Add("water",.31f,.48f,.46f,0);Add("ember",.95f,.59f,.24f,0);Add("sign",.26f,.31f,.28f,1);
        }
        // New seamless relief/albedo set, intentionally separate from the earlier WesternMaterials archive.
        public static Texture2D[] GenerateFrontierMaps(int kind,bool readable){
            const int n=512;int count=n*n;var color=new Color32[count];var height=new float[count];var detail=new Color32[count];var rough=new float[count];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float u=x/(float)n,v=y/(float)n;
                float a=PeriodicNoise(u,v,8,290+kind*31),b=PeriodicNoise(u,v,32,771+kind*17),c=PeriodicNoise(u,v,128,913+kind*21);
                float t=.78f+(a-.5f)*.22f+(b-.5f)*.13f+(c-.5f)*.07f,h=.50f+(b-.5f)*.12f+(c-.5f)*.06f,rr=.78f;
                float rust=0;
                if(kind==1){
                    float board=Mathf.Repeat(u*5,1);float grain=Mathf.Sin((u+.007f*Mathf.Sin(v*6*Mathf.PI)+.009f*b)*Mathf.PI*2*72);
                    float gap=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.012f,.055f,Mathf.Min(board,1-board)));
                    float knot=Mathf.Exp(-38f*(Mathf.Pow((board-.37f)*.9f,2)+Mathf.Pow((v-.62f)*2.4f,2)));
                    t=(t+grain*.07f-knot*.20f)*Mathf.Lerp(.56f,1,gap);h=Mathf.Lerp(.20f,h+grain*.045f-knot*.04f,gap);rr=.80f;
                }else if(kind==3||kind==9){
                    float row=v*(kind==3?12:6),xx=Mathf.Repeat(u*(kind==3?6:4)+Mathf.Floor(row)*.5f,1),yy=Mathf.Repeat(row,1);
                    float edge=Mathf.Min(Mathf.Min(xx,1-xx),Mathf.Min(yy,1-yy))-.035f*(b-.5f);
                    float raised=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.025f,.085f,edge));
                    t=Mathf.Lerp(.48f,t+(a-.5f)*.12f,raised);h=Mathf.Lerp(.18f,.52f+(c-.5f)*.10f,raised);rr=.88f;
                }else if(kind==2){float chip=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.70f,.88f,a+b*.20f));t-=chip*.24f;h-=chip*.16f;rr=.90f;}
                else if(kind==4){float grit=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.76f,.95f,c));t-=grit*.18f+(1-a)*.08f;h+=grit*.10f;rr=.93f;}
                else if(kind==5){float crease=Mathf.Abs(Mathf.Sin((u+v*.35f+b*.04f)*Mathf.PI*2*17));t-=crease*.07f;h-=crease*.06f;rr=.68f;}
                else if(kind==6){rust=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,.86f,a+b*.18f));t-=rust*.18f;h+=rust*.07f;rr=.43f+rust*.43f;}
                else if(kind==7){float weave=Mathf.Sin(u*2*Mathf.PI*96)*Mathf.Sin(v*2*Mathf.PI*96);t+=weave*.035f;h+=weave*.035f;rr=.86f;}
                else if(kind==8){float lap=Mathf.Repeat(v*8,1);float seam=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.015f,.10f,lap));t*=Mathf.Lerp(.68f,1,seam);h-=.10f*(1-seam);rr=.87f;}
                int k=y*n+x;height[k]=h;rough[k]=Mathf.Clamp01(rr+(c-.5f)*.16f);
                color[k]=new Color(Mathf.Clamp01(t+rust*.13f),Mathf.Clamp01(t*(kind==4?.94f:.98f)-rust*.05f),Mathf.Clamp01(t*(kind==4?.86f:.94f)-rust*.11f),1);
            }
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                int i=y*n+x;float dx=height[y*n+(x+1)%n]-height[y*n+(x+n-1)%n],dy=height[((y+1)%n)*n+x]-height[((y+n-1)%n)*n+x];
                var normal=new Vector3(-dx*3.4f,-dy*3.4f,1).normalized;
                detail[i]=new Color(normal.x*.5f+.5f,normal.y*.5f+.5f,rough[i],Mathf.Lerp(.52f,1,Mathf.Clamp01(height[i]*1.8f)));
            }
            Texture2D Make(Color32[] pixels,bool linear){var tex=new Texture2D(n,n,TextureFormat.RGBA32,true,linear){wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4,name="Frontier "+kind+(linear?" relief":" albedo")};tex.SetPixels32(pixels);tex.Apply(true,!readable);return tex;}
            return new[]{Make(color,false),Make(detail,true)};
        }
        static Mesh FrontierPoly(bool pyramid){
            var verts=new List<Vector3>();var ids=new List<int>();var uv=new List<Vector2>();
            void Face(params Vector3[] corners){
                // All faces point away from the centre. Duplicate vertices for hard architectural edges.
                Vector3 centre=Vector3.zero;foreach(var c in corners)centre+=c;centre/=corners.Length;
                if(Vector3.Dot(Vector3.Cross(corners[1]-corners[0],corners[2]-corners[0]),centre)<0)Array.Reverse(corners);
                int first=verts.Count;for(int i=0;i<corners.Length;i++){verts.Add(corners[i]);uv.Add(new Vector2(corners[i].x+.5f,corners[i].z+.5f));}
                for(int i=1;i<corners.Length-1;i++){ids.Add(first);ids.Add(first+i);ids.Add(first+i+1);}
            }
            Vector3 a=new Vector3(-.5f,-.5f,-.5f),b=new Vector3(.5f,-.5f,-.5f),c=new Vector3(.5f,-.5f,.5f),d=new Vector3(-.5f,-.5f,.5f);
            Face(a,b,c,d);
            if(pyramid){Vector3 top=new Vector3(0,.5f,0);Face(a,b,top);Face(b,c,top);Face(c,d,top);Face(d,a,top);}
            else{Vector3 e=new Vector3(0,.5f,-.5f),f=new Vector3(0,.5f,.5f);Face(a,b,e);Face(c,d,f);Face(b,c,f,e);Face(d,a,e,f);}
            var m=new Mesh{name=pyramid?"Original steeple":"Original gable"};m.SetVertices(verts);m.SetUVs(0,uv);m.SetTriangles(ids,0);m.RecalculateNormals();m.RecalculateBounds();return m;
        }
        void BuildFrontier(bool alley,bool title){
            frontierData=LoadFrontier();frontierPhase=alley?2:1;frontierTitle=title;Palette();if(!title)frontierNavigation=new FrontierNavigation(frontierPhase);
            frontierActors=new Transform[frontierData.people.Length];nextPopulationCheck=0;
            var scenery=new GameObject("FRONTIER / original districts").transform;scenery.SetParent(transform,false);
            var collision=new GameObject("FRONTIER / collision").transform;collision.SetParent(transform,false);
            Mesh Primitive(PrimitiveType type){var g=GameObject.CreatePrimitive(type);g.SetActive(false);var mesh=g.GetComponent<MeshFilter>().sharedMesh;Destroy(g);return mesh;}
            var meshes=new List<Mesh>{Primitive(PrimitiveType.Cube),Primitive(PrimitiveType.Cylinder),Primitive(PrimitiveType.Sphere),FrontierPoly(false),FrontierPoly(true)};
            combinedMeshes.Add(meshes[3]);combinedMeshes.Add(meshes[4]);
            foreach(var mesh in BuildCustomFrontierMeshes()){meshes.Add(mesh);combinedMeshes.Add(mesh);}
            var buckets=new Dictionary<(Material,int,int,bool),List<CombineInstance>>();
            foreach(var p in frontierData.parts){
                if(!InPhase(p.phase,frontierPhase))continue;
                Vector3 pos=new Vector3(p.x,p.y,p.z),size=new Vector3(p.a,p.b,p.c);
                Quaternion rotation=Quaternion.Euler(p.rx,p.ry,p.rz);
                Vector3 meshScale=size;if(p.shape==1)meshScale.y*=.5f;
                bool cast=p.b>.05f&&Mathf.Max(p.a,p.b,p.c)<65f&&p.n!="outer ridge";
                var key=(frontierPalette[p.m],Mathf.FloorToInt(p.x/12f),Mathf.FloorToInt(p.z/12f),cast);
                if(!buckets.TryGetValue(key,out var batch)){batch=new List<CombineInstance>();buckets.Add(key,batch);}
                if(!p.hidden)batch.Add(new CombineInstance{mesh=meshes[p.shape],transform=Matrix4x4.TRS(pos,rotation,meshScale)});
                if(p.solid&&!title&&!(p.hidden&&(p.n.EndsWith(" / roof")||p.n.EndsWith(" / pitched roof")||p.n.EndsWith(" / flat roof")))){
                    var g=new GameObject(p.n+" collider");g.transform.SetParent(collision,false);g.transform.localPosition=pos;g.transform.localRotation=rotation;var box=g.AddComponent<BoxCollider>();box.size=size;
                }
            }
            BuildFrontierArchitecture(scenery,frontierPhase);
            foreach(var pair in buckets){
                if(pair.Value.Count==0)continue;
                var mesh=new Mesh{name="Original frontier sector",indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(pair.Value.ToArray(),true,true);mesh.RecalculateBounds();combinedMeshes.Add(mesh);
                var g=new GameObject("Sector "+pair.Key.Item2+" / "+pair.Key.Item3+" / "+pair.Key.Item1.name);g.transform.SetParent(scenery,false);g.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=g.AddComponent<MeshRenderer>();renderer.sharedMaterial=pair.Key.Item1;renderer.shadowCastingMode=pair.Key.Item4?ShadowCastingMode.On:ShadowCastingMode.Off;renderer.receiveShadows=true;
            }
            foreach(var s in frontierData.signs)if(InPhase(s.phase,frontierPhase)){
                Text(scenery,s.t,new Vector3(s.x,s.y,s.z),s.size,new Color(.93f,.84f,.66f),Quaternion.Euler(0,s.ry,0));
            }
            if(!title){
                foreach(var h in frontierData.horses)if(InPhase(h.phase,frontierPhase))Horse(new Vector3(h.x,0,h.z),h.ry);
                if(!alley){
                    OfficerHead=Person(new Vector3(0,.03f,5.85f),new Color(.25f,.33f,.34f),false,"Clerk");
                    var actor=OfficerHead.parent.GetComponent<CampaignTownMotion>();actor.SetActivity(CampaignTownMotion.Activity.Clerk);if(actor.Continuous)OfficerHead.parent.rotation=Quaternion.Euler(0,180,0);
                    // Newly constructed entry rewards; signature paper and tracked pencil remain mission systems.
                    EntryMedal=new GameObject("Frontier race medal");EntryMedal.transform.SetParent(transform,false);EntryMedal.transform.localPosition=new Vector3(-.45f,1.05f,4.88f);
                    Visual(EntryMedal.transform,PrimitiveType.Cylinder,"Stamped bronze",Vector3.zero,new Vector3(.068f,.008f,.068f),Gold,Quaternion.identity);
                    Visual(EntryMedal.transform,PrimitiveType.Cylinder,"Inset face",Vector3.up*.008f,new Vector3(.051f,.003f,.051f),Dark,Quaternion.identity);
                    Text(EntryMedal.transform,"SBR",Vector3.up*.014f,.00048f,Gold.color,Quaternion.Euler(90,0,0));
                    EntryBadge=new GameObject("Frontier rider badge");EntryBadge.transform.SetParent(transform,false);EntryBadge.transform.localPosition=new Vector3(.48f,1.052f,4.88f);
                    Visual(EntryBadge.transform,PrimitiveType.Cube,"Badge plate",Vector3.zero,new Vector3(.105f,.009f,.067f),Canvas,Quaternion.identity);
                    Text(EntryBadge.transform,"B-637",new Vector3(0,.006f,0),.0014f,Dark.color,Quaternion.Euler(90,0,0));
                    EntryMedal.SetActive(false);EntryBadge.SetActive(false);
                    LooseFrontierProp("ink bottle",new Vector3(.89f,1.17f,4.72f),new Vector3(.10f,.25f,.10f),.12f,true,"glass");
                    LooseFrontierProp("seal stamp",new Vector3(.52f,1.105f,5.13f),new Vector3(.09f,.14f,.09f),.10f,true,"wood");
                }
                LooseFrontierProp("saloon tin cup",new Vector3(-33.4f,1.15f,42.30f),new Vector3(.13f,.13f,.13f),.10f,true,"metal");
                LooseFrontierProp("dropped packing box",new Vector3(-3.7f,.29f,11.2f),new Vector3(.55f,.55f,.55f),1.8f,false,"wood");
            }
            Debug.Log("Frontier runtime: "+buckets.Count+" spatial material sectors; phase "+frontierPhase+"; new geometry loaded.");
        }
        void LooseFrontierProp(string label,Vector3 p,Vector3 size,float mass,bool cylinder,string material){
            var g=new GameObject("Grabbable / "+label);g.transform.SetParent(transform,false);g.transform.localPosition=p;
            var visual=Visual(g.transform,cylinder?PrimitiveType.Cylinder:PrimitiveType.Cube,label,Vector3.zero,cylinder?new Vector3(size.x,size.y*.5f,size.z):size,frontierPalette[material],Quaternion.identity);
            if(cylinder)Visual(g.transform,PrimitiveType.Cylinder,"Rim",Vector3.up*(size.y*.48f),new Vector3(size.x*1.07f,.012f,size.z*1.07f),frontierPalette["dark"],Quaternion.identity);
            var box=g.AddComponent<BoxCollider>();box.size=size;var body=g.AddComponent<Rigidbody>();body.mass=mass;body.interpolation=RigidbodyInterpolation.Interpolate;body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;body.maxDepenetrationVelocity=1.5f;
        }
        void TickFrontierPopulation(Vector3 observer){
            if(frontierData==null||frontierTitle||Time.unscaledTime<nextPopulationCheck||!Application.isFocused)return;
            nextPopulationCheck=Time.unscaledTime+.65f;
            var order=new List<int>();for(int i=0;i<frontierData.people.Length;i++){var p=frontierData.people[i];if(InPhase(p.phase,frontierPhase))order.Add(i);}
            float Distance(int i){var p=frontierData.people[i];var actor=frontierActors[i];var rig=actor?actor.GetComponent<EuphoriaRig>():null;var at=rig&&rig.pelvis?rig.pelvis.position:actor?actor.position:new Vector3(p.x,0,p.z);return (at-observer).sqrMagnitude;}
            order.Sort((a,b)=>Distance(a).CompareTo(Distance(b)));
            var wanted=new HashSet<int>();for(int i=0;i<Mathf.Min(8,order.Count);i++)if(Distance(order[i])<32f*32f)wanted.Add(order[i]);
            for(int i=0;i<frontierActors.Length;i++)if(frontierActors[i]){
                var root=frontierActors[i];var combat=root.GetComponent<CampaignOpponent>();
                bool active=combat?Distance(i)<36f*36f||!combat.CanSuspend:wanted.Contains(i);
                if(root.gameObject.activeSelf!=active)root.gameObject.SetActive(active);
            }
            foreach(int i in order){
                if(!wanted.Contains(i)||frontierActors[i])continue;
                var p=frontierData.people[i];var coat=Color.Lerp(new Color(.25f,.34f,.32f),new Color(.47f,.32f,.22f),(i%5)/4f);
                var h=Person(new Vector3(p.x,0,p.z),coat,true,"FrontierCivilian"+(i%5));var root=h.parent;frontierActors[i]=root;root.rotation=Quaternion.Euler(0,p.ry,0);
                var motion=root.GetComponent<CampaignTownMotion>();motion.SetActivity((CampaignTownMotion.Activity)Mathf.Clamp(p.act,0,5));
                if(frontierChapter){var contact=root.gameObject.AddComponent<FrontierCivilianContact>();contact.Setup(this,i);}
                if(frontierNavigation!=null){motion.SetActivity(CampaignTownMotion.Activity.Idle);root.gameObject.AddComponent<FrontierWander>().Setup(frontierNavigation,i,i%5);}
                break; // At most one high-detail actor creation per update.
            }
        }
        public bool PromoteCivilian(int index,Vector3 point,Vector3 incoming,float speed,float impulse){return ActivateCivilian(index,point,incoming,speed,impulse,true)!=null;}
        public Rigidbody GrabCivilian(int index,Vector3 point){return ActivateCivilian(index,point,Vector3.zero,0,0,false);}
        Rigidbody ActivateCivilian(int index,Vector3 point,Vector3 incoming,float speed,float impulse,bool punch){
            if(!frontierChapter||frontierChapter.IsMenu||frontierChapter.IsTransitioning||frontierChapter.DialogueActive||index<0||index>=frontierActors.Length)return null;
            var old=frontierActors[index];if(!old||old.GetComponent<EuphoriaRig>())return null;
            Vector3 feet=old.position;Quaternion rotation=old.rotation;
            if(!Physics.Raycast(feet+Vector3.up*.40f,Vector3.down,out var floor,.9f,~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer)),QueryTriggerInteraction.Ignore)||floor.normal.y<.6f||floor.rigidbody)return null;
            feet.y=EuphoriaRig.SpawnOriginY(floor.point.y);
            var root=new GameObject("Frontier civilian / physical combat");root.transform.SetParent(transform,false);root.transform.position=feet;
            var rig=root.AddComponent<EuphoriaRig>();rig.enableSelectiveSelfCollision=false;rig.muscleStrength=.99f;
            rig.Build(feet,"FrontierCivilian"+(index%5));
            foreach(var body in root.GetComponentsInChildren<Rigidbody>()){body.position=feet+rotation*(body.position-feet);body.rotation=rotation*body.rotation;}
            var coat=Color.Lerp(new Color(.25f,.34f,.32f),new Color(.47f,.32f,.22f),(index%5)/4f);
            var skin=root.GetComponentInChildren<EuphoriaSmoothHuman>();if(skin)skin.SetWesternPalette(false,false,coat);
            var fighter=root.AddComponent<CampaignOpponent>();fighter.Setup(frontierChapter,rig,true);
            old.gameObject.SetActive(false);frontierActors[index]=root.transform;Destroy(old.gameObject);
            Physics.SyncTransforms();fighter.EnterPhysics();fighter.Hostile=true;
            Rigidbody nearest=rig.pelvis;float best=float.PositiveInfinity;
            foreach(var body in root.GetComponentsInChildren<Rigidbody>()){float dist=(body.worldCenterOfMass-point).sqrMagnitude;if(dist<best){nearest=body;best=dist;}}
            if(punch){fighter.PlayerPunch(point,Mathf.Clamp(speed,1.2f,8f));
            Vector3 direction=incoming.sqrMagnitude>.001f?incoming.normalized:root.transform.forward;
            nearest.AddForceAtPosition(direction*Mathf.Clamp(impulse*.15f,.15f,.8f),point,ForceMode.Impulse);
            rig.Condition.QueuePunch(nearest,point,speed,impulse);rig.Balance.NotifyImpact(nearest,point,direction*Mathf.Clamp(speed*.85f+impulse*.18f,1.2f,8f));
            }
            TrackContact(rig.pelvis.transform,.88f,.72f);return nearest;
        }
        static readonly Vector3[] RoadNodes={
            new Vector3(0,0,-20),new Vector3(0,0,-10),new Vector3(0,0,5),new Vector3(0,0,23),new Vector3(0,0,51),new Vector3(0,0,73),
            new Vector3(-24,0,-20),new Vector3(-24,0,23),new Vector3(-24,0,51),new Vector3(-24,0,60),
            new Vector3(24,0,-20),new Vector3(24,0,23),new Vector3(24,0,51),new Vector3(24,0,60),
            new Vector3(-44,0,23),new Vector3(-44,0,51),new Vector3(44,0,23),new Vector3(44,0,51)
        };
        bool[,] roadLinks;
        static bool ClearRoad(Vector3 a,Vector3 b){
            Vector3 d=b-a;d.y=0;
            return d.sqrMagnitude<.04f||!Physics.SphereCast(a+Vector3.up*.70f,.24f,d.normalized,out _,Mathf.Max(0,d.magnitude-.10f),~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer)),QueryTriggerInteraction.Ignore);
        }
        public Vector3 FrontierChaseTarget(Vector3 from,Vector3 goal,out bool waypoint){
            from.y=goal.y=0;waypoint=false;if(ClearRoad(from,goal))return goal;
            int n=RoadNodes.Length;if(roadLinks==null){roadLinks=new bool[n,n];for(int a=0;a<n;a++)for(int b=a+1;b<n;b++)if((Mathf.Abs(RoadNodes[a].x-RoadNodes[b].x)<.01f||Mathf.Abs(RoadNodes[a].z-RoadNodes[b].z)<.01f)&&ClearRoad(RoadNodes[a],RoadNodes[b]))roadLinks[a,b]=roadLinks[b,a]=true;}
            var dist=new float[n];var first=new int[n];var used=new bool[n];for(int i=0;i<n;i++){dist[i]=float.PositiveInfinity;first[i]=-1;if(ClearRoad(from,RoadNodes[i])){dist[i]=Vector3.Distance(from,RoadNodes[i]);first[i]=i;}}
            float best=float.PositiveInfinity;int bestFirst=-1;
            for(int step=0;step<n;step++){
                int u=-1;for(int i=0;i<n;i++)if(!used[i]&&(u<0||dist[i]<dist[u]))u=i;
                if(u<0||float.IsInfinity(dist[u]))break;used[u]=true;
                float toGoal=Vector3.Distance(RoadNodes[u],goal);
                if(dist[u]+toGoal<best&&ClearRoad(RoadNodes[u],goal)){best=dist[u]+toGoal;bestFirst=first[u];}
                for(int v=0;v<n;v++)if(roadLinks[u,v]&&!used[v]){
                    float nd=dist[u]+Vector3.Distance(RoadNodes[u],RoadNodes[v]);
                    if(nd<dist[v]){dist[v]=nd;first[v]=Vector3.Distance(from,RoadNodes[first[u]])<.55f?v:first[u];}
                }
            }
            if(bestFirst>=0){waypoint=true;return RoadNodes[bestFirst];}
            // No clear route: wait rather than walking through a building.
            waypoint=true;return from;
        }
    }
}
