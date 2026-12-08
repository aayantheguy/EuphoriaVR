# Building Euphoria VR on Quest 3 / 3S

Current source version is v0.17.0. Build from the latest main commit. Source checks do not substitute for Unity compilation or a Quest headset test.

## Recommended: Unity Build Automation (phone-friendly)

1. Sign into https://cloud.unity.com/ and create a Unity project named Euphoria VR.
2. Open Build Automation, create an Android build configuration, and authorize GitHub access to aayantheguy/EuphoriaVR.
3. Choose branch main; project directory is repository root (blank); Unity version auto-detect (6000.0.66f2) or select that exact version if supported.
4. Select APK, not Android App Bundle. Use a test signing key if the service requires signing credentials. Keep the key private; do not commit it.
5. Under advanced script hooks, set Pre-Export Method to EuphoriaQuestBuild.PreExport. Leave build-manifest argument disabled. Do not override the startup scene with QuestLab. Leave the scene list unset so the project settings are used, or include TitleScreen.unity first, ChapterOne.unity second and QuestLab.unity third. Enable clean build after a package/module change.
6. Check current pricing/quota and disable automatic builds initially. Start one build manually.
7. If successful, download the APK. If unsuccessful, share the first compilation or setup error and its surrounding log. A successful source check is not proof of a successful Android build.

Official configuration: https://docs.unity.com/en-us/build-automation/basic-build-configuration/overview
Script hooks: https://docs.unity.com/en-us/build-automation/advanced-build-configuration/run-custom-scripts-during-the-build-process

## Optional: GitHub Actions

The manual Build Quest APK workflow (if available in Actions) uses GameCI Unity Builder. It requires a valid Unity license and the appropriate GitHub Actions secrets configured by the repository owner. See https://game.ci/docs/github/activation/ for current activation instructions. Never send a password or license file in chat or commit it to the repository. Run manually only after checking quota and licensing. The APK artifact is for private testing; debug signatures may change across runners.

## On your headset

Enable Meta developer mode and use a supported APK sideloading method. Installation procedures depend on headset software version. Do not install source archives. Follow TEST_CHECKLIST.md before treating this as a working game; check XR startup, controller tracking, menu confirmation, avatar, NPC reset, balance, and comfort. No measured performance or compatibility is claimed.

## Build #15 diagnostic and compatibility update (2026-12-06)
The user-provided Unity Cloud Build #15 log checked out ddaa05e093acd0be694815c8c9f44413368e6c00. Unity 6000.0.66f2, OpenXR 1.14.1, ARM64/GLES3, asset import and Euphoria editor preflight passed; the user reported downloading the APK. The supplied log ends with successful postbuild steps, not a complete device test.
- Lines 33–37 and 9548–9552: Ruby RVM PATH warning on Unity's managed runner. Lines 294/4323: LogAssemblyErrors profiler label (0 ms). Lines 1310–1562: cloud-injected editor DLL AssemblyUpdater diagnostics about ignored constructor/delegate references; not game C# compiler errors. NAS reconnect and telemetry rate-limit messages are managed-service diagnostics. No game code changes to suppress those messages.
- Lines 7300 and 7322: optional PoseControl/StickControl migration recommendations. Preserve working controller layouts and defer optional define changes until a separate tracking/input regression test; a pre-export define change alone cannot certify the recompiled package behavior.
- Line 7344: Vulkan-only Optimize Buffer Discards enabled despite the GLES3 renderer. Explicitly disable the Meta Quest serialized flag in Prepare; retain OpenGLES3 and verify the flag.
- Line 9145: libUnityOpenXR.so is not 16 KB-aligned. Pin stable OpenXR 1.15.1, whose release family includes the Android native plugin 16 KB page-size fix introduced in 1.15.0-pre.1. Keep XR Management 4.5.0 and Input System 1.11.2 unchanged.
Official notes: https://docs.unity.cn/Packages/com.unity.xr.openxr@1.15/changelog/CHANGELOG.html and https://developer.android.com/guide/practices/page-sizes
After this targeted upgrade, run a clean Unity Cloud Build with the same hook and settings. Check the resolved package version, OpenXR validation, APK generation, native-library alignment (ELF PT_LOAD and APK zip alignment as applicable), then test Quest startup, both controllers, grip/trigger, sticks, haptics, menu, and campaign combat. Keep the known-working #15 APK as a fallback. Do not claim the replacement APK is verified until this succeeds.

## APK reliability update — frontier redevelopment
The latest Western UI/animation work is on `redevelopment/frontier-town`, not main. To build it, choose that branch in Unity Build Automation, keep Unity 6000.0.66f2, project root, Android APK (not AAB), and Pre-Export Method `EuphoriaQuestBuild.PreExport`. Use one clean build; retain the previously working main APK until this revision is proven. Pre-export hooks run after C# compilation, so compile errors must be diagnosed from the first compiler error in the Unity log rather than from the hook. The updated pipeline restores project working directory after imports, accepts both known serialized Quest flag names, reports stages, verifies the ARM64 Unity/IL2CPP/OpenXR libraries and Android manifest/DEX in the exported archive, and removes invalid APKs. GitHub Actions additionally checks ZIP CRC and writes the exact commit and SHA256 beside the artifact. Strict mode is enabled for the manual GitHub build. No credentials or paid runs were initiated, and source regression success is not a Unity compilation or headset pass. For Cloud build failures share the first error and log context, not credentials.