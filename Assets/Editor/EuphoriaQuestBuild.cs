using System;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

public static class EuphoriaQuestBuild {
    static void EnsureBloomResources(){
        const string dest="Assets/EuphoriaVR/Resources/EuphoriaPostProcessResources.asset";
        var source=AssetDatabase.LoadAssetAtPath<PostProcessResources>("Packages/com.unity.postprocessing/PostProcessing/PostProcessResources.asset");
        if(!source){
            foreach(var guid in AssetDatabase.FindAssets("t:PostProcessResources",new[]{"Packages/com.unity.postprocessing"})){
                source=AssetDatabase.LoadAssetAtPath<PostProcessResources>(AssetDatabase.GUIDToAssetPath(guid));if(source)break;
            }
        }
        if(!source){Debug.LogWarning("Post-processing resources not found; bloom will be unavailable rather than blocking the build.");return;}
        var existing=AssetDatabase.LoadAssetAtPath<PostProcessResources>(dest);
        if(existing){EditorUtility.CopySerialized(source,existing);EditorUtility.SetDirty(existing);}
        else AssetDatabase.CreateAsset(UnityEngine.Object.Instantiate(source),dest);
    }
    [MenuItem("Tools/Euphoria VR/Prepare Quest Build")]
    public static void Prepare() {
        var group=BuildTargetGroup.Android;
        if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)throw new BuildFailedException("Select Android as the build target first.");
        // Cloud runners can invoke hooks with a different working directory.
        string project=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        string original=Directory.GetCurrentDirectory();
        try {
            Directory.SetCurrentDirectory(project);
            Debug.Log("Euphoria preflight / stage 1: approved asset imports.");
            CampaignMusicImport.Ensure();
            CampaignInkArchiveImport.Import();
            CampaignApprovedArtImport.Import();
            CampaignApprovedActorImport.Import();
            CampaignApprovedHorseImport.Import();
            CampaignMaterialBake.Bake();
            CampaignMapMaterialBake.Bake();
            EnsureBloomResources();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("Euphoria preflight / stage 2: scene, shader, asset and gameplay checks.");
            EuphoriaBuildChecks.Run();
        } finally { Directory.SetCurrentDirectory(original); }
        Debug.Log("Euphoria preflight / stage 3: Android and XR configuration.");
        if(!EditorBuildSettings.TryGetConfigObject<XRGeneralSettingsPerBuildTarget>(XRGeneralSettings.k_SettingsKey,out var perTarget) || !perTarget){
            perTarget=AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>("Assets/EuphoriaXRSettings.asset");
            if(!perTarget){perTarget=ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();AssetDatabase.CreateAsset(perTarget,"Assets/EuphoriaXRSettings.asset");}
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey,perTarget,true);
        }
        if(!perTarget.HasSettingsForBuildTarget(group))perTarget.CreateDefaultSettingsForBuildTarget(group);
        if(!perTarget.HasManagerSettingsForBuildTarget(group))perTarget.CreateDefaultManagerSettingsForBuildTarget(group);
        var general=perTarget.SettingsForBuildTarget(group);var manager=perTarget.ManagerSettingsForBuildTarget(group);
        if(!general||!manager)throw new BuildFailedException("Android XR general or manager settings unavailable.");
        if(!manager.activeLoaders.Any(l=>l && l.GetType().FullName=="UnityEngine.XR.OpenXR.OpenXRLoader")){
            if(!XRPackageMetadataStore.AssignLoader(manager,"UnityEngine.XR.OpenXR.OpenXRLoader",group))throw new BuildFailedException("OpenXR loader assignment failed.");
        }
        general.InitManagerOnStart=true;
        FeatureHelpers.RefreshFeatures(group);
        var settings=OpenXRSettings.GetSettingsForBuildTargetGroup(group);
        if(!settings)throw new BuildFailedException("OpenXR Android settings missing.");
        settings.renderMode=OpenXRSettings.RenderMode.SinglePassInstanced;
        bool quest=false,touch=false;
        foreach(var feature in settings.GetFeatures()){
            if(!feature)continue;
            var name=feature.GetType().Name;
            if(name=="MetaQuestFeature" || name=="MetaQuestSupportFeature"){
                feature.enabled=true;quest=true;
                // The Meta Quest validation rule reads its own serialized flag, not only runtime OpenXRSettings.
                // GLES3 remains the tested renderer: Vulkan-only memoryless MSAA must be off.
                var questOptions=new SerializedObject(feature);
                var bufferDiscards=questOptions.FindProperty("optimizeBufferDiscards")??questOptions.FindProperty("m_optimizeBufferDiscards");
                if(bufferDiscards==null||bufferDiscards.propertyType!=SerializedPropertyType.Boolean)
                    throw new BuildFailedException("OpenXR Meta Quest buffer-discard option changed; review package compatibility.");
                bufferDiscards.boolValue=false;
                questOptions.ApplyModifiedPropertiesWithoutUndo();
                questOptions.Update();
                if(bufferDiscards.boolValue)throw new BuildFailedException("Vulkan buffer discards must be disabled for GLES3.");
                EditorUtility.SetDirty(feature);
            }
            if(name=="OculusTouchControllerProfile" || name=="MetaQuestTouchPlusControllerProfile"){feature.enabled=true;touch=true;EditorUtility.SetDirty(feature);}
        }
        if(!quest || !touch)throw new BuildFailedException("Quest support or Touch controller profile not found. Verify installed OpenXR package.");
        EditorUtility.SetDirty(settings);EditorUtility.SetDirty(general);EditorUtility.SetDirty(manager);EditorUtility.SetDirty(perTarget);
        PlayerSettings.companyName="Euphoria Prototype";PlayerSettings.productName="Steel Ball Run VR - Chapter I";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.euphoria.prototypevr.campaign");
        PlayerSettings.bundleVersion="0.19.1";PlayerSettings.Android.bundleVersionCode=191;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel29;
        PlayerSettings.Android.targetSdkVersion=AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.colorSpace=ColorSpace.Linear;
        EditorUserBuildSettings.androidBuildSubtarget=MobileTextureSubtarget.ASTC;
        PlayerSettings.defaultInterfaceOrientation=UIOrientation.LandscapeLeft;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android,false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,new[]{GraphicsDeviceType.OpenGLES3});
        // Android does not support Both; XR device APIs do not require legacy UnityEngine.Input.
        var playerAssets=AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
        if(playerAssets.Length>0){var obj=new SerializedObject(playerAssets[0]);var input=obj.FindProperty("activeInputHandler");if(input!=null){input.intValue=1;obj.ApplyModifiedPropertiesWithoutUndo();}}
        EditorUserBuildSettings.buildAppBundle=false;EditorUserBuildSettings.exportAsGoogleAndroidProject=false;
        PlayerSettings.Android.splitApplicationBinary=false; // Standalone APK; do not require an external OBB.
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene("Assets/Scenes/TitleScreen.unity",true),new EditorBuildSettingsScene("Assets/Scenes/ChapterOne.unity",true),new EditorBuildSettingsScene("Assets/Scenes/QuestLab.unity",true)};
        AssetDatabase.SaveAssets();
        if(!manager.activeLoaders.Any(l=>l&&l.GetType().FullName=="UnityEngine.XR.OpenXR.OpenXRLoader"))throw new BuildFailedException("OpenXR loader was not persisted.");
        if(EditorUserBuildSettings.buildAppBundle||EditorUserBuildSettings.exportAsGoogleAndroidProject||PlayerSettings.Android.splitApplicationBinary)throw new BuildFailedException("Standalone APK settings were overridden.");
        Debug.Log("Euphoria Quest preflight: Android ARM64, OpenXR, Quest and Touch features, linear GLES3, single-pass stereo and TitleScreen startup scene configured. Vulkan-only buffer discards disabled. Inspect OpenXR validation before distribution.");
    }
    public static void PreExport(){Prepare();}
}
