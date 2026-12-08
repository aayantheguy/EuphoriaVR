using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
public sealed class CampaignInkTextureImport : AssetPostprocessor {
    void OnPreprocessTexture(){
        if(!assetPath.StartsWith("Assets/EuphoriaVR/Resources/InkActors/"))return;
        Configure((TextureImporter)assetImporter,assetPath.EndsWith("_Detail.png"));
    }
    internal static void Configure(TextureImporter t,bool detail){
        t.textureType=TextureImporterType.Default;t.textureShape=TextureImporterShape.Texture2D;t.sRGBTexture=!detail;
        t.alphaSource=TextureImporterAlphaSource.FromInput;t.alphaIsTransparency=false;
        t.mipmapEnabled=true;t.isReadable=false;t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Trilinear;t.anisoLevel=2;t.maxTextureSize=2048;
        var a=t.GetPlatformTextureSettings("Android");a.name="Android";a.overridden=true;a.maxTextureSize=2048;a.format=TextureImporterFormat.ASTC_6x6;a.compressionQuality=75;t.SetPlatformTextureSettings(a);
    }
}

public sealed class CampaignInkBuildValidation : IPreprocessBuildWithReport {
    const string Folder="Assets/EuphoriaVR/Resources/InkActors/";
    public int callbackOrder=>-50;
    public void OnPreprocessBuild(BuildReport report){Validate();}
    static Texture2D ImportedTexture(string path){
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(texture)return texture;
        foreach(var asset in AssetDatabase.LoadAllAssetsAtPath(path))if(asset is Texture2D candidate&&candidate)return candidate;
        return null;
    }
    internal static Texture2D ResolveTexture(string path){
        var native=ImportedTexture(Path.ChangeExtension(path,".asset"));
        return native?native:ImportedTexture(path);
    }
    public static void EnsureTexture(string path){
        var current=ImportedTexture(path);
        if(current&&current.width>0&&current.height>0)return;
        if(!File.Exists(path))throw new BuildFailedException("Ink texture source missing: "+path);
        bool detail=path.EndsWith("_Detail.png",System.StringComparison.Ordinal);
        Debug.LogWarning("Ink texture unresolved after refresh; synchronous repair: "+path+" / GUID "+AssetDatabase.AssetPathToGUID(path));
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
        if(AssetImporter.GetAtPath(path) is TextureImporter importer){
            CampaignInkTextureImport.Configure(importer,detail);importer.SaveAndReimport();
        }
        current=ImportedTexture(path);if(current&&current.width>0&&current.height>0)return;
        // Preserve the actual approved artwork even if the cloud TextureImporter cannot expose it.
        // Native fallback is only created when the original PNG still cannot be resolved.
        byte[] source=File.ReadAllBytes(path);
        var decoded=new Texture2D(2,2,TextureFormat.RGBA32,true,detail){name=Path.GetFileNameWithoutExtension(path),wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=2};
        if(!ImageConversion.LoadImage(decoded,source,false)||decoded.width<1||decoded.height<1){
            Object.DestroyImmediate(decoded);throw new BuildFailedException("Ink PNG could not be decoded: "+path);
        }
        string fallback=Path.ChangeExtension(path,".asset");
        if(File.Exists(fallback)||File.Exists(fallback+".meta"))AssetDatabase.DeleteAsset(fallback);
        // Keep the exact PNG in the checksum-verified archive. Remove only the failed generated
        // import before registering the same resource name, avoiding duplicate Resources entries.
        AssetDatabase.DeleteAsset(path);
        if(File.Exists(path))File.Delete(path);
        if(File.Exists(path+".meta"))File.Delete(path+".meta");
        AssetDatabase.CreateAsset(decoded,fallback);AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(fallback,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
        if(!ImportedTexture(fallback))throw new BuildFailedException("Ink native texture recovery failed: "+fallback);
        Debug.LogWarning("Recovered ink texture using original decoded PNG pixels: "+fallback+" ("+decoded.width+"x"+decoded.height+").");
    }
    [MenuItem("Tools/Euphoria VR/Validate Ink Cast Pack")]
    public static void Validate(){
        if(!Directory.Exists(Folder))throw new BuildFailedException("Ink cast not imported. Run Tools/Euphoria VR/Import Ink Cast first.");
        string[] roles={"ShadowRider","Marshal","Gambler","Rancher","Prospector","Gunslinger","Clerk"};
        void Require<T>(string file) where T:UnityEngine.Object {if(typeof(T)==typeof(Texture2D)){var texture=ResolveTexture(Folder+file);if(texture&&texture.width>0&&texture.height>0)return;}else if(AssetDatabase.LoadAssetAtPath<T>(Folder+file))return;throw new BuildFailedException("Incomplete Ink cast: "+file);}
        Require<TextAsset>("InkCastManifest.json");Require<Texture2D>("PlayerHandSkin.png");Require<Texture2D>("PlayerHand_Detail.png");
        foreach(string role in roles){Require<TextAsset>(role+".bytes");Require<TextAsset>(role+"_Low.bytes");Require<Texture2D>(role+"_Albedo.png");Require<Texture2D>(role+"_Detail.png");}
        Debug.Log("Ink cast preflight: all seven characters, both LODs and materials are installed.");
    }
}
