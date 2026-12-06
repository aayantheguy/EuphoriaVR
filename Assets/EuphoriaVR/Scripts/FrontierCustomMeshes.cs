using System;
using UnityEngine;
namespace EuphoriaVR {
    public sealed partial class CampaignWorld {
        [Serializable] sealed class CustomMeshData {public string name;public float[] xyz,uv;public int[] tri;}
        [Serializable] sealed class CustomMeshBank {public CustomMeshData[] models;}
        static CustomMeshData[] LoadCustomFrontierMeshes(){
            var asset=Resources.Load<TextAsset>("FrontierMeshes");if(!asset)throw new InvalidOperationException("Original frontier mesh bank missing");
            var bank=JsonUtility.FromJson<CustomMeshBank>(asset.text);if(bank==null||bank.models==null||bank.models.Length!=18)throw new InvalidOperationException("Invalid frontier mesh bank");
            return bank.models;
        }
        static int CustomFrontierMeshCount=>18;
        public static void ValidateCustomFrontierMeshes(){
            foreach(var m in LoadCustomFrontierMeshes()){
                if(m==null||string.IsNullOrEmpty(m.name)||m.xyz==null||m.uv==null||m.tri==null||m.xyz.Length%3!=0||m.xyz.Length<9||m.uv.Length!=m.xyz.Length/3*2||m.tri.Length%3!=0||m.tri.Length<3)throw new InvalidOperationException("Malformed custom frontier geometry");
                foreach(float v in m.xyz)if(float.IsNaN(v)||float.IsInfinity(v))throw new InvalidOperationException("Nonfinite frontier vertex");
                foreach(int i in m.tri)if(i<0||i>=m.xyz.Length/3)throw new InvalidOperationException("Custom frontier index outside mesh");
            }
        }
        static Mesh[] BuildCustomFrontierMeshes(){
            ValidateCustomFrontierMeshes();var data=LoadCustomFrontierMeshes();var output=new Mesh[data.Length];
            for(int j=0;j<data.Length;j++){var d=data[j];int n=d.xyz.Length/3;var v=new Vector3[n];var uv=new Vector2[n];
                for(int i=0;i<n;i++){v[i]=new Vector3(d.xyz[i*3],d.xyz[i*3+1],d.xyz[i*3+2]);uv[i]=new Vector2(d.uv[i*2],d.uv[i*2+1]);}
                var m=new Mesh{name="Original frontier / "+d.name};m.vertices=v;m.uv=uv;m.triangles=d.tri;m.RecalculateNormals();m.RecalculateBounds();output[j]=m;
            }return output;
        }
    }
}
