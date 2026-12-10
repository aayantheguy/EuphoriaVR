using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace EuphoriaVR {
    // Original continuous skin, driven by the actual physics-bone transforms.
    public sealed class EuphoriaSmoothHuman : MonoBehaviour {
        static readonly string[] names={"Pelvis","Chest","Head","Left Upper Arm","Left Forearm","Left Hand","Left Thigh","Left Shin","Left Foot","Right Upper Arm","Right Forearm","Right Hand","Right Thigh","Right Shin","Right Foot"};
        static readonly Color[] colors={new Color(.68f,.43f,.29f),new Color(.31f,.48f,.57f),new Color(.40f,.44f,.49f),new Color(.23f,.27f,.31f),new Color(.12f,.09f,.07f),new Color(.22f,.16f,.11f)};
        Mesh mesh,lowMesh,garmentCoreMesh;Material[] materials;Material garmentCoreMaterial;bool inkCast;
        Color32[] castColors;string castRole;bool castFirstPerson;CampaignApprovedActor.Data approvedActor;
        SkinnedMeshRenderer faceRenderer;EuphoriaRig physicalRig;float facialEmotion,facialSpeech,facialLook,nextBlink,blinkStart=-10,smoothedGaze,nextSaccade,saccadeOffset;readonly float[] faceWeights=new float[12];readonly float[] faceTargets=new float[12];
        public void SetFace(float emotion,float speech,float look){facialEmotion=Mathf.Clamp(emotion,-1,1);facialSpeech=Mathf.Clamp01(speech);facialLook=Mathf.Clamp(look,-1,1);}
        public bool IsApprovedCast=>inkCast||castColors!=null;
        public static bool Attach(Transform rig,Vector3 feet,bool firstPerson=false,bool ambient=false,string westernRole=null){
            var go=new GameObject("Continuous skinned human");go.transform.SetParent(rig,false);go.transform.position=feet;
            var owner=go.AddComponent<EuphoriaSmoothHuman>();
            try{owner.Build(rig,firstPerson,ambient,westernRole);return true;}catch(Exception e){Debug.LogWarning("Continuous human unavailable, reverting to original model: "+e.Message);go.SetActive(false);Destroy(go);return false;}
        }
        void Build(Transform rig,bool firstPerson,bool ambient,string westernRole){
            if(!string.IsNullOrEmpty(westernRole)&&CampaignInkCast.TryGet(westernRole,firstPerson,ambient,rig.position,out var ink,out var distant)){BuildInk(rig,firstPerson,ambient,westernRole,ink,distant);return;}
            Vector3[] v,n;BoneWeight[] weights;int[][] faces;
            if(!string.IsNullOrEmpty(westernRole)){
                try{
                    approvedActor=CampaignApprovedActor.Load(westernRole);
                    if(approvedActor!=null){
                        v=approvedActor.vertices;n=approvedActor.normals;weights=approvedActor.weights;faces=new[]{approvedActor.triangles};
                        castColors=new Color32[v.Length];for(int i=0;i<v.Length;i++)castColors[i]=new Color32(255,255,255,0);
                    }else{
                        var data=CampaignCastMesh.Load(westernRole);v=data.vertices;n=data.normals;weights=data.weights;faces=new[]{data.triangles};castColors=data.colors;
                    }
                    castRole=westernRole;castFirstPerson=firstPerson;
                }catch(Exception e){approvedActor=null;castColors=null;Debug.LogWarning("Approved cast asset unavailable: "+e.Message);ReadLegacy(out v,out n,out weights,out faces);}
            }else ReadLegacy(out v,out n,out weights,out faces);
            // Distinct civilian silhouettes without changing skeleton lengths or shared source meshes.
            if(ambient&&approvedActor!=null){v=(Vector3[])v.Clone();n=(Vector3[])n.Clone();int identity=Mathf.Abs(Mathf.RoundToInt(transform.position.x*173f+transform.position.z*97f));float wide=.95f+(identity%7)*.018f,tall=.97f+(identity/7%5)*.014f,depth=.97f+(identity/35%5)*.018f;
                for(int i=0;i<v.Length;i++){float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,.98f,HeadInfluence(weights[i])));if(weight<=0)continue;Vector3 p=v[i];Vector3 scale=Vector3.Lerp(Vector3.one,new Vector3(wide,tall,depth),weight);p.x*=scale.x;p.y=1.63f+(p.y-1.63f)*scale.y;p.z*=scale.z;v[i]=p;n[i]=new Vector3(n[i].x/scale.x,n[i].y/scale.y,n[i].z/scale.z).normalized;}}
            int count=v.Length,boneCount=names.Length,sub=faces.Length;
            var bones=new Transform[boneCount];var bind=new Matrix4x4[boneCount];
            for(int i=0;i<boneCount;i++){bones[i]=rig.Find(names[i]);if(!bones[i])throw new InvalidDataException("Physics bone missing: "+names[i]);bind[i]=bones[i].worldToLocalMatrix*transform.localToWorldMatrix;}
            mesh=new Mesh{name=IsApprovedCast?"Approved Western cast / "+castRole:"Euphoria continuous human mesh"};mesh.vertices=v;mesh.normals=n;mesh.boneWeights=weights;mesh.bindposes=bind;mesh.subMeshCount=sub;
            if(IsApprovedCast)mesh.colors32=castColors;
            for(int i=0;i<sub;i++){
                var t=faces[i];if(firstPerson){
                    var filtered=new List<int>(t.Length);
                    for(int k=0;k<t.Length;k+=3){if(HiddenFirstPerson(weights[t[k]])||HiddenFirstPerson(weights[t[k+1]])||HiddenFirstPerson(weights[t[k+2]])||FirstPersonSleeveTriangle(weights[t[k]],weights[t[k+1]],weights[t[k+2]]))continue;filtered.Add(t[k]);filtered.Add(t[k+1]);filtered.Add(t[k+2]);}
                    mesh.SetTriangles(filtered,i,false);
                }else mesh.SetTriangles(t,i,false);
            }
            var uv=new Vector2[count];for(int i=0;i<count;i++){Vector3 p=v[i],normal=n[i];Vector3 a=new Vector3(Mathf.Abs(normal.x),Mathf.Abs(normal.y),Mathf.Abs(normal.z));uv[i]=(a.y>a.x&&a.y>a.z?new Vector2(p.x,p.z):a.x>a.z?new Vector2(p.z,p.y):new Vector2(p.x,p.y))*1.35f;}if(approvedActor!=null){uv=approvedActor.uv;mesh.uv2=approvedActor.tile;}mesh.uv=uv;
            mesh.RecalculateBounds();
            if(IsApprovedCast&&!firstPerson){if(approvedActor!=null)approvedActor.ApplyShapes(mesh);else BuildFaceMorphs(v,weights);}
            // Built-in Standard shader is retained by a reference in the Graphics Settings on normal Unity projects;
            // fallback to the primitive's built-in material if shader stripping removes it.
            var reference=GameObject.CreatePrimitive(PrimitiveType.Sphere);reference.SetActive(false);var original=reference.GetComponent<Renderer>().sharedMaterial;
            var stylized=Resources.Load<Shader>("EuphoriaSurface");var shader=stylized?stylized:Shader.Find("Standard");materials=new Material[sub];for(int i=0;i<sub;i++){materials[i]=shader?new Material(shader):new Material(original);materials[i].color=IsApprovedCast?Color.white:colors[i];if(stylized)materials[i].SetFloat("_BloodEnabled",firstPerson?0f:1f);if(materials[i].HasProperty("_Glossiness"))materials[i].SetFloat("_Glossiness",i==0?.30f:.14f);}
            Destroy(reference);
            var skin=gameObject.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;skin.bones=bones;skin.rootBone=rig;skin.sharedMaterials=materials;skin.quality=SkinQuality.Bone4;skin.localBounds=new Bounds(Vector3.up*.9f,ambient?new Vector3(1.8f,2.3f,1.8f):new Vector3(5,5,5));skin.updateWhenOffscreen=!ambient;
            if(IsApprovedCast&&!firstPerson){faceRenderer=skin;physicalRig=rig.GetComponent<EuphoriaRig>();nextBlink=Time.time+1.2f+Mathf.Abs(feetSeed(v)%2f);}
            if(ambient)BuildAmbientLOD(skin,v,n,uv,weights,bind,bones);
            if(!firstPerson){RepairTorsoWeights(mesh);if(lowMesh)RepairTorsoWeights(lowMesh);BuildGarmentCore(skin,bones,bind);}
            if(IsApprovedCast)SetWesternPalette(false,westernRole=="Stranger");
            if(stylized&&!firstPerson&&!ambient){var surface=gameObject.AddComponent<EuphoriaSurfaceBlood>();surface.Setup(skin,mesh);foreach(var material in materials)if(material&&material.HasProperty("_BloodEnabled"))material.SetFloat("_BloodEnabled",1f);}
        }
        void BuildInk(Transform rig,bool firstPerson,bool ambient,string role,CampaignInkCast.Data data,CampaignInkCast.Data distant){
            var bones=new Transform[names.Length];var bind=new Matrix4x4[bones.Length];
            for(int i=0;i<bones.Length;i++){bones[i]=rig.Find(names[i]);if(!bones[i])throw new InvalidDataException("Ink cast bone missing: "+names[i]);bind[i]=bones[i].worldToLocalMatrix*transform.localToWorldMatrix;}
            var surface=Resources.Load<Shader>("CampaignSurface");var outline=Resources.Load<Shader>("CampaignInkOutline");
            if(!surface||!surface.isSupported||!outline||!outline.isSupported)throw new InvalidDataException("Ink cast shaders unavailable");
            inkCast=true;castRole=role;castFirstPerson=firstPerson;
            materials=new[]{new Material(surface),new Material(outline)};
            var m=materials[0];m.mainTexture=data.albedo;m.SetTexture("_SurfaceDetail",data.detail);m.SetFloat("_AtlasMode",2);m.SetFloat("_DetailStrength",.48f);m.SetFloat("_Glossiness",.13f);m.SetFloat("_BloodEnabled",firstPerson||ambient?0:1);
            mesh=data.CreateMesh(bind,firstPerson,!firstPerson);
            var skin=gameObject.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;skin.bones=bones;skin.rootBone=rig;skin.sharedMaterials=materials;skin.quality=SkinQuality.Bone4;skin.localBounds=new Bounds(Vector3.up*.9f,new Vector3(2.5f,2.8f,2.5f));skin.updateWhenOffscreen=!ambient;
            if(!firstPerson){faceRenderer=skin;physicalRig=rig.GetComponent<EuphoriaRig>();nextBlink=Time.time+1.2f+Mathf.Abs(feetSeed(data.vertices)%2f);}
            if(!firstPerson&&distant!=null){
                lowMesh=distant.CreateMesh(bind,false,false);var child=new GameObject("Ink cast distance LOD");child.transform.SetParent(transform,false);
                var low=child.AddComponent<SkinnedMeshRenderer>();low.sharedMesh=lowMesh;low.bones=bones;low.rootBone=rig;low.sharedMaterials=materials;low.quality=SkinQuality.Bone4;low.localBounds=skin.localBounds;low.updateWhenOffscreen=false;low.shadowCastingMode=ShadowCastingMode.Off;
                var lod=gameObject.AddComponent<LODGroup>();lod.localReferencePoint=Vector3.up*.9f;lod.size=1.85f;lod.fadeMode=LODFadeMode.None;
                lod.SetLODs(new[]{new LOD(ambient?.42f:.30f,new Renderer[]{skin}),new LOD(.012f,new Renderer[]{low})});
            }
            if(!firstPerson){RepairTorsoWeights(mesh);if(lowMesh)RepairTorsoWeights(lowMesh);BuildGarmentCore(skin,bones,bind);}
            // Physical rigs retain blood flow on the high-detail surface; their LOD is never switched while near the player.
            if(!firstPerson&&!ambient){var blood=gameObject.AddComponent<EuphoriaSurfaceBlood>();blood.Setup(skin,mesh);}
        }
        // A low-poly closed, continuously skinned undershirt joins the waist and chest under the original outfit.
        // These vertices use the same rest coordinates and bind poses as the original cast, not a separate rigid torso.
        public static BoneWeight TorsoBridgeWeight(float y){
            float chest=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.97f,1.25f,y));
            return new BoneWeight{boneIndex0=0,weight0=1f-chest,boneIndex1=1,weight1=chest};
        }
        public static BoneWeight CorrectTorsoWeight(Vector3 p,BoneWeight original){
            // Overlapping vest, jacket, shirt and skin vertices share the same continuous torso influence.
            // Preserve shoulders, neck, arms, coat tails and legs.
            if(Mathf.Abs(p.x)>.145f||p.y<1.005f||p.y>1.39f)return original;
            float torso=(original.boneIndex0<=1?original.weight0:0)+(original.boneIndex1<=1?original.weight1:0)+(original.boneIndex2<=1?original.weight2:0)+(original.boneIndex3<=1?original.weight3:0);
            return torso>=.88f?TorsoBridgeWeight(p.y):original;
        }
        static void RepairTorsoWeights(Mesh mesh){
            var vertices=mesh.vertices;var weights=mesh.boneWeights;if(vertices.Length!=weights.Length)return;
            for(int k=0;k<vertices.Length;k++)weights[k]=CorrectTorsoWeight(vertices[k],weights[k]);mesh.boneWeights=weights;
        }
        public static Mesh CreateGarmentCore(Matrix4x4[] bind){
            const int n=16;
            float[] height={.865f,.95f,1.045f,1.115f,1.21f,1.32f,1.40f,1.465f};
            float[] width={.09f,.125f,.133f,.125f,.137f,.148f,.132f,.067f};
            float[] depth={.071f,.088f,.088f,.081f,.092f,.097f,.081f,.052f};
            var verts=new List<Vector3>();var uv=new List<Vector2>();var w=new List<BoneWeight>();var tris=new List<int>();
            for(int j=0;j<height.Length;j++)for(int k=0;k<n;k++){
                float a=k*Mathf.PI*2/n;verts.Add(new Vector3(Mathf.Cos(a)*width[j]*.72f,height[j],Mathf.Sin(a)*depth[j]*.72f));uv.Add(new Vector2(k/(float)n,(height[j]-.865f)*2f));w.Add(TorsoBridgeWeight(height[j]));
            }
            for(int j=0;j<height.Length-1;j++)for(int k=0;k<n;k++){int a=j*n+k,b=j*n+(k+1)%n,c=b+n,d=a+n;tris.AddRange(new[]{a,d,c,a,c,b});}
            int bottom=verts.Count,top=bottom+1;verts.Add(Vector3.up*height[0]);verts.Add(Vector3.up*height[height.Length-1]);uv.Add(Vector2.zero);uv.Add(Vector2.one);w.Add(TorsoBridgeWeight(height[0]));w.Add(TorsoBridgeWeight(height[height.Length-1]));
            int last=(height.Length-1)*n;for(int k=0;k<n;k++){int next=(k+1)%n;tris.AddRange(new[]{bottom,k,next,top,last+next,last+k});}
            var mesh=new Mesh{name="Closed skinned NPC torso underlayer"};mesh.SetVertices(verts);mesh.SetUVs(0,uv);mesh.boneWeights=w.ToArray();mesh.bindposes=bind;mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        void BuildGarmentCore(SkinnedMeshRenderer outer,Transform[] bones,Matrix4x4[] bind){
            var shader=Resources.Load<Shader>("CampaignSurface");if(!shader||!shader.isSupported)shader=Shader.Find("Standard");if(!shader)return;
            garmentCoreMesh=CreateGarmentCore(bind);garmentCoreMaterial=new Material(shader){name="NPC fitted inner garment",color=new Color(.24f,.215f,.185f)};
            if(garmentCoreMaterial.HasProperty("_Glossiness"))garmentCoreMaterial.SetFloat("_Glossiness",.045f);
            if(garmentCoreMaterial.HasProperty("_FocusActor"))garmentCoreMaterial.SetFloat("_FocusActor",0);
            var child=new GameObject("Connected NPC torso lining");child.transform.SetParent(transform,false);
            var core=child.AddComponent<SkinnedMeshRenderer>();core.sharedMesh=garmentCoreMesh;core.sharedMaterial=garmentCoreMaterial;core.bones=bones;core.rootBone=outer.rootBone;core.quality=SkinQuality.Bone2;core.localBounds=outer.localBounds;core.updateWhenOffscreen=false;core.shadowCastingMode=ShadowCastingMode.Off;core.receiveShadows=false;
            // Use the same LOD visibility as the approved outer garment without introducing another rig.
            var lod=GetComponent<LODGroup>();if(lod){var levels=lod.GetLODs();for(int i=0;i<levels.Length;i++){var list=new List<Renderer>(levels[i].renderers);list.Add(core);levels[i].renderers=list.ToArray();}lod.SetLODs(levels);}
        }
        // Rebind the exact existing skin (including its face weights, atlas and LOD) to the new pose owner.
        public bool TransferToPhysicalRig(EuphoriaRig owner){
            if(!owner||!mesh||castFirstPerson)return false;
            var bones=new Transform[names.Length];
            for(int i=0;i<bones.Length;i++){bones[i]=owner.transform.Find(names[i]);if(!bones[i])return false;}
            var renderers=GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if(renderers.Length==0)return false;
            foreach(var renderer in renderers)if(!renderer.sharedMesh||renderer.sharedMesh.bindposes.Length!=bones.Length)return false;
            transform.SetParent(owner.transform,true);
            foreach(var renderer in renderers){
                renderer.bones=bones;renderer.rootBone=owner.pelvis.transform;
                renderer.localBounds=new Bounds(Vector3.zero,new Vector3(4.5f,4.5f,4.5f));
                renderer.updateWhenOffscreen=renderer.gameObject==gameObject||renderer.sharedMesh==garmentCoreMesh;
            }
            physicalRig=owner;
            // A converted civilian keeps its high-detail outfit and the connected lining during ragdoll motion.
            var lod=GetComponent<LODGroup>();if(lod)lod.ForceLOD(0);
            foreach(var material in materials)if(material&&material.HasProperty("_BloodEnabled"))material.SetFloat("_BloodEnabled",1);
            var high=GetComponent<SkinnedMeshRenderer>();
            if(high&&!GetComponent<EuphoriaSurfaceBlood>()){var blood=gameObject.AddComponent<EuphoriaSurfaceBlood>();blood.Setup(high,mesh);}
            return true;
        }
        static float feetSeed(Vector3[] v)=>v.Length*.137f;
        static float Bell(float v,float center,float radius){float d=Mathf.Abs(v-center)/radius;return Mathf.Exp(-d*d*3f);}
        static float HeadInfluence(BoneWeight w){return (w.boneIndex0==2?w.weight0:0)+(w.boneIndex1==2?w.weight1:0)+(w.boneIndex2==2?w.weight2:0)+(w.boneIndex3==2?w.weight3:0);}
        void BuildFaceMorphs(Vector3[] vertices,BoneWeight[] weights){
            // These regions are calibrated to the actual WC01 cast rest geometry, not a separate preview skeleton.
            float eyeY=castRole=="Clerk"||castRole=="Deputy"?1.689f:castRole=="Stranger"?1.678f:1.684f;
            float mouthY=castRole=="Stranger"?1.598f:1.601f;
            string[] names={"Blink","Speech","Smile","Tension","Fear","LookLeft","LookRight"};
            var zero=new Vector3[vertices.Length];
            for(int shape=0;shape<names.Length;shape++){
                var delta=new Vector3[vertices.Length];
                for(int i=0;i<vertices.Length;i++){
                    Vector3 p=vertices[i];float x=Mathf.Abs(p.x);if(HeadInfluence(weights[i])<.60f||p.z<.037f||p.z>.113f||p.y<1.548f||p.y>1.748f||x>.085f)continue;
                    float eye=Bell(p.y,eyeY,.020f)*Bell(x,.036f,.038f),mouth=Bell(p.y,mouthY,.036f)*Bell(x,.014f,.042f),brow=Bell(p.y,eyeY+.018f,.026f)*Bell(x,.037f,.045f);
                    Vector3 d=Vector3.zero;
                    if(shape==0)d.y=(eyeY-p.y)*.88f*eye;
                    else if(shape==1){d.y=(p.y<mouthY?-.012f:.0035f)*mouth;d.z=-.002f*mouth;}
                    else if(shape==2){d.y=mouth*Mathf.Clamp01(x/.025f)*.011f;d.x=Mathf.Sign(p.x)*mouth*.003f;}
                    else if(shape==3){d.y=-brow*.010f*(1-Mathf.Clamp01(x/.07f))+(eyeY-p.y)*eye*.30f;d.x=-Mathf.Sign(p.x)*brow*.003f;}
                    else if(shape==4){d.y=brow*.009f+(p.y<mouthY?-.008f:0)*mouth;}
                    else {
                        // The tiny separate eye surfaces are within the front eye band; don't drag the full face.
                        float pupil=Bell(p.y,eyeY,.010f)*Bell(x,.034f,.020f)*Bell(p.z,.065f,.013f);
                        d.x=(shape==5?-.0045f:.0045f)*pupil;
                    }
                    delta[i]=d;
                }
                mesh.AddBlendShapeFrame(names[shape],100f,delta,zero,zero);
            }
        }
        void LateUpdate(){
            if(!faceRenderer||!faceRenderer.isVisible||mesh.blendShapeCount<7)return;
            float dt=Mathf.Min(Time.deltaTime,.05f),now=Time.time;
            if(now>=nextBlink){blinkStart=now;nextBlink=now+2.6f+Mathf.Abs(Mathf.Sin(now*1.7f+mesh.vertexCount)) *2.0f;}
            float age=now-blinkStart,blink=age<0||age>=.20f?0:age<.065f?Mathf.SmoothStep(0,1,age/.065f):Mathf.SmoothStep(1,0,(age-.065f)/.135f);
            if(now>=nextSaccade){saccadeOffset=Mathf.Sin(now*3.17f+mesh.vertexCount)*.08f;nextSaccade=now+.65f+Mathf.Abs(Mathf.Sin(now+mesh.vertexCount))*1.6f;}
            smoothedGaze=Mathf.Lerp(smoothedGaze,Mathf.Clamp(facialLook+saccadeOffset,-1,1),1-Mathf.Exp(-dt*19f));
            float e=facialEmotion,s=facialSpeech;
            if(physicalRig&&physicalRig.Condition){e=Mathf.Lerp(e,-Mathf.Clamp01(physicalRig.Condition.Severity+.25f),Mathf.Clamp01(physicalRig.Condition.Severity*2));s=Mathf.Max(s,physicalRig.Balance&&physicalRig.Balance.Guarding?.15f:0);}
            float smile=Mathf.Max(0,e),tension=Mathf.Max(0,-e),fear=physicalRig&&physicalRig.Condition?Mathf.Clamp01((physicalRig.Condition.Severity-.35f)*1.5f):0;
            float k=1-Mathf.Exp(-dt*9f);
            if(approvedActor!=null&&mesh.blendShapeCount==12){
                Array.Clear(faceTargets,0,faceTargets.Length);
                faceTargets[0]=blink;faceTargets[1]=Mathf.Max(0,-smoothedGaze);faceTargets[2]=Mathf.Max(0,smoothedGaze);
                faceTargets[3]=smile;faceTargets[4]=tension*(1-fear*.5f);faceTargets[5]=fear;
                faceTargets[6]=physicalRig&&physicalRig.Condition?Mathf.Clamp01((physicalRig.Condition.Severity-.10f)*1.3f):0;
                faceTargets[7]=Mathf.Max(tension*.38f*(1-fear),Mathf.Abs(smoothedGaze)*.12f);
                // Text-only speech: four original mouth poses, no pretend audio lip sync.
                float phase=now*5.2f;int mouth=Mathf.FloorToInt(phase)%4;float u=Mathf.SmoothStep(0,1,phase-Mathf.Floor(phase));
                faceTargets[8+mouth]=s*(1-u);faceTargets[8+(mouth+1)%4]=s*u;
                for(int i=0;i<12;i++){faceWeights[i]=i==0?faceTargets[i]*100:Mathf.Lerp(faceWeights[i],faceTargets[i]*100,k);faceRenderer.SetBlendShapeWeight(i,faceWeights[i]);}
                return;
            }
            faceWeights[0]=blink*100;faceWeights[1]=Mathf.Lerp(faceWeights[1],s*100,k);faceWeights[2]=Mathf.Lerp(faceWeights[2],smile*100,k);faceWeights[3]=Mathf.Lerp(faceWeights[3],tension*100,k);faceWeights[4]=Mathf.Lerp(faceWeights[4],fear*100,k);faceWeights[5]=Mathf.Lerp(faceWeights[5],Mathf.Max(0,-smoothedGaze)*100,k);faceWeights[6]=Mathf.Lerp(faceWeights[6],Mathf.Max(0,smoothedGaze)*100,k);
            for(int i=0;i<7;i++)faceRenderer.SetBlendShapeWeight(i,faceWeights[i]);
        }
        static void ReadLegacy(out Vector3[] v,out Vector3[] n,out BoneWeight[] weights,out int[][] faces){
            var asset=Resources.Load<TextAsset>("EuphoriaHuman");if(!asset)throw new InvalidDataException("Mesh resource missing");
            using var reader=new BinaryReader(new MemoryStream(asset.bytes));
            if(new string(reader.ReadChars(4))!="EH08")throw new InvalidDataException("Mesh header invalid");
            int count=reader.ReadInt32(),boneCount=reader.ReadInt32(),sub=reader.ReadInt32();if(count<1||count>65000||boneCount!=names.Length||sub!=colors.Length)throw new InvalidDataException("Mesh dimensions invalid");
            v=new Vector3[count];n=new Vector3[count];var indices=new int[count,4];weights=new BoneWeight[count];faces=new int[sub][];
            for(int i=0;i<count;i++)v[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            for(int i=0;i<count;i++)n[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            for(int i=0;i<count;i++)for(int j=0;j<4;j++)indices[i,j]=reader.ReadInt32();
            for(int i=0;i<count;i++)weights[i]=new BoneWeight{boneIndex0=indices[i,0],boneIndex1=indices[i,1],boneIndex2=indices[i,2],boneIndex3=indices[i,3],weight0=reader.ReadSingle(),weight1=reader.ReadSingle(),weight2=reader.ReadSingle(),weight3=reader.ReadSingle()};
            for(int i=0;i<sub;i++){int len=reader.ReadInt32();if(len<0||len%3!=0||len>count*12)throw new InvalidDataException("Invalid triangle count");var t=new int[len];for(int j=0;j<len;j++){t[j]=reader.ReadInt32();if(t[j]<0||t[j]>=count)throw new InvalidDataException("Triangle index invalid");}faces[i]=t;}
        }
        void BuildAmbientLOD(SkinnedMeshRenderer high,Vector3[] vertices,Vector3[] normals,Vector2[] uv,BoneWeight[] weights,Matrix4x4[] bind,Transform[] bones){
            // Material-aware spatial clustering preserves separate garments and bone regions.
            var positions=new List<Vector3>();var ns=new List<Vector3>();var uvs=new List<Vector2>();var ws=new List<BoneWeight>();var counts=new List<int>();
            var lodColors=new List<Color32>();var lodTiles=new List<Vector2>();var map=new Dictionary<(int,int,int,int,int,int),int>();
            var output=new List<int>[mesh.subMeshCount];
            for(int sub=0;sub<mesh.subMeshCount;sub++){
                var remap=new Dictionary<int,int>();var source=mesh.GetTriangles(sub);var tris=new List<int>(source.Length);output[sub]=tris;
                int Remap(int original){
                    if(remap.TryGetValue(original,out int cached))return cached;
                    var p=vertices[original];var w=weights[original];int bone=w.boneIndex0;float strongest=w.weight0;
                    if(w.weight1>strongest){bone=w.boneIndex1;strongest=w.weight1;}if(w.weight2>strongest){bone=w.boneIndex2;strongest=w.weight2;}if(w.weight3>strongest)bone=w.boneIndex3;
                    float scale=bone==2?100f:44f;Color32 tint=IsApprovedCast?castColors[original]:new Color32(255,255,255,0);int rgb=approvedActor!=null?((int)approvedActor.tile[original].x+8*(int)approvedActor.tile[original].y):tint.r|(tint.g<<8)|(tint.b<<16);var key=(Mathf.RoundToInt(p.x*scale),Mathf.RoundToInt(p.y*scale),Mathf.RoundToInt(p.z*scale),bone,sub,rgb);
                    if(!map.TryGetValue(key,out int index)){
                        index=positions.Count;map.Add(key,index);positions.Add(p);ns.Add(normals[original]);uvs.Add(uv[original]);ws.Add(w);counts.Add(1);lodColors.Add(tint);if(approvedActor!=null)lodTiles.Add(approvedActor.tile[original]);
                    }else{positions[index]+=p;ns[index]+=normals[original];uvs[index]+=uv[original];counts[index]++;}
                    remap.Add(original,index);return index;
                }
                for(int i=0;i<source.Length;i+=3){int a=Remap(source[i]),b=Remap(source[i+1]),c=Remap(source[i+2]);if(a==b||b==c||a==c)continue;tris.Add(a);tris.Add(b);tris.Add(c);}
            }
            for(int i=0;i<positions.Count;i++){positions[i]/=counts[i];ns[i]=ns[i].normalized;uvs[i]/=counts[i];}
            lowMesh=new Mesh{name="Western civilian distant mesh"};lowMesh.SetVertices(positions);lowMesh.SetNormals(ns);lowMesh.SetUVs(0,uvs);if(approvedActor!=null)lowMesh.SetUVs(1,lodTiles);if(IsApprovedCast)lowMesh.SetColors(lodColors);lowMesh.boneWeights=ws.ToArray();lowMesh.bindposes=bind;lowMesh.subMeshCount=output.Length;
            for(int i=0;i<output.Length;i++)lowMesh.SetTriangles(output[i],i,false);lowMesh.RecalculateBounds();
            var child=new GameObject("Civilian distance LOD");child.transform.SetParent(transform,false);var low=child.AddComponent<SkinnedMeshRenderer>();low.sharedMesh=lowMesh;low.bones=bones;low.rootBone=high.rootBone;low.sharedMaterials=materials;low.quality=SkinQuality.Bone4;low.localBounds=high.localBounds;low.updateWhenOffscreen=false;low.shadowCastingMode=ShadowCastingMode.Off;
            var lod=gameObject.AddComponent<LODGroup>();lod.fadeMode=LODFadeMode.None;lod.localReferencePoint=Vector3.up*.9f;lod.size=1.85f;
            lod.SetLODs(new[]{new LOD(.12f,new Renderer[]{high}),new LOD(.025f,new Renderer[]{low})});
        }
        // Rigid echo silhouette from the original hand-dominant triangles; never modify the live mesh.
        public Mesh CreateFocusHandMesh(int side){
            if(!mesh||side<0||side>1)return null;int bone=side==0?5:11;
            var vertices=mesh.vertices;var weights=mesh.boneWeights;var bind=mesh.bindposes;
            if(bind.Length<=bone||weights.Length!=vertices.Length)return null;
            float Weight(BoneWeight w)=>(w.boneIndex0==bone?w.weight0:0)+(w.boneIndex1==bone?w.weight1:0)+(w.boneIndex2==bone?w.weight2:0)+(w.boneIndex3==bone?w.weight3:0);
            var positions=new List<Vector3>();var tris=new List<int>();var remap=new Dictionary<int,int>();
            int Map(int index){if(remap.TryGetValue(index,out var found))return found;int n=positions.Count;positions.Add(bind[bone].MultiplyPoint3x4(vertices[index]));remap[index]=n;return n;}
            for(int sub=0;sub<mesh.subMeshCount;sub++){var indices=mesh.GetTriangles(sub);for(int i=0;i<indices.Length;i+=3){int a=indices[i],b=indices[i+1],c=indices[i+2];if(Weight(weights[a])<.65f||Weight(weights[b])<.65f||Weight(weights[c])<.65f)continue;tris.Add(Map(a));tris.Add(Map(b));tris.Add(Map(c));}}
            if(tris.Count<12)return null;
            var result=new Mesh{name="Strike focus / hand silhouette"};result.SetVertices(positions);result.SetTriangles(tris,0);result.RecalculateBounds();return result;
        }
        static float ArmInfluence(BoneWeight b){
            bool Arm(int i)=>i==3||i==4||i==5||i==9||i==10||i==11;
            return (Arm(b.boneIndex0)?b.weight0:0)+(Arm(b.boneIndex1)?b.weight1:0)+(Arm(b.boneIndex2)?b.weight2:0)+(Arm(b.boneIndex3)?b.weight3:0);
        }
        public static bool FirstPersonSleeveTriangle(BoneWeight a,BoneWeight b,BoneWeight c)=>ArmInfluence(a)+ArmInfluence(b)+ArmInfluence(c)>1.35f;
        static bool HiddenFirstPerson(BoneWeight b){
            float w=0;bool H(int i)=>i==2||i==5||i==11;
            if(H(b.boneIndex0))w+=b.weight0;if(H(b.boneIndex1))w+=b.weight1;if(H(b.boneIndex2))w+=b.weight2;if(H(b.boneIndex3))w+=b.weight3;
            return w>.50f;
        }
        public void SetWesternPalette(bool flashback,bool opponent=false,Color? jacket=null){
            if(materials==null)return;
            if(inkCast){materials[0].color=castFirstPerson&&flashback?new Color(.97f,.90f,.83f):Color.white;materials[0].SetFloat("_FocusActor",opponent?2f:castFirstPerson?1f:0f);return;}
            var toon=Resources.Load<Shader>("CampaignSurface");
            if(IsApprovedCast){
                if(approvedActor!=null){
                    var atlas=materials[0];if(toon&&toon.isSupported)atlas.shader=toon;
                    atlas.color=Color.white;atlas.mainTexture=castFirstPerson&&flashback&&approvedActor.flash?approvedActor.flash:approvedActor.albedo;
                    atlas.SetTexture("_SurfaceDetail",approvedActor.detail);atlas.SetFloat("_AtlasMode",1);atlas.SetFloat("_VertexTint",0);atlas.SetFloat("_CastDetail",0);atlas.SetFloat("_DetailStrength",.22f);if(jacket.HasValue){atlas.SetColor("_ClothTint",jacket.Value);atlas.SetFloat("_ClothVariation",.75f);}atlas.SetFloat("_Reflection",.12f);atlas.SetFloat("_Glossiness",.13f);atlas.SetFloat("_BloodEnabled",opponent&&!castFirstPerson?1f:0f);atlas.SetFloat("_FocusActor",opponent?2f:castFirstPerson?1f:0f);
                    return;
                }
                var m=materials[0];if(toon&&toon.isSupported){m.shader=toon;m.color=Color.white;m.mainTexture=Texture2D.whiteTexture;m.SetFloat("_VertexTint",1);m.SetFloat("_FocusActor",opponent?2f:castFirstPerson?1f:0f);m.SetFloat("_Glossiness",.13f);m.SetFloat("_CastDetail",1f);if(CampaignWorld.TryMaterialMaps(2,out _,out var woven)){m.SetTexture("_SurfaceDetail",woven);m.SetFloat("_DetailStrength",.34f);}m.SetFloat("_BloodEnabled",opponent&&GetComponent<EuphoriaSurfaceBlood>()?1f:0f);}
                if(castFirstPerson&&castRole=="Rider"){
                    var tinted=(Color32[])castColors.Clone();
                    if(flashback)for(int i=0;i<tinted.Length;i++){var c=tinted[i];if(c.g>c.r*1.55f&&c.b>c.r*1.6f)tinted[i]=new Color32((byte)Mathf.Clamp(c.r*2.8f,0,255),(byte)(c.g*.68f),(byte)(c.b*.46f),c.a);}
                    mesh.colors32=tinted;
                }
                return;
            }
            var palette=new[]{new Color(.89f,.62f,.45f),opponent?new Color(.47f,.28f,.19f):flashback?new Color(.56f,.29f,.20f):new Color(.22f,.48f,.54f),
                flashback?new Color(.91f,.75f,.51f):new Color(.96f,.86f,.65f),
                new Color(.25f,.28f,.37f),new Color(.24f,.13f,.10f),new Color(.35f,.20f,.14f)};
            if(jacket.HasValue)palette[1]=jacket.Value;
            for(int i=0;i<materials.Length;i++){
                var m=materials[i];if(toon&&toon.isSupported){m.shader=toon;m.SetFloat("_FocusActor",opponent?2f:castFirstPerson?1f:0f);m.SetFloat("_SkinLight",i==0?.62f:0);m.SetFloat("_Reflection",i==0?.14f:i==4?.20f:.08f);m.SetFloat("_BloodEnabled",opponent&&GetComponent<EuphoriaSurfaceBlood>()?1f:0f);m.mainTexture=Texture2D.whiteTexture;
                    if(i>0&&i!=4&&CampaignWorld.TryMaterialMaps(i==5?1:2,out var cloth,out var detail)){m.mainTexture=cloth;m.SetTexture("_SurfaceDetail",detail);m.SetFloat("_DetailStrength",i==5?.26f:.34f);}
                }if(m.HasProperty("_Color"))m.SetColor("_Color",palette[i]);if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",palette[i]);
                if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",i==0?.25f:.08f);
            }
        }
        void OnDestroy(){if(garmentCoreMesh)Destroy(garmentCoreMesh);if(garmentCoreMaterial)Destroy(garmentCoreMaterial);if(lowMesh)Destroy(lowMesh);if(mesh)Destroy(mesh);if(materials!=null)foreach(var m in materials)if(m)Destroy(m);}
    }
}
