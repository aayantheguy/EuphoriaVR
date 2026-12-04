# Euphoria VR 0.8.0 — Hands, Skin & Sandbox Quality of Life

Read **UPGRADE_v080.md** first. This is Unity source, NOT an APK. Unity 6000.0.66f2 and OpenXR 1.14.1 remain pinned. The Unity editor and Quest hardware were not available to compile or test this release. Older notes below are historical, not the current controls.

## Current controls
- Grip (either hand): close middle/ring/little fingers and attempt a nearby physical grab. Release grip to release objects.
- Index trigger: curl index finger; grip without trigger points the index finger. Grip + trigger closes a fist when fingers are unobstructed. Thumb follows a blended curl. Controller-free finger tracking is not implemented.
- A (right): toggle slow motion; B/Y: open/recenter menu; menu selection uses index trigger; both thumbstick clicks held for 0.8 seconds reset NPC.
- Left thumbstick moves, right thumbstick snap-turns. Settings page is accessible from height calibration; it can reset the arena and adjust muscle strength, get-up, slow-motion speed, movement speed and snap angle.
- Calibrate on startup. Use a clear physical play area. Do not try to lean on virtual objects; virtual collision cannot stop real-world motion.

## Phone-only source upload
1. Create a private GitHub repository with a README. Download the supplied EuphoriaVR_QuestProject_v061.zip.
2. Open the repository's Code > Codespaces > Create codespace. In the browser IDE upload the zip to the repository root (Explorer upload or drag/drop). In the terminal run:
   ```sh
   unzip -o EuphoriaVR_QuestProject_v061.zip
   rm EuphoriaVR_QuestProject_v061.zip
   git add .
   git commit -m "Add Euphoria VR Quest project"
   git push
   ```
   The ZIP is flat: Assets, Packages, ProjectSettings must be directly at repository root. Codespaces usage may be metered; stop it after committing.
3. Open Unity Cloud Dashboard > create project > Build Automation > Configurations. Connect the GitHub repository and main branch. Select Android, project subdirectory empty, editor 6000.0.66f2 if available. Select APK rather than AAB; debug signing for private testing if available. In Advanced Settings set Pre-Export Method to `EuphoriaQuestBuild.PreExport`; select `Assets/Scenes/QuestLab.unity` if a scene override is required. Save and manually start build. Check price/quota first.
4. If build fails, inspect the first actual error and share the log. The hook generates XR settings and enables Android OpenXR, Quest and Touch profiles. It is not runtime-validated and may require adjustment if the build service or package APIs differ. Do not distribute until XR initialization and gameplay are tested.
5. Download the successful signed APK to the headset and install with a supported sideloading method and developer mode. Do not install the source zip.

## Local editor alternative
Open the project in Unity with Android Build Support. Switch to Android; run Tools > Euphoria VR > Prepare Quest Build. Check XR Plug-in Management and OpenXR project validation, confirm input system enabled, restart editor if requested. Build the QuestLab scene as APK. Use debug signing only for private testing.

## Prototype controls (untested)
Startup height calibration: point controller at text and pull index trigger. Auto Match then Confirm. B/Y reopens. Hold grip to enable velocity-based punches. Left stick moves, right stick horizontal snap turn. The hands are tracked visuals and swept contact sensors, not solid grab hands. The lab contains one procedural mannequin; no animation clips, get-up system, or grabbing. Keep a clear physical play area; height offsets do not match physical floor reach, locomotion is not collider-constrained, and no performance or tracking compatibility is guaranteed. Stop if uncomfortable. Hold both thumbstick clicks for 0.8 seconds to reset the NPC. Reopen height calibration with B/Y; press again while open to recenter the menu.

## V0.5.2 protective reflexes
Incoming tracked fists can trigger a short, front-facing anticipatory guard when the projected sweep sees the NPC before an obstacle. Actual contact applies the existing impulse and a brief compliant torso target, followed by reach-limited arm guarding. Severe balance loss takes priority. No animation clips. Timings and reach are experimental; no Unity build or headset testing performed.

## V0.6.0 changes and caveats
- Softens torso/arm joint drives during the transient recoil window, smooths joint target changes, adds asymmetric knee flexion limits, and makes the bracing IK target the nearby surface rather than always extending to full reach.
- Wider approximate support footprint, alternating forward/back recovery steps, slope-aware foot orientation, and capped equal/opposite stance leg forces applied only on actual foot contact. These forces approximate muscle action; no pelvis-to-world spring or motion clips.
- Punch sweeps use elapsed time between distinct controller pose samples; reject invalid tracking, long gaps, focus loss, and tracking jumps. Blend contact normal with relative approach direction. Collision distress uses the normal impact speed rather than sliding speed.
- Layer 8 is reserved for NPC colliders. Terrain rays exclude NPCs and fail closed if their reusable buffer saturates. Mixed continuous/speculative collision detection, cached drive weights, balanced 12/4 solver iterations, optional 16/6 desktop test profile.
- Android runtime uses 72 Hz physics target (not display refresh), 2x MSAA, one pixel light, no realtime shadows/reflection probe updates and a capped physics catch-up window. These are conservative unprofiled defaults; verify stability and headset refresh before distribution.
- Height calibration matches the nominal 1.68 m eye line, throttles readout updates and uses registered punch components. Added reset gesture and short artificial movement clearance sweep. Not a full player collider and cannot prevent physical room-scale clipping.
- Version code 61, same Android package identifier; APK signing must match any previous installed build.

## Before distributing
See TEST_CHECKLIST.md. No Unity compilation, Android build, gameplay or Quest timing measurements were available. No native APK is included. Automatic full-body get-up, solid physical hands/grabbing, and production assets remain pending.

## V0.6.1 full-body player
The player now has a generated torso, pelvis, two arms, two legs and shoes. The existing tracked hands remain the punch sensors; no duplicate fist visuals. Head geometry is hidden in first person. The body follows headset heading, uses analytical two-bone IK for arms and knees, inferred hip height, alternating procedural foot placement on the flat lab floor, crouch response, and resets after calibration, snap-turns or tracking loss. The player visual parts have no colliders, do not add rigidbodies, and reuse built-in primitive meshes. Extreme reach may still show gaps and three-point tracking cannot know actual leg or elbow positions. This is a visual avatar, not a simulated player ragdoll, and it does not add grabbing.
An optional EuphoriaRigVisualBinding component can copy pose rotations from explicitly mapped physics or player segments to fitted imported skeleton bones; bind in matching initial pose, copy position at pelvis as needed, and disable original primitive renderers only after verifying the fit. It is not automatic humanoid retargeting. Different proportions require fitted colliders and balance retuning. No human mesh is included.
Other fixes: reject nonfinite/invalid XR poses, clear reset/snap-turn state on loss of tracking, require a current head pose before calibration, avoid global punch scan when registered components exist, guard NPC reset against missing lab. No Unity or Quest compile/playtest.
If you uploaded the zip through GitHub web instead of Codespaces, commit it first, then run git pull --ff-only in Codespaces before unzip. Stop Codespaces once git push succeeds.
