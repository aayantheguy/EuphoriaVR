using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
public sealed class CampaignInkTextureImport : AssetPostprocessor {
    void OnPreprocessTexture(){
        if(!assetPath.StartsWith("Assets/EuphoriaVR/Resources/InkActors/"))return;
        var t=(TextureImporter)assetImporter;bool detail=assetPath.EndsWith("_Detail.png");
        t.textureType=TextureImporterType.Default;t.sRGBTexture=!detail;t.mipmapEnabled=true;t.isReadable=false;t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Trilinear;t.anisoLevel=2;t.maxTextureSize=2048;
        var a=t.GetPlatformTextureSettings("Android");a.name="Android";a.overridden=true;a.maxTextureSize=2048;a.format=TextureImporterFormat.ASTC_6x6;a.compressionQuality=75;t.SetPlatformTextureSettings(a);
    }
}

public sealed class CampaignInkBuildValidation : IPreprocessBuildWithReport {
    const string Folder="Assets/EuphoriaVR/Resources/InkActors/";
    public int callbackOrder=>-50;
    public void OnPreprocessBuild(BuildReport report){Validate();}
    [MenuItem("Tools/Euphoria VR/Validate Ink Cast Pack")]
    public static void Validate(){
        if(!Directory.Exists(Folder)){Debug.LogWarning("Ink cast assets not installed; the existing character visuals will be used.");return;}
        string[] roles={"ShadowRider","Marshal","Gambler","Rancher","Prospector","Gunslinger","Clerk"};
        void Require<T>(string file) where T:UnityEngine.Object {if(!AssetDatabase.LoadAssetAtPath<T>(Folder+file))throw new BuildFailedException("Incomplete Ink cast: "+file);}
        Require<TextAsset>("InkCastManifest.json");Require<Texture2D>("PlayerHandSkin.png");Require<Texture2D>("PlayerHand_Detail.png");
        foreach(string role in roles){Require<TextAsset>(role+".bytes");Require<TextAsset>(role+"_Low.bytes");Require<Texture2D>(role+"_Albedo.png");Require<Texture2D>(role+"_Detail.png");}
        Debug.Log("Ink cast preflight: all seven characters, both LODs and materials are installed.");
    }
}
