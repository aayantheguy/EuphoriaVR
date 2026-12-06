using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace EuphoriaVR {
    // Original local GLB cast converted to FC01, one atlas per character, full 55-bone deform hierarchy.
    // The fifteen physics/IK drivers own movement. The extra deform bones never apply forces to the solver.
    [DefaultExecutionOrder(150)]
    public sealed class FrontierCastSkin:MonoBehaviour {
        sealed class Data {public Mesh mesh;public Material material;public string[] names;public int[] parent;public Vector3[] local,rest;}
        static readonly Dictionary<int,Data> cache=new();
        static readonly string[] drivers={"Pelvis","Chest","Head","Left Upper Arm","Left Forearm","Left Hand","Left Thigh","Left Shin","Left Foot","Right Upper Arm","Right Forearm","Right Hand","Right Thigh","Right Shin","Right Foot"};
        static readonly int[] modelIds={1,3,5,8,9,10,11,12,13,32,33,34,35,36,37};
        static readonly int[] nextIds={-1,-1,-1,9,10,19,12,13,14,33,34,43,36,37,38};
        static readonly float[] lengths={.22f,.36f,.32f,.304f,.253f,.151f,.431f,.430f,.19f,.304f,.253f,.151f,.431f,.430f,.19f};
        Data data;Transform[] skeleton;Transform[] driver=new Transform[15];Vector3[] offset=new Vector3[15];Quaternion[] rotation=new Quaternion[15];
        CampaignTownMotion town;EuphoriaRig physical;CampaignOpponent fighter;float speech,look;
        public static int RoleId(string role){
            if(role=="Clerk")return 5;
            if(role!=null&&role.StartsWith("FrontierCivilian",StringComparison.Ordinal)&&int.TryParse(role.Substring(16),out int id)&&id>=0&&id<5)return id;
            return -1;
        }
        public static bool Present(int id)=>Resources.Load<TextAsset>("FrontierCast/Cast"+id)!=null&&Resources.Load<Texture2D>("FrontierCast/Cast"+id+"Albedo")&&Resources.Load<Texture2D>("FrontierCast/Cast"+id+"Detail");
        static Vector3 V(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        static Data Load(int id){
            if(cache.TryGetValue(id,out var d)&&d.mesh&&d.material)return d;
            var bytes=Resources.Load<TextAsset>("FrontierCast/Cast"+id);if(!bytes)throw new InvalidDataException("Frontier cast "+id+" missing");
            using var stream=new MemoryStream(bytes.bytes);using var r=new BinaryReader(stream);
            if(new string(r.ReadChars(4))!="FC01")throw new InvalidDataException("Invalid cast header");
            int n=r.ReadInt32(),count=r.ReadInt32(),bones=r.ReadInt32();
            if(n<1000||n>100000||count<3||count>600000||count%3!=0||bones!=55)throw new InvalidDataException("Invalid cast dimensions");
            d=new Data{names=new string[bones],parent=new int[bones],local=new Vector3[bones],rest=new Vector3[bones]};
            var bind=new Matrix4x4[bones];
            for(int i=0;i<bones;i++){d.names[i]=r.ReadString();d.parent[i]=r.ReadInt32();d.local[i]=V(r);if(d.parent[i]>=i||d.parent[i]<-1)throw new InvalidDataException("Invalid skeleton parent");d.rest[i]=d.local[i]+(d.parent[i]<0?Vector3.zero:d.rest[d.parent[i]]);bind[i]=Matrix4x4.Translate(-d.rest[i]);}
            var p=new Vector3[n];var normal=new Vector3[n];var uv=new Vector2[n];var weight=new BoneWeight[n];
            for(int i=0;i<n;i++)p[i]=V(r);for(int i=0;i<n;i++)normal[i]=V(r);
            for(int i=0;i<n;i++)uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
            for(int i=0;i<n;i++){weight[i].boneIndex0=r.ReadByte();weight[i].boneIndex1=r.ReadByte();weight[i].boneIndex2=r.ReadByte();weight[i].boneIndex3=r.ReadByte();if(Mathf.Max(Mathf.Max(weight[i].boneIndex0,weight[i].boneIndex1),Mathf.Max(weight[i].boneIndex2,weight[i].boneIndex3))>=55)throw new InvalidDataException("Invalid joint");}
            for(int i=0;i<n;i++){weight[i].weight0=r.ReadSingle();weight[i].weight1=r.ReadSingle();weight[i].weight2=r.ReadSingle();weight[i].weight3=r.ReadSingle();float total=weight[i].weight0+weight[i].weight1+weight[i].weight2+weight[i].weight3;if(Mathf.Abs(total-1)>.003f)throw new InvalidDataException("Invalid skin weight");}
            var indices=new int[count];for(int i=0;i<count;i++){indices[i]=r.ReadInt32();if(indices[i]<0||indices[i]>=n)throw new InvalidDataException("Invalid cast triangle");}if(stream.Position!=stream.Length)throw new InvalidDataException("Unexpected cast data");
            var mesh=new Mesh{name="Original frontier cast "+id,indexFormat=IndexFormat.UInt32};mesh.vertices=p;mesh.normals=normal;mesh.uv=uv;mesh.boneWeights=weight;mesh.bindposes=bind;mesh.triangles=indices;mesh.RecalculateBounds();d.mesh=mesh;
            var shader=Resources.Load<Shader>("CampaignSurface");if(!shader)throw new InvalidDataException("Missing cast shader");
            d.material=new Material(shader){name="Frontier cast atlas "+id,color=Color.white,mainTexture=Resources.Load<Texture2D>("FrontierCast/Cast"+id+"Albedo")};
            d.material.SetTexture("_SurfaceDetail",Resources.Load<Texture2D>("FrontierCast/Cast"+id+"Detail"));d.material.SetFloat("_FrontierNaturalLight",1);d.material.SetFloat("_DetailStrength",.52f);d.material.SetFloat("_DirectAtlas",1);
            d.material.SetFloat("_VertexTint",0);d.material.SetFloat("_Glossiness",.13f);d.material.SetFloat("_BloodEnabled",0);
            cache[id]=d;return d;
        }
        public void Build(Transform rig,int id,bool ambient){
            data=Load(id);town=rig.GetComponent<CampaignTownMotion>();physical=rig.GetComponent<EuphoriaRig>();
            skeleton=new Transform[55];
            for(int i=0;i<skeleton.Length;i++){var node=new GameObject(data.names[i]).transform;node.SetParent(data.parent[i]<0?transform:skeleton[data.parent[i]],false);node.localPosition=data.local[i];skeleton[i]=node;}
            // Anchor joints to the existing segment starts; orient A-pose limb axes into their reference segment frames.
            for(int i=0;i<drivers.Length;i++){
                var t=driver[i]=rig.Find(drivers[i]);if(!t)throw new InvalidDataException("Missing cast driver "+drivers[i]);
                Vector3 anchor=i==0?new Vector3(0,-.06f,0):i==1?new Vector3(0,.05f,0):i==2?new Vector3(0,-.032f,0):Vector3.down*lengths[i]*.5f;
                // Foot driver has local Y pointing forward, not vertically.
                if(i==8||i==14)anchor=new Vector3(0,-.095f,.0075f);
                offset[i]=anchor;
                Quaternion initial=transform.rotation;
                if(nextIds[i]>=0){Vector3 axis=data.rest[nextIds[i]]-data.rest[modelIds[i]];if(axis.sqrMagnitude>.0001f)initial=Quaternion.FromToRotation(transform.TransformDirection(axis.normalized),t.up)*transform.rotation;}
                rotation[i]=Quaternion.Inverse(t.rotation)*initial;
            }
            var renderer=gameObject.AddComponent<SkinnedMeshRenderer>();renderer.sharedMesh=data.mesh;renderer.sharedMaterial=data.material;renderer.bones=skeleton;renderer.rootBone=skeleton[0];renderer.quality=SkinQuality.Bone4;renderer.localBounds=new Bounds(Vector3.up*.95f,ambient?new Vector3(2.5f,2.8f,2.5f):new Vector3(6,6,6));renderer.updateWhenOffscreen=!ambient;
            SyncPose();
        }
        public void SetFace(float s,float l){speech=Mathf.Clamp01(s);look=Mathf.Clamp(l,-1,1);}
        void SyncPose(){
            if(data==null||skeleton==null)return;
            // Parents first; child fingers/jaw/eyes inherit the resulting deformation.
            for(int i=0;i<driver.Length;i++)if(driver[i])skeleton[modelIds[i]].SetPositionAndRotation(driver[i].TransformPoint(offset[i]),driver[i].rotation*rotation[i]);
            skeleton[6].localRotation=Quaternion.Euler(speech*11f,0,0);
            skeleton[15].localRotation=skeleton[39].localRotation=Quaternion.Euler(0,look*12f,0);
            if(physical&&!fighter)fighter=physical.GetComponent<CampaignOpponent>();
            for(int side=0;side<2;side++){
                float curl=physical?(fighter&&fighter.Hostile?.77f:.26f):town?Mathf.Lerp(.16f,town.CurrentGesture==CampaignTownMotion.IdleGesture.Hat?.36f:.48f,town.IdleGestureWeight):.16f;
                int first=side==0?16:40;
                for(int j=0;j<15;j++){int k=first+j;Vector3 axis=Vector3.Cross(data.local[k].normalized,Vector3.forward);if(axis.sqrMagnitude<.01f)axis=Vector3.right;skeleton[k].localRotation=Quaternion.AngleAxis(curl*(j>=12?29f:46f),axis.normalized);}
            }
        }
        void LateUpdate()=>SyncPose();
    }
}
