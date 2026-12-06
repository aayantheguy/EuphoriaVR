using System;
using UnityEngine;
using UnityEngine.Rendering;
namespace EuphoriaVR {
 public sealed partial class CampaignWorld {
    [Serializable] sealed class ArchitecturalMesh {public string m;public float[] xyz,uv;public int[] tri;}
    [Serializable] sealed class ArchitecturalLot {public string name,style;public float x,z,yaw;public int phase;public ArchitecturalMesh[] meshes;}
    static ArchitecturalLot[] LoadFrontierArchitecture(){
      var result=new ArchitecturalLot[20];for(int i=0;i<result.Length;i++){var file=Resources.Load<TextAsset>("FrontierBuildings/Lot"+i.ToString("D2"));if(!file)throw new InvalidOperationException("Original architecture bank absent: "+i);result[i]=JsonUtility.FromJson<ArchitecturalLot>(file.text);}return result;
    }
    public static void ValidateFrontierArchitecture(){
      foreach(var lot in LoadFrontierArchitecture()){
       if(lot==null||lot.meshes==null||lot.meshes.Length==0||lot.phase<0||lot.phase>2)throw new InvalidOperationException("Invalid lot");
       foreach(var d in lot.meshes){
        if(d==null||d.xyz==null||d.tri==null||d.uv==null||d.xyz.Length%3!=0||d.xyz.Length<9||d.uv.Length!=d.xyz.Length/3*2||d.tri.Length%3!=0||d.tri.Length<3||Array.IndexOf(FrontierKeys,d.m)<0)throw new InvalidOperationException("Invalid building mesh "+lot.name);
        foreach(var i in d.tri)if(i<0||i>=d.xyz.Length/3)throw new InvalidOperationException("Invalid building index "+lot.name);
       }
      }
    }
    void BuildFrontierArchitecture(Transform parent,int phase){
      foreach(var lot in LoadFrontierArchitecture()){
       if(!InPhase(lot.phase,phase))continue;
       var root=new GameObject("Authored architecture / "+lot.name).transform;root.SetParent(parent,false);root.localPosition=new Vector3(lot.x,0,lot.z);root.localRotation=Quaternion.Euler(0,lot.yaw,0);
       foreach(var d in lot.meshes){
        var mesh=new Mesh{name=lot.name+" / "+d.m,indexFormat=IndexFormat.UInt32};int n=d.xyz.Length/3;var v=new Vector3[n];var uv=new Vector2[n];
        for(int i=0;i<n;i++){v[i]=new Vector3(d.xyz[i*3],d.xyz[i*3+1],d.xyz[i*3+2]);uv[i]=new Vector2(d.uv[i*2],d.uv[i*2+1]);}
        mesh.vertices=v;mesh.uv=uv;mesh.triangles=d.tri;mesh.RecalculateNormals();mesh.RecalculateBounds();combinedMeshes.Add(mesh);
        var obj=new GameObject(d.m);obj.transform.SetParent(root,false);obj.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=frontierPalette[d.m];renderer.shadowCastingMode=lot.style=="terrain"?ShadowCastingMode.Off:ShadowCastingMode.On;renderer.receiveShadows=true;
        if(!frontierTitle&&lot.style!="terrain"&&d.m=="roof"){var collider=obj.AddComponent<MeshCollider>();collider.sharedMesh=mesh;}
       }
      }
    }
 }
}
