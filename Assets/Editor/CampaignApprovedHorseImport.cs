using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using EuphoriaVR;

public static class CampaignApprovedHorseImport {
    const string Archive="Tools/ApprovedArt/BayHorse.zip";
    const string Digest="50456debedbfe9eeb677bc3b6670ef37827304c49db2c994be1da419dd8df844";
    const string Source="Assets/EuphoriaVR/Resources/ApprovedArt/BayHorse.bytes";
    const string Folder="Assets/EuphoriaVR/Resources/ApprovedHorse";
    [MenuItem("Tools/Euphoria VR/Import Approved Horse")]
    public static void Import(){
        if(!File.Exists(Archive))throw new BuildFailedException("Missing approved horse archive");
        using(var hash=SHA256.Create())using(var input=File.OpenRead(Archive)){
            if(BitConverter.ToString(hash.ComputeHash(input)).Replace("-","").ToLowerInvariant()!=Digest)throw new BuildFailedException("Approved horse checksum mismatch");
        }
        using(var zip=ZipFile.OpenRead(Archive)){
            if(zip.Entries.Count!=1||zip.Entries[0].FullName!=Source||zip.Entries[0].Length>4000000)throw new BuildFailedException("Invalid horse transfer layout");
            Directory.CreateDirectory(Path.GetDirectoryName(Source));using var input=zip.Entries[0].Open();using var target=File.Create(Source);input.CopyTo(target);
        }
        AssetDatabase.ImportAsset(Source,ImportAssetOptions.ForceSynchronousImport);
        var data=CampaignApprovedHorse.Decode();CampaignApprovedHorse.Validate(data);
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/EuphoriaVR/Resources","ApprovedHorse");
        for(int l=0;l<2;l++)for(int g=0;g<4;g++){
            string path=Folder+"/LOD"+l+"_"+CampaignApprovedHorse.GroupName(g)+".asset";
            var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(old){EditorUtility.CopySerialized(data[l][g],old);EditorUtility.SetDirty(old);UnityEngine.Object.DestroyImmediate(data[l][g]);}
            else AssetDatabase.CreateAsset(data[l][g],path);
        }
        AssetDatabase.SaveAssets();AssetDatabase.DeleteAsset(Source);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("Approved horse import PASS: original nine morphs, 80,225 and 30,405 triangles; native Mesh assets.");
    }
}
