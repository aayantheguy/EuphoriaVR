using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
namespace EuphoriaVR {
    // Five approved original props, quantized to 0.1 mm from western_prop_models.zip.
    // Model geometry is preserved; materials use the campaign's shared texture set.
    public sealed class CampaignApprovedFurniture:MonoBehaviour {
        public enum Kind { Trough,WritingTable,Bench,Ladder,Chair }
        static readonly string[] Names={"Horse trough","Plank writing table","Wooden bench","Timber ladder","Spindle-back chair"};
        const string Packed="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";
        sealed class Group {public int material;public Vector3[][] vertices;public byte[][] triangles;}
        static Group[][] cache;
        readonly List<Mesh> owned=new();
        static Group[][] Read(){
            if(cache!=null)return cache;
            using var input=new MemoryStream(Convert.FromBase64String(Packed));
            using var unzip=new GZipStream(input,CompressionMode.Decompress);
            using var output=new MemoryStream();unzip.CopyTo(output);
            if(output.Length!=4389)throw new InvalidDataException("Approved furniture length mismatch");
            output.Position=0;using var r=new BinaryReader(output);
            if(new string(r.ReadChars(4))!="WB01"||r.ReadByte()!=5)throw new InvalidDataException("Approved furniture header");
            int count=r.ReadByte();var patterns=new byte[count][];for(int i=0;i<count;i++)patterns[i]=r.ReadBytes(36);
            var result=new Group[5][];
            for(int k=0;k<5;k++){
                result[k]=new Group[r.ReadByte()];
                for(int j=0;j<result[k].Length;j++){
                    var g=new Group{material=r.ReadByte()};int n=r.ReadByte();
                    g.vertices=new Vector3[n][];g.triangles=new byte[n][];
                    for(int i=0;i<n;i++){
                        g.triangles[i]=patterns[r.ReadByte()];g.vertices[i]=new Vector3[8];
                        for(int v=0;v<8;v++)g.vertices[i][v]=new Vector3(r.ReadInt16(),r.ReadInt16(),r.ReadInt16())*.0001f;
                    }result[k][j]=g;
                }
            }
            if(output.Position!=output.Length)throw new InvalidDataException("Approved furniture trailing data");return cache=result;
        }
        public static int ValidateGeometry(){
            int count=0;foreach(var groups in Read())foreach(var g in groups){
                if(g.material<0||g.material>3)throw new InvalidDataException("Furniture material");
                foreach(var p in g.triangles){if(p.Length!=36)throw new InvalidDataException("Furniture topology");foreach(byte b in p)if(b>=8)throw new InvalidDataException("Furniture index");count+=p.Length/3;}
            }return count;
        }
        public static Transform Spawn(Kind kind,Transform parent,Vector3 p,Quaternion rotation,Vector3 scale,Material[] palette,bool collision=true){
            var go=new GameObject("Approved / "+Names[(int)kind]);go.transform.SetParent(parent,false);go.transform.localPosition=p;go.transform.localRotation=rotation;go.transform.localScale=scale;
            go.AddComponent<CampaignApprovedFurniture>().Build(kind,palette,collision);return go.transform;
        }
        void Build(Kind kind,Material[] palette,bool collision){
            foreach(var g in Read()[(int)kind]){
                var v=new List<Vector3>();var uv=new List<Vector2>();var n=new List<Vector3>();var indices=new List<int>();
                for(int i=0;i<g.vertices.Length;i++){
                    var part=g.vertices[i];var faces=g.triangles[i];
                    // Original box winding, flat normals and metre-scaled planar UVs.
                    for(int t=0;t<faces.Length;t+=3){
                        Vector3 a=part[faces[t]],b=part[faces[t+1]],c=part[faces[t+2]],normal=Vector3.Cross(b-a,c-a).normalized;
                        for(int q=0;q<3;q++){
                            Vector3 pt=part[faces[t+q]];indices.Add(v.Count);v.Add(pt);n.Add(normal);
                            Vector3 abs=new Vector3(Mathf.Abs(normal.x),Mathf.Abs(normal.y),Mathf.Abs(normal.z));
                            uv.Add(abs.y>=abs.x&&abs.y>=abs.z?new Vector2(pt.x,pt.z):abs.x>=abs.z?new Vector2(pt.z,pt.y):new Vector2(pt.x,pt.y));
                        }
                    }
                    if(collision&&g.material!=3){
                        var bounds=new Bounds(part[0],Vector3.zero);foreach(var pt in part)bounds.Encapsulate(pt);
                        if(bounds.size.x>.018f&&bounds.size.y>.018f&&bounds.size.z>.018f){
                            var c=gameObject.AddComponent<BoxCollider>();c.center=bounds.center;c.size=bounds.size;
                        }
                    }
                }
                var mesh=new Mesh{name=Names[(int)kind]+" / original group "+g.material};mesh.SetVertices(v);mesh.SetNormals(n);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateBounds();owned.Add(mesh);
                var child=new GameObject("Original material group");child.transform.SetParent(transform,false);child.AddComponent<MeshFilter>().sharedMesh=mesh;child.AddComponent<MeshRenderer>().sharedMaterial=palette[g.material];
            }
        }
        void OnDestroy(){foreach(var mesh in owned)if(mesh)Destroy(mesh);}
    }
}
