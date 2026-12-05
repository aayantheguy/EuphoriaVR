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


## 0.11.0 — anime art and active combat pass

This revision deliberately targets stylized Western anime, not photorealism. The campaign surface shader now uses softened light bands, warm highlights, cool shadows and a restrained rim. Environment materials opt in explicitly; player and opponent skinned surfaces and physical hands use the same look. The registration square and alley have revised palettes, painted procedural textures, graphic ground shades, façade trim, shutters, distant scenery and more expressive crowd faces and costumes. The character mesh remains the existing continuous procedural mesh; no new production-quality imported character asset is claimed.

Combat changes: grip alone grabs; grip plus trigger signals a fist and suppresses new grabs until grip release. A verified physical contact gates the punch response, with a per-hand cooldown and bounded game-feel assist, distress response, recoil, sound and haptics. The opponent alternates hands with a wind-up, extension, follow-through and guard recovery curve; only the active arm can register a hit, and impacts interrupt the sequence. Knee limits are tightened and leg IK uses a body-relative knee pole. Recovery progressively rolls, plants limbs and reduces hand support as the character rises; lift is reduced without support. The opponent turns with bounded torque rather than teleportation. Defeated opponent distress is latched for the rest of the encounter. Existing joint-driven motion remains in use.

Additional fixes: side façades now face the playable street; signs resized; pencil hand transfers break strokes; late OpenXR initialization reapplies render-scale settings; unfocused frames excluded from performance sampling; dialogue no longer depends on a narrow frame-time window. Main branch is unchanged. Pre-export build hook now sets 0.11.0 / 110.

### Validation and remaining release gates

GitHub readback of 17 changed implementation files: no delimiter mismatch detected and nine source-wiring checks passed (stereo macros, shader selection, punch call chain, grab separation, strike arm routing, defeated-state latch, knee/recovery paths, preflight curve assertions, version). The Unity pre-export assertions were added but not executed here. No Unity executable or Quest headset is available in this environment; no compiled build, shader import, render, gameplay playtest or measured FPS is claimed. The signed knee limit behavior, exact fist feel, hand tracking at high speeds, stand-up from front/back/side, NPC turning, all mission transitions, stereo rendering and device performance remain mandatory headset tests. Existing geometry is still procedural and real-time shadows remain disabled in favor of stylized inexpensive ground shadows.

Manual regression cases: grip-only vs fist, fist release/re-grab, slow and fast physical impacts, two hands striking in quick succession, strike interrupt during wind-up, attack from each arm, recovery on front/back/side and against a wall, single-leg grab and release, defeated opponent remaining down, pencil transfer/release, purse attachment/detachment and checkpoint resets, Quest tracking loss, paused/reopened headset, stereo and render profiles. Run Unity's Tools > Euphoria VR > Run build checks before exporting. Use the campaign/chapter-one branch and ChapterOne startup scene.


## 0.11.1 — atmosphere and contact shading

Added scene-specific distance/ground haze directly to the existing opaque material pass, reusing its view vector rather than allocating a screen-space texture or ray marching. The existing graphics presets control haze and approximate AO strength; registration uses warm dust and the alley uses a denser sunset tint. Grounded wood/brick materials receive a height-based occlusion approximation, with a shared soft-contact quad shader for building bases, stationary props and townspeople. These are artistic approximations, not physically simulated volumetric fog or full SSAO. Grain textures are shared per area by grain type to avoid redundant generation and uploads during scene construction and deputy spawning. Added contact shader resource preflight and version 0.11.1 / 111. Source readback of seven changed files found no delimiter mismatches; seven wiring/metadata checks passed. Unity compilation, stereo appearance, GPU timing and hitch profiling remain unverified. Test both areas on Quest 3/3S, cycle profiles, check nearby paper and props for visibility, verify floor haze and contact blending in both eyes, and capture CPU/GPU frame time during fights, scene transitions and deputy spawns. Main remains unchanged.


## 0.12.0 — failed-playtest rebuild (main)

