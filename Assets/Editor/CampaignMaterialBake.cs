using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using EuphoriaVR;

public static class CampaignMaterialBake {
    const string Folder="Assets/EuphoriaVR/Resources/WesternMaterials";
    const int Revision=4;
    [MenuItem("Tools/Euphoria VR/Bake Western Materials")]
    public static void Bake(){
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/EuphoriaVR/Resources","WesternMaterials");
        for(int grain=1;grain<=7;grain++){
            string a=Folder+"/Albedo"+grain+".png",d=Folder+"/Detail"+grain+".png";
            int size=grain==1||grain==3||grain==4?1024:512;
            bool stale=!File.Exists(a)||!File.Exists(d);
            if(!stale){
                var ai=AssetImporter.GetAtPath(a) as TextureImporter;
                var di=AssetImporter.GetAtPath(d) as TextureImporter;
                stale=ai==null||di==null||ai.userData!="Western"+Revision||di.userData!="Western"+Revision;
            }
            if(stale){
                var textures=CampaignWorld.GenerateMaterialTextures(grain,true,size);
                try{File.WriteAllBytes(a,textures.albedo.EncodeToPNG());File.WriteAllBytes(d,textures.detail.EncodeToPNG());}
                finally{Object.DestroyImmediate(textures.albedo);Object.DestroyImmediate(textures.detail);}
            }
            Configure(a,false,size);Configure(d,true,size);
        }
        // The original approved horse is baked by CampaignApprovedHorseImport.
        AssetDatabase.SaveAssets();
        Debug.Log("Western material bake: 14 imported textures, 1024 px wood/brick/dirt and 512 px remaining materials, ASTC Android platform settings, mipmaps and packed normal/roughness/AO.");
    }
    static void BakeHorse(){
        const string path=Folder+"/HorseCoatV2.asset";
        if(!AssetDatabase.LoadAssetAtPath<Mesh>(path)){
            var mesh=CampaignHorse.CreateCoatMesh();
            if(mesh.vertexCount<500||mesh.vertexCount>50000||mesh.blendShapeCount!=1)throw new BuildFailedException("Horse mesh integrity check failed");
            AssetDatabase.CreateAsset(mesh,path);
        }
    }
    static void Configure(string path,bool detail,int size){
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var importer=AssetImporter.GetAtPath(path) as TextureImporter;
        if(!importer)throw new BuildFailedException("Missing baked Western material: "+path);
        importer.textureType=TextureImporterType.Default;
        importer.sRGBTexture=!detail;
        importer.alphaSource=detail?TextureImporterAlphaSource.FromInput:TextureImporterAlphaSource.None;
        importer.alphaIsTransparency=false;
        importer.mipmapEnabled=true;importer.isReadable=false;
        importer.wrapMode=TextureWrapMode.Repeat;importer.filterMode=FilterMode.Trilinear;importer.anisoLevel=size>=1024?4:2;
        importer.maxTextureSize=size;importer.userData="Western"+Revision;
        var android=importer.GetPlatformTextureSettings("Android");
        android.name="Android";android.overridden=true;android.maxTextureSize=size;
        android.format=detail?TextureImporterFormat.ASTC_4x4:TextureImporterFormat.ASTC_6x6;
        android.compressionQuality=75;importer.SetPlatformTextureSettings(android);importer.SaveAndReimport();
        var baked=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        var check=importer.GetPlatformTextureSettings("Android");
        if(!baked||baked.width!=size||baked.height!=size||!check.overridden||check.format!=(detail?TextureImporterFormat.ASTC_4x4:TextureImporterFormat.ASTC_6x6))throw new BuildFailedException("Western texture import validation failed: "+path);
    }
}
