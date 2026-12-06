using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using EuphoriaVR;
public static class CampaignApprovedActorImport {
    const string Folder="Assets/EuphoriaVR/Resources/ApprovedActors/";
    static readonly string[] Hashes={
        "3a30436ef95257c446c75380e30ff28c9bcb969f2ae49493c65043e15f268cb2",
        "3b4d2e5c4a872cca30e78c99f8bedbabb04c622693854001549c99bb0b03316b",
        "2ab2e8a773f7176672d1b6237955b2a38028a937a8ff247995255f75d672807d",
        "efc90b76a6a5055284c791a83e7a3ccf17c337e75fe44eab780748f9bef3850b"
    };
    [MenuItem("Tools/Euphoria VR/Import Approved Actors")]
    public static void Import(){
        int files=0;
        for(int i=0;i<CampaignApprovedActor.Roles.Length;i++){
            string role=CampaignApprovedActor.Roles[i];
            string[] parts=Directory.GetFiles("Tools/ApprovedArt",role+".zip.part*").OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            if(parts.Length!=(i==0?5:4))throw new BuildFailedException("Missing original actor archive parts "+role);
            using var bytes=new MemoryStream();foreach(string p in parts){using var input=File.OpenRead(p);input.CopyTo(bytes);}
            bytes.Position=0;using var sha=SHA256.Create();string hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
            if(hash!=Hashes[i])throw new BuildFailedException("Actor archive hash mismatch "+role);
            bytes.Position=0;using var zip=new ZipArchive(bytes,ZipArchiveMode.Read);
            foreach(var e in zip.Entries){
                string path=e.FullName.Replace('\\','/');
                if(!path.StartsWith(Folder+role,StringComparison.Ordinal)||path.Contains("..")||(!path.EndsWith(".bytes")&&!path.EndsWith(".png")))throw new BuildFailedException("Invalid actor archive entry "+path);
                if(e.Length<=0||e.Length>10000000)throw new BuildFailedException("Actor entry size "+path);
                Directory.CreateDirectory(Path.GetDirectoryName(path));using var input=e.Open();using var output=File.Create(path);input.CopyTo(output);files++;
            }
        }
        if(files!=17)throw new BuildFailedException("Original cast file count mismatch");
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach(string p in Directory.GetFiles(Folder,"*.png")){
            var t=AssetImporter.GetAtPath(p.Replace('\\','/')) as TextureImporter;if(!t)throw new BuildFailedException("Actor texture import "+p);
            bool detail=p.EndsWith("_Detail.png",StringComparison.Ordinal);
            t.textureType=TextureImporterType.Default;t.sRGBTexture=!detail;t.alphaSource=detail?TextureImporterAlphaSource.FromInput:TextureImporterAlphaSource.None;t.alphaIsTransparency=false;
            t.mipmapEnabled=true;t.isReadable=false;t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Trilinear;t.anisoLevel=2;t.maxTextureSize=2048;
            var a=t.GetPlatformTextureSettings("Android");a.name="Android";a.overridden=true;a.maxTextureSize=2048;a.format=detail?TextureImporterFormat.ASTC_6x6:TextureImporterFormat.ASTC_6x6;a.compressionQuality=75;t.SetPlatformTextureSettings(a);t.SaveAndReimport();
        }
        AssetDatabase.SaveAssets();CampaignApprovedActor.ClearCache();int vertices=0,triangles=0,shapes=0,clips=0;
        foreach(string role in CampaignApprovedActor.Roles){
            var actor=CampaignApprovedActor.Load(role);var motion=CampaignApprovedActor.LoadMotion(role);
            if(actor==null||motion==null||motion.Count!=21)throw new BuildFailedException("Actor or motion missing "+role);
            if(actor.albedo.width!=2048||actor.albedo.height!=1024||actor.detail.width!=2048||actor.detail.height!=1024)throw new BuildFailedException("Actor atlas dimensions "+role);
            vertices+=actor.vertices.Length;triangles+=actor.triangles.Length/3;shapes+=actor.shapeIndices.Length;clips+=motion.Count;
        }
        if(vertices!=91629||triangles!=132078||shapes!=48||clips!=84)throw new BuildFailedException("Original actor totals mismatch");
        Debug.Log("Approved actor import PASS: 4 original textured actors / 48 facial shapes / 84 original body motion references.");
        CampaignApprovedActor.ClearCache();
    }
}
