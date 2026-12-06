using System;
using System.IO;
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
                options = BuildOptions.None
            });
        } catch {
            if(File.Exists(apk))File.Delete(apk);
            throw;
        }
        if (report.summary.result != BuildResult.Succeeded || !File.Exists(apk) || new FileInfo(apk).Length == 0) {
            if(File.Exists(apk))File.Delete(apk);
            throw new BuildFailedException("Quest APK build failed: " + report.summary.result);
        }
        Debug.Log("Quest APK written to " + apk);
    }
}
