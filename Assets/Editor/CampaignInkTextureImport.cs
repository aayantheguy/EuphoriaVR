using System.IO;
using UnityEditor;
using UnityEngine;
public sealed class CampaignInkTextureImport : AssetPostprocessor {
    void OnPreprocessTexture(){
        if(!assetPath.StartsWith("Assets/EuphoriaVR/Resources/InkActors/"))return;
        var t=(TextureImporter)assetImporter;bool detail=assetPath.EndsWith("_Detail.png");
        t.textureType=TextureImporterType.Default;t.sRGBTexture=!detail;t.mipmapEnabled=true;t.isReadable=false;t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Trilinear;t.anisoLevel=2;t.maxTextureSize=2048;
        var a=t.GetPlatformTextureSettings("Android");a.name="Android";a.overridden=true;a.maxTextureSize=2048;a.format=TextureImporterFormat.ASTC_6x6;a.compressionQuality=75;t.SetPlatformTextureSettings(a);
    }
}
