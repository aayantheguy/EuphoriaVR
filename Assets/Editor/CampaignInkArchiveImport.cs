using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using EuphoriaVR;
public static class CampaignInkArchiveImport {
    const string Folder="Assets/EuphoriaVR/Resources/InkActors";
    const string Parts="Tools/InkCast/InkCast.zip.part";
    const string Digest="9219522ef266d01f02b6497f36d57594f71b850c035c17795bed2aaab61ac1c3";
    const long ArchiveLength=40227924;
    static string Hash(Stream s){using var sha=SHA256.Create();return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","").ToLowerInvariant();}
    [MenuItem("Tools/Euphoria VR/Import Ink Cast")]
    public static void Import(){
        var expected=new HashSet<string>(StringComparer.Ordinal);
        foreach(var role in CampaignInkCast.Roles)foreach(var suffix in new[]{".bytes","_Low.bytes","_Albedo.png","_Detail.png"})expected.Add(Folder+"/"+role+suffix);
        foreach(var name in new[]{"InkCastManifest.json","PlayerHandSkin.png","PlayerHand_Detail.png"})expected.Add(Folder+"/"+name);
        foreach(var name in new List<string>(expected))expected.Add(name+".meta");
        expected.Add(Folder+".meta");
        using var bytes=new MemoryStream((int)ArchiveLength);
        for(int i=0;i<30;i++){string path=Parts+i.ToString("000");if(!File.Exists(path))throw new BuildFailedException("Missing ink cast archive part "+path);using var part=File.OpenRead(path);if(part.Length!=(i==29?1077924:1350000))throw new BuildFailedException("Incorrect ink cast part length "+path);part.CopyTo(bytes);}
        bytes.Position=0;if(bytes.Length!=ArchiveLength||Hash(bytes)!=Digest)throw new BuildFailedException("Ink cast archive checksum mismatch");
        bytes.Position=0;using var zip=new ZipArchive(bytes,ZipArchiveMode.Read);
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var e in zip.Entries){string p=e.FullName;if(p=="INSTALL.txt")continue;if(!expected.Contains(p)||!seen.Add(p)||e.Length<=0||e.Length>8000000)throw new BuildFailedException("Invalid ink cast archive entry "+p);}
        if(!seen.SetEquals(expected))throw new BuildFailedException("Incomplete ink cast archive");
        Directory.CreateDirectory(Folder);
        // Restore the verified source bytes, not a stale artifact from the cloud Library.
        foreach(var p in expected)if(p.EndsWith(".png",StringComparison.Ordinal)){
            string native=Path.ChangeExtension(p,".asset");
            if(File.Exists(native)||File.Exists(native+".meta"))AssetDatabase.DeleteAsset(native);
        }
        foreach(var e in zip.Entries){string p=e.FullName;if(!expected.Contains(p))continue;using(var input=e.Open())using(var output=File.Create(p)){input.CopyTo(output);}}
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
        // Some cloud imports report a completed artifact before the typed texture is resolvable.
        foreach(var p in expected)if(p.EndsWith(".png",StringComparison.Ordinal))CampaignInkBuildValidation.EnsureTexture(p);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        CampaignInkBuildValidation.Validate();CampaignInkCast.ValidateAll();
        Debug.Log("Ink cast imported and decoded successfully: 7 characters, 14 mesh LODs, outline and texture data.");
    }
    [InitializeOnLoadMethod]
    static void ImportOnOpen(){EditorApplication.delayCall+=()=>{if(EditorApplication.isPlayingOrWillChangePlaymode||BuildPipeline.isBuildingPlayer||!File.Exists(Parts+"000")||File.Exists(Folder+"/InkCastManifest.json"))return;try{Import();}catch(Exception e){Debug.LogError("Ink cast import failed: "+e);}};}
}
