using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using EuphoriaVR;
public static class FrontierMaterialBake {
    const string Folder="Assets/EuphoriaVR/Resources/FrontierTextures";
    public static void Bake(){
        Directory.CreateDirectory(Folder);
        for(int kind=1;kind<=9;kind++){
            string a=Folder+"/Albedo"+kind+".png",d=Folder+"/Detail"+kind+".png";
            var maps=CampaignWorld.GenerateFrontierMaps(kind,true);
            try{File.WriteAllBytes(a,maps[0].EncodeToPNG());File.WriteAllBytes(d,maps[1].EncodeToPNG());}
            finally{foreach(var m in maps)Object.DestroyImmediate(m);}
            Configure(a,false);Configure(d,true);
        }
        AssetDatabase.SaveAssets();Debug.Log("Frontier texture bake PASS: 18 new albedo/packed relief textures, 512 px ASTC Android mipmaps.");
    }
    static void Configure(string path,bool detail){
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var t=AssetImporter.GetAtPath(path) as TextureImporter;if(!t)throw new BuildFailedException("Missing frontier texture importer "+path);
        t.textureType=TextureImporterType.Default;t.sRGBTexture=!detail;t.alphaSource=detail?TextureImporterAlphaSource.FromInput:TextureImporterAlphaSource.None;
        t.isReadable=false;t.mipmapEnabled=true;t.wrapMode=TextureWrapMode.Repeat;t.filterMode=FilterMode.Trilinear;t.anisoLevel=4;t.maxTextureSize=512;
        var p=t.GetPlatformTextureSettings("Android");p.name="Android";p.overridden=true;p.maxTextureSize=512;p.format=detail?TextureImporterFormat.ASTC_4x4:TextureImporterFormat.ASTC_6x6;p.compressionQuality=75;t.SetPlatformTextureSettings(p);t.SaveAndReimport();
        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(!tex||tex.width!=512||tex.height!=512)throw new BuildFailedException("Invalid frontier baked texture "+path);
    }
}
