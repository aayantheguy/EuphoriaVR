using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
namespace EuphoriaVR {
    // Source meshes, facial deformations and 60 Hz reference motions from the approved GLBs.
    // Runtime bone transforms remain owned by the physical rig / grounded IK controller.
    public static class CampaignApprovedActor {
        public static readonly string[] Roles={"Rider","Clerk","Stranger","Deputy"};
        public static readonly string[] BoneNames={"Pelvis","Chest","Head","Left Upper Arm","Left Forearm","Left Hand","Left Thigh","Left Shin","Left Foot","Right Upper Arm","Right Forearm","Right Hand","Right Thigh","Right Shin","Right Foot"};
        public static readonly string[] ShapeNames={"Blink","Look_Left","Look_Right","Smile","Angry","Fear","Hurt","Suspicious","Speech_A","Speech_O","Speech_E","Speech_M"};
        public sealed class Data {
            public Vector3[] vertices,normals;public Vector2[] uv,tile;public BoneWeight[] weights;public int[] triangles;
            public int[][] shapeIndices;public Vector3[][] shapeDeltas;
            public Texture2D albedo,detail,flash;
            public void ApplyShapes(Mesh mesh){
                for(int s=0;s<ShapeNames.Length;s++){
                    var delta=new Vector3[vertices.Length];for(int i=0;i<shapeIndices[s].Length;i++)delta[shapeIndices[s][i]]=shapeDeltas[s][i];
                    mesh.AddBlendShapeFrame(ShapeNames[s],100f,delta,null,null);
                }
            }
        }
        static readonly Dictionary<string,Data> actors=new();
        static readonly Dictionary<string,MotionBank> motions=new();
        public static int BoneIndex(string name)=>Array.IndexOf(BoneNames,name);
        static float F(BinaryReader r){float f=r.ReadSingle();if(float.IsNaN(f)||float.IsInfinity(f))throw new InvalidDataException("Nonfinite actor data");return f;}
        static Vector3 V(BinaryReader r)=>new Vector3(F(r),F(r),F(r));
        static Quaternion Q(BinaryReader r){var q=new Quaternion(F(r),F(r),F(r),F(r));if(Mathf.Abs(Quaternion.Dot(q,q)-1)>.002f)throw new InvalidDataException("Actor rotation norm");return q.normalized;}
        public static Data Load(string role){
            if(actors.TryGetValue(role,out var cached))return cached;
            var bytes=Resources.Load<TextAsset>("ApprovedActors/"+role);
            if(!bytes)return null;
            using var input=new MemoryStream(bytes.bytes);using var zip=new GZipStream(input,CompressionMode.Decompress);using var r=new BinaryReader(zip);
            if(new string(r.ReadChars(4))!="AC02")throw new InvalidDataException("Actor header "+role);
            int n=r.ReadInt32(),k=r.ReadInt32();if(n<10000||n>=65536||k<30000||k%3!=0||k>n*12)throw new InvalidDataException("Actor mesh dimensions");
            var d=new Data{vertices=new Vector3[n],normals=new Vector3[n],uv=new Vector2[n],tile=new Vector2[n],weights=new BoneWeight[n],triangles=new int[k],shapeIndices=new int[12][],shapeDeltas=new Vector3[12][]};
            for(int i=0;i<n;i++)d.vertices[i]=V(r);for(int i=0;i<n;i++)d.normals[i]=V(r);
            for(int i=0;i<n;i++)d.uv[i]=new Vector2(F(r),F(r));
            for(int i=0;i<n;i++){int x=r.ReadByte(),y=r.ReadByte();if(x>=8||y>=4)throw new InvalidDataException("Actor atlas tile");d.tile[i]=new Vector2(x,y);}
            for(int i=0;i<n;i++){
                int a=r.ReadByte(),b=r.ReadByte(),c=r.ReadByte(),e=r.ReadByte();if(a>=15||b>=15||c>=15||e>=15)throw new InvalidDataException("Actor joint index");
                d.weights[i]=new BoneWeight{boneIndex0=a,boneIndex1=b,boneIndex2=c,boneIndex3=e};
            }
            for(int i=0;i<n;i++){
                var w=d.weights[i];w.weight0=F(r);w.weight1=F(r);w.weight2=F(r);w.weight3=F(r);
                if(Mathf.Abs(w.weight0+w.weight1+w.weight2+w.weight3-1)>.001f||Mathf.Min(Mathf.Min(w.weight0,w.weight1),Mathf.Min(w.weight2,w.weight3))<0)throw new InvalidDataException("Actor skin weights");
                d.weights[i]=w;
            }
            for(int i=0;i<k;i++){d.triangles[i]=r.ReadUInt16();if(d.triangles[i]>=n)throw new InvalidDataException("Actor triangle index");}
            for(int i=0;i<12;i++){
                if(r.ReadString()!=ShapeNames[i])throw new InvalidDataException("Actor morph order");
                int count=r.ReadInt32();if(count<0||count>n)throw new InvalidDataException("Actor morph count");
                var ids=new int[count];var values=new Vector3[count];int previous=-1;
                for(int j=0;j<count;j++){int index=r.ReadUInt16();if(index>=n||index<=previous)throw new InvalidDataException("Actor morph vertex");ids[j]=index;previous=index;}
                for(int j=0;j<count;j++)values[j]=V(r);
                d.shapeIndices[i]=ids;d.shapeDeltas[i]=values;
            }
            if(r.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Actor trailing data");
            d.albedo=Resources.Load<Texture2D>("ApprovedActors/"+role+"_Albedo");
            d.detail=Resources.Load<Texture2D>("ApprovedActors/"+role+"_Detail");
            d.flash=role=="Rider"?Resources.Load<Texture2D>("ApprovedActors/Rider_Flash"):null;
            if(!d.albedo||!d.detail||(role=="Rider"&&!d.flash))throw new InvalidDataException("Actor atlas missing "+role);
            return actors[role]=d;
        }
        public sealed class MotionBank {
            internal sealed class Clip {
                public float[] times;public Vector3[] p;public Quaternion[] q;
                public float Duration=>times[times.Length-1];
            }
            internal readonly Dictionary<string,Clip> clips=new();
            public readonly Vector3[] rest=new Vector3[15];
            public int Count=>clips.Count;
            public IEnumerable<string> ClipNames=>clips.Keys;
            public bool HasClip(string name)=>!string.IsNullOrEmpty(name)&&clips.ContainsKey(name);
            public float Duration(string name)=>HasClip(name)?clips[name].Duration:0;
            bool Frame(string name,float time,bool loop,out Clip c,out int lower,out int upper,out float u){
                c=null;lower=upper=0;u=0;
                if(string.IsNullOrEmpty(name)||!clips.TryGetValue(name,out c)||c.Duration<=0)return false;
                float t=loop?Mathf.Repeat(time,c.Duration):Mathf.Clamp(time,0,c.Duration);
                upper=Array.BinarySearch(c.times,t);if(upper<0)upper=~upper;
                upper=Mathf.Clamp(upper,1,c.times.Length-1);lower=upper-1;
                u=Mathf.InverseLerp(c.times[lower],c.times[upper],t);return true;
            }
            void SampleBone(Clip c,int lower,int upper,float u,int bone,out Vector3 p,out Quaternion q){
                p=Vector3.Lerp(c.p[lower*15+bone],c.p[upper*15+bone],u)-rest[bone];
                q=Quaternion.Slerp(c.q[lower*15+bone],c.q[upper*15+bone],u);
            }
            public bool Sample(string name,float time,bool loop,int bone,out Vector3 displacement,out Quaternion rotation){
                displacement=Vector3.zero;rotation=Quaternion.identity;
                if(bone<0||bone>=15||!Frame(name,time,loop,out var c,out int lo,out int hi,out float u))return false;
                SampleBone(c,lo,hi,u,bone,out displacement,out rotation);return true;
            }
            public bool SamplePose(string name,float time,bool loop,Vector3[] positions,Quaternion[] rotations){
                if(positions==null||rotations==null||positions.Length<15||rotations.Length<15||!Frame(name,time,loop,out var c,out int lo,out int hi,out float u))return false;
                for(int i=0;i<15;i++)SampleBone(c,lo,hi,u,i,out positions[i],out rotations[i]);
                return true;
            }
        }
        public static MotionBank LoadMotion(string role){
            if(motions.TryGetValue(role,out var cached))return cached;
            var asset=Resources.Load<TextAsset>("ApprovedActors/"+role+"_Motion");if(!asset)return null;
            using var input=new MemoryStream(asset.bytes);using var zip=new GZipStream(input,CompressionMode.Decompress);using var r=new BinaryReader(zip);
            if(new string(r.ReadChars(4))!="MO02"||r.ReadInt32()!=21)throw new InvalidDataException("Approved motion header");
            var bank=new MotionBank();for(int i=0;i<15;i++)bank.rest[i]=V(r);
            for(int clip=0;clip<21;clip++){
                string name=r.ReadString();int n=r.ReadInt32();if(n<2||n>1024||bank.clips.ContainsKey(name))throw new InvalidDataException("Motion frame count");
                var c=new MotionBank.Clip{times=new float[n],p=new Vector3[n*15],q=new Quaternion[n*15]};
                for(int i=0;i<n;i++){c.times[i]=F(r);if(i>0&&c.times[i]<=c.times[i-1])throw new InvalidDataException("Nonmonotonic motion time");}
                if(c.Duration<=0||c.times[0]<0)throw new InvalidDataException("Invalid motion duration "+name);
                for(int i=0;i<n*15;i++){c.p[i]=V(r);c.q[i]=Q(r);}
                bank.clips.Add(name,c);
            }
            if(r.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Motion trailing data");
            return motions[role]=bank;
        }
        // Shared performance envelopes: continuous and frame-rate independent.
        public static Vector3 AngularVelocity(Quaternion previous,Quaternion current,float dt,float limit){
            if(dt<=.0001f||dt>.25f)return Vector3.zero;
            Quaternion delta=current*Quaternion.Inverse(previous);
            if(delta.w<0)delta=new Quaternion(-delta.x,-delta.y,-delta.z,-delta.w);
            delta.ToAngleAxis(out float angle,out Vector3 axis);
            if(float.IsNaN(angle)||float.IsInfinity(angle)||axis.sqrMagnitude<.5f||angle<.001f)return Vector3.zero;
            return Vector3.ClampMagnitude(axis.normalized*(angle*Mathf.Deg2Rad/dt),limit);
        }
        public static Vector3 AnchorVelocity(Vector3 parentVelocity,Vector3 parentAngular,Vector3 parentOffset,Vector3 childAngular,Vector3 childOffset)=>
            parentVelocity+Vector3.Cross(parentAngular,parentOffset)-Vector3.Cross(childAngular,childOffset);
        public static float StepLift(float u){float s=Mathf.Sin(Mathf.PI*Mathf.Clamp01(u));return s*s;}
        public static float Ease(float u){u=Mathf.Clamp01(u);return u*u*u*(10f+u*(-15f+6f*u));}
        public static float Damp(float value,float target,float rate,float dt)=>Mathf.Lerp(value,target,1f-Mathf.Exp(-Mathf.Max(0,rate)*Mathf.Max(0,dt)));
        public static float GesturePulse(float age,float duration){
            if(duration<=0||age<=0||age>=duration)return 0;
            return Ease(Mathf.Min(age/(duration*.28f),(duration-age)/(duration*.40f)));
        }
        public static float SpeechEnvelope(float time,float seed){
            // Silent caption performance: irregular syllable groups separated by small rests.
            float syllable=Mathf.Max(0,Mathf.Sin(time*11.1f+seed)+.32f*Mathf.Sin(time*17.3f+seed*.7f));
            float phrase=.35f+.65f*Mathf.SmoothStep(0,1,Mathf.Clamp01(.5f+.65f*Mathf.Sin(time*2.45f+seed)));
            return Mathf.Clamp01(syllable*.68f)*phrase;
        }
        public sealed class MotionLayer {
            readonly MotionBank bank;string current;float time,mix=1,transition=.28f;
            readonly Vector3[] fromP=new Vector3[15],cachedP=new Vector3[15];readonly Quaternion[] fromQ=new Quaternion[15],cachedQ=new Quaternion[15];bool dirty=true,valid;
            public MotionLayer(MotionBank bank){this.bank=bank;}
            public void Tick(string name,float dt,float speed=1,float fade=.28f){
                if(bank==null)return;
                if(!bank.HasClip(name))name=bank.HasClip("Idle_Relaxed")?"Idle_Relaxed":null;
                if(current!=name){
                    bool had=current!=null;
                    for(int i=0;i<15;i++){Pose(i,out var p,out var q);fromP[i]=p;fromQ[i]=q;}
                    float phase=had&&bank.Duration(current)>0?Mathf.Repeat(time,bank.Duration(current))/bank.Duration(current):0;
                    bool gait=had&&(current=="Walk"||current=="Run")&&(name=="Walk"||name=="Run");
                    current=name;time=gait?phase*bank.Duration(name):0;mix=had?0:1;transition=Mathf.Max(.08f,fade);
                }
                dt=Mathf.Max(0,dt);time+=dt*Mathf.Max(0,speed);mix=Mathf.MoveTowards(mix,1,dt/transition);dirty=true;
            }
            public bool Pose(int bone,out Vector3 p,out Quaternion q){
                p=Vector3.zero;q=Quaternion.identity;if(bone<0||bone>=15||bank==null||current==null)return false;
                if(dirty){
                    dirty=false;valid=bank.SamplePose(current,time,true,cachedP,cachedQ);
                    if(valid&&mix<1){float u=Ease(mix);for(int i=0;i<15;i++){cachedP[i]=Vector3.Lerp(fromP[i],cachedP[i],u);cachedQ[i]=Quaternion.Slerp(fromQ[i],cachedQ[i],u);}}
                }
                if(!valid)return false;p=cachedP[bone];q=cachedQ[bone];return true;
            }
        }
        public static void ClearCache(){actors.Clear();motions.Clear();}
    }
}
