# Building Euphoria VR on Quest 3 / 3S

Current source revision is v0.16.0. Build from the latest main commit. Source checks do not substitute for Unity compilation or a Quest headset test.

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
