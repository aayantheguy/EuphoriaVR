using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Manual CI entry point: configure XR before invoking BuildPipeline.
public static class EuphoriaQuestCI {
    public static void Build() {
        EuphoriaQuestBuild.Prepare();
        PlayerSettings.Android.useCustomKeystore = false;
        string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string apk = Path.Combine(project, "build", "Android", "EuphoriaVR.apk");
        Directory.CreateDirectory(Path.GetDirectoryName(apk));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { "Assets/Scenes/QuestLab.unity" },
            locationPathName = apk,
            target = BuildTarget.Android,
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded || !File.Exists(apk))
            throw new BuildFailedException("Quest APK build failed: " + report.summary.result);
        Debug.Log("Quest APK written to " + apk);
    }
}
