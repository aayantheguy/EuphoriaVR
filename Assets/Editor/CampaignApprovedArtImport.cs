using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using EuphoriaVR;
public static class CampaignApprovedArtImport {
    const string Pack="Tools/ApprovedArt/WesternProps.zip";
    const string Digest="a6acc9e40f030a3fb89097dd9ce5c00f123add5f1e955bd0838ee13917fccd22";
    const string Folder="Assets/EuphoriaVR/Resources/ApprovedArt/";
    [MenuItem("Tools/Euphoria VR/Import Approved Art")]
    public static void Import(){
        if(!File.Exists(Pack))throw new BuildFailedException("Missing approved art archive: "+Pack);
        using(var hash=SHA256.Create())using(var source=File.OpenRead(Pack)){
            if(BitConverter.ToString(hash.ComputeHash(source)).Replace("-","").ToLowerInvariant()!=Digest)throw new BuildFailedException("Approved prop archive checksum mismatch");
        }
        CampaignApprovedArt.ClearEditorCache();
        int meshes=0,textures=0;
        using(var archive=ZipFile.OpenRead(Pack)){
            foreach(var entry in archive.Entries){
                string path=entry.FullName.Replace('\\','/');
                if(!path.StartsWith(Folder,StringComparison.Ordinal)||path.Contains("..")||(!path.EndsWith(".bytes")&&!path.EndsWith(".png")))continue;
                if(entry.Length<=0||entry.Length>12000000)throw new BuildFailedException("Invalid art entry: "+path);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using(var stream=entry.Open())using(var target=File.Create(path))stream.CopyTo(target);
                if(path.EndsWith(".bytes"))meshes++;else textures++;
            }
        }
        if(meshes!=39||textures!=28)throw new BuildFailedException("Approved art archive count mismatch");
        const string environments="Tools/ApprovedArt/WesternEnvironments.zip";
        using(var hash=SHA256.Create())using(var source=File.OpenRead(environments)){
            if(BitConverter.ToString(hash.ComputeHash(source)).Replace("-","").ToLowerInvariant()!="6eb02f372eb8250f8a7b72aa0b943cd549d5866da011ffd425d34bf81c37fd6b")throw new BuildFailedException("Approved environment checksum mismatch");
        }
        int architecture=0,environmentTextures=0;
        using(var archive=ZipFile.OpenRead(environments)){
            foreach(var entry in archive.Entries){
                string path=entry.FullName.Replace('\\','/');
                if(!path.StartsWith(Folder,StringComparison.Ordinal)||path.Contains("..")||(!path.EndsWith(".bytes")&&!path.EndsWith(".png")))continue;
                if(entry.Length<=0||entry.Length>12000000)throw new BuildFailedException("Invalid environment entry: "+path);
                Directory.CreateDirectory(Path.GetDirectoryName(path));using(var stream=entry.Open())using(var target=File.Create(path))stream.CopyTo(target);
                if(path.EndsWith(".bytes"))architecture++;else environmentTextures++;
            }
        }
        if(architecture!=6||environmentTextures!=43)throw new BuildFailedException("Approved environment archive count mismatch");
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach(string path in Directory.GetFiles(Folder+"Textures","*.png")){
            string normalized=path.Replace('\\','/');var t=AssetImporter.GetAtPath(normalized) as TextureImporter;
            if(!t)throw new BuildFailedException("Approved texture importer missing: "+path);
            bool detail=Path.GetFileName(path).StartsWith("d");
            t.sRGBTexture=!detail;t.textureType=TextureImporterType.Default;t.alphaSource=detail?TextureImporterAlphaSource.FromInput:TextureImporterAlphaSource.None;t.alphaIsTransparency=false;
            t.isReadable=false;t.mipmapEnabled=true;t.wrapMode=TextureWrapMode.Repeat;t.filterMode=FilterMode.Trilinear;t.anisoLevel=2;t.maxTextureSize=Path.GetFileName(path).Contains("env")?512:256;
            var android=t.GetPlatformTextureSettings("Android");android.name="Android";android.overridden=true;android.maxTextureSize=t.maxTextureSize;android.format=detail?TextureImporterFormat.ASTC_4x4:TextureImporterFormat.ASTC_6x6;android.compressionQuality=75;t.SetPlatformTextureSettings(android);t.SaveAndReimport();
        }
        AssetDatabase.SaveAssets();
        try{if(CampaignApprovedArt.ValidateAll()!=93384)throw new BuildFailedException("Approved model triangle total mismatch");
            if(CampaignApprovedArt.ValidateEnvironments()!=69037)throw new BuildFailedException("Approved environment triangle total mismatch");}
        finally{CampaignApprovedArt.ClearEditorCache();}
        Debug.Log("Approved art import PASS: 39 models / 93,384 source triangles / 28 shared compressed textures.");
    }
}
