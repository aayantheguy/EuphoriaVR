using UnityEngine;
using UnityEditor;
using UnityEditor.Build;
using EuphoriaVR;
public static class FrontierCastImport {
    public static void Prepare(){
        const string path="Assets/EuphoriaVR/Resources/FrontierCast/";
        for(int id=0;id<6;id++){
            if(!System.IO.File.Exists(path+"Cast"+id+".bytes"))throw new BuildFailedException("Missing original frontier cast. Extract Frontier_Living_Town_Import.zip into the repository root before building.");
            foreach(string suffix in new[]{"Albedo","Detail"}){
                string file=path+"Cast"+id+suffix+".png";
                if(!System.IO.File.Exists(file))throw new BuildFailedException("Missing cast atlas "+file);
                AssetDatabase.ImportAsset(file,ImportAssetOptions.ForceSynchronousImport);
                var t=AssetImporter.GetAtPath(file) as TextureImporter;if(!t)throw new BuildFailedException("Invalid atlas "+file);
                t.textureType=TextureImporterType.Default;t.sRGBTexture=suffix=="Albedo";t.alphaSource=suffix=="Detail"?TextureImporterAlphaSource.FromInput:TextureImporterAlphaSource.None;
                t.mipmapEnabled=true;t.isReadable=false;t.wrapMode=TextureWrapMode.Clamp;t.maxTextureSize=2048;
                var p=t.GetPlatformTextureSettings("Android");p.name="Android";p.overridden=true;p.maxTextureSize=2048;p.format=suffix=="Detail"?TextureImporterFormat.ASTC_6x6:TextureImporterFormat.ASTC_6x6;p.compressionQuality=75;t.SetPlatformTextureSettings(p);t.SaveAndReimport();
            }
        }AssetDatabase.SaveAssets();Debug.Log("Frontier cast asset preflight: six original characters and atlas pairs present.");
    }
}
