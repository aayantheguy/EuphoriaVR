using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using EuphoriaVR;

public static class CampaignMapMaterialBake {
    const string Folder="Assets/EuphoriaVR/Resources/FrontierMaterials";
    const string Revision="FrontierMap2-ground3";
    [MenuItem("Tools/Euphoria VR/Bake Frontier Map Materials")]
    public static void Bake(){
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/EuphoriaVR/Resources","FrontierMaterials");
        for(int kind=1;kind<=CampaignWorld.MapTextureCount;kind++){
            int size=CampaignWorld.MapTextureSize(kind);
            string a=Folder+"/Albedo"+kind+".png",d=Folder+"/Detail"+kind+".png";
            var ai=AssetImporter.GetAtPath(a) as TextureImporter;var di=AssetImporter.GetAtPath(d) as TextureImporter;
            if(!File.Exists(a)||!File.Exists(d)||!ai||!di||ai.userData!=Revision||di.userData!=Revision){
                var maps=CampaignWorld.GenerateMapTextures(kind,true,size);
                try{File.WriteAllBytes(a,maps.albedo.EncodeToPNG());File.WriteAllBytes(d,maps.detail.EncodeToPNG());}
                finally{Object.DestroyImmediate(maps.albedo);Object.DestroyImmediate(maps.detail);}
            }
            Configure(a,false,size);Configure(d,true,size);
        }
        AssetDatabase.SaveAssets();Validate();
    }
    static void Configure(string path,bool detail,int size){
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var importer=AssetImporter.GetAtPath(path) as TextureImporter;if(!importer)throw new BuildFailedException("Map texture missing: "+path);
        importer.textureType=TextureImporterType.Default;importer.sRGBTexture=!detail;
        importer.alphaSource=detail?TextureImporterAlphaSource.FromInput:TextureImporterAlphaSource.None;
        importer.alphaIsTransparency=false;importer.mipmapEnabled=true;importer.isReadable=false;
        importer.wrapMode=TextureWrapMode.Repeat;importer.filterMode=FilterMode.Trilinear;importer.anisoLevel=detail?2:4;importer.maxTextureSize=size;importer.userData=Revision;
        var android=importer.GetPlatformTextureSettings("Android");android.name="Android";android.overridden=true;android.maxTextureSize=size;
        android.format=detail?TextureImporterFormat.ASTC_4x4:TextureImporterFormat.ASTC_6x6;android.compressionQuality=75;importer.SetPlatformTextureSettings(android);importer.SaveAndReimport();
    }
    public static void Validate(){
        for(int k=1;k<=CampaignWorld.MapTextureCount;k++)for(int d=0;d<2;d++){
            int size=CampaignWorld.MapTextureSize(k);string path=Folder+"/"+(d==0?"Albedo":"Detail")+k+".png";
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);var importer=AssetImporter.GetAtPath(path) as TextureImporter;
            if(!tex||!importer||tex.width!=size||tex.height!=size||!importer.mipmapEnabled||importer.sRGBTexture!=(d==0)||importer.isReadable)throw new BuildFailedException("Invalid map texture: "+path);
            var a=importer.GetPlatformTextureSettings("Android");if(!a.overridden||a.maxTextureSize!=size||a.format!=(d==0?TextureImporterFormat.ASTC_6x6:TextureImporterFormat.ASTC_4x4))throw new BuildFailedException("Map ASTC import mismatch: "+path);
        }
    }
}
