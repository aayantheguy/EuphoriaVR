# Chapter I — A Borrowed Future (campaign development build)
  
This branch extends EuphoriaVR 0.9.4 rather than replacing its physics sandbox. The original main branch is not modified. Unity 6000.0.66f2, OpenXR 1.14.1. The campaign build uses a separate package ID (com.euphoria.prototypevr.campaign) and version 0.10.0 / 100 so it can coexist with the sandbox APK. This is uncompiled source, not a tested APK.

## Build
Use Unity Build Automation with branch `campaign/chapter-one`, Android / APK, project root, `EuphoriaQuestBuild.PreExport`. Remove any explicit QuestLab scene override or set Assets/Scenes/ChapterOne.unity. The hook sets ChapterOne as the startup scene and retains QuestLab as a secondary scene. Run Tools > Euphoria VR > Run build checks in the editor. Verify OpenXR validation before exporting. A new package may need a new signing configuration.

## Gameplay implemented in source
- Main/pause/settings menu, chapter replay, height calibration and comfort controls. A toggles slow motion, B/Y opens menu, left stick moves, left stick click while moving sprints, right stick turns. Both stick clicks held reset checkpoint; long X recenters without returning to the old gym.
- Registration area: approach clerk, grip pencil with either hand, physically trace on the secured document, then release pencil after writing. The graphite texture uses local paper coordinates, separated strokes, tip contact gating, scratch audio and haptics.
- Walk away to trigger black fade and THREE MONTHS EARLIER.
- Alley confrontation: the existing simulated Euphoria rig receives arm targets, guards, recovery steps and limited pursuit; full physics contacts and existing hand grabbing remain in use.
- Physical bag starts attached to opponent pelvis. Grasp and pull to detach. Mission advances only after actual possession and opponent incapacitation. Release near right hip to attach to belt; grip to retrieve. Out-of-bounds bag is restored to accessible ground.
- Two deputies approach from behind the player after retrieval, with staged audio, impact particles, proximity/exposure health and exit objective. Completion requires carrying or belting the bag. Checkpoint recreates the area and all mission objects.
- Continuous existing skin is also driven by first-person IK, with head and hand triangles masked. Period palette changes by area; original physical hand colliders remain.
- Graphics profiles: 2x/4x MSAA, attempted viewport scaling, runtime FPS/CPU/GPU timing if reported by runtime. Static geometry combines by material and six-metre sectors. Dynamic actors/props remain separate. ASTC build target for imported assets; generated textures are still RGBA at runtime.

## Static checks performed
Read back 15 changed gameplay C# scripts; lexical delimiter balance passed. Seven source integration checks passed (XR bootstrap, paper coordinates, purse possession, checkpoint rebuild, active balance, avatar skin, runtime diagnostics). Read back 18 scene/build/shader/meta files; 12 metadata GUIDs were well-formed and unique among the new assets. Scene ordering, scene GUID, ARM64/ASTC/single-pass configuration, stereo shader markers and editor paper coordinate test wiring verified. These are not C# compilation, Unity import or play-mode tests. An attempted whole-repository check could not run because the tool call limit was reached. The execution environment has no Unity or dotnet executable and could not resolve github.com for a local clone.

## Release-blocking work
- No editor import, shader compile, Android APK, live XR tracking or device profiling has been performed.
- Art is intentionally original procedural fallback geometry plus the existing continuous human mesh; not finished production art. No licensed photoreal human meshes, facial animation, horse rigs, hand-sculpted assets, authored normal maps, real baked lighting, or voice performances. NPC/crowd motion and gunfire sequence are simplified. The runtime-generated scenes do not have baked lightmaps or authored occlusion data.
- The first-person skinned model may require retargeting, proportion tuning and verification of arm/hand alignment. Do not claim it is visually polished before headset review.
- The opponent arm-target attack, belt socket, pencil grip stiffness/contact tolerances, registration readability, fight difficulty and deputy exposure tuning all need in-headset playtests.
- The project has no automatic hardware benchmark in this environment. The monitor only reports runtime samples; unsupported CPU/GPU measurements appear as unavailable. Rendering settings are starting points, not guaranteed performance.

## Quest research and acceptance targets
- Meta basic optimization workflow: https://developers.meta.com/vr/documentation/unity/po-perf-opt-mobile/
- Meta testing and performance: https://developers.meta.com/vr/documentation/unity/unity-perf/
- Meta runtime performance settings: https://developers.meta.com/vr/documentation/unity/unity-sample-performance-settings/
- Meta rendering: https://developers.meta.com/vr/documentation/unity/unity-rendering/
  
At 72 Hz each frame has 13.89 ms, at 90 Hz 11.11 ms. Start with sustained 72 Hz, target 90 Hz only if verified with frame-time headroom on both devices. Capture CPU and GPU timing, dropped frames, thermal throttling, and draw-call/triangle counts over a representative sustained session. Evaluate fixed foveated rendering through the installed OpenXR feature set before enabling it; no unsupported package API assumed. Prefer authored lightmaps, compressed imported textures and LODs over indiscriminate realtime lights or post effects.

## Required manual QA matrix
| Area | Pass criteria |
|---|---|
| XR startup | Floor/device tracking, seated and standing calibration, both controller poses, no black/stuck menu |
| Registration | Both hands; drop pencil; lift and separate strokes; no marks while hovering; resume after pause; stamp only after actual writing and release |
| Transition | Stable head, title readable both eyes, audio fade, tracking loss/recovery, no sandbox reset |
| Fight | Soft touches do not collapse opponent; impacts, guard, pursuit, braces, get-up, two-hand grabs; no detached joints, explosive forces or player camera motion |
| Purse | Early grab cannot bypass fight; detach by pulling; both hands; drop, regrab, belt, restore out-of-bounds; exit without bag blocked |
| Escape | Deputies appear at a distance; cover and timing feel fair; sprint/turn; failure resets correct checkpoint; successful completion/replay |
| UI | Main, pause, settings, height, volume, graphics and replay; no overlaps at different calibrated heights |
| Performance | Both Quest 3 and Quest 3S, 72 Hz sustained; assess 90 Hz, MSAA, memory, thermal behavior, garbage collection, physics frame timing |
| Art | Inspect desk, floor, signage, meshes, outfit and hand seams at VR viewing distance; replace fallback assets before release |
