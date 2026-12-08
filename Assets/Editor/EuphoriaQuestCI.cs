using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Manual CI entry point: configure XR before invoking BuildPipeline.
public static class EuphoriaQuestCI {
    public static void Build() {
        string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string apk = Path.Combine(project, "build", "Android", "EuphoriaVR.apk");
        Directory.CreateDirectory(Path.GetDirectoryName(apk));
        // Clear the previous artifact before imports or preflight can fail.
        if(File.Exists(apk))File.Delete(apk);
        // The command line must select Android before this entry point runs.
        EuphoriaQuestBuild.Prepare();
        PlayerSettings.Android.useCustomKeystore = false;
        string[] scenes=Array.FindAll(EditorBuildSettings.scenes,s=>s.enabled).Select(s=>s.path).ToArray();
        if(scenes.Length==0||scenes[0]!="Assets/Scenes/TitleScreen.unity")throw new BuildFailedException("Campaign startup scene missing or out of order.");
        BuildReport report;
        try {
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = scenes,
                locationPathName = apk,
                target = BuildTarget.Android,
                options = BuildOptions.StrictMode
            });
        } catch {
            if(File.Exists(apk))File.Delete(apk);
            throw;
        }
        if (report.summary.result != BuildResult.Succeeded || !File.Exists(apk) || new FileInfo(apk).Length == 0) {
            if(File.Exists(apk))File.Delete(apk);
            throw new BuildFailedException("Quest APK build failed: " + report.summary.result);
        }
        try { ValidateApk(apk); }
        catch { if(File.Exists(apk))File.Delete(apk); throw; }
        Debug.Log("Quest APK written to " + apk + " | bytes=" + new FileInfo(apk).Length + " | errors=" + report.summary.totalErrors);
    }

    // Verify the actual player artifact, not merely the output filename.
    public static void ValidateApk(string apk) {
        if(!File.Exists(apk)||new FileInfo(apk).Length==0)throw new BuildFailedException("Missing or empty APK: "+apk);
        using(var zip=ZipFile.OpenRead(apk)){
            foreach(string name in new[]{"AndroidManifest.xml","lib/arm64-v8a/libunity.so","lib/arm64-v8a/libil2cpp.so","lib/arm64-v8a/libUnityOpenXR.so"}){
                var entry=zip.Entries.FirstOrDefault(e=>string.Equals(e.FullName,name,StringComparison.OrdinalIgnoreCase));
                if(entry==null||entry.Length==0)throw new BuildFailedException("APK missing required entry: "+name);
            }
            if(!zip.Entries.Any(e=>e.FullName.StartsWith("classes",StringComparison.Ordinal)&&e.FullName.EndsWith(".dex",StringComparison.Ordinal)&&e.Length>0))
                throw new BuildFailedException("APK missing Android DEX code.");
        }
        using(var input=File.OpenRead(apk))using(var sha=SHA256.Create()){
            Debug.Log("Euphoria APK structural verification PASS; SHA256="+BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant());
        }
    }

    // Also runs for Unity Cloud Build, without changing its signing configuration.
    [UnityEditor.Callbacks.PostProcessBuild(999)]
    public static void VerifyExport(BuildTarget target,string path){
        if(target!=BuildTarget.Android)return;
        if(!path.EndsWith(".apk",StringComparison.OrdinalIgnoreCase)){
            Debug.LogWarning("Euphoria APK verification skipped: Android output is not an APK path: "+path);
            return;
        }
        try { ValidateApk(path); }
        catch { if(File.Exists(path))File.Delete(path); throw; }
    }
}
