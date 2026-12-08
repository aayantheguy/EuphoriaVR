using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EuphoriaVR {
    // The authored town plan is the single source of truth for scale, placements and mission anchors.
    // Runtime construction keeps the original VR physics and mission interaction systems.
    public sealed partial class CampaignWorld {
        [Serializable] sealed class TownPlan {
            public string name;public int version;
            public float minX,maxX,minZ,maxZ,visualMin,visualMax;
            public Building[] buildings;public Road[] roads;public TownPoint[] points;public Actor[] actors;
        }
        [Serializable] sealed class Building {
            public string id,district,style,roof,label;public float x,z,w,d,h,yaw;public bool open;
        }
        [Serializable] sealed class Road {public string id;public float width,x1,z1,x2,z2;}
        [Serializable] sealed class TownPoint {public string id;public float x,z;}
        [Serializable] sealed class Actor {public string id,activity,role;public float x,z,gx,gz,yaw;public RoutineStop[] stops;}
        [Serializable] public sealed class RoutineStop {public float x,z,dwell;public string activity;}
        static TownPlan plan;
        static TownPlan Plan {
            get {
                if(plan==null){
                    var asset=Resources.Load<TextAsset>("FrontierLayout");
                    if(!asset)throw new InvalidOperationException("Missing authored frontier layout");
                    plan=JsonUtility.FromJson<TownPlan>(asset.text);
                    if(plan==null||(plan.version!=1&&plan.version!=2)||plan.buildings==null||plan.points==null||plan.roads==null||plan.actors==null)
                        throw new InvalidOperationException("Invalid frontier layout");
                }
                return plan;
            }
        }
        public bool FrontierActive{get;private set;}
        public static Rect FrontierBounds=>Rect.MinMaxRect(Plan.minX,Plan.minZ,Plan.maxX,Plan.maxZ);
        public static bool FrontierContains(Vector3 p,float margin=0){
            var b=FrontierBounds;return p.x>=b.xMin-margin&&p.x<=b.xMax+margin&&p.z>=b.yMin-margin&&p.z<=b.yMax+margin;
        }
        public static Vector3 FrontierPoint(string name){
            foreach(var p in Plan.points)if(p.id==name)return new Vector3(p.x,FrontierHeight(p.x,p.z),p.z);
            throw new ArgumentException("Unknown frontier mission anchor "+name);
        }
        // Linear east ridge, with larger landforms only outside the player bounds. Mesh samples
        // use 2 m spacing, so the walkable grade is identical to the locomotion floor function.
        public static float FrontierHeight(float x,float z){
            float ridge=Mathf.Clamp((x-56f)*.08f,0,2.56f);
            float coast=-Mathf.Clamp((-x-64f)*.13f,0,2.8f);
            float north=Mathf.Max(0,z-72f)*.17f;
            float south=Mathf.Max(0,-z-52f)*.08f;
            float outer=Mathf.Clamp01(Mathf.Max(Mathf.Max(0,z-72f),Mathf.Max(0,x-72f))/18f);
            return ridge+coast+north+south+outer*(2f+Mathf.Sin(x*.09f)*1.5f+Mathf.Sin(z*.13f));
        }
        public static int ValidateFrontierLayout(){
            var p=Plan;var b=FrontierBounds;
            if(b.width*b.height<14000||p.buildings.Length<28||p.roads.Length<6)throw new InvalidOperationException("Frontier scale regression");
            var ids=new HashSet<string>();var districts=new HashSet<string>();int open=0;
            foreach(var q in p.buildings){
                if(!ids.Add(q.id)||q.w<5||q.d<(q.id=="registration"?4.8f:5f)||q.h<3)throw new InvalidOperationException("Invalid frontier building "+q.id);
                districts.Add(q.district);if(q.open)open++;
                float hx=Mathf.Abs(q.yaw)%180==90?q.d*.5f:q.w*.5f,hz=Mathf.Abs(q.yaw)%180==90?q.w*.5f:q.d*.5f;
                if(!FrontierContains(new Vector3(q.x-hx,0,q.z-hz))||!FrontierContains(new Vector3(q.x+hx,0,q.z+hz)))throw new InvalidOperationException("Building outside frontier bounds "+q.id);
            }
            if(districts.Count<7||open<16)throw new InvalidOperationException("Frontier district/interior regression");
            foreach(var key in new[]{"race_spawn","registration_approach","flashback_spawn","stranger","deputy_a","deputy_b","escape","lookout"}){
                if(!FrontierContains(FrontierPoint(key)))throw new InvalidOperationException("Mission anchor outside playable world: "+key);
            }
            return p.buildings.Length;
        }

        readonly Dictionary<string,Material> frontierMaterials=new();
        readonly List<Transform> frontierCrowd=new();
        float frontierCrowdAt;CampaignTownNavigation townNavigation;
        Material frontierRoad,frontierRuts,frontierRoof,frontierStone,frontierGlass,frontierMud;
        readonly Dictionary<Material,Material> groundMaterials=new();readonly List<MeshRenderer> terrainRenderers=new();
        Material GroundMaterial(Material source){
            if(groundMaterials.TryGetValue(source,out var cached)&&cached)return cached;
            var shader=Resources.Load<Shader>("CampaignGround");if(!shader||!shader.isSupported)shader=Shader.Find("Unlit/Texture");
            if(!shader||!shader.isSupported){Debug.LogError("Ground shader unavailable; retaining original material.");return source;}
            var mat=new Material(shader){name=source.name+" / independent ground",color=source.color};mat.mainTexture=source.mainTexture?source.mainTexture:Texture2D.whiteTexture;mat.mainTextureScale=source.mainTextureScale;mats.Add(mat);groundMaterials.Add(source,mat);return mat;
        }
        Material FMat(string key,Color color,int grain){
            if(frontierMaterials.TryGetValue(key,out var m))return m;
            m=Mat("Frontier / "+key,color,grain);frontierMaterials.Add(key,m);return m;
        }
        Vector3 FGround(float x,float z,float lift=0)=>new Vector3(x,FrontierHeight(x,z)+lift,z);
        IEnumerator BuildFrontierStages(bool alley,Action<float,string> report){
            ValidateFrontierLayout();FrontierActive=true;
            frontierRoad=FMat("Compacted road",new Color(.58f,.43f,.30f),4);
            frontierRuts=FMat("Wheel-polished dirt",new Color(.39f,.29f,.21f),4);
            frontierMud=FMat("Damp service yard",new Color(.34f,.25f,.20f),4);
            frontierRoof=FMat("Weathered roofing",new Color(.31f,.25f,.22f),1);
            frontierStone=FMat("Rough foundation stone",new Color(.47f,.43f,.37f),3);
            frontierGlass=FMat("Dark reflected window",new Color(.14f,.22f,.25f),0);frontierGlass.SetFloat("_Reflection",.90f);frontierGlass.SetFloat("_Glossiness",.83f);frontierMud.SetFloat("_Reflection",.34f);frontierMud.SetFloat("_Glossiness",.34f);frontierMud.SetFloat("_RoughnessBias",-.28f);
            BuildFrontierTerrain();report?.Invoke(.32f,"Terrain and ground collision ready");yield return null;
            foreach(var road in Plan.roads)BuildFrontierRoad(road);report?.Invoke(.39f,"Road network ready");yield return null;
            int built=0;foreach(var b in Plan.buildings){
                if(b.id=="registration"&&!alley){
                    // Keep the actual original counter, hinge, pencil and paper coordinates.
                    Office();BuildRegistrationCraft();RegistrationCourt();
                }else BuildFrontierBuilding(b,alley);
                built++;report?.Invoke(Mathf.Lerp(.39f,.68f,built/(float)Plan.buildings.Length),"Building the frontier "+built+" / "+Plan.buildings.Length);yield return null;
            }
            BuildFrontierYards(alley);report?.Invoke(.72f,"Furnishing yards and streets");yield return null;
            BuildFrontierLandmarks();BuildStreetPolish();BuildDistrictPockets();BuildFrontierTrees();BuildFrontierVegetation();BatchGroundDecor();report?.Invoke(.76f,"Landmarks and scenery ready");yield return null;
            ApplyFrontierVisualPass();yield return null;
            Physics.SyncTransforms();townNavigation=gameObject.AddComponent<CampaignTownNavigation>();townNavigation.Setup(FrontierBounds);BuildFrontierPopulation(alley);report?.Invoke(.82f,"Civilian routines and navigation ready");yield return null;
            // Real static collision remains separate from the batched visual meshes.
            Debug.Log("Frontier runtime: "+Plan.buildings.Length+" authored buildings; "+Plan.roads.Length+" streets; bounds "+FrontierBounds);
        }

        void BuildFrontierTerrain(){
            const int cells=12;const float tile=24f,step=2f;
            for(float x=Plan.visualMin;x<Plan.visualMax;x+=tile)for(float z=Plan.visualMin;z<Plan.visualMax;z+=tile){
                var verts=new Vector3[(cells+1)*(cells+1)];var uv=new Vector2[verts.Length];var idx=new int[cells*cells*6];int k=0;
                for(int j=0;j<=cells;j++)for(int i=0;i<=cells;i++){
                    int n=j*(cells+1)+i;float px=x+i*step,pz=z+j*step;verts[n]=new Vector3(i*step,FrontierHeight(px,pz),j*step);uv[n]=new Vector2(px*.22f,pz*.22f);
                }
                for(int j=0;j<cells;j++)for(int i=0;i<cells;i++){
                    int a=j*(cells+1)+i,b=a+1,c=a+cells+1,d=c+1;
                    idx[k++]=a;idx[k++]=c;idx[k++]=b;idx[k++]=b;idx[k++]=c;idx[k++]=d;
                }
                var mesh=new Mesh{name="Frontier terrain tile"};mesh.vertices=verts;mesh.uv=uv;mesh.triangles=idx;mesh.RecalculateNormals();mesh.RecalculateBounds();combinedMeshes.Add(mesh);
                var g=new GameObject("Terrain sector "+x+" "+z);g.transform.SetParent(transform,false);g.transform.localPosition=new Vector3(x,0,z);g.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=GroundMaterial(Dirt);r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;terrainRenderers.Add(r);
                // Only tiles intersecting the playable boundary need physical terrain.
                var bnd=FrontierBounds;
                if(x+tile>=bnd.xMin-2&&x<=bnd.xMax+2&&z+tile>=bnd.yMin-2&&z<=bnd.yMax+2)
                    g.AddComponent<MeshCollider>().sharedMesh=mesh;
            }
        }
        void FStrip(string name,Vector2 a,Vector2 b,float width,float lift,Material material){
            Vector2 delta=b-a;float len=delta.magnitude;if(len<.01f)return;
            Vector2 side=new Vector2(-delta.y,delta.x).normalized*width*.5f;
            int count=Mathf.Max(1,Mathf.CeilToInt(len/2f));var verts=new Vector3[(count+1)*2];var uv=new Vector2[verts.Length];var edgeUV=new Vector2[verts.Length];var ids=new int[count*6];
            for(int i=0;i<=count;i++){Vector2 p=Vector2.Lerp(a,b,(float)i/count);
                for(int j=0;j<2;j++){Vector2 q=p+side*(j==0?-1:1);verts[i*2+j]=FGround(q.x,q.y,lift);uv[i*2+j]=new Vector2(j*width*.3f,i*len/count*.3f);edgeUV[i*2+j]=new Vector2(j,1);}
                if(i<count){int v=i*2,k=i*6;ids[k]=v;ids[k+1]=v+1;ids[k+2]=v+2;ids[k+3]=v+1;ids[k+4]=v+3;ids[k+5]=v+2;}
            }
            // Correct the winding for any strip direction, including horizontal roads.
            if(Vector3.Cross(verts[ids[1]]-verts[ids[0]],verts[ids[2]]-verts[ids[0]]).y<0)
                for(int i=0;i<ids.Length;i+=3){int t=ids[i+1];ids[i+1]=ids[i+2];ids[i+2]=t;}
            var mesh=new Mesh{name=name};mesh.vertices=verts;mesh.uv=uv;mesh.uv2=edgeUV;mesh.triangles=ids;mesh.RecalculateNormals();mesh.RecalculateBounds();combinedMeshes.Add(mesh);
            var g=new GameObject(name);g.transform.SetParent(transform,false);g.AddComponent<MeshFilter>().sharedMesh=mesh;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=GroundMaterial(material);r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;
        }
        void BuildFrontierRoad(Road road){
            Vector2 a=new Vector2(road.x1,road.z1),b=new Vector2(road.x2,road.z2),dir=(b-a).normalized,side=new Vector2(-dir.y,dir.x);
            float lift=Mathf.Abs(road.z2-road.z1)>.1f?.013f:.006f;
            FStrip("Road / "+road.id,a,b,road.width,lift,road.id=="west_lane"?frontierMud:frontierRoad);
            // Broken wheel tracks taper at the intersections rather than layering solid stripes.
            float len=Vector2.Distance(a,b);
            for(int i=0;i<Mathf.FloorToInt(len/13f);i++){
                float t=4+i*13;Vector2 from=a+dir*t,to=a+dir*Mathf.Min(len-1,t+7.8f);
                if(Vector2.Distance(from,to)<1)continue;
                for(int s=-1;s<=1;s+=2)FStrip("Wheel rut",from+side*s*.82f,to+side*s*.82f,.12f,lift+.009f,frontierRuts);
            }
        }
        Material WallMaterial(Building b){
            switch(b.style){
                case "saloon":return FMat("Dark red brick",new Color(.47f,.28f,.22f),3);
                case "mercantile":return FMat("Faded cream siding",new Color(.72f,.68f,.55f),1);
                case "hotel":case "boarding":return FMat("Aged whitewash",new Color(.75f,.73f,.65f),1);
                case "sheriff":case "telegraph":return FMat("County masonry",new Color(.52f,.43f,.36f),3);
                case "forge":return FMat("Soot-stained masonry",new Color(.32f,.29f,.26f),3);
                case "livery":case "feed":case "repair":return FMat("Red barn boards",new Color(.49f,.28f,.23f),1);
                case "laundry":case "doctor":return FMat("Weathered blue paint",new Color(.47f,.57f,.57f),1);
                case "derelict":case "oldshop":return FMat("Neglected grey timber",new Color(.38f,.35f,.30f),1);
                case "chapel":return FMat("Sun-bleached stucco",new Color(.78f,.67f,.51f),3);
                case "cottage2":return FMat("Dusty ochre siding",new Color(.68f,.53f,.34f),1);
                case "cottage":case "school":return FMat("Sage-painted siding",new Color(.48f,.54f,.43f),1);
                case "warehouse":case "freight":case "carriage":return FMat("Unpainted freight timber",new Color(.52f,.40f,.28f),1);
                default:return Wood;
            }
        }
        void FBox(Transform root,string name,Vector3 p,Vector3 size,Material m,bool collision=true){
            if(collision)Solid(name,p,size,m,root);else V(name,p,size,m,parent:root);
            // Apertures and collision are authored by the existing panels. Add only shallow exterior cladding.
            bool side=name=="Side wall"||name=="Side wall around real opening";
            bool front=name=="Entry header"||name=="Door pier"||name=="Outer pier"||name=="Window sill masonry"||name=="Window head masonry";
            bool rear=name=="Rear wall"||name=="Rear loading wing"||name=="Rear loading header";
            int profile=MapMaterialProfile(m.name);
            if((side||front||rear)&&(profile==1||profile==2)&&size.y>.12f)BuildReliefSiding(root,p,size,m,side,front?-1f:rear?1f:Mathf.Sign(p.x));
            if((side||front||rear)&&(profile==3||profile==4)&&size.y>.12f)CraftMasonry(root,p,size,m,side,front?-1f:rear?1f:Mathf.Sign(p.x),profile==4);
        }
        // One closed mesh per wall section, not hundreds of scene objects or individual colliders.
        // Shallow lapped boards physically project from the original wall with real top/bottom/side faces.
        void BuildReliefSiding(Transform root,Vector3 center,Vector3 size,Material source,bool side,float sign){
            float width=side?size.z:size.x;if(width<.09f||size.y<.12f)return;
            int rows=Mathf.Clamp(Mathf.CeilToInt(size.y/.24f),1,42);float pitch=size.y/rows;
            var verts=new List<Vector3>(rows*24);var normals=new List<Vector3>(rows*24);var uv=new List<Vector2>(rows*24);var ids=new List<int>(rows*36);
            Vector3 outward=side?Vector3.right*sign:Vector3.forward*sign;
            Vector3 horizontal=Vector3.Cross(Vector3.up,outward);
            Vector3 origin=center+outward*(side?size.x*.5f:size.z*.5f);
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n){int k=verts.Count;verts.Add(a);verts.Add(b);verts.Add(c);verts.Add(d);for(int j=0;j<4;j++)normals.Add(n);
                uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(Vector2.one);uv.Add(Vector2.up);
                if(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>0){ids.Add(k);ids.Add(k+1);ids.Add(k+2);ids.Add(k);ids.Add(k+2);ids.Add(k+3);}else{ids.Add(k);ids.Add(k+2);ids.Add(k+1);ids.Add(k);ids.Add(k+3);ids.Add(k+2);}}
            for(int i=0;i<rows;i++){
                float y0=-size.y*.5f+i*pitch+.003f,y1=-size.y*.5f+(i+1)*pitch-.003f;
                float jitter=.5f+.5f*Mathf.Sin((center.x*7.3f+center.z*4.7f+i*12.989f));
                float bottom=.027f+jitter*.012f,top=.009f+jitter*.005f;float half=width*.5f-.004f;
                Vector3 A=origin-horizontal*half+Vector3.up*y0,B=origin+horizontal*half+Vector3.up*y0,C=origin+horizontal*half+Vector3.up*y1,D=origin-horizontal*half+Vector3.up*y1;
                Vector3 a=A+outward*bottom,b=B+outward*bottom,c=C+outward*top,d=D+outward*top;
                Quad(a,b,c,d,(outward+Vector3.up*(bottom-top)/Mathf.Max(.01f,pitch)).normalized);Quad(A,D,C,B,-outward);
                Quad(A,B,b,a,Vector3.down);Quad(D,d,c,C,Vector3.up);Quad(A,a,d,D,-horizontal);Quad(B,C,c,b,horizontal);
            }
            var mesh=new Mesh{name="Lapped siding relief"};mesh.SetVertices(verts);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(ids,0);mesh.RecalculateBounds();combinedMeshes.Add(mesh);
            var g=new GameObject("Lapped siding relief");g.transform.SetParent(root,false);g.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=g.AddComponent<MeshRenderer>();renderer.sharedMaterial=Architecture(source,new Vector3(width,size.y,1.3f));renderer.shadowCastingMode=ShadowCastingMode.On;renderer.receiveShadows=true;
        }
        void FRoofMesh(Transform root,string name,List<Vector3> verts,List<int> ids,Material m){
            var mesh=new Mesh{name=name};mesh.SetVertices(verts);mesh.SetTriangles(ids,0);var uv=new Vector2[verts.Count];
            for(int i=0;i<verts.Count;i++)uv[i]=new Vector2(verts[i].x*.35f,verts[i].z*.35f+verts[i].y*.19f);
            mesh.uv=uv;mesh.RecalculateNormals();mesh.RecalculateBounds();combinedMeshes.Add(mesh);
            var g=new GameObject(name);g.transform.SetParent(root,false);g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=Architecture(m,new Vector3(10,2,10));
        }
        void FRoof(Transform root,Building b,Material wall){
            float w=b.w*.5f+.27f,d=b.d*.5f+.28f,h=b.h;
            if(b.roof=="parapet"){
                FBox(root,"Flat timber roof",new Vector3(0,h,0),new Vector3(w*2,.16f,d*2),frontierRoof);
                CraftRoof(root,new List<Vector3>{new Vector3(-w,h+.08f,-d),new Vector3(-w,h+.08f,d),new Vector3(w,h+.08f,d),new Vector3(-w,h+.08f,-d),new Vector3(w,h+.08f,d),new Vector3(w,h+.08f,-d)});
                FBox(root,"Masonry front parapet",new Vector3(0,h+.45f,-d+.10f),new Vector3(w*2,.90f,.23f),wall);
                FBox(root,"Parapet stone cap",new Vector3(0,h+.93f,-d+.10f),new Vector3(w*2+.14f,.13f,.36f),frontierStone,false);
                if(b.style=="saloon"){FBox(root,"Raised central pediment",new Vector3(0,h+1.12f,-d+.10f),new Vector3(w*.98f,.60f,.30f),wall);FBox(root,"Pediment cornice",new Vector3(0,h+1.45f,-d+.10f),new Vector3(w*1.08f,.13f,.40f),Gold,false);}
                return;
            }
            var v=new List<Vector3>();var ids=new List<int>();
            void Triangle(Vector3 a,Vector3 c,Vector3 e){
                Vector3 normal=Vector3.Cross(c-a,e-a);if(normal.sqrMagnitude<.000001f)return;
                if(normal.y<0){var t=c;c=e;e=t;}
                int k=v.Count;v.Add(a);v.Add(c);v.Add(e);ids.Add(k);ids.Add(k+1);ids.Add(k+2);
            }
            void Face(Vector3 a,Vector3 c,Vector3 e,Vector3 f,bool upward){
                Triangle(a,c,e);Triangle(a,e,f);
            }
            float rise=b.roof=="barn"?1.7f:b.roof=="shed"?.65f:Mathf.Min(2f,b.w*.21f);
            if(b.roof=="hip"){
                float r=Mathf.Max(.3f,d-w*.62f);Vector3 a=new Vector3(-w,h,-d),c=new Vector3(w,h,-d),e=new Vector3(w,h,d),f=new Vector3(-w,h,d);
                Vector3 p=new Vector3(0,h+rise,-r),q=new Vector3(0,h+rise,r);
                Face(a,f,q,p,true);Face(c,p,q,e,true);Face(a,p,c,c,true);Face(f,e,q,q,true);
            }else{
                Vector2[] section=b.roof=="barn"?new[]{new Vector2(-w,0),new Vector2(-w*.67f,rise*.76f),new Vector2(0,rise),new Vector2(w*.67f,rise*.76f),new Vector2(w,0)}:
                    b.roof=="shed"?new[]{new Vector2(-w,rise),new Vector2(w,0)}:new[]{new Vector2(-w,0),new Vector2(0,rise),new Vector2(w,0)};
                for(int i=0;i<section.Length-1;i++){
                    Vector2 a=section[i],c=section[i+1];
                    Face(new Vector3(a.x,h+a.y,-d),new Vector3(a.x,h+a.y,d),new Vector3(c.x,h+c.y,d),new Vector3(c.x,h+c.y,-d),true);
                }
                // Separate outward-facing triangles prevent doubled normals and degenerate roof ends.
                var endV=new List<Vector3>();var endI=new List<int>();
                void EndTri(Vector3 a,Vector3 c,Vector3 e,int sign){
                    Vector3 n=Vector3.Cross(c-a,e-a);if(n.sqrMagnitude<.000001f)return;
                    if(n.z*sign<0){var t=c;c=e;e=t;}
                    int k=endV.Count;endV.Add(a);endV.Add(c);endV.Add(e);endI.Add(k);endI.Add(k+1);endI.Add(k+2);
                }
                for(int s=-1;s<=1;s+=2)for(int i=0;i<section.Length-1;i++){
                    var a=section[i];var c=section[i+1];float z=s*(d-.20f);
                    Vector3 p0=new Vector3(a.x,h,z),p1=new Vector3(a.x,h+a.y,z),p2=new Vector3(c.x,h+c.y,z),p3=new Vector3(c.x,h,z);
                    EndTri(p0,p1,p2,s);EndTri(p0,p2,p3,s);
                }
                FRoofMesh(root,"Gable / shed infill",endV,endI,wall);
            }
            FRoofMesh(root,"Profiled "+b.roof+" roof",v,ids,frontierRoof);CraftRoof(root,v);
            // Solid ceiling keeps physics props from crossing the roof; ground-floor interiors only.
            FBox(root,"Ceiling / roof structure",new Vector3(0,h-.12f,0),new Vector3(b.w,.18f,b.d),Dark);
            for(int s=-1;s<=1;s+=2)FBox(root,"Roof edge fascia",new Vector3(s*w,h-.07f,0),new Vector3(.13f,.20f,d*2),Dark,false);
        }
        void FFront(Transform root,Building b,Material wall,float door){
            float f=-b.d*.5f+.09f,h=b.h,half=b.w*.5f;
            float doorH=b.style=="livery"||b.style=="repair"||b.style=="freight"?2.8f:2.30f;
            FBox(root,"Entry header",new Vector3(0,(h+doorH)*.5f,f),new Vector3(door,h-doorH,.18f),wall);
            if(!b.open)FBox(root,"Boarded / closed entry",new Vector3(0,doorH*.5f,f-.02f),new Vector3(door-.04f,doorH,.14f),Dark);
            for(int s=-1;s<=1;s+=2){
                float lo=door*.5f,hi=half,span=hi-lo,c=(lo+hi)*.5f,ww=Mathf.Min(1.30f,span*.55f),a=c-ww*.5f,bb=c+ww*.5f;
                FBox(root,"Door pier",new Vector3(s*(lo+a)*.5f,h*.5f,f),new Vector3(a-lo,h,.18f),wall);
                FBox(root,"Outer pier",new Vector3(s*(bb+hi)*.5f,h*.5f,f),new Vector3(hi-bb,h,.18f),wall);
                FBox(root,"Window sill masonry",new Vector3(s*c,.50f,f),new Vector3(ww,1f,.18f),wall);
                FBox(root,"Window head masonry",new Vector3(s*c,(h+2.20f)*.5f,f),new Vector3(ww,h-2.20f,.18f),wall);
                // Open shops have visible interior and a real sill; closed houses retain opaque glass.
                if(!b.open)FBox(root,"Recessed glass",new Vector3(s*c,1.60f,f),new Vector3(ww,1.20f,.035f),frontierGlass);
                else if(environmentPhysics&&(b.style=="hotel"||b.style=="mercantile"||b.style=="doctor"||b.style=="saloon")){
                    if(s<0)BuildFrontierWindow(root,new Vector3(s*c,1.60f,f+.025f),ww);
                    else BuildBreakablePane(root,new Vector3(s*c,1.60f,f+.025f),new Vector3(ww-.10f,1.12f,.026f));
                }else FBox(root,"Real glazed front aperture",new Vector3(s*c,1.60f,f+.025f),new Vector3(ww-.02f,1.19f,.027f),frontierGlass);
                for(int j=-1;j<=1;j+=2){
                    FBox(root,"Painted window casing",new Vector3(s*c+j*ww*.5f,1.60f,f-.12f),new Vector3(.09f,1.31f,.10f),Canvas,false);
                    FBox(root,"Window cap / sill",new Vector3(s*c,1.60f+j*.64f,f-.14f),new Vector3(ww+.18f,.09f,.18f),Dark,false);
                }
                FBox(root,"Window mullion",new Vector3(s*c,1.60f,f-.06f),new Vector3(.06f,1.19f,.10f),Wood,false);
                FBox(root,"Window sash",new Vector3(s*c,1.60f,f-.07f),new Vector3(ww,.055f,.10f),Wood,false);
                FBox(root,"Entry jamb",new Vector3(s*(door*.5f+.06f),doorH*.5f,f-.12f),new Vector3(.12f,doorH,.18f),Dark,false);
                if(b.h>4.6f){
                    FBox(root,"Upper recessed casement",new Vector3(s*c,h-1.13f,f-.13f),new Vector3(1.04f,1.18f,.06f),frontierGlass,false);
                    FBox(root,"Upper lintel",new Vector3(s*c,h-.51f,f-.16f),new Vector3(1.28f,.12f,.15f),Canvas,false);
                    FBox(root,"Upper sill",new Vector3(s*c,h-1.76f,f-.16f),new Vector3(1.28f,.12f,.19f),Canvas,false);
                }
            }
            FBox(root,"Heavy entrance lintel",new Vector3(0,doorH+.05f,f-.14f),new Vector3(door+.23f,.14f,.20f),Dark,false);
            if(environmentPhysics&&b.open&&door<1.6f)
                BuildFrontierDoor(root,door,doorH,f);
        }
        void FPorch(Transform root,Building b,Material wall){
            bool veranda=b.style=="saloon"||b.style=="hotel"||b.style=="boarding";
            float width=b.w+.20f,depth=veranda?1.7f:b.style=="market"?1.4f:.95f;
            float z=-b.d*.5f-depth*.5f;
            FBox(root,"Walkable timber boardwalk",new Vector3(0,.035f,z),new Vector3(width,.07f,depth),Wood);
            CraftFloor(root,width,depth,.070f,z,true);
            if(b.style=="derelict"||b.style=="oldshop"||b.style=="warehouse"||b.style=="laundry"||b.style=="carriage")return;
            float height=veranda?3.0f:2.65f;
            var awning=Solid("Covered porch",new Vector3(0,height,z),new Vector3(width,.13f,depth+.20f),veranda?frontierRoof:Canvas,root);
            awning.transform.localRotation=Quaternion.Euler(-6,0,0);
            for(int s=-1;s<=1;s+=2){
                FBox(root,"Porch support",new Vector3(s*(width*.5f-.22f),height*.5f,z-depth*.5f+.14f),new Vector3(.14f,height,.14f),Dark);
                FBox(root,"Porch support base",new Vector3(s*(width*.5f-.22f),.14f,z-depth*.5f+.14f),new Vector3(.27f,.28f,.27f),frontierStone,false);
            }
            if(veranda){
                FBox(root,"Upper balcony deck",new Vector3(0,3.20f,z),new Vector3(width,.15f,depth),Dark);
                FBox(root,"Balcony handrail",new Vector3(0,4.12f,z-depth*.5f+.12f),new Vector3(width,.12f,.11f),Wood,false);
                for(float x=-width*.5f+.24f;x<width*.5f;x+=.64f)FBox(root,"Balcony baluster",new Vector3(x,3.69f,z-depth*.5f+.12f),new Vector3(.06f,.86f,.06f),Canvas,false);
            }
        }
        GameObject FProp(Transform parent,string name,float x,float y,float z,float w,float h,float d,float yaw=0,bool solid=true,float mass=0){
            // World-root prop y is always a ground-relative offset. Interior coordinates remain local.
            Vector3 floor=new Vector3(x,parent==transform?FrontierHeight(x,z)+y:y,z),size=new Vector3(w,h,d);
            if(environmentPhysics&&name=="record_cabinet")return BuildInteractiveCabinet(parent,floor,size,yaw);
            if(environmentPhysics&&CampaignEnvironmentPhysics.ProfileFor(name,out var profile)&&!(name=="oil_lantern"&&y>1.5f)){
                // Mounted lanterns and structural props are intentionally not detached from walls.
                if(parent==transform&&Mathf.Abs(y)<.01f)floor.y+=.025f;
                var movable=CampaignApprovedArt.Place(parent,name,floor,size,yaw,false,0);
                if(movable)environmentPhysics.RegisterLoose(movable,name,size,profile,mass);
                return movable;
            }
            return CampaignApprovedArt.Place(parent,name,floor,size,yaw,solid,mass);
        }
        Rigidbody MovingFixture(Transform parent,string name,Vector3 point,Quaternion rotation,float mass){
            var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=point;go.transform.localRotation=rotation;
            var body=go.AddComponent<Rigidbody>();body.mass=mass;body.useGravity=false;body.interpolation=RigidbodyInterpolation.Interpolate;body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            body.maxDepenetrationVelocity=1f;body.maxAngularVelocity=4f;body.solverIterations=12;body.solverVelocityIterations=4;return body;
        }
        void BuildHangingRope(Vector3 top){
            // Six bounded physical links, anchored outside the rail's collider.
            const float length=.125f;Rigidbody previous=null;Collider previousCollider=null;
            for(int i=0;i<6;i++){
                var body=MovingFixture(transform,"Hitching rail rope link",top-Vector3.up*(length*(i+.5f)),Quaternion.identity,.13f);
                body.useGravity=true;body.linearDamping=.35f;body.angularDamping=1.6f;body.maxLinearVelocity=3;body.maxAngularVelocity=7;
                var col=body.gameObject.AddComponent<CapsuleCollider>();col.radius=.018f;col.height=length+.012f;
                Visual(body.transform,PrimitiveType.Cylinder,"Braided rope segment",Vector3.zero,new Vector3(.034f,length*.5f,.034f),Leather,Quaternion.identity);
                var joint=body.gameObject.AddComponent<ConfigurableJoint>();joint.connectedBody=previous;joint.autoConfigureConnectedAnchor=false;joint.anchor=Vector3.up*length*.5f;
                joint.connectedAnchor=previous?Vector3.down*length*.5f:top;joint.xMotion=joint.yMotion=joint.zMotion=ConfigurableJointMotion.Locked;
                joint.angularXMotion=joint.angularYMotion=joint.angularZMotion=ConfigurableJointMotion.Limited;
                joint.lowAngularXLimit=new SoftJointLimit{limit=-32};joint.highAngularXLimit=new SoftJointLimit{limit=32};joint.angularYLimit=new SoftJointLimit{limit=35};joint.angularZLimit=new SoftJointLimit{limit=35};
                joint.enableCollision=false;if(previousCollider)Physics.IgnoreCollision(previousCollider,col,true);
                environmentPhysics.RegisterFixture(body,CampaignEnvironmentPhysics.Surface.Fabric);previous=body;previousCollider=col;
            }
        }
        void BuildFrontierDoor(Transform parent,float width,float height,float front){
            // Starts open inward, with the other half of the entrance always available.
            float leaf=width*.5f-.10f;
            var body=MovingFixture(parent,"Physical timber door",new Vector3(-width*.5f+.075f,height*.5f+.045f,front+.17f),Quaternion.Euler(0,-90,0),7f);
            Solid("Door leaf",new Vector3(leaf*.5f,0,0),new Vector3(leaf,height-.24f,.065f),Wood,body.transform);
            for(int i=-1;i<=1;i+=2){
                V("Door inset panel",new Vector3(leaf*.5f,i*.46f,-.039f),new Vector3(leaf*.80f,.70f,.018f),Dark,parent:body.transform);
                Solid("Brass door handle",new Vector3(leaf-.10f,-.04f,i*.082f),new Vector3(.10f,.055f,.105f),Gold,body.transform);
            }
            var joint=body.gameObject.AddComponent<HingeJoint>();joint.axis=Vector3.up;joint.autoConfigureConnectedAnchor=false;joint.anchor=Vector3.zero;joint.connectedAnchor=body.position;
            joint.useLimits=true;joint.limits=new JointLimits{min=-3,max=90,bounciness=0,contactDistance=2};body.angularDamping=2.2f;
            environmentPhysics.RegisterFixture(body,CampaignEnvironmentPhysics.Surface.Wood);
        }
        void BuildBreakablePane(Transform parent,Vector3 point,Vector3 size){
            var go=Solid("Breakable shop window",point,size,frontierGlass,parent);var body=go.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;
            environmentPhysics.RegisterPane(body,size);
        }
        void BuildFrontierWindow(Transform parent,Vector3 point,float width){
            // A lower wooden sash slides vertically. The upper opening stays unobstructed.
            var body=MovingFixture(parent,"Sliding lower window sash",point-Vector3.up*.29f,Quaternion.identity,2.5f);
            float half=(width-.13f)*.5f;
            Solid("Sash lower grip",new Vector3(0,-.26f,0),new Vector3(half*2,.075f,.07f),Wood,body.transform);
            Solid("Sash upper rail",new Vector3(0,.26f,0),new Vector3(half*2,.05f,.07f),Wood,body.transform);
            for(int s=-1;s<=1;s+=2)Solid("Sash side rail",new Vector3(s*(half-.026f),0,0),new Vector3(.052f,.53f,.055f),Wood,body.transform);
            Solid("Sash pane",Vector3.zero,new Vector3(half*2-.10f,.46f,.024f),frontierGlass,body.transform);
            var joint=body.gameObject.AddComponent<ConfigurableJoint>();joint.axis=Vector3.up;joint.secondaryAxis=Vector3.right;joint.autoConfigureConnectedAnchor=false;joint.anchor=Vector3.zero;joint.connectedAnchor=body.position+Vector3.up*.20f;
            joint.xMotion=ConfigurableJointMotion.Limited;joint.yMotion=joint.zMotion=ConfigurableJointMotion.Locked;joint.angularXMotion=joint.angularYMotion=joint.angularZMotion=ConfigurableJointMotion.Locked;
            joint.linearLimit=new SoftJointLimit{limit=.20f,contactDistance=.008f};joint.xDrive=new JointDrive{positionDamper=9f,maximumForce=35f};
            environmentPhysics.RegisterFixture(body,CampaignEnvironmentPhysics.Surface.Wood);
        }
        GameObject BuildInteractiveCabinet(Transform parent,Vector3 point,Vector3 size,float yaw){
            var root=new GameObject("Working three-drawer record cabinet");root.transform.SetParent(parent,false);root.transform.localPosition=point;root.transform.localRotation=Quaternion.Euler(0,yaw,0);
            float width=size.x,height=size.y,depth=size.z,side=.045f,cell=(height-.15f)/3;
            for(int s=-1;s<=1;s+=2)Solid("Cabinet side",new Vector3(s*(width*.5f-side*.5f),height*.5f,0),new Vector3(side,height,depth),Dark,root.transform);
            Solid("Cabinet back",new Vector3(0,height*.5f,depth*.5f-.025f),new Vector3(width-.09f,height,.05f),Wood,root.transform);
            for(int i=0;i<=3;i++)Solid("Cabinet shelf",new Vector3(0,.075f+i*cell,0),new Vector3(width-.09f,.045f,depth-.05f),Dark,root.transform);
            for(int i=0;i<3;i++){
                var body=MovingFixture(root.transform,"Physical cabinet drawer",new Vector3(0,.075f+(i+.5f)*cell,-depth*.5f+.030f),Quaternion.identity,1.6f);
                float span=width-.15f,inside=depth-.13f;
                Solid("Drawer face",new Vector3(0,0,-.015f),new Vector3(span,cell-.085f,.045f),Wood,body.transform);
                Solid("Brass drawer handle",new Vector3(0,.015f,-.075f),new Vector3(.15f,.045f,.095f),Gold,body.transform);
                Solid("Drawer bottom",new Vector3(0,-cell*.5f+.067f,inside*.5f),new Vector3(span-.045f,.028f,inside),Dark,body.transform);
                for(int s=-1;s<=1;s+=2)Solid("Drawer side",new Vector3(s*(span*.5f-.033f),-.025f,inside*.5f),new Vector3(.028f,cell-.16f,inside),Wood,body.transform);
                Solid("Drawer rear",new Vector3(0,-.025f,inside-.014f),new Vector3(span-.07f,cell-.16f,.028f),Wood,body.transform);
                var joint=body.gameObject.AddComponent<ConfigurableJoint>();joint.axis=Vector3.forward;joint.secondaryAxis=Vector3.up;joint.autoConfigureConnectedAnchor=false;joint.anchor=Vector3.zero;joint.connectedAnchor=body.position-body.transform.forward*(inside*.40f);
                joint.xMotion=ConfigurableJointMotion.Limited;joint.yMotion=joint.zMotion=ConfigurableJointMotion.Locked;joint.angularXMotion=joint.angularYMotion=joint.angularZMotion=ConfigurableJointMotion.Locked;
                joint.linearLimit=new SoftJointLimit{limit=inside*.40f,contactDistance=.006f};joint.xDrive=new JointDrive{positionDamper=10f,maximumForce=35f};
                environmentPhysics.RegisterFixture(body,CampaignEnvironmentPhysics.Surface.Wood);
            }
            return root;
        }
        void FSign(Transform root,Building b,string label){
            if(string.IsNullOrEmpty(label))return;
            float y=b.style=="livery"||b.style=="repair"||b.style=="freight"?3.20f:b.h>4.6f?2.82f:Mathf.Min(b.h-.38f,2.95f),z=-b.d*.5f-.15f;
            FBox(root,"Hand-painted business fascia",new Vector3(0,y,z),new Vector3(Mathf.Min(b.w-.55f,6.8f),.44f,.09f),Dark,false);
            float signWidth=Mathf.Min(b.w-.55f,6.8f);FBox(root,"Fascia upper border",new Vector3(0,y+.215f,z-.035f),new Vector3(signWidth+.06f,.045f,.035f),Wood,false);FBox(root,"Fascia lower border",new Vector3(0,y-.215f,z-.035f),new Vector3(signWidth+.06f,.045f,.035f),Wood,false);
            SignText(root,label,new Vector3(0,y,z-.075f),Mathf.Min(.0047f,signWidth/(Mathf.Max(1,label.Length)*39f)),new Color(.98f,.91f,.73f),Quaternion.identity);
        }
        void BuildFrontierBuilding(Building b,bool alley){
            var root=new GameObject(b.district+" / "+b.id).transform;root.SetParent(transform,false);root.localPosition=FGround(b.x,b.z);root.localRotation=Quaternion.Euler(0,b.yaw,0);
            BeginCraft(root);var wall=WallMaterial(b);float half=b.w*.5f,dep=b.d*.5f,h=b.h;
            FBox(root,"Low foundation",new Vector3(0,.035f,0),new Vector3(b.w,.07f,b.d),frontierStone);
            ContactShade(root,new Vector3(0,.019f,0),b.w+1.1f,b.d+1.1f);
            if(b.style=="market"){
                for(int s=-1;s<=1;s+=2)for(int j=-1;j<=1;j++)
                    FBox(root,"Market timber column",new Vector3(s*(half-.25f),h*.5f,j*(dep-.25f)),new Vector3(.20f,h,.20f),Dark);
                FRoof(root,b,wall);FSign(root,b,b.label);FInterior(root,b);EndCraft();return;
            }
            for(int s=-1;s<=1;s+=2){
                BuildSideWall(root,b,wall,s);
                FBox(root,"Corner timber / stone",new Vector3(s*(half-.12f),h*.5f,-dep-.015f),new Vector3(.20f,h,.22f),Dark,false);
                FBox(root,"Side foundation trim",new Vector3(s*(half-.04f),.18f,0),new Vector3(.15f,.36f,b.d),frontierStone,false);
                // Side windows follow the same authored aperture positions as the wall panels.
                for(float z=-dep+2f;z<dep-1.2f;z+=3.1f){
                    if(HasSideWindows(b))continue;
                    FBox(root,"Side window recess",new Vector3(s*(half+.014f),1.62f,z),new Vector3(.07f,1.08f,.84f),frontierGlass,false);
                    FBox(root,"Side window sill",new Vector3(s*(half+.04f),1.05f,z),new Vector3(.18f,.10f,1.02f),Dark,false);
                    FBox(root,"Window cap",new Vector3(s*(half+.05f),2.19f,z),new Vector3(.16f,.12f,1.03f),Dark,false);
                    for(int edge=-1;edge<=1;edge+=2)FBox(root,"Window jamb",new Vector3(s*(half+.05f),1.63f,z+edge*.45f),new Vector3(.13f,1.08f,.09f),Dark,false);
                    FBox(root,"Window muntin",new Vector3(s*(half+.062f),1.63f,z),new Vector3(.10f,1.01f,.045f),Canvas,false);
                }
            }
            bool back=b.open&&(b.style=="warehouse"||b.style=="freight"||b.style=="livery"||b.style=="repair"||b.style=="depot");
            if(back){
                for(int s=-1;s<=1;s+=2)FBox(root,"Rear loading wing",new Vector3(s*(half+1.15f)*.5f,h*.5f,dep-.09f),new Vector3(half-1.15f,h,.18f),wall);
                FBox(root,"Rear loading header",new Vector3(0,(h+2.55f)*.5f,dep-.09f),new Vector3(2.30f,h-2.55f,.18f),wall);
            }else CraftRearWall(root,b,wall);
            float door=b.style=="livery"||b.style=="repair"||b.style=="freight"||b.style=="carriage"?2.65f:1.50f;
            FFront(root,b,wall,door);FRoof(root,b,wall);
            FBox(root,"Front cornice",new Vector3(0,h-.16f,-dep-.15f),new Vector3(b.w+.18f,.18f,.25f),Dark,false);
            FPorch(root,b,wall);FSign(root,b,b.id=="registration"&&alley?"COUNTY RECORDS":b.label);
            BuildFrontierWindFixtures(root,b);
            if(b.style=="chapel"){
                // The chapel's asymmetric tower gives the north-west residential district its silhouette.
                var tower=new GameObject("Chapel bell tower").transform;tower.SetParent(root,false);tower.localPosition=new Vector3(-half+1.25f,0,-dep+1.55f);
                FBox(tower,"Bell tower masonry",new Vector3(0,3.75f,0),new Vector3(2.15f,7.5f,2.15f),wall);
                FBox(tower,"Bell opening",new Vector3(0,6.45f,-1.11f),new Vector3(.95f,1.28f,.08f),Dark,false);
                var cap=new Building{w=2.40f,d=2.40f,h=7.5f,roof="hip",style="chapel"};FRoof(tower,cap,wall);
                FBox(tower,"Cross post",new Vector3(0,8.92f,0),new Vector3(.12f,.96f,.12f),Dark,false);
                FBox(tower,"Cross beam",new Vector3(0,9.08f,0),new Vector3(.66f,.12f,.12f),Dark,false);
            }
            if(b.style=="forge"||b.style=="laundry"||b.style.StartsWith("cottage")||b.style=="boarding"){
                FBox(root,"Weathered chimney",new Vector3(half-.85f,h*.5f+.85f,dep-.85f),new Vector3(.70f,h+1.7f,.70f),Brick);
                FBox(root,"Chimney cap",new Vector3(half-.85f,h+1.70f,dep-.85f),new Vector3(.91f,.18f,.91f),frontierStone,false);
            }
            if(b.style=="derelict"||b.style=="oldshop"){
                for(int i=0;i<3;i++){var plank=V("Repaired / nailed board",new Vector3(half*.72f,.6f+i*.48f,-dep-.15f),new Vector3(1.15f,.13f,.08f),Wood,parent:root);plank.transform.localRotation=Quaternion.Euler(0,0,-8+i*7);}
            }
            if(b.open)FInterior(root,b);
            CraftTrim(root,b);EndCraft();
        }
        static bool HasSideWindows(Building b)=>b.open&&b.style!="market";
        static bool ActiveSideGlass(Building b)=>b.style=="cottage"||b.style=="cottage2"||b.style=="school"||b.style=="doctor"||b.style=="hotel"||b.style=="boarding"||b.style=="laundry"||b.style=="saloon";
        void BuildSideWall(Transform root,Building b,Material wall,int side){
            float x=side*(b.w*.5f-.09f),dep=b.d*.5f,h=b.h;
            if(!HasSideWindows(b)){FBox(root,"Side wall",new Vector3(x,h*.5f,0),new Vector3(.18f,h,b.d),wall);return;}
            const float aperture=.86f,bottom=1.05f,top=2.17f;
            float previous=-dep;
            void Panel(float lo,float hi,float y,float height){if(hi-lo>.01f&&height>.01f)FBox(root,"Side wall around real opening",new Vector3(x,y,(lo+hi)*.5f),new Vector3(.18f,height,hi-lo),wall);}
            for(float z=-dep+2f;z<dep-1.2f;z+=3.1f){
                float lo=z-aperture*.5f,hi=z+aperture*.5f;
                Panel(previous,lo,h*.5f,h);Panel(lo,hi,bottom*.5f,bottom);Panel(lo,hi,(h+top)*.5f,h-top);previous=hi;
                var frame=new GameObject("Side window / framed aperture").transform;frame.SetParent(root,false);frame.localPosition=new Vector3(side*b.w*.5f,(bottom+top)*.5f,z);frame.localRotation=Quaternion.Euler(0,side<0?90:-90,0);
                for(int k=-1;k<=1;k+=2){
                    FBox(frame,"Side casing",new Vector3(k*.47f,0,0),new Vector3(.09f,1.23f,.17f),Canvas,false);
                    FBox(frame,"Side sill / lintel",new Vector3(0,k*.60f,0),new Vector3(1.03f,.09f,.22f),Dark,false);
                }
                if(environmentPhysics&&ActiveSideGlass(b))BuildBreakablePane(frame,Vector3.zero,new Vector3(aperture-.025f,top-bottom-.025f,.028f));
                else FBox(frame,"Side window glass",Vector3.zero,new Vector3(aperture,top-bottom,.035f),frontierGlass);
                FBox(frame,"Side sash muntin",Vector3.zero,new Vector3(.045f,top-bottom,.065f),Wood,false);
                FBox(frame,"Side sash crossbar",Vector3.zero,new Vector3(aperture,.045f,.065f),Wood,false);
            }
            Panel(previous,dep,h*.5f,h);
        }
        void FInterior(Transform root,Building b){
            float x=b.w*.5f-.72f,z=b.d*.5f-.80f;
            // Keep the central aisle and both loading exits clear. Props cluster around work areas.
            V("Plank interior finish",new Vector3(0,.071f,0),new Vector3(b.w-.30f,.002f,b.d-.30f),Wood,parent:root);
            CraftFloor(root,b.w-.30f,b.d-.30f,.072f,0,false);
            Material wallForHome()=>FMat("Interior limewashed timber",new Color(.77f,.69f,.54f),1);
            void P(string id,float px,float py,float pz,float w,float h,float d,float yaw=0,bool solid=true,float mass=0)=>FProp(root,id,px,py,pz,w,h,d,yaw,solid,mass);
            void Table(float px,float pz){P("plank_writing_table",px,.072f,pz,1.35f,.83f,.73f);P("spindle_back_chair",px,.072f,pz-.94f,.45f,.90f,.46f,180);}
            void Shelf(float px,float pz){
                // Open shelves with physical boards and side uprights, not props buried inside a solid block.
                for(int s=-1;s<=1;s+=2)FBox(root,"Stock shelf end",new Vector3(px,1.00f,pz+s*.77f),new Vector3(.64f,1.86f,.07f),Wood);
                for(int i=0;i<4;i++)FBox(root,"Stock shelf board",new Vector3(px,.30f+i*.48f,pz),new Vector3(.64f,.06f,1.60f),Wood);
                for(int i=0;i<3;i++)P("tin_camp_mug",px,.335f+i*.48f,pz-.35f,.15f,.13f,.13f,0,false);
            }
            void Crates(float px,float pz){
                P("cross_braced_crate",px,.072f,pz,.80f,.72f,.70f,8);
                P("open_produce_box",px,.826f,pz,.62f,.28f,.51f,-5,false);
            }
            switch(b.style){
                case "saloon":
                    FBox(root,"Long saloon counter",new Vector3(-x+.75f,.56f,.70f),new Vector3(1.1f,1.0f,b.d*.58f),Dark);
                    for(int i=0;i<4;i++){float pz=-2.3f+i*1.50f;P("round_stool",-x+1.65f,.072f,pz,.42f,.53f,.42f);P("corked_glass_bottle",-x+.75f,1.07f,pz,.12f,.33f,.12f,0,false);}
                    Table(x-1.25f,-1.3f);Table(x-1.25f,2.0f);P("oak_barrel",x,.072f,z-.4f,.65f,.83f,.65f);break;
                case "hotel":case "boarding":
                    FBox(root,"Reception desk",new Vector3(-x+.95f,.57f,1.10f),new Vector3(1.8f,1.0f,.85f),Dark);
                    P("open_ruled_ledger",-x+.95f,1.08f,1.10f,.30f,.07f,.24f,0,false);
                    P("brass_desk_lamp",-x+.43f,1.08f,1.10f,.24f,.44f,.23f,0,false);
                    P("wooden_bench",x-.25f,.072f,-1.1f,1.50f,.49f,.42f,90);P("leather_travel_trunk",x-.3f,.072f,z-.55f,.70f,.50f,.55f);Table(x-1.2f,2.7f);break;
                case "sheriff":
                    Table(-x+1f,1.4f);P("record_cabinet",x,.072f,z-1f,.95f,1.48f,.46f,-90);
                    Notice(root,new Vector3(x-.1f,1.65f,-z),"WANTED\nCOUNTY NOTICE",Quaternion.Euler(0,180,0),.50f,.65f);
                    for(int i=0;i<5;i++)FBox(root,"Holding-cell bars",new Vector3(x-1.6f,.99f,z-1.4f+i*.30f),new Vector3(.07f,1.98f,.07f),Iron);
                    break;
                case "forge":
                    FBox(root,"Masonry forge hearth",new Vector3(-x+.5f,.62f,z-.6f),new Vector3(1.7f,1.12f,1.6f),Brick);
                    FBox(root,"Dark forge opening",new Vector3(-x+.5f,.88f,z-1.43f),new Vector3(.95f,.52f,.05f),Iron,false);
                    FBox(root,"Blacksmith workbench",new Vector3(x-.35f,.56f,1),new Vector3(.78f,1f,2.4f),Dark);
                    P("twelve_spoke_wheel",x-.4f,.072f,z-.35f,.94f,.94f,.24f,90);P("wooden_pail",x-.4f,.072f,-1.9f,.30f,.42f,.30f,0,true,.6f);break;
                case "livery":case "feed":case "carriage":
                    for(int s=-1;s<=1;s+=2)for(int i=0;i<2;i++){float pz=-1.1f+i*2.0f;
                        FBox(root,"Stall divider",new Vector3(s*(x-.65f),.63f,pz),new Vector3(1.5f,1.15f,.12f),Wood);
                        P("bound_hay_bale",s*x,.072f,pz+.55f,.73f,.49f,.48f,12);
                    }
                    FBox(root,"Saddle stand",new Vector3(x-.3f,.36f,z-1.0f),new Vector3(.72f,.57f,.69f),Wood);P("western_saddle",x-.3f,.65f,z-1.0f,.64f,.49f,.62f,0,false);P("tied_feed_sack",-x,.072f,z-.5f,.46f,.60f,.44f);break;
                case "market":
                    for(int s=-1;s<=1;s+=2){FBox(root,"Produce counter",new Vector3(s*(x-1.0f),.53f,.2f),new Vector3(.9f,.94f,b.d*.65f),Wood);
                        for(int i=0;i<3;i++)P("open_produce_box",s*(x-1.0f),1.0f,-1.4f+i*1.25f,.62f,.28f,.54f,0,false);}
                    break;
                case "chapel":case "school":
                    for(int s=-1;s<=1;s+=2)for(int i=0;i<3;i++)P("wooden_bench",s*(x-1.3f),.072f,-1.1f+i*1.5f,1.65f,.47f,.42f,0);
                    FBox(root,b.style=="chapel"?"Pulpit":"Teacher's desk",new Vector3(0,.55f,z-.35f),new Vector3(1.30f,.98f,.75f),Dark);break;
                case "warehouse":case "freight":case "repair":
                    for(int s=-1;s<=1;s+=2){Crates(s*x,-1.4f);Crates(s*x,1.3f);P("tied_feed_sack",s*x,.072f,z-.35f,.45f,.60f,.45f);}
                    P("handcart",x-.65f,.072f,-z+.9f,1.30f,.75f,1.40f,90);break;
                case "depot":
                    for(int s=-1;s<=1;s+=2)P("wooden_bench",s*(x-1.1f),.072f,-.2f,1.70f,.47f,.43f,90);
                    FBox(root,"Ticket desk",new Vector3(-x+1.3f,.56f,z-1.2f),new Vector3(1.9f,1.0f,.84f),Dark);
                    P("open_ruled_ledger",-x+1.3f,1.07f,z-1.2f,.32f,.07f,.24f,0,false);P("leather_travel_trunk",x-.7f,.072f,z-1.1f,.72f,.52f,.56f);break;
                case "cottage":case "cottage2":
                    // Two domestic rooms with an unobstructed centre doorway; no fake second floor.
                    for(int s=-1;s<=1;s+=2)FBox(root,"Domestic partition",new Vector3(s*(b.w*.25f+.30f),1.30f,1.25f),new Vector3(b.w*.5f-.60f,2.46f,.12f),wallForHome());
                    FBox(root,"Partition header",new Vector3(0,2.43f,1.25f),new Vector3(1.2f,.20f,.12f),Dark);
                    float bedX=b.style=="cottage"?-x+.65f:x-.65f,bedZ=z-1.05f;
                    FBox(root,"Timber bed frame",new Vector3(bedX,.27f,bedZ),new Vector3(1.18f,.34f,1.95f),Dark);
                    FBox(root,"Linen mattress",new Vector3(bedX,.52f,bedZ),new Vector3(1.13f,.20f,1.87f),Canvas);
                    FBox(root,"Woven quilt",new Vector3(bedX,.635f,bedZ-.32f),new Vector3(1.15f,.045f,1.19f),b.style=="cottage"?Cloth:Sage,false);
                    FBox(root,"Pillow",new Vector3(bedX,.67f,bedZ+.62f),new Vector3(.62f,.12f,.32f),Canvas,false);
                    FBox(root,"Bed headboard",new Vector3(bedX,.76f,bedZ+.98f),new Vector3(1.20f,.98f,.12f),Wood);
                    Table(x-1.1f,-1.5f);P("leather_travel_trunk",-bedX,.072f,z-.35f,.82f,.55f,.52f);
                    P("wooden_pail",-x+.30f,.072f,-1.6f,.32f,.43f,.32f);
                    P("tin_camp_mug",x-1.1f,.95f,-1.5f,.13f,.13f,.13f,0,false);
                    FBox(root,"Hearth stone",new Vector3(-x+.45f,.15f,-z+.85f),new Vector3(1.14f,.16f,1.06f),frontierStone);
                    FBox(root,"Domestic brick hearth",new Vector3(-x+.45f,.62f,-z+.65f),new Vector3(.88f,.96f,.58f),Brick);
                    break;
                case "derelict":case "oldshop":
                    Crates(-x, z-.7f);P("tied_feed_sack",-x,.072f,-.8f,.46f,.60f,.44f,18);Table(x-1.1f,1.3f);P("wooden_pail",x-.35f,.072f,-1.4f,.32f,.43f,.32f,12);Shelf(-x,.8f);break;
                case "laundry":
                    for(int i=0;i<2;i++){
                        float pz=-.7f+i*1.8f;FBox(root,"Laundry wash stand",new Vector3(-x+.55f,.47f,pz),new Vector3(1.05f,.80f,.74f),Wood);
                        P("wooden_pail",-x+.55f,.91f,pz,.42f,.36f,.42f);
                        FBox(root,"Folded linen stack",new Vector3(x-.45f,.93f,pz),new Vector3(.55f,.13f,.38f),Canvas,false);
                    }
                    FBox(root,"Laundry folding counter",new Vector3(x-.45f,.49f,.20f),new Vector3(.85f,.83f,3.1f),Dark);
                    P("ribbed_waste_bin",x-.45f,.072f,z-.35f,.42f,.48f,.42f);break;
                case "carpenter":
                    FBox(root,"Joiner's long workbench",new Vector3(-x+.52f,.52f,.30f),new Vector3(.96f,.89f,2.8f),Dark);
                    for(int i=0;i<3;i++)FBox(root,"Stacked cut lumber",new Vector3(x-.58f,.16f+i*.13f,1.0f),new Vector3(.85f,.12f,2.7f),Wood);
                    P("twelve_spoke_wheel",-x+.55f,.072f,z-.7f,.94f,.94f,.24f,90);
                    P("round_stool",-x+1.45f,.072f,-.5f,.42f,.53f,.42f);P("wooden_pail",x-.5f,.072f,-1.3f,.32f,.42f,.32f);break;
                case "doctor":
                    Table(-x+1f,1f);P("record_cabinet",x,.072f,z-.45f,.95f,1.48f,.46f,-90);
                    FBox(root,"Examination couch frame",new Vector3(x-.65f,.36f,.6f),new Vector3(.86f,.56f,1.90f),Dark);
                    FBox(root,"Padded examination surface",new Vector3(x-.65f,.68f,.6f),new Vector3(.86f,.16f,1.90f),Canvas);
                    P("wooden_bench",-x+.45f,.072f,-1.6f,1.30f,.47f,.42f,90);P("corked_glass_bottle",-x+1f,.95f,1f,.12f,.28f,.12f,0,false);break;
                case "telegraph":
                    FBox(root,"Telegraph service counter",new Vector3(-x+.7f,.58f,.80f),new Vector3(1.20f,1.02f,2.65f),Dark);
                    FBox(root,"Telegraph key base",new Vector3(-x+.7f,1.13f,.45f),new Vector3(.35f,.06f,.23f),Wood,false);
                    FBox(root,"Telegraph lever",new Vector3(-x+.7f,1.21f,.45f),new Vector3(.24f,.045f,.055f),Iron,false);
                    P("open_ruled_ledger",-x+.7f,1.11f,1.45f,.32f,.07f,.24f,0,false);P("record_cabinet",x,.072f,z-.45f,.95f,1.48f,.46f,-90);P("wooden_bench",x-.35f,.072f,-1.2f,1.4f,.47f,.42f,90);break;
                case "printer":case "registration":
                    Table(-x+1f,1f);Table(x-1f,1.8f);
                    P("open_ruled_ledger",-x+1f,.95f,1f,.32f,.07f,.24f,0,false);
                    P("ink_bottle",-x+1.3f,.95f,1f,.084f,.12f,.08f,0,true,.08f);P("record_cabinet",x,.072f,z-.45f,.95f,1.48f,.46f,-90);break;
                default:
                    Shelf(-x,.2f);Shelf(x,1.7f);Crates(-x,z-.7f);
                    Table(x-1.1f,-.7f);
                    if(b.style=="saddlery"){FBox(root,"Saddle display platform",new Vector3(-x+.66f,.52f,.2f),new Vector3(.74f,.86f,.73f),Wood);P("western_saddle",-x+.66f,.95f,.2f,.64f,.49f,.62f,0,false);P("coiled_lariat",x-.8f,.95f,-.7f,.40f,.12f,.30f,0,false);}
                    break;
            }
            if(b.style!="market"){FBox(root,"Wall lantern shelf",new Vector3(-x+.12f,1.92f,-z+.32f),new Vector3(.36f,.06f,.38f),Dark,false);P("oil_lantern",-x+.12f,1.95f,-z+.32f,.18f,.41f,.18f,0,false);}
        }

        // Geometry-first detail: one mesh per shared material per building, no tiny colliders.
        sealed class CraftBatch {
            public readonly List<Vector3> verts=new();public readonly List<Vector3> normals=new();
            public readonly List<Vector2> uv=new();public readonly List<int> tris=new();
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n){
                int k=verts.Count;verts.Add(a);verts.Add(b);verts.Add(c);verts.Add(d);
                for(int i=0;i<4;i++)normals.Add(n);
                // Normalized face coordinates for fine geometric ink; the material uses metre-mapped color.
                uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(Vector2.one);uv.Add(Vector2.up);
                bool forward=Vector3.Dot(Vector3.Cross(b-a,c-a),n)>0;
                if(forward){tris.Add(k);tris.Add(k+1);tris.Add(k+2);tris.Add(k);tris.Add(k+2);tris.Add(k+3);}
                else{tris.Add(k);tris.Add(k+2);tris.Add(k+1);tris.Add(k);tris.Add(k+3);tris.Add(k+2);}
            }
            public void Block(Vector3 c,Vector3 size){
                if(size.x<=0||size.y<=0||size.z<=0)return;
                Vector3 x=Vector3.right*size.x*.5f,y=Vector3.up*size.y*.5f,z=Vector3.forward*size.z*.5f;
                Quad(c-x-y+z,c+x-y+z,c+x+y+z,c-x+y+z,Vector3.forward);
                Quad(c+x-y-z,c-x-y-z,c-x+y-z,c+x+y-z,Vector3.back);
                Quad(c+x-y+z,c+x-y-z,c+x+y-z,c+x+y+z,Vector3.right);
                Quad(c-x-y-z,c-x-y+z,c-x+y+z,c-x+y-z,Vector3.left);
                Quad(c-x+y+z,c+x+y+z,c+x+y-z,c-x+y-z,Vector3.up);
                Quad(c-x-y-z,c+x-y-z,c+x-y+z,c-x-y+z,Vector3.down);
            }
            public void Plate(List<Vector3> polygon,Vector3 n,float thickness){
                if(polygon.Count<3)return;
                int k=verts.Count;foreach(var p in polygon){verts.Add(p+n*thickness);normals.Add(n);uv.Add(new Vector2(p.x*.7f,p.z*.7f));}
                for(int i=1;i<polygon.Count-1;i++){
                    if(Vector3.Dot(Vector3.Cross(polygon[i]-polygon[0],polygon[i+1]-polygon[0]),n)>0){tris.Add(k);tris.Add(k+i);tris.Add(k+i+1);}
                    else{tris.Add(k);tris.Add(k+i+1);tris.Add(k+i);}
                }
                for(int i=0;i<polygon.Count;i++){Vector3 a=polygon[i],b=polygon[(i+1)%polygon.Count];if((b-a).sqrMagnitude<.000001f)continue;
                    Vector3 side=Vector3.Cross(b-a,n).normalized;if(Vector3.Dot(side,polygon[(i+2)%polygon.Count]-a)>0)side=-side;
                    Quad(a,b,b+n*thickness,a+n*thickness,side);
                }
            }
        }
        Transform craftRoot;
        readonly Dictionary<Material,CraftBatch> craftBatches=new();
        void BeginCraft(Transform root){craftRoot=root;craftBatches.Clear();}
        CraftBatch Craft(Material material){
            material=Architecture(material,new Vector3(2,2,2));
            if(!craftBatches.TryGetValue(material,out var batch)){batch=new CraftBatch();craftBatches.Add(material,batch);}return batch;
        }
        void EndCraft(){
            if(!craftRoot)return;
            var group=new GameObject("Crafted architectural detail LOD");group.transform.SetParent(craftRoot,false);
            var renderers=new List<Renderer>();int triangles=0;
            foreach(var pair in craftBatches){var batch=pair.Value;if(batch.tris.Count==0)continue;
                var mesh=new Mesh{name="Crafted "+pair.Key.name,indexFormat=batch.verts.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
                mesh.SetVertices(batch.verts);mesh.SetNormals(batch.normals);mesh.SetUVs(0,batch.uv);mesh.SetTriangles(batch.tris,0);mesh.RecalculateBounds();combinedMeshes.Add(mesh);
                var go=new GameObject("Craft detail / "+pair.Key.name);go.transform.SetParent(group.transform,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=pair.Key;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;renderers.Add(r);triangles+=batch.tris.Count/3;
            }
            if(renderers.Count>0){var lod=group.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.11f,renderers.ToArray())});lod.RecalculateBounds();}
            else Destroy(group);
            Debug.Log("Craft detail: "+craftRoot.name+" / "+triangles+" triangles / "+renderers.Count+" material batches");
            craftBatches.Clear();craftRoot=null;
        }
        void CraftMasonry(Transform root,Vector3 center,Vector3 size,Material source,bool side,float sign,bool stone){
            if(root!=craftRoot)return;
            float width=side?size.z:size.x;if(width<.12f)return;
            float pitch=stone?.37f:.22f,length=stone?.78f:.48f;
            var batch=Craft(source);int rows=Mathf.CeilToInt(size.y/pitch);float baseY=center.y-size.y*.5f;
            float origin=(side?center.z:center.x)-width*.5f,limit=origin+width;
            for(int i=0;i<rows;i++){
                float y0=baseY+i*pitch+.006f,y1=Mathf.Min(baseY+size.y,baseY+(i+1)*pitch)-.006f;
                if(y1-y0<.025f)continue;
                float start=Mathf.Floor(origin/length)*length-(i%2)*length*.5f;
                for(float a=start;a<limit;a+=length){
                    float lo=Mathf.Max(origin,a)+.007f,hi=Mathf.Min(limit,a+length)-.007f;if(hi-lo<.025f)continue;
                    float depth=.025f+.018f*(.5f+.5f*Mathf.Sin(a*12.1f+y0*17.3f));
                    Vector3 p=side?new Vector3(center.x+sign*(size.x*.5f+depth*.35f),(y0+y1)*.5f,(lo+hi)*.5f):new Vector3((lo+hi)*.5f,(y0+y1)*.5f,center.z+sign*(size.z*.5f+depth*.35f));
                    batch.Block(p,side?new Vector3(depth,y1-y0,hi-lo):new Vector3(hi-lo,y1-y0,depth));
                }
            }
        }
        void CraftFloor(Transform root,float width,float depth,float y,float zCenter,bool porch){
            if(root!=craftRoot)return;
            var a=Craft(Wood);var b=Craft(FMat("Dark aged floor timber",new Color(.49f,.34f,.23f),1));
            float left=-width*.5f,right=width*.5f,front=zCenter-depth*.5f,back=zCenter+depth*.5f;
            int i=0;for(float x=left;x<right;x+=.25f,i++){
                float x1=Mathf.Min(right,x+.25f);if(x1-x<.025f)continue;
                float run=porch?depth:2.3f;
                float start=front-(porch?0:(i%3)*.61f);
                for(float z=start;z<back;z+=run){float lo=Mathf.Max(front,z),hi=Mathf.Min(back,z+run);
                    if(hi-lo<.03f)continue;float variation=Mathf.Sin(i*13.7f+z*5.2f);
                    (variation<-.45f?b:a).Block(new Vector3((x+x1)*.5f,y+.002f,(lo+hi)*.5f),new Vector3(x1-x-.005f,.008f,hi-lo-.006f));
                }
            }
        }
        static List<Vector3> CraftClip(List<Vector3> input,int axis,float bound,bool above){
            var output=new List<Vector3>();if(input.Count==0)return output;
            Vector3 prev=input[input.Count-1];float pv=(axis==0?prev.x:prev.z)-bound;bool pin=above?pv>=0:pv<=0;
            foreach(var cur in input){float cv=(axis==0?cur.x:cur.z)-bound;bool cin=above?cv>=0:cv<=0;
                if(pin!=cin){float denom=pv-cv;if(Mathf.Abs(denom)>.000001f)output.Add(Vector3.LerpUnclamped(prev,cur,pv/denom));}
                if(cin)output.Add(cur);prev=cur;pv=cv;pin=cin;
            }return output;
        }
        void CraftRoof(Transform root,List<Vector3> vertices){
            if(root!=craftRoot)return;
            var a=Craft(frontierRoof);var b=Craft(FMat("Weathered roofing / faded shake",new Color(.39f,.32f,.27f),1));
            for(int t=0;t+2<vertices.Count;t+=3){Vector3 p=vertices[t],q=vertices[t+1],r=vertices[t+2];Vector3 n=Vector3.Cross(q-p,r-p).normalized;if(n.y<0)n=-n;if(n.y<.12f)continue;
                float minX=Mathf.Min(p.x,Mathf.Min(q.x,r.x)),maxX=Mathf.Max(p.x,Mathf.Max(q.x,r.x));
                float minZ=Mathf.Min(p.z,Mathf.Min(q.z,r.z)),maxZ=Mathf.Max(p.z,Mathf.Max(q.z,r.z));
                const float row=.58f,span=1.25f;
                // Orient the short overlapping course along the dominant slope.
                bool alongX=Mathf.Abs(n.x)>=Mathf.Abs(n.z);float pitchX=alongX?row:span,pitchZ=alongX?span:row;
                int firstX=Mathf.FloorToInt(minX/pitchX),lastX=Mathf.CeilToInt(maxX/pitchX);
                for(int ix=firstX;ix<lastX;ix++){float x0=ix*pitchX;float offset=(ix&1)*pitchZ*.5f;
                    int firstZ=Mathf.FloorToInt((minZ-offset)/pitchZ),lastZ=Mathf.CeilToInt((maxZ-offset)/pitchZ);
                    for(int iz=firstZ;iz<lastZ;iz++){float z0=iz*pitchZ+offset;
                        var poly=new List<Vector3>{p,q,r};poly=CraftClip(poly,0,x0+.009f,true);poly=CraftClip(poly,0,x0+pitchX-.009f,false);
                        poly=CraftClip(poly,1,z0+.009f,true);poly=CraftClip(poly,1,z0+pitchZ-.009f,false);
                        if(poly.Count<3)continue;Vector3 area=Vector3.zero;for(int k=1;k<poly.Count-1;k++)area+=Vector3.Cross(poly[k]-poly[0],poly[k+1]-poly[0]);
                        if(area.sqrMagnitude<.00003f)continue;
                        ((ix*19+iz*7)%5==0?b:a).Plate(poly,n,.025f+.007f*Mathf.Abs(Mathf.Sin(ix*8.1f+iz*3.1f)));
                    }
                }
            }
        }
        void CraftRearWall(Transform root,Building b,Material wall){
            float half=b.w*.5f,h=b.h,z=b.d*.5f-.09f;
            if(!b.open){FBox(root,"Rear wall",new Vector3(0,h*.5f,z),new Vector3(b.w,h,.18f),wall);return;}
            float prev=-half;const float bottom=1.07f,top=2.18f;
            void Panel(float lo,float hi,float y,float height){if(hi-lo>.01f&&height>.01f)FBox(root,"Rear wall",new Vector3((lo+hi)*.5f,y,z),new Vector3(hi-lo,height,.18f),wall);}
            for(int s=-1;s<=1;s+=2){float x=s*half*.51f,lo=x-.46f,hi=x+.46f;
                Panel(prev,lo,h*.5f,h);Panel(lo,hi,bottom*.5f,bottom);Panel(lo,hi,(h+top)*.5f,h-top);prev=hi;
                FBox(root,"Rear glazed aperture",new Vector3(x,(bottom+top)*.5f,z),new Vector3(.90f,top-bottom-.02f,.032f),frontierGlass);
                for(int k=-1;k<=1;k+=2){FBox(root,"Rear window casing",new Vector3(x+k*.48f,(bottom+top)*.5f,z+.12f),new Vector3(.09f,1.27f,.11f),Wood,false);
                    FBox(root,"Rear sill / lintel",new Vector3(x,(bottom+top)*.5f+k*.61f,z+.13f),new Vector3(1.06f,.10f,.18f),Dark,false);}
                FBox(root,"Rear muntin",new Vector3(x,(bottom+top)*.5f,z+.07f),new Vector3(.045f,1.1f,.06f),Wood,false);
            }Panel(prev,half,h*.5f,h);
        }
        void CraftTrim(Transform root,Building b){
            if(root!=craftRoot)return;float half=b.w*.5f,dep=b.d*.5f,h=b.h;
            var trim=Craft(Dark);var light=Craft(Wood);var stone=Craft(frontierStone);
            for(int s=-1;s<=1;s+=2){
                trim.Block(new Vector3(s*(half-.085f),h*.5f,dep+.055f),new Vector3(.18f,h,.18f));
                trim.Block(new Vector3(s*(half+.025f),h-.15f,0),new Vector3(.18f,.22f,b.d+.20f));
                for(float z=-dep+.45f;z<dep;z+=.88f){light.Block(new Vector3(s*(half+.13f),h-.29f,z),new Vector3(.32f,.25f,.13f));}
                for(float z=-dep+.28f;z<dep-.12f;z+=.63f){stone.Block(new Vector3(s*(half+.025f),.16f,z),new Vector3(.16f,.24f,Mathf.Min(.59f,dep-z)));}
                // Interior skirting and roof framing are real geometry; floor-level path stays clear.
                if(b.open){light.Block(new Vector3(s*(half-.20f),.18f,0),new Vector3(.075f,.20f,b.d-.40f));
                    if(b.style!="market")for(float z=-dep+.7f;z<dep-.3f;z+=1.65f)trim.Block(new Vector3(0,h-.31f,z),new Vector3(b.w-.35f,.18f,.14f));}
            }
            for(float x=-half+.3f;x<half-.1f;x+=.64f)stone.Block(new Vector3(x,.16f,dep+.025f),new Vector3(Mathf.Min(.60f,half-x),.24f,.16f));
            trim.Block(new Vector3(0,h-.14f,dep+.12f),new Vector3(b.w+.15f,.19f,.21f));
        }
        readonly List<(Transform pivot,float phase,float amplitude,bool curtain)> frontierWindFixtures=new();
        void BuildFrontierWindFixtures(Transform root,Building b){
            float half=b.w*.5f,dep=b.d*.5f;
            // Pivoted business signs sit above eye height and remain independent of the static batch.
            if(b.style=="saloon"||b.style=="hotel"||b.style=="doctor"||b.style=="mercantile"||b.style=="saddlery"||b.style=="boarding"){
                var pivot=new GameObject("Wind fixture / hanging business sign").transform;pivot.SetParent(root,false);
                pivot.localPosition=new Vector3(half-.62f,Mathf.Min(b.h-.15f,3.42f),-dep-.34f);
                FBox(root,"Sign hanger bracket",pivot.localPosition+new Vector3(0,.035f,.16f),new Vector3(.09f,.09f,.54f),Iron,false);
                V("Sign hanging chain",new Vector3(0,-.13f,0),new Vector3(.035f,.26f,.035f),Iron,parent:pivot);
                V("Hanging carved wood sign",new Vector3(0,-.36f,0),new Vector3(.74f,.42f,.085f),Dark,parent:pivot);
                V("Hanging sign inset",new Vector3(0,-.36f,-.049f),new Vector3(.62f,.31f,.025f),Wood,parent:pivot);
                SignText(pivot,b.style=="mercantile"?"GOODS":b.style.ToUpperInvariant(),new Vector3(0,-.36f,-.069f),.0022f,new Color(.97f,.85f,.66f),Quaternion.identity);
                frontierWindFixtures.Add((pivot,b.x*.14f+b.z*.08f,4f,false));
            }
            if(b.style=="cottage"||b.style=="cottage2"||b.style=="hotel"||b.style=="boarding"||b.style=="doctor"){
                float z=-dep+2f;
                if(z<dep-1.2f)for(int side=-1;side<=1;side+=2){
                    var pivot=new GameObject("Wind fixture / gathered curtain").transform;pivot.SetParent(root,false);
                    pivot.localPosition=new Vector3(side*(half-.20f),2.25f,z);pivot.localRotation=Quaternion.identity;
                    V("Curtain rod",pivot.localPosition,new Vector3(.065f,.065f,1.05f),Iron,parent:root);
                    for(int k=0;k<5;k++){
                        float shift=k*.067f;
                        V("Folded cloth curtain",new Vector3(side*(.02f+.024f*Mathf.Sin(k*2.1f)),-.49f,-.43f+shift),new Vector3(.048f,.95f,.086f),b.style=="doctor"?Canvas:Cloth,parent:pivot);
                    }
                    frontierWindFixtures.Add((pivot,b.x*.08f+side,2.1f,true));
                }
            }
        }
        bool IsFrontierWindFixture(Transform item){
            for(var node=item;node&&node!=transform;node=node.parent)if(node.name.StartsWith("Wind fixture / ",StringComparison.Ordinal))return true;return false;
        }
        void TickFrontierWind(Camera viewer){
            float t=Time.unscaledTime;
            foreach(var item in frontierWindFixtures){
                if(!item.pivot)continue;
                bool near=(item.pivot.position-viewer.transform.position).sqrMagnitude<32f*32f;
                if(item.pivot.gameObject.activeSelf!=near)item.pivot.gameObject.SetActive(near);
                if(!near)continue;
                float wave=(Mathf.Sin(t*1.2f+item.phase)+.30f*Mathf.Sin(t*2.7f+item.phase*1.8f))*item.amplitude;
                item.pivot.localRotation=item.curtain?Quaternion.Euler(0,0,wave):Quaternion.Euler(wave*.45f,wave,wave*.35f);
            }
        }
        void BuildRegistrationCraft(){
            var root=new GameObject("Registration architectural craftsmanship").transform;root.SetParent(transform,false);
            BeginCraft(root);var trim=Craft(Dark);var timber=Craft(Wood);var stone=Craft(frontierStone);
            // Original mission anchors remain in world space. These details are visual-only.
            CraftFloor(root,5.40f,4.62f,.030f,5.55f,false);
            for(int s=-1;s<=1;s+=2){
                BuildReliefSiding(root,new Vector3(s*2.75f,1.48f,4.1475f),new Vector3(.16f,2.96f,2.045f),Wood,true,s);
                BuildReliefSiding(root,new Vector3(s*2.75f,1.48f,7.1225f),new Vector3(.16f,2.96f,1.705f),Wood,true,s);
                BuildReliefSiding(root,new Vector3(s*2.75f,.62f,5.72f),new Vector3(.16f,1.24f,1.10f),Wood,true,s);
                BuildReliefSiding(root,new Vector3(s*2.75f,2.60f,5.72f),new Vector3(.16f,.72f,1.10f),Wood,true,s);
                BuildReliefSiding(root,new Vector3(s*1.91f,1.48f,3.17f),new Vector3(1.72f,2.96f,.18f),Wood,false,-1);
                trim.Block(new Vector3(s*2.76f,1.48f,3.07f),new Vector3(.16f,2.96f,.20f));
                trim.Block(new Vector3(s*2.76f,1.48f,8.05f),new Vector3(.16f,2.96f,.20f));
                for(float z=3.42f;z<7.95f;z+=.62f)stone.Block(new Vector3(s*2.80f,.13f,z),new Vector3(.15f,.20f,.58f));
                for(float z=3.42f;z<7.95f;z+=.72f)timber.Block(new Vector3(s*2.90f,2.97f,z),new Vector3(.28f,.18f,.12f));
            }
            BuildReliefSiding(root,new Vector3(0,1.48f,7.95f),new Vector3(5.6f,2.96f,.17f),Wood,false,1);
            BuildReliefSiding(root,new Vector3(0,2.63f,3.17f),new Vector3(2.25f,.66f,.18f),Wood,false,-1);
            for(int s=-1;s<=1;s+=2){Quaternion q=Quaternion.Euler(0,0,-s*16);Vector3 c=new Vector3(s*1.49f,3.42f,5.55f);
                Vector3 a=c+q*new Vector3(-1.635f,.07f,-2.725f),b=c+q*new Vector3(-1.635f,.07f,2.725f),d=c+q*new Vector3(1.635f,.07f,2.725f),e=c+q*new Vector3(1.635f,.07f,-2.725f);
                CraftRoof(root,new List<Vector3>{a,b,d,a,d,e});}
            EndCraft();
        }

        void RegistrationCourt(){
            // The main office stays at its physical signing coordinates. A separate public queue
            // court and pennants frame its entrance without obstructing the tracked-hand task.
            for(int s=-1;s<=1;s+=2){
                FBox(transform,"Race office porch pillar",new Vector3(s*2.62f,1.28f,2.13f),new Vector3(.15f,2.56f,.15f),Dark);
                FBox(transform,"Race pennant mast",new Vector3(s*3.25f,2.10f,.40f),new Vector3(.12f,4.2f,.12f),Dark);
                FProp(transform,"draped_race_banner",s*3.25f,1.8f,.40f,.78f,2.08f,.13f,0,false);
                FProp(transform,"wooden_bench",s*4.0f,0,2.0f,1.35f,.47f,.43f,90);
            }
            FBox(transform,"Registration porch roof",new Vector3(0,2.62f,2.48f),new Vector3(5.8f,.13f,1.40f),frontierRoof);
            Notice(transform,new Vector3(-2.12f,1.55f,3.03f),"STEEL BALL RUN\nENTRIES OPEN",Quaternion.identity,.68f,.83f);
            Notice(transform,new Vector3(2.12f,1.55f,3.03f),"ENTRY FEE\n$1,200",Quaternion.identity,.64f,.76f);
        }
        void BuildFrontierYards(bool alley){
            // Distinct work zones, with tools and storage beside the buildings rather than scattered on the road.
            FProp(transform,"notice_and_poster_board",4.8f,0,-5.0f,1.10f,1.28f,.15f,0);
            FProp(transform,"cast_iron_water_pump",17.0f,0,18.0f,.46f,.91f,.41f,30);
            FProp(transform,"open_horse_trough",21.0f,0,18.1f,1.60f,.62f,.65f,90);
            FProp(transform,"hitching_rail",24.0f,0,17.9f,3.20f,1.17f,.20f,0);
            if(environmentPhysics)BuildHangingRope(new Vector3(25.05f,FrontierHeight(25.05f,18.07f)+1.10f,18.07f));
            Horse(FGround(22.2f,15.5f),0);Horse(FGround(27.5f,16.2f),180);
            FProp(transform,"bound_hay_bale",28.9f,0,17.7f,.85f,.55f,.56f,15);
            FProp(transform,"tied_feed_sack",29.8f,0,17.7f,.45f,.58f,.43f);
            FProp(transform,"handcart",-29.0f,0,17.8f,1.5f,.82f,1.75f,90);
            FProp(transform,"freight_wagon",-15.2f,0,45.0f,2.1f,1.72f,3.4f,90);
            FProp(transform,"cross_braced_crate",-19.3f,0,45.0f,.78f,.72f,.70f,8);
            FProp(transform,"oak_barrel",-20.3f,0,45.2f,.65f,.83f,.65f);
            FProp(transform,"leather_travel_trunk",5.7f,0,53.0f,.72f,.50f,.54f);
            FProp(transform,"wooden_bench",4.0f,0,53.2f,1.50f,.49f,.42f,0);
            FProp(transform,"oil_lantern",-37.0f,2.0f,-29.0f,.18f,.41f,.18f,90,false);
            FProp(transform,"wall_drain_pipe",-31.0f,.10f,-32.0f,.22f,2.0f,.12f,90,false);
            FProp(transform,"ribbed_waste_bin",-36.6f,0,-25.5f,.45f,.50f,.45f,0,true,1.5f);
            FProp(transform,"oak_barrel",-31.5f,0,-34.2f,.55f,.73f,.55f,0,true,5f);
            FProp(transform,"cross_braced_crate",-36.4f,0,-35.4f,.61f,.60f,.61f,12,true,3f);
            // Loose props along the encounter's edges, outside the central approach/escape lane.
            if(alley){
                FProp(transform,"round_stool",-36.1f,0,-30.3f,.40f,.49f,.40f,12);
                FProp(transform,"wooden_pail",-35.9f,0,-31.5f,.29f,.36f,.29f,0);
                FProp(transform,"corked_glass_bottle",-35.7f,0,-30.8f,.10f,.29f,.10f,0,false);
                FProp(transform,"cross_braced_crate",-31.8f,0,-30.7f,.48f,.46f,.48f,7,true,3f);
            }
            for(int i=0;i<8;i++){
                float z=-39+i*2.2f;float x=-35.8f+(i%3)*.31f;
                FStrip("Muddy boot mark",new Vector2(x,z),new Vector2(x+.09f,z+.22f),.10f,.028f,frontierRuts);
                if(i%3==0)V("Discarded broadsheet",FGround(-32.0f,z,.025f),new Vector3(.24f,.008f,.32f),Canvas,q:Quaternion.Euler(0,i*37,0));
            }
            Notice(transform,new Vector3(-37.02f,1.52f,-27.0f),"FREIGHT\nPAY AT OFFICE",Quaternion.Euler(0,-90,0),.45f,.55f);
            Notice(transform,new Vector3(-31.02f,1.46f,-31.5f),"ROOMS\n25 CENTS",Quaternion.Euler(0,90,0),.38f,.49f);
            // Race camp appears in September; in June the yard is used for supplies.
            for(int i=0;i<4;i++){
                float x=45+(i%2)*6,z=-35-(i/2)*6;
                if(!alley)Tent(FGround(x,z),i%2==0?1:-1);
                else FProp(transform,"bound_hay_bale",x,0,z,.85f,.52f,.55f,15*i);
            }
            Horse(FGround(45.5f,-43.8f),15);
            FProp(transform,"freight_wagon",51.0f,0,-32.0f,2.04f,1.70f,3.35f,0);
        }
        void FFence(Vector3 a,Vector3 b){
            Vector3 delta=b-a;float len=delta.magnitude;if(len<.2f)return;Vector3 dir=delta/len;
            int n=Mathf.CeilToInt(len/2.2f);
            for(int i=0;i<=n;i++){
                Vector3 p=Vector3.Lerp(a,b,(float)i/n);p.y=FrontierHeight(p.x,p.z);
                Solid("Fence post",p+Vector3.up*.58f,new Vector3(.14f,1.16f,.14f),Dark);
                if(i<n){Vector3 q=Vector3.Lerp(a,b,(float)(i+1)/n);q.y=FrontierHeight(q.x,q.z);
                    foreach(float y in new[]{.38f,.84f}){
                        Vector3 mid=(p+q)*.5f+Vector3.up*y,span=q-p;
                        var rail=Solid("Fence rail",mid,new Vector3(.10f,.11f,span.magnitude+.05f),Wood);rail.transform.localRotation=Quaternion.LookRotation(span.normalized,Vector3.up);
                    }
                }
            }
        }
        void BuildFrontierLandmarks(){
            // Railway skyline and fenced boundaries make the world extend beyond the playable routes.
            for(int i=-39;i<=39;i++)V("Railway sleeper",FGround(i*2,70,.045f),new Vector3(.28f,.09f,2.0f),Dark);
            foreach(float z in new[]{69.25f,70.75f})V("Steel railway rail",FGround(0,z,.12f),new Vector3(158,.14f,.07f),Iron);
            for(int i=0;i<2;i++){
                float x=-25+i*13;var car=new GameObject("Parked timber freight car").transform;car.SetParent(transform,false);car.localPosition=FGround(x,70);
                FBox(car,"Car underframe",new Vector3(0,.61f,0),new Vector3(10.8f,.32f,2.6f),Iron);
                FBox(car,"Weathered timber boxcar",new Vector3(0,2.05f,0),new Vector3(10.6f,2.68f,2.55f),Brick);
                FBox(car,"Sliding freight door",new Vector3(0,1.98f,-1.30f),new Vector3(2.6f,2.26f,.12f),Wood,false);
                FBox(car,"Car roof",new Vector3(0,3.46f,0),new Vector3(10.95f,.18f,2.84f),frontierRoof,false);
                for(int s=-1;s<=1;s+=2)for(int j=-1;j<=1;j+=2)V("Iron wheel",new Vector3(j*3.9f,.40f,s*1.08f),new Vector3(.78f,.14f,.78f),Iron,PrimitiveType.Cylinder,car,Quaternion.Euler(90,0,0));
                Text(car,"SOUTHERN PACIFIC",new Vector3(0,2.80f,-1.39f),.0058f,Canvas.color,Quaternion.identity);
            }
            var tower=new GameObject("Rail water tower").transform;tower.SetParent(transform,false);tower.localPosition=FGround(26,60);
            for(int s=-1;s<=1;s+=2)for(int j=-1;j<=1;j+=2){
                FBox(tower,"Tower post",new Vector3(s*1.25f,2.65f,j*1.25f),new Vector3(.23f,5.3f,.23f),Dark);
                var brace=Solid("Tower diagonal brace",new Vector3(s*1.25f,2.6f,0),new Vector3(.14f,5.55f,.14f),Wood,tower);brace.transform.localRotation=Quaternion.Euler(j*27,0,0);
            }
            FBox(tower,"Tank platform",new Vector3(0,5.25f,0),new Vector3(3.8f,.23f,3.8f),Dark);
            V("Cylindrical water tank",new Vector3(0,6.45f,0),new Vector3(3.5f,1.18f,3.5f),Wood,PrimitiveType.Cylinder,tower);
            for(int i=0;i<3;i++)V("Iron tank hoop",new Vector3(0,5.65f+i*.72f,0),new Vector3(3.56f,.055f,3.56f),Iron,PrimitiveType.Cylinder,tower);
            V("Tank lid",new Vector3(0,7.72f,0),new Vector3(3.75f,.12f,3.75f),frontierRoof,PrimitiveType.Cylinder,tower);
            FProp(transform,"timber_ladder",24.2f,0,60.5f,.66f,1.84f,.46f,90,false);
            FFence(new Vector3(-59,0,-47),new Vector3(-39,0,-47));FFence(new Vector3(-29,0,-47),new Vector3(7,0,-47));
            FFence(new Vector3(17,0,-47),new Vector3(33,0,-47));FFence(new Vector3(43,0,-47),new Vector3(60,0,-47));
            FFence(new Vector3(-59,0,65),new Vector3(6,0,65));FFence(new Vector3(18,0,65),new Vector3(60,0,65));
            FFence(new Vector3(-59,0,-40),new Vector3(-59,0,-13));FFence(new Vector3(-59,0,-3),new Vector3(-59,0,20));
            FFence(new Vector3(-59,0,28),new Vector3(-59,0,46));FFence(new Vector3(-59,0,54),new Vector3(-59,0,65));
            // Open residential gardens and a ridge overlook. The grade is walkable, not a painted horizon.
            FFence(new Vector3(-28,0,43.5f),new Vector3(-17,0,43.5f));
            FFence(new Vector3(-13,0,43.5f),new Vector3(-3,0,43.5f));
            Vector3 look=FrontierPoint("lookout");
            FProp(transform,"wooden_bench",look.x,0,look.z+1.2f,1.45f,.47f,.42f,90);
            Notice(transform,look+new Vector3(0,1.30f,2.1f),"PACIFIC\nOVERLOOK",Quaternion.identity,.55f,.46f);
            FFence(new Vector3(63.5f,0,-47),new Vector3(63.5f,0,-13));
            FFence(new Vector3(63.5f,0,-3),new Vector3(63.5f,0,20));
            FFence(new Vector3(63.5f,0,28),new Vector3(63.5f,0,46));
            FFence(new Vector3(63.5f,0,54),new Vector3(63.5f,0,65));
            for(int i=0;i<5;i++)Telegraph(FGround(41.8f,-2+i*14),i<4?14:0);
            Notice(transform,new Vector3(9.0f,1.50f,-8.8f),"RACE OFFICE\nWEST / NORTH",Quaternion.identity,.65f,.62f);
            Notice(transform,new Vector3(8.5f,1.52f,62.0f),"RAIL ROAD\nNORTH EXIT",Quaternion.identity,.63f,.58f);
        }
        // Run against the actual colliders after all scenery has been built. This is an
        // in-game diagnostic, not an offline assertion that the real map is clear.
        public void AuditFrontierRuntime(){
            if(!FrontierActive)return;
            Physics.SyncTransforms();
            int floors=0,doors=0,blocked=0;
            int visibleTiles=0;foreach(var tileRenderer in terrainRenderers)if(tileRenderer&&tileRenderer.enabled&&tileRenderer.sharedMaterial&&tileRenderer.sharedMaterial.shader.isSupported&&tileRenderer.bounds.size.x>1&&tileRenderer.bounds.size.z>1)visibleTiles++;
            Debug.Log("Frontier ground render audit: "+visibleTiles+"/"+terrainRenderers.Count+" independent sectors; shader "+(visibleTiles>0?terrainRenderers[0].sharedMaterial.shader.name:"MISSING"));if(visibleTiles!=terrainRenderers.Count||visibleTiles==0)Debug.LogError("Frontier ground renderer missing or invalid.");
            int mask=~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer));
            bool Clear(float x,float z,string label){
                float baseY=FrontierHeight(x,z);
                Vector3 at=new Vector3(x,baseY+.30f,z);
                if(!Physics.Raycast(at,Vector3.down,out var ground,.50f,mask,QueryTriggerInteraction.Ignore)||ground.normal.y<.65f||ground.rigidbody){
                    Debug.LogWarning("Frontier audit: missing static floor "+label+" "+at);return false;
                }
                float y=ground.point.y;
                if(Physics.CheckCapsule(new Vector3(x,y+.24f,z),new Vector3(x,y+1.62f,z),.18f,mask,QueryTriggerInteraction.Ignore)){
                    Debug.LogWarning("Frontier audit: obstructed torso clearance "+label+" "+at);return false;
                }
                return true;
            }
            foreach(var road in Plan.roads){
                Vector2 a=new Vector2(road.x1,road.z1),b=new Vector2(road.x2,road.z2);float len=Vector2.Distance(a,b);
                for(float t=3;t<len-3;t+=4){
                    Vector2 q=Vector2.Lerp(a,b,t/len);floors++;if(!Clear(q.x,q.y,road.id))blocked++;
                }
            }
            foreach(var b in Plan.buildings)if(b.open){
                Vector3 front=Quaternion.Euler(0,b.yaw,0)*Vector3.back;
                Vector3 center=new Vector3(b.x,0,b.z);
                foreach(float depth in new[]{b.d*.5f+.48f,b.d*.5f-.48f}){
                    Vector3 q=center+front*depth;doors++;if(!Clear(q.x,q.z,b.id+" door"))blocked++;
                }
            }
            Debug.Log("Frontier collider audit "+(blocked==0?"PASS":"REVIEW REQUIRED")+": "+floors+" street samples, "+doors+" entrance samples, "+blocked+" obstructed/missing. Headset playthrough still required.");
        }
        void BatchGroundDecor(){
            // Keep terrain sectors independent; only decorative ground strips sharing the same material are combined in local 24m cells.
            var groups=new Dictionary<(Material,int,int),List<MeshRenderer>>();foreach(var r in GetComponentsInChildren<MeshRenderer>()){if(!r||!(r.name=="Worn pedestrian verge"||r.name=="Wheel rut"||r.name=="Muddy boot mark"||r.name=="District worn ground")||!r.sharedMaterial)continue;var p=r.bounds.center;var key=(r.sharedMaterial,Mathf.FloorToInt(p.x/24),Mathf.FloorToInt(p.z/24));if(!groups.TryGetValue(key,out var list)){list=new List<MeshRenderer>();groups.Add(key,list);}list.Add(r);}
            foreach(var g in groups){if(g.Value.Count<2)continue;var root=new GameObject("Local ground detail group");root.transform.SetParent(transform,false);root.transform.localPosition=new Vector3(g.Key.Item2*24,0,g.Key.Item3*24);var ci=new CombineInstance[g.Value.Count];for(int i=0;i<ci.Length;i++){var r=g.Value[i];ci[i]=new CombineInstance{mesh=r.GetComponent<MeshFilter>().sharedMesh,transform=root.transform.worldToLocalMatrix*r.localToWorldMatrix};}var mesh=new Mesh{name="Local ground detail",indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(ci,true,true);mesh.RecalculateBounds();combinedMeshes.Add(mesh);root.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=root.AddComponent<MeshRenderer>();renderer.sharedMaterial=g.Key.Item1;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;foreach(var r in g.Value)r.enabled=false;}
        }
        void BuildStreetPolish(){
            // Separate footpaths and curbs from the wagon lane; no new collider across the road.
            var verge=FMat("Sun-worn roadside earth",new Color(.64f,.48f,.33f),4);
            foreach(var road in Plan.roads){Vector2 a=new Vector2(road.x1,road.z1),b=new Vector2(road.x2,road.z2),dir=(b-a).normalized,side=new Vector2(-dir.y,dir.x);float len=Vector2.Distance(a,b);
                for(int j=-1;j<=1;j+=2){Vector2 offset=side*j*(road.width*.5f+.48f);for(float d=2;d<len-2;d+=12){Vector2 from=a+dir*d+offset,to=a+dir*Mathf.Min(len-2,d+8)+offset;Vector2 mid=(from+to)*.5f;bool blocked=false;foreach(var cross in Plan.roads){if(cross==road)continue;Vector2 ca=new Vector2(cross.x1,cross.z1),cb=new Vector2(cross.x2,cross.z2),v=cb-ca;float u=Mathf.Clamp01(Vector2.Dot(mid-ca,v)/Mathf.Max(.01f,v.sqrMagnitude));if(Vector2.Distance(mid,ca+v*u)<cross.width*.5f+5f){blocked=true;break;}}if(!blocked)FStrip("Worn pedestrian verge",from,to,.80f,.017f,verge);}}
            }
            // Authored roadside furniture clusters, outside central travel lanes and signing area.
            FProp(transform,"wooden_bench",-12.3f,0,-3.1f,1.45f,.47f,.42f,0);
            FProp(transform,"oak_barrel",30.5f,0,11.7f,.62f,.80f,.62f,0);
            FProp(transform,"bound_hay_bale",30.2f,0,-28.9f,.86f,.52f,.56f,10);
            FProp(transform,"wooden_bench",-43.0f,0,27.4f,1.45f,.47f,.42f,0);
            FProp(transform,"cross_braced_crate",45.8f,0,46.0f,.75f,.65f,.70f,12);
        }
        // District landmarks: authored footprints, with static geometry kept outside the travel network.
        public static float RoadClearance(Vector2 p,Vector2 a,Vector2 b,float width){
            Vector2 v=b-a;float t=Mathf.Clamp01(Vector2.Dot(p-a,v)/Mathf.Max(.001f,v.sqrMagnitude));
            return Vector2.Distance(p,a+v*t)-width*.5f;
        }
        static bool ClearDecoration(Vector2 p,float radius,bool avoidStops=true){
            if(!FrontierContains(new Vector3(p.x,0,p.y),-(radius+.2f)))return false;
            foreach(var road in Plan.roads)if(RoadClearance(p,new Vector2(road.x1,road.z1),new Vector2(road.x2,road.z2),road.width)<radius+.65f)return false;
            foreach(var b in Plan.buildings){
                Vector3 local=Quaternion.Inverse(Quaternion.Euler(0,b.yaw,0))*new Vector3(p.x-b.x,0,p.y-b.z);
                if(Mathf.Abs(local.x)<b.w*.5f+radius+.40f&&Mathf.Abs(local.z)<b.d*.5f+radius+(local.z<0?2.1f:.45f))return false;
            }
            foreach(var point in Plan.points)if(Vector2.Distance(p,new Vector2(point.x,point.z))<radius+1.4f)return false;
            if(avoidStops)foreach(var a in Plan.actors)if(a.stops!=null)foreach(var stop in a.stops)if(Vector2.Distance(p,new Vector2(stop.x,stop.z))<radius+.75f)return false;
            return true;
        }
        void DistrictSign(float x,float z,float yaw,string first,string second){
            if(!ClearDecoration(new Vector2(x,z),.40f))return;
            var root=new GameObject("District wayfinding / "+first).transform;root.SetParent(transform,false);root.localPosition=FGround(x,z);root.localRotation=Quaternion.Euler(0,yaw,0);
            FBox(root,"Signpost",new Vector3(0,1.10f,0),new Vector3(.13f,2.2f,.13f),Dark);
            FBox(root,"Upper direction board",new Vector3(0,1.99f,0),new Vector3(1.15f,.28f,.085f),Wood,false);
            FBox(root,"Lower direction board",new Vector3(0,1.63f,0),new Vector3(1.15f,.28f,.085f),Wood,false);
            for(int s=-1;s<=1;s+=2){Quaternion rotation=Quaternion.Euler(0,s<0?0:180,0);SignText(root,first,new Vector3(0,1.99f,s*.052f),.0036f,Canvas.color,rotation);SignText(root,second,new Vector3(0,1.63f,s*.052f),.0036f,Canvas.color,rotation);}
        }
        void BuildDistrictPockets(){
            // Public water court, residential garden, and freight rest yard remain open on their approach sides.
            void Pocket(string label,float x,float z,float radius,Material mat){
                if(!ClearDecoration(new Vector2(x,z),radius,false))return;
                for(int i=0;i<5;i++){float offset=(i-2)*radius*.35f;FStrip("District worn ground",new Vector2(x-radius*.75f,z+offset),new Vector2(x+radius*.75f,z+offset),radius*.36f,.021f+i*.0007f,mat);}
            }
            Pocket("Water court",2.8f,15.5f,2.0f,frontierRoad);
            if(ClearDecoration(new Vector2(2.8f,15.5f),.8f)){
                FProp(transform,"cast_iron_water_pump",2.8f,0,15.5f,.49f,1.08f,.42f,0);
                FProp(transform,"wooden_pail",3.35f,0,15.5f,.32f,.41f,.32f);
            }
            if(ClearDecoration(new Vector2(4.3f,17.1f),.85f))FProp(transform,"wooden_bench",4.3f,0,17.1f,1.50f,.48f,.44f,0);
            Pocket("Residential garden",2.1f,39.5f,2.1f,frontierMud);
            if(ClearDecoration(new Vector2(2.1f,39.5f),1.35f)){
                var garden=new GameObject("Residential raised herb garden").transform;garden.SetParent(transform,false);garden.localPosition=FGround(2.1f,39.5f);
                FBox(garden,"Garden soil",new Vector3(0,.11f,0),new Vector3(1.85f,.18f,1.35f),frontierMud);
                for(int s=-1;s<=1;s+=2){FBox(garden,"Garden long edging",new Vector3(0,.15f,s*.72f),new Vector3(1.98f,.26f,.10f),Wood);FBox(garden,"Garden end edging",new Vector3(s*.96f,.15f,0),new Vector3(.10f,.26f,1.42f),Wood);}
                for(int j=0;j<3;j++)for(int i=0;i<4;i++)V("Garden herb",new Vector3(-.64f+i*.43f,.29f,-.38f+j*.38f),new Vector3(.22f,.26f,.22f),Sage,PrimitiveType.Sphere,garden);
            }
            if(ClearDecoration(new Vector2(3.4f,42f),.8f))FProp(transform,"wooden_bench",3.4f,0,42f,1.38f,.47f,.42f,90);
            Pocket("Freight waiting yard",25.5f,44f,1.85f,frontierRoad);
            if(ClearDecoration(new Vector2(25.5f,44f),.85f))FProp(transform,"wooden_bench",25.5f,0,44f,1.6f,.47f,.42f,0);
            if(ClearDecoration(new Vector2(27.3f,44f),.6f))FProp(transform,"leather_travel_trunk",27.3f,0,44f,.78f,.54f,.58f,12);
            DistrictSign(6.5f,-13.9f,0,"N  RACE OFFICE","SE  LIVERY");
            DistrictSign(6.4f,18.3f,0,"NE  MARKET","S  RACE OFFICE");
            DistrictSign(-28.8f,19.4f,90,"NW  CHAPEL","S  MAIN STREET");
            DistrictSign(17.9f,44.9f,0,"NW  RAIL DEPOT","S  MARKET");
            DistrictSign(43.0f,45.2f,90,"E  OVERLOOK","S  WAREHOUSE");
        }
        void BuildFrontierTrees(){
            // Hand-placed silhouettes. Bark and canopy are mesh geometry; only the trunk has a collider.
            var bark=FMat("Tree bark",new Color(.38f,.29f,.20f),1);
            var leaf=FMat("Coastal scrub canopy",new Color(.39f,.48f,.28f),0);
            var pale=FMat("Sunlit coastal scrub",new Color(.51f,.55f,.31f),0);
            Vector2[] locations={new Vector2(1.5f,11),new Vector2(-1,33.5f),new Vector2(4,36),new Vector2(-56,36),new Vector2(-56,43.5f),new Vector2(59,36),new Vector2(59,41),new Vector2(21.5f,41)};
            Physics.SyncTransforms();
            int mask=~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer));
            for(int index=0;index<locations.Length;index++){
                Vector2 p=locations[index];if(!ClearDecoration(p,1.6f))continue;
                Vector3 floor=FGround(p.x,p.y);
                if(Physics.CheckCapsule(floor+Vector3.up*.45f,floor+Vector3.up*2.4f,.24f,mask,QueryTriggerInteraction.Ignore))continue;
                var random=new System.Random(1890+index*53);
                float Next()=> (float)random.NextDouble();
                var root=new GameObject("Coastal shade tree "+index).transform;root.SetParent(transform,false);root.localPosition=floor;
                float height=2.75f+Next()*.65f;
                var col=root.gameObject.AddComponent<CapsuleCollider>();col.radius=.19f;col.height=height;col.center=Vector3.up*height*.5f;
                // Shared, bounded mesh parts with tapered organic branches and irregular crown rings.
                var woodV=new List<Vector3>();var woodUV=new List<Vector2>();var woodI=new List<int>();
                var leafV=new List<Vector3>();var leafUV=new List<Vector2>();var leafI=new List<int>();
                void Tube(Vector3 a,Vector3 b,float ra,float rb){
                    const int n=7;int start=woodV.Count;Vector3 axis=(b-a).normalized;
                    Vector3 u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.right:Vector3.up).normalized,v=Vector3.Cross(axis,u);
                    for(int ring=0;ring<2;ring++)for(int k=0;k<n;k++){float angle=k*Mathf.PI*2/n;woodV.Add((ring==0?a:b)+(u*Mathf.Cos(angle)+v*Mathf.Sin(angle))*(ring==0?ra:rb));woodUV.Add(new Vector2(k/(float)n,ring));}
                    for(int k=0;k<n;k++){int a0=start+k,b0=start+(k+1)%n,c0=a0+n,d0=b0+n;woodI.Add(a0);woodI.Add(b0);woodI.Add(c0);woodI.Add(b0);woodI.Add(d0);woodI.Add(c0);}
                }
                void Crown(Vector3 center,float radius,float tall){
                    const int n=8;int start=leafV.Count;
                    for(int ring=0;ring<3;ring++)for(int k=0;k<n;k++){
                        float angle=k*Mathf.PI*2/n+ring*.21f;
                        float r=radius*(ring==1?1f:.56f)*(.84f+Next()*.26f);
                        leafV.Add(center+new Vector3(Mathf.Cos(angle)*r,(ring-1)*tall*.68f+Next()*.10f,Mathf.Sin(angle)*r));
                        leafUV.Add(new Vector2(k/(float)n,ring*.5f));
                    }
                    for(int ring=0;ring<2;ring++)for(int k=0;k<n;k++){
                        int a=start+ring*n+k,b=start+ring*n+(k+1)%n,c=a+n,d=b+n;
                        leafI.Add(a);leafI.Add(c);leafI.Add(b);leafI.Add(b);leafI.Add(c);leafI.Add(d);
                    }
                    int bottom=leafV.Count;leafV.Add(center-Vector3.up*tall*.83f);leafUV.Add(new Vector2(.5f,0));
                    int top=leafV.Count;leafV.Add(center+Vector3.up*tall*.83f);leafUV.Add(new Vector2(.5f,1));
                    for(int k=0;k<n;k++){leafI.Add(bottom);leafI.Add(start+k);leafI.Add(start+(k+1)%n);leafI.Add(top);leafI.Add(start+2*n+(k+1)%n);leafI.Add(start+2*n+k);}
                }
                Vector3 fork=new Vector3((Next()-.5f)*.25f,height*.64f,(Next()-.5f)*.25f);
                Tube(Vector3.zero,fork,.19f,.115f);Tube(fork,Vector3.up*height,.115f,.065f);
                for(int branch=0;branch<4;branch++){
                    float a=branch*Mathf.PI*.5f+Next()*.6f;Vector3 radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    Vector3 tip=fork+radial*(.55f+Next()*.23f)+Vector3.up*(.48f+Next()*.30f);
                    Tube(fork,tip,.075f,.025f);Crown(tip+Vector3.up*.25f,.63f+Next()*.12f,.55f+Next()*.12f);
                }
                Crown(Vector3.up*(height+.15f),.73f,.68f);
                void Part(string name,List<Vector3> verts,List<Vector2> uv,List<int> indices,Material material){
                    var mesh=new Mesh{name=name};mesh.SetVertices(verts);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();combinedMeshes.Add(mesh);
                    var go=new GameObject(name);go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;
                }
                Part("Tapered tree trunk and branches",woodV,woodUV,woodI,bark);
                Part("Irregular coastal crown",leafV,leafUV,leafI,index%3==0?pale:leaf);
                ContactShade(root,new Vector3(0,.014f,0),2.5f,2.25f);
            }
        }
        // Sparse, deterministic, non-colliding terrain details in local chunks; no per-plant GameObjects.
        void BuildFrontierVegetation(){
            var foliage=FMat("Dry grass and sage",new Color(.49f,.52f,.30f),0);
            const int sector=12;var random=new System.Random(1890);
            for(int x=-60;x<64;x+=sector)for(int z=-48;z<66;z+=sector){
                var verts=new List<Vector3>();var uv=new List<Vector2>();var ids=new List<int>();
                for(int i=0;i<10;i++){
                    float px=x+(float)random.NextDouble()*sector,pz=z+(float)random.NextDouble()*sector;
                    if(!ClearDecoration(new Vector2(px,pz),.20f))continue;
                    float density=(Mathf.Abs(px)>45||pz>38||pz< -32)?1f:.28f;if(random.NextDouble()>density)continue;
                    Vector3 basePoint=FGround(px,pz,.012f)-new Vector3(x,0,z);
                    for(int blade=0;blade<4;blade++){
                        float yaw=(float)random.NextDouble()*Mathf.PI*2f;Vector3 across=new Vector3(Mathf.Cos(yaw),0,Mathf.Sin(yaw));
                        float width=.025f+(float)random.NextDouble()*.035f,height=.10f+(float)random.NextDouble()*.19f;
                        int k=verts.Count;verts.Add(basePoint-across*width);verts.Add(basePoint+across*width);verts.Add(basePoint+Vector3.up*height+across*.035f);
                        uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(new Vector2(.5f,1));
                        ids.Add(k);ids.Add(k+1);ids.Add(k+2);
                    }
                }
                if(ids.Count==0)continue;
                var mesh=new Mesh{name="Frontier vegetation patch"};mesh.SetVertices(verts);mesh.SetUVs(0,uv);mesh.SetTriangles(ids,0);mesh.RecalculateNormals();mesh.RecalculateBounds();combinedMeshes.Add(mesh);
                var g=new GameObject("Frontier vegetation sector");g.transform.SetParent(transform,false);g.transform.localPosition=new Vector3(x,0,z);g.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=GroundMaterial(foliage);r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            }
        }
        void BuildFrontierPopulation(bool alley){
            foreach(var a in Plan.actors){
                // June has no race queue. Other inhabitants keep the same places and purpose.
                if(alley&&(a.id=="race_walker"||a.id=="camp_worker"))continue;
                Color[] coats={new Color(.72f,.42f,.25f),new Color(.32f,.52f,.64f),new Color(.46f,.53f,.31f),new Color(.54f,.30f,.32f),new Color(.38f,.36f,.31f)};int variant=0;foreach(char ch in a.id)variant=(variant*31+ch)%coats.Length;
                if(!townNavigation.TrySpawn(FGround(a.x,a.z),out var position)){Debug.LogWarning("No safe civilian spawn: "+a.id);continue;}
                Color coat=a.role=="Deputy"?new Color(.20f,.26f,.31f):coats[variant];var head=Person(position,coat,true,a.role);
                if(!head)continue;var root=head.parent;root.name="Ambient / "+a.id;
                var motion=root.GetComponent<CampaignTownMotion>();if(!motion)continue;
                root.rotation=Quaternion.Euler(0,a.yaw+(motion.Continuous?0:180),0);
                if(Enum.TryParse<CampaignTownMotion.Activity>(a.activity,out var activity))motion.SetActivity(activity);
                if(a.stops!=null&&a.stops.Length>1)motion.ConfigureRoutine(townNavigation,a.stops,variant);else if(Mathf.Abs(a.gx-a.x)+Mathf.Abs(a.gz-a.z)>.1f)motion.SetStroll(FGround(a.gx,a.gz));
                townNavigation.Register(motion);
                root.gameObject.AddComponent<CampaignCivilianContact>().Setup(this,motion,a.role,coat,false);
                frontierCrowd.Add(root);
            }
        }
        float lightingAt;Building litRoom;GameObject shaftRoot;Material shaftMaterial;ParticleSystem shaftDust;readonly Transform[] shaftSheets=new Transform[2];
        void UpdateFrontierLighting(Camera viewer){
            if(!FrontierActive||!viewer||Time.unscaledTime<lightingAt)return;lightingAt=Time.unscaledTime+.32f;
            Vector3 eye=viewer.transform.position;Building best=null;float nearest=64f;
            foreach(var room in Plan.buildings){
                if(!room.open||room.style=="market")continue;
                Vector3 center=FGround(room.x,room.z);Vector3 local=Quaternion.Inverse(Quaternion.Euler(0,room.yaw,0))*(eye-center);
                float dx=Mathf.Max(0,Mathf.Abs(local.x)-room.w*.5f),dz=Mathf.Max(0,Mathf.Abs(local.z)-room.d*.5f);
                float score=dx*dx+dz*dz+.006f*local.sqrMagnitude;if(score<nearest){nearest=score;best=room;}
            }
            if(best==null){Shader.SetGlobalVector("_FrontierRoom",Vector4.zero);if(shaftRoot)shaftRoot.SetActive(false);litRoom=null;return;}
            Vector3 basePoint=FGround(best.x,best.z);Quaternion rotation=Quaternion.Euler(0,best.yaw,0);Vector3 right=rotation*Vector3.right;
            Shader.SetGlobalVector("_FrontierRoom",new Vector4(best.x,best.z,best.w*.5f-.13f,best.d*.5f-.13f));
            Shader.SetGlobalVector("_FrontierRoomAxis",new Vector4(right.x,right.z,basePoint.y,basePoint.y+best.h));
            Vector3 lamp=basePoint+rotation*new Vector3(-best.w*.5f+.84f,1.95f,-best.d*.5f+1.12f);
            Shader.SetGlobalVector("_FrontierRoomLamp",new Vector4(lamp.x,lamp.y,lamp.z,best.style=="forge"?1.3f:1f));
            if(!shaftRoot)BuildLightShaft();
            if(!shaftRoot)return;
            bool enabled=CampaignPerformance.GlowScale>.01f&&PlayerPrefs.GetInt("Euphoria.CampaignGraphics",1)>0;
            if(enabled&&TrySunShaft(best,basePoint,rotation,eye,out Vector3 start,out Vector3 direction,out float length,out float width)){
                Vector3 center=start+direction*length*.5f;
                if(litRoom!=best||(shaftRoot.transform.position-center).sqrMagnitude>.12f){if(shaftDust)shaftDust.Clear();}
                litRoom=best;shaftRoot.transform.SetPositionAndRotation(center,Quaternion.LookRotation(direction,Vector3.up));
                foreach(var sheet in shaftSheets)if(sheet)sheet.localScale=new Vector3(length,width,1);
                if(shaftDust){var shape=shaftDust.shape;shape.scale=new Vector3(width*.55f,width*.55f,length*.82f);}
            }else enabled=false;
            if(shaftRoot.activeSelf!=enabled){shaftRoot.SetActive(enabled);if(enabled&&shaftDust)shaftDust.Play();}
        }
        // Direct sunlight only: test the authored opening, exterior occlusion and interior travel.
        bool TrySunShaft(Building room,Vector3 origin,Quaternion rotation,Vector3 eye,out Vector3 start,out Vector3 direction,out float length,out float width){
            Vector3 sun=((Vector3)Shader.GetGlobalVector("_CampaignSunDirection")).normalized;
            Vector3 ray=-sun,bestStart=Vector3.zero;float bestLength=0,bestWidth=0,bestScore=0;
            int mask=~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer));
            void Candidate(Vector3 point,Vector3 inward,float aperture,bool glazed){
                float incidence=Vector3.Dot(ray,inward);if(incidence<.24f)return;
                if((point-eye).sqrMagnitude>100)return;
                if(Physics.Raycast(point-inward*.23f,sun,18f,mask,QueryTriggerInteraction.Ignore))return;
                // Check the real opening, including moving door leaves. Only glass may transmit.
                Vector3 outer=point-inward*.24f;
                if(Physics.Raycast(outer,inward,out var obstruction,.48f,mask,QueryTriggerInteraction.Ignore)){
                    string name=obstruction.collider.name.ToLowerInvariant();
                    if(!glazed||(!name.Contains("pane")&&!name.Contains("window")&&!name.Contains("glass")&&!name.Contains("sash")))return;
                }
                Vector3 inside=point+ray*(.18f/incidence);
                float travel=4.5f;
                if(Physics.Raycast(inside,ray,out var hit,travel,mask,QueryTriggerInteraction.Ignore))travel=Mathf.Max(0,hit.distance-.06f);
                if(travel<.42f)return;
                float score=incidence*travel/(1+(point-eye).sqrMagnitude*.025f);
                if(score<=bestScore)return;
                bestScore=score;bestStart=inside;bestLength=travel;bestWidth=Mathf.Clamp(aperture*.60f,.22f,1.10f);
            }
            if(room.id=="registration"){
                Candidate(new Vector3(0,1.40f,3.17f),Vector3.forward,1.85f,false);
            }else{
                float door=room.style=="livery"||room.style=="repair"||room.style=="freight"||room.style=="carriage"?2.65f:1.50f;
                Candidate(origin+rotation*new Vector3(0,1.45f,-room.d*.5f+.09f),rotation*Vector3.forward,door,false);
                for(int side=-1;side<=1;side+=2){
                    float span=room.w*.5f-door*.5f,c=door*.5f+span*.5f,ww=Mathf.Min(1.30f,span*.55f);
                    Candidate(origin+rotation*new Vector3(side*c,1.60f,-room.d*.5f+.09f),rotation*Vector3.forward,ww,true);
                    if(HasSideWindows(room))for(float z=-room.d*.5f+2f;z<room.d*.5f-1.2f;z+=3.1f)
                        Candidate(origin+rotation*new Vector3(side*(room.w*.5f-.09f),1.61f,z),rotation*Vector3.left*side,.86f,true);
                }
            }
            start=bestStart;direction=ray;length=bestLength;width=bestWidth;return bestLength>.42f;
        }
        void BuildLightShaft(){
            var shader=Resources.Load<Shader>("CampaignAtmosphericBeam");if(!shader||!shader.isSupported)return;
            shaftMaterial=new Material(shader);shaftRoot=new GameObject("Sun-aligned pooled aperture shaft");shaftRoot.transform.SetParent(transform,false);
            // Two crossed sheets along the measured sunlight path, never camera-facing.
            for(int i=0;i<2;i++){
                var g=GameObject.CreatePrimitive(PrimitiveType.Quad);g.name="Soft doorway scattering sheet";g.transform.SetParent(shaftRoot.transform,false);
                g.transform.localRotation=Quaternion.AngleAxis(i*90f,Vector3.forward)*Quaternion.Euler(0,90,0);g.transform.localScale=Vector3.one;shaftSheets[i]=g.transform;
                var col=g.GetComponent<Collider>();col.enabled=false;Destroy(col);var r=g.GetComponent<Renderer>();r.sharedMaterial=shaftMaterial;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            }
            var dust=new GameObject("Bounded illuminated dust");dust.transform.SetParent(shaftRoot.transform,false);shaftDust=dust.AddComponent<ParticleSystem>();shaftDust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=shaftDust.main;main.loop=true;main.playOnAwake=true;main.maxParticles=24;main.startLifetime=4f;main.startSpeed=.025f;main.startSize=new ParticleSystem.MinMaxCurve(.009f,.023f);main.startColor=new Color(1,.94f,.76f,.20f);main.simulationSpace=ParticleSystemSimulationSpace.Local;
            var shape=shaftDust.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(.65f,1.4f,2.1f);var emission=shaftDust.emission;emission.rateOverTime=4f;
            var particleShader=Shader.Find("Particles/Standard Unlit");if(particleShader){var mat=new Material(particleShader);mats.Add(mat);dust.GetComponent<ParticleSystemRenderer>().sharedMaterial=mat;}else dust.GetComponent<ParticleSystemRenderer>().enabled=false;
            shaftRoot.SetActive(false);
        }
        void ReleaseFrontierLighting(){if(shaftMaterial)Destroy(shaftMaterial);}
        void FrontierTick(Camera viewer){
            if(!FrontierActive||!viewer||Time.unscaledTime<frontierCrowdAt)return;
            frontierCrowdAt=Time.unscaledTime+.4f;
            foreach(var actor in frontierCrowd)if(actor){
                float d=(actor.position-viewer.transform.position).sqrMagnitude;
                bool active=actor.gameObject.activeSelf;
                // Distant ambient animation/skin work is suspended; mission actors never enter this list.
                if(active&&d>55f*55f)actor.gameObject.SetActive(false);
                else if(!active&&d<46f*46f)actor.gameObject.SetActive(true);
            }
        }
        static readonly float[] PursuitX={-34f,12f,38f};
        static readonly float[] PursuitZ={-42f,-8f,24f,50f,63f};
        static Vector3 PursuitNode(int i)=>new Vector3(PursuitX[i%3],0,PursuitZ[i/3]);
        static bool ClearPursuit(Vector3 a,Vector3 b){
            Vector3 delta=Vector3.ProjectOnPlane(b-a,Vector3.up);
            if(delta.sqrMagnitude<.04f)return true;
            return !Physics.SphereCast(a+Vector3.up*.65f,.22f,delta.normalized,out _,delta.magnitude,~((1<<EuphoriaRig.BodyLayer)|(1<<EuphoriaBodyProxy.Layer)),QueryTriggerInteraction.Ignore);
        }
        public static Vector3 FrontierPursuitGoal(Vector3 from,Vector3 target){
            target.y=FrontierHeight(target.x,target.z);
            if(ClearPursuit(from,target))return target;
            int goal=0;float best=float.PositiveInfinity;
            for(int i=0;i<15;i++){var node=PursuitNode(i);float d=(node-target).sqrMagnitude;if(d<best){goal=i;best=d;}}
            Vector3 dest=PursuitNode(goal),chosen=from;best=float.PositiveInfinity;
            // Only real open street junctions that can be reached without crossing a wall.
            for(int i=0;i<15;i++){
                Vector3 node=PursuitNode(i);float travel=Vector3.ProjectOnPlane(node-from,Vector3.up).magnitude;
                if(travel<2.2f||!ClearPursuit(from,node))continue;
                float score=travel+Mathf.Abs(node.x-dest.x)+Mathf.Abs(node.z-dest.z);
                if(score<best){best=score;chosen=node;}
            }
            return chosen;
        }
    }
}
