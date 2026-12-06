using System;
using System.IO;
using UnityEngine;

namespace EuphoriaVR {
    // Exact geometry from the approved character previews, baked offline.
    // Data is independent of physics: all 15 existing bones retain their names and joints.
    public static class CampaignCastMesh {
        public sealed class Data {
            public Vector3[] vertices,normals;
            public Color32[] colors;
            public BoneWeight[] weights;
            public int[] triangles;
        }
        public static Data Load(string role){
            if(role!="Rider"&&role!="Clerk"&&role!="Stranger"&&role!="Deputy")throw new ArgumentException("Unknown cast role: "+role);
            var asset=Resources.Load<TextAsset>("WesternCast/"+role);
            if(!asset)throw new InvalidDataException("Approved cast asset missing: "+role);
            return Decode(asset.bytes);
        }
        public static Data Decode(byte[] bytes){
            using var r=new BinaryReader(new MemoryStream(bytes,false));
            if(new string(r.ReadChars(4))!="WC01")throw new InvalidDataException("Cast header");
            int n=r.ReadInt32(),k=r.ReadInt32();
            if(n<1||n>65535||k<3||k%3!=0||k>n*12||bytes.Length!=12L+n*48L+k*2L)throw new InvalidDataException("Cast dimensions");
            var d=new Data{vertices=new Vector3[n],normals=new Vector3[n],colors=new Color32[n],weights=new BoneWeight[n],triangles=new int[k]};
            for(int i=0;i<n;i++){d.vertices[i]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());if(!Finite(d.vertices[i]))throw new InvalidDataException("Nonfinite vertex");}
            for(int i=0;i<n;i++){d.normals[i]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());if(!Finite(d.normals[i]))throw new InvalidDataException("Nonfinite normal");}
            for(int i=0;i<n;i++){byte red=r.ReadByte(),green=r.ReadByte(),blue=r.ReadByte();r.ReadByte();d.colors[i]=new Color32(red,green,blue,0);}
            // Alpha in WC01 is reserved for dynamic surface effects.
            for(int i=0;i<n;i++){
                int a=r.ReadByte(),b=r.ReadByte(),c=r.ReadByte(),e=r.ReadByte();
                if(a>=15||b>=15||c>=15||e>=15)throw new InvalidDataException("Cast bone index");
                d.weights[i]=new BoneWeight{boneIndex0=a,boneIndex1=b,boneIndex2=c,boneIndex3=e};
            }
            for(int i=0;i<n;i++){
                var w=d.weights[i];w.weight0=r.ReadSingle();w.weight1=r.ReadSingle();w.weight2=r.ReadSingle();w.weight3=r.ReadSingle();
                float sum=w.weight0+w.weight1+w.weight2+w.weight3;
                if(float.IsNaN(sum)||Mathf.Abs(sum-1)>.001f||w.weight0<0||w.weight1<0||w.weight2<0||w.weight3<0)throw new InvalidDataException("Cast skin weights");
                d.weights[i]=w;
            }
            for(int i=0;i<k;i++){int v=r.ReadUInt16();if(v>=n)throw new InvalidDataException("Cast triangle index");d.triangles[i]=v;}
            return d;
        }
        static bool Finite(Vector3 v)=>!float.IsNaN(v.sqrMagnitude)&&!float.IsInfinity(v.sqrMagnitude);
    }
}
