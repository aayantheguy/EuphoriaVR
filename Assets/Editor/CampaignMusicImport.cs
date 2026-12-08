using System;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

public static class CampaignMusicImport {
    const string AssetPath="Assets/Resources/CampaignMusic/Dance_with_STEEL_BALL_RUN_2.mp3";
    const string Expected="0697824f874759a1db7867e4e028d5f29ba91a6b0de1345ea3d0c75b427b4f6b";
    static bool busy;
    static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
    [InitializeOnLoadMethod] static void Schedule(){EditorApplication.delayCall+=()=>{try{Ensure();}catch(Exception ex){Debug.LogError("Campaign soundtrack reconstruction failed: "+ex.Message);}};}
    public static void Ensure(){
        if(busy)return;busy=true;try{
            string project=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
            string target=Path.Combine(project,AssetPath),parts=Path.Combine(project,"Tools/CampaignMusicParts");
            if(!Directory.Exists(parts))throw new BuildFailedException("Soundtrack parts directory missing.");
            var files=Directory.GetFiles(parts,"*.part");Array.Sort(files,StringComparer.Ordinal);
            if(files.Length!=11)throw new BuildFailedException("Expected eleven soundtrack parts.");
            byte[] data;using(var stream=new MemoryStream(4530419)){foreach(var file in files){var bytes=File.ReadAllBytes(file);stream.Write(bytes,0,bytes.Length);}data=stream.ToArray();}
            if(data.Length!=4530419||Hash(data)!=Expected)throw new BuildFailedException("Soundtrack checksum mismatch.");
            bool changed=!File.Exists(target)||Hash(File.ReadAllBytes(target))!=Expected;
            // Keep generated audio and its metadata paired. The metadata template lives outside Assets,
            // so a clean checkout has no orphaned asset on Unity's initial import.
            string metaPath=target+".meta",metaTemplate=Path.Combine(parts,"SoundtrackImporter.template");
            if(!File.Exists(metaTemplate))throw new BuildFailedException("Soundtrack importer template missing.");
            bool restoreMeta=!File.Exists(metaPath);
            if(changed||restoreMeta){
                AssetDatabase.StartAssetEditing();
                try{
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    if(changed)File.WriteAllBytes(target,data);
                    if(restoreMeta)File.Copy(metaTemplate,metaPath);
                }finally{AssetDatabase.StopAssetEditing();}
            }
            if(changed||restoreMeta||!AssetDatabase.LoadAssetAtPath<AudioClip>(AssetPath))AssetDatabase.ImportAsset(AssetPath,ImportAssetOptions.ForceSynchronousImport);
            if(!AssetDatabase.LoadAssetAtPath<AudioClip>(AssetPath))throw new BuildFailedException("Original soundtrack failed Unity import.");
        }finally{busy=false;}
    }
}