Replaced the outdoor registration booth with a roofed, collidable race office, open entrance, counter, ledger, cabinet, seating and coastal camp surroundings. Signing is recognized inside the office and the flashback starts after leaving through the doorway. The registration office is grounded in SBR Chapter 1 (https://jojowiki.com/SBR_Chapter_1); the three-month flashback remains an original player story, not a canonical event. Removed most world text and made short dialogue captions optional.

Replaced coupled spring joints for the pencil and purse with lightweight tracked prop ownership and collision-free hand following while held. Dropped props return to normal rigidbody physics; the purse follows its mount until taken and can be stowed without a rigid joint. The purse is 75 g. The writing texture is smaller and contact tolerance is more forgiving. Explicit controller references replace hierarchy discovery (the old controller hierarchy lookup was not established as the root cause).

The stranger is now staged upright using authored kinematic bone targets, walks and strikes using bounded poses, and switches to physical simulation on a grab or confirmed player punch. Two-link elbow/knee pose generation keeps endpoints connected. Explicit fist overlap checks support contact with the kinematic player proxy. The recovery fallback blends from physical poses; its naturalness and collision behavior still require playtesting. Pursuit begins on taking the purse even if the stranger has not collapsed; deputies spawn behind the player, move toward them and turn to face them. Alley boundaries and exit street were revised. Civilians/deputies use the existing continuous human asset and connected animated limbs; primitive fallback remains if mesh load fails. No professional imported models, animation clips or handcrafted AAA art are claimed.

Validation: readback of 13 changed source files found no delimiter mismatches and passed 12 source-wiring checks. Binary mesh EH08 decoded and validated: 26,750 vertices, 15 bones, six submeshes, no invalid triangle indices. GitHub source regression workflow run 126 reported success at commit 429970a8aa6e18dc426dc9e48a47a7f62ad912c2. No Unity compile, rendering, or headset test performed here. Required runtime gates: doorway/counter navigation; pick up, write and drop pen; verify stranger standing on arrival; first punch and grab takeover; recovery on front/back/side; purse detach, carry, turn, stow and drop; deputy spawn and pursuit; checkpoint/reload; no text overlap; actual Quest frame-time report. Version 0.12.0/120, main, ChapterOne startup.


## 0.12.0 — Failed-playtest rebuild and lore direction

Source references (research, not copied assets):
- Steel Ball Run opening arc, Chapters 1–4: https://jojowiki.com/San_Diego_Beach_(Story_Arc)
- Starting location and camp: https://jojowiki.com/San_Diego_Beach
- Registration staff and rules: https://jojowiki.com/Steel_Ball_Run_Staff
- First stage and race rules: https://jojowiki.com/Steel_Ball_Run_(Race)
- Historical setting reference archive: https://sandiegohistory.org/gallery/
- Period clothing context: https://fashionhistory.fitnyc.edu/1890-1899/

Canon anchor: San Diego Beach, September 23, 1890, two days before the race start. Registration at an indoor counter, $1,200 entry fee, signature, commemorative medal and assigned rider number; September 25 at 10 AM race start. Use a small coastal camp with tents, horses, water troughs, stalls and the sheriff's office rather than an invented generic desert settlement. The race ends in New York; first stage 15 km and overall grand prize $50 million. The protagonist, assigned number B-637, June flashback, theft and pursuit are original fan-game choices; B-637 is a fictional assignment for this project, not claimed as verified unused canon number. No literal reproduction of manga art or dialogue. Medal and badge are visible desk props, not collectible inventory. No payment or horse inspection gameplay yet.

Rebuilt small mission prop handling (kinematic controller tracking while held, free rigidbody on release); physical hand force is disabled while these props are held, without changing heavy ragdoll grips. Purse uses lightweight mounting instead of a fixed joint; escape can trigger on actual purse possession. Opponent starts in a stable authored pose and uses connected limb targets for locomotion and attack, switches to physics on punch or grab, blends back after recovery. Deputies pursue in the alley with collision-aware movement and visible skinned models. Indoor registration, coastal camp, stable and alley expansions; shorter captions with toggle; real date cards. These are procedural models, not finished authored AAA art.

Release gates: verify an actual Unity clean build, then play entire registration and escape on Quest. Confirm pencil pickup, continuous writing and release; medal/badge visibility, doorway exit; stranger upright and interactive before fight, actual strike and grab handoff; purse possession triggers pursuit; deputies move and face player; exit completes; repeat checkpoint without duplicated objects. Check for hitches, skin deformation and caption legibility. No claim of runtime verification or measured performance.

## 0.13.0 — The Pacific title screen and soft sunlight

TitleScreen.unity is now the first build scene; the runtime director constructs a separate coastal title vista and swaps the world root for gameplay without replacing or moving the user's tracked camera. Menu: printed western plaque shader, gold borders, chapter journal, genuine saved checkpoint continue, new game confirmation, unlocked flashback replay, credits and exit, separated graphics/controls/audio/comfort pages, eased panel entry and hover feedback. Original synthesized western-inspired theme and menu cue, saved master/music volume. Loading cards and fades, not external artwork or recorded orchestral music. Chapter select exposes Chapter I and its unlocked flashback only; no fake playable future chapters.

Directional soft shadow receiving/casting added to the built-in render pipeline campaign shader using Unity AutoLight helpers. Balanced: medium shadow resolution, 11m distance, no cascades. Detail: high resolution, 18m distance, two cascades. Comfort: real-time shadow maps off; feathered contact shadows retained, including moving player and opponent. One directional light, exclude small props and large flat ground from casting, preserve caster mode when batching. Real headset timings are not available until the APK runs; source checks are not shader compilation or stereo visual validation.

References: https://docs.unity.com/en-us/engine/6000.0/manual/materials-and-shaders/shaders/writing-shaders-birp/built-in-shader-examples/receive-shadows and https://developers.meta.com/vr/documentation/unity/unity-mobile-performance-intro/ .

Release gates: verify clean Unity build, both-eye shadow correctness and menu text legibility, every button and subpage, first-run calibration, saved Continue after restarting app, locked and unlocked journal, music mute and persistence, loading fades and pause/resume, and Quest frame timing by graphics preset.
