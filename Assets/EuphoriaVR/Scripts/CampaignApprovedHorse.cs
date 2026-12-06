using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace EuphoriaVR {
    // The original approved sculpt, hardware, tack and hair. Two mesh LODs share
    // the nine original deformation channels; no mount or riding system.
    public sealed class CampaignApprovedHorse:MonoBehaviour {
        public static readonly string[] Shapes={"Breath","Head_Low","Head_High","Look_Left","Look_Right","Ear_Flick","Tail_Left","Tail_Right","Weight_Shift"};
        static readonly string[] Groups={"Coat","Hardware","Tack","Hair"};
        static Mesh[][] meshes;
        SkinnedMeshRenderer[][] renderers;
        Material[] materials;
        Transform headContact,neckContact;
        Camera viewer;
        float phase,attention,alertAge,alertCooldown,lastNear=-10,elapsed,colliderAge,playerLook,lookInfluence;
        bool alerted;int activeLOD=-1;
        readonly float[] weights=new float[9],idle=new float[9],alert=new float[9],applied=new float[9];
        static void Require(bool ok,string message){if(!ok)throw new InvalidDataException("Approved horse: "+message);}
        static float F(BinaryReader r){float f=r.ReadSingle();Require(!float.IsNaN(f)&&!float.IsInfinity(f),"nonfinite data");return f;}
        static Vector3 V(BinaryReader r)=>new Vector3(F(r),F(r),F(r));
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache(){meshes=null;}
        public static Mesh[][] Decode(){
            var source=Resources.Load<TextAsset>("ApprovedArt/BayHorse");if(!source)return null;
            using var input=new MemoryStream(source.bytes);
            using var gzip=new GZipStream(input,CompressionMode.Decompress);
            using var r=new BinaryReader(gzip);
            Require(new string(r.ReadChars(4))=="HO03","header");
            Require(r.ReadInt32()==2&&r.ReadInt32()==9,"LOD/morph count");
            var result=new Mesh[2][];
            try{
                for(int level=0;level<2;level++){
                    Require(r.ReadInt32()==4,"material group count");result[level]=new Mesh[4];
                    for(int g=0;g<4;g++){
                        Require(r.ReadString()==Groups[g],"material group order");
                        int nv=r.ReadInt32(),ni=r.ReadInt32();
                        Require(nv>=3&&nv<65536&&ni>=3&&ni%3==0&&ni<=500000,"geometry counts");
                        var v=new Vector3[nv];var n=new Vector3[nv];var uv=new Vector2[nv];var c=new Color32[nv];var idx=new int[ni];var w=new BoneWeight[nv];
                        for(int i=0;i<nv;i++)v[i]=V(r);
                        for(int i=0;i<nv;i++)n[i]=V(r);
                        for(int i=0;i<nv;i++)uv[i]=new Vector2(F(r),F(r));
                        for(int i=0;i<nv;i++){c[i]=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());w[i]=new BoneWeight{boneIndex0=0,weight0=1};}
                        for(int i=0;i<ni;i++){idx[i]=r.ReadInt32();Require(idx[i]>=0&&idx[i]<nv,"triangle index");}
                        for(int i=0;i<ni;i+=3)Require(idx[i]!=idx[i+1]&&idx[i+1]!=idx[i+2]&&idx[i]!=idx[i+2],"degenerate triangle");
                        var mesh=new Mesh{name="Approved bay / "+Groups[g]+" LOD"+level,indexFormat=IndexFormat.UInt16};
                        result[level][g]=mesh;
                        mesh.vertices=v;mesh.normals=n;mesh.uv=uv;mesh.colors32=c;mesh.triangles=idx;mesh.boneWeights=w;mesh.bindposes=new[]{Matrix4x4.identity};mesh.RecalculateBounds();
                        for(int shape=0;shape<9;shape++){
                            int count=r.ReadInt32();Require(count>=0&&count<=nv,"morph count");var ids=new int[count];int prev=-1;
                            for(int i=0;i<count;i++){ids[i]=r.ReadInt32();Require(ids[i]>prev&&ids[i]<nv,"morph index");prev=ids[i];}
                            var delta=new Vector3[nv];
                            for(int i=0;i<count;i++)delta[ids[i]]=new Vector3(r.ReadInt16(),r.ReadInt16(),r.ReadInt16())*.0001f;
                            mesh.AddBlendShapeFrame(Shapes[shape],100f,delta,null,null);
                        }
                    }
                }
                Require(gzip.ReadByte()==-1,"trailing data");return result;
            }catch{
                foreach(var level in result)if(level!=null)foreach(var m in level)if(m){if(Application.isPlaying)Destroy(m);else DestroyImmediate(m);}throw;
            }
        }
        static Mesh[][] Load(){
            if(meshes!=null)return meshes;
            var baked=new Mesh[2][];
            bool complete=true;
            for(int l=0;l<2;l++){baked[l]=new Mesh[4];for(int g=0;g<4;g++){baked[l][g]=Resources.Load<Mesh>("ApprovedHorse/LOD"+l+"_"+Groups[g]);if(!baked[l][g])complete=false;}}
            meshes=complete?baked:Decode();return meshes;
        }
        public static string GroupName(int i)=>Groups[i];
        public static void Validate(Mesh[][] data){
            Require(data!=null&&data.Length==2,"source missing");
            int[] expectedVertices={39980,13313},expectedTriangles={80225,30405};
            for(int l=0;l<2;l++){
                int nv=0,nt=0;Require(data[l].Length==4,"parts");
                for(int g=0;g<4;g++){
                    Mesh m=data[l][g];Require(m&&m.blendShapeCount==9&&m.uv.Length==m.vertexCount,"deformations/UVs");
                    Require(m.bindposes.Length==1&&m.boneWeights.Length==m.vertexCount,"root skin");
                    for(int s=0;s<9;s++)Require(m.GetBlendShapeName(s)==Shapes[s],"morph name");
                    nv+=m.vertexCount;nt+=(int)m.GetIndexCount(0)/3;
                }
                Require(nv==expectedVertices[l]&&nt==expectedTriangles[l],"LOD totals");
            }
        }
        public bool Build(Material coat,Material leather,Material dark,Material iron){
            var data=Load();if(data==null)return false;
            materials=new[]{new Material(coat),new Material(iron),new Material(leather),new Material(dark)};
            foreach(var m in materials){m.color=Color.white;m.SetFloat("_VertexTint",1);m.SetFloat("_BloodEnabled",0);m.enableInstancing=true;}
            renderers=new SkinnedMeshRenderer[2][];
            for(int l=0;l<2;l++){
                renderers[l]=new SkinnedMeshRenderer[4];
                for(int g=0;g<4;g++){
                    var obj=new GameObject("Bay "+Groups[g]+" LOD "+l);obj.transform.SetParent(transform,false);
                    var r=obj.AddComponent<SkinnedMeshRenderer>();r.sharedMesh=data[l][g];r.sharedMaterial=materials[g];r.bones=new[]{transform};r.rootBone=transform;r.quality=SkinQuality.Bone1;
                    r.localBounds=new Bounds(new Vector3(0,1.2f,.2f),new Vector3(1.8f,3.1f,3.9f));r.updateWhenOffscreen=false;
                    r.shadowCastingMode=g==0||g==2?ShadowCastingMode.On:ShadowCastingMode.Off;r.skinnedMotionVectors=false;renderers[l][g]=r;
                }
            }
            // A distance-based budget prevents both 80k-triangle horses from
            // rendering at the high LOD merely because they are visible in VR.
            SelectLOD(1);
            var body=gameObject.AddComponent<BoxCollider>();body.center=new Vector3(0,1.23f,-.10f);body.size=new Vector3(.72f,.78f,1.85f);
            foreach(float side in new[]{-1f,1f})foreach(float z in new[]{.60f,-.75f}){
                var leg=gameObject.AddComponent<CapsuleCollider>();leg.center=new Vector3(side*.215f,.53f,z);leg.radius=.10f;leg.height=1.06f;
            }
            neckContact=Contact("Neck collision",new Vector3(0,1.55f,.77f),new Vector3(.37f,.73f,.54f));
            headContact=Contact("Head collision",new Vector3(0,1.84f,1.27f),new Vector3(.32f,.47f,.53f));
            phase=Mathf.Abs(transform.position.x*1.7f+transform.position.z*.8f);return true;
        }
        void SelectLOD(int next){
            if(next==activeLOD)return;activeLOD=next;
            for(int i=0;i<applied.Length;i++)applied[i]=-1;
            for(int l=0;l<2;l++)foreach(var r in renderers[l])if(r)r.enabled=l==next;
        }
        Transform Contact(string label,Vector3 pos,Vector3 size){
            var go=new GameObject(label);go.transform.SetParent(transform,false);go.transform.localPosition=pos;
            go.AddComponent<BoxCollider>().size=size;return go.transform;
        }
        // Same source formulas as the approved six-second idle and four-second alert clips.
        static void IdleWeights(float time,float[] o){
            float t=Mathf.Repeat(time,6)/6*Mathf.PI*2,s=Mathf.Sin(t),b=Mathf.Sin(t*2);
            o[0]=.5f+.5f*b;o[1]=.48f*(.5f+.5f*s);o[2]=0;o[3]=.24f*(.5f+.5f*s);o[4]=0;
            o[5]=Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*3)),8);o[6]=.55f*Mathf.Pow(Mathf.Max(0,b),3);o[7]=.55f*Mathf.Pow(Mathf.Max(0,-b),3);o[8]=.5f+.5f*s;
        }
        static void AlertWeights(float time,float[] o){
            float u=Mathf.Clamp01(time/4),t=u*Mathf.PI*2,a=Mathf.Pow(Mathf.Sin(Mathf.PI*u),2);
            o[0]=.5f+.5f*Mathf.Sin(t*2);o[1]=0;o[2]=.9f*a;o[3]=.6f*a;o[4]=0;
            o[5]=Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*3)),6);o[6]=.2f*Mathf.Max(0,Mathf.Sin(t));o[7]=0;o[8]=.35f*a;
        }
        Vector3 MoveContact(Vector3 rest,float influence){
            Vector3 pivot=new Vector3(0,1.525f,.52f),d=rest-pivot;
            Vector3 result=rest+(Quaternion.AngleAxis(13,Vector3.right)*d-d)*weights[1]*influence+
                (Quaternion.AngleAxis(-9,Vector3.right)*d-d)*weights[2]*influence+
                (Quaternion.AngleAxis(-12,Vector3.up)*d-d)*weights[3]*influence+
                (Quaternion.AngleAxis(12,Vector3.up)*d-d)*weights[4]*influence;
            result.x-=.038f*weights[8];return result;
        }
        void LateUpdate(){
            if(renderers==null||!Application.isFocused)return;if(!viewer)viewer=Camera.main;
            elapsed+=Time.deltaTime;colliderAge+=Time.deltaTime;
            float distance=viewer?Vector3.Distance(viewer.transform.position,transform.position+Vector3.up*1.15f):100;
            int quality=Mathf.Clamp(PlayerPrefs.GetInt("Euphoria.CampaignGraphics",1),0,2);
            float near=quality==0?0:quality==1?3.0f:4.5f;
            int next=distance>42f?-1:near>0&&distance<(activeLOD==0?near+.5f:near)?0:1;
            bool changed=next!=activeLOD;SelectLOD(next);
            if(!changed&&elapsed<(distance>12?.15f:distance>5?.065f:0))return;
            float dt=elapsed;elapsed=0;
            Vector3 local=viewer?transform.InverseTransformPoint(viewer.transform.position):Vector3.zero;
            bool nearPlayer=distance<3.4f;
            if(nearPlayer){if(Time.time-lastNear>1.0f&&Time.time>=alertCooldown&&!alerted){alerted=true;alertAge=0;alertCooldown=Time.time+6.5f;}lastNear=Time.time;}
            if(alerted){alertAge+=dt;if(alertAge>=4)alerted=false;}
            attention=Mathf.MoveTowards(attention,alerted?1:0,dt*(alerted?3:2));
            IdleWeights(Time.time+phase,idle);AlertWeights(alertAge,alert);
            for(int i=0;i<9;i++)weights[i]=Mathf.Lerp(idle[i],alert[i],attention);
            float look=nearPlayer?Mathf.Clamp(local.x/2,-1,1)*.40f:0;
            // Fade tracking across the awareness boundary; preserve the authored idle/alert curves.
            playerLook=Mathf.Lerp(playerLook,look,1-Mathf.Exp(-5f*dt));
            lookInfluence=Mathf.MoveTowards(lookInfluence,nearPlayer?.65f:0,dt*1.6f);
            weights[3]=Mathf.Lerp(weights[3],Mathf.Max(0,-playerLook),lookInfluence);
            weights[4]=Mathf.Max(0,playerLook);
            if(activeLOD>=0)for(int i=0;i<9;i++){
                float value=Mathf.Clamp01(weights[i])*100;
                // The cache is invalidated on LOD changes, so a newly visible mesh never retains a stale pose.
                if(applied[i]<0||Mathf.Abs(value-applied[i])>=.25f||((value==0||value==100)&&value!=applied[i])){
                    foreach(var r in renderers[activeLOD])r.SetBlendShapeWeight(i,value);
                    applied[i]=value;
                }
                weights[i]=applied[i]*.01f;
            }
            // Colliders are a coarse physical proxy; update only when a player can touch them.
            if(distance<5f&&(changed||colliderAge>.10f)){
                colliderAge=0;
                if(neckContact)neckContact.localPosition=MoveContact(new Vector3(0,1.55f,.77f),.45f);
                if(headContact){headContact.localPosition=MoveContact(new Vector3(0,1.84f,1.27f),1);headContact.localRotation=Quaternion.Euler(13*weights[1]-9*weights[2],12*(weights[4]-weights[3]),0);}
            }
        }
        void OnDestroy(){if(materials!=null)foreach(var m in materials)if(m)Destroy(m);}
    }
}
