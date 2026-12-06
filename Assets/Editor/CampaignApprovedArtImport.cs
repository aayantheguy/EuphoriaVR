using System;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using EuphoriaVR;
public static class CampaignApprovedArtImport {
    const string Pack="Tools/ApprovedArt/WesternProps.zip";
    const string Folder="Assets/EuphoriaVR/Resources/ApprovedArt/";
    [MenuItem("Tools/Euphoria VR/Import Approved Art")]
    public static void Import(){
        if(!File.Exists(Pack))throw new BuildFailedException("Missing approved art archive: "+Pack);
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
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach(string path in Directory.GetFiles(Folder+"Textures","*.png")){
            string normalized=path.Replace('\\','/');var t=AssetImporter.GetAtPath(normalized) as TextureImporter;
            if(!t)throw new BuildFailedException("Approved texture importer missing: "+path);
            bool detail=Path.GetFileName(path).StartsWith("d");
            t.sRGBTexture=!detail;t.textureType=TextureImporterType.Default;t.alphaSource=detail?TextureImporterAlphaSource.FromInput:TextureImporterAlphaSource.None;t.alphaIsTransparency=false;
            t.isReadable=false;t.mipmapEnabled=true;t.wrapMode=TextureWrapMode.Repeat;t.filterMode=FilterMode.Trilinear;t.anisoLevel=2;t.maxTextureSize=256;
            var android=t.GetPlatformTextureSettings("Android");android.name="Android";android.overridden=true;android.maxTextureSize=256;android.format=detail?TextureImporterFormat.ASTC_4x4:TextureImporterFormat.ASTC_6x6;android.compressionQuality=75;t.SetPlatformTextureSettings(android);t.SaveAndReimport();
        }
        AssetDatabase.SaveAssets();
        if(CampaignApprovedArt.ValidateAll()!=93384)throw new BuildFailedException("Approved model triangle total mismatch");
        Debug.Log("Approved art import PASS: 39 models / 93,384 source triangles / 28 shared compressed textures.");
    }
}
