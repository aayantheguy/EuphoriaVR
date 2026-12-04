# V0.6.0 addendum
See README and TEST_CHECKLIST for latest behavior; historical notes below describe earlier versions.

# Project Euphoria VR — V0.5 Stability Update

Unity 6 source drop, not a full project or APK. Replace the existing Assets/EuphoriaVR folder rather than importing duplicate scripts. Back up your project first and preserve scene references.

## V0.5 changes
- Balance: support segment instead of ankle midpoint; planted foot targets, landing timeout, step retry delay, spacing and height checks, safer IK fallback, reset of transient balance data.
- Rig: selective collision between initially separated non-adjacent limbs; foot friction; mass-scaled joint drives; depenetration speed cap. No joint projection, prerecorded animations or kinematic foot snapping. Toggle selective self-collision off and reset if it causes instability.
- Punching: current tracking-frame sweep, tracking-loss and snap-turn rejection, grip release after re-enable, starting overlap rejection, nearest obstacle check, relative approach direction and haptic capability check. Assign Player Collision Root to your XR Origin, and exclude player layers from Contact Mask. Conservative overlap rejection may miss some contacts.
- Calibration: periodic suspension of new punch components during menu, valid tracking required for confirmation. Existing vertical offset behavior retained.
- Downed states: stronger posture/contact check, reset transient balance data, reject invalid impact values, detect other NPC collisions. Procedural guarding and shifting retained.
- Performance: reusable query buffers, rare full-query fallback for crowded terrain, conservative rejection of saturated punch buffers, stale foot-contact cleanup. No FPS benchmark.
- Desktop: supported feet, step count, capture error, self-collision toggle and editor setup shortcut.

## Quick test
In an empty Unity 6 3D scene, import Assets/EuphoriaVR, select Tools > Euphoria VR > Add Desktop Physics Lab, then press Play. Observe standing for 30 seconds, try the light/strong/side impulse buttons, preview downed, clear distress, disable/resume muscles, and reset. Compare selective collision on and off. Follow the XR setup below for Quest. Test tracking loss, height changes, snap turns, obstacle blocking and repeated contact in a clear play area.

Source delimiter and numerical spot checks passed; no compiler, Unity runtime or headset available. Joint stability, standing, stepping and rolling are not runtime validated. Solid VR hands, grabbing and automatic get-up remain unimplemented. No animations or medical injury model added. Previous documentation follows; V0.5 changes supersede any conflicting older details.

---
# Project Euphoria VR — V0.4 procedural downed-state prototype

Unity 6 (6000.x) C# source, not a compiled game or full Unity project. It has not been run in Unity or tested on a headset. Values are provisional gameplay tuning, not measurements of real-world impacts.

## V0.4 — distress and procedural ground behavior

Adds two scripts: EuphoriaCondition and EuphoriaImpactContact. EuphoriaRig automatically installs them while generating the existing 15-body rig. No scene references need to be added. All earlier XR calibration and punching code is unchanged.

- Abstract accumulated distress tracks recent gameplay contacts, with no real-world injury diagnosis or anatomy-specific damage rules. A short cooldown and strongest-contact selection reduce duplicate environmental collision events. The most recent significant affected body and its local contact point guide protective arm targets.
- Joint drive strength is reduced as distress accumulates. Once the configurable collapse threshold is reached, the controller stops upright assistance and recovery stepping, and attempts a weak buckling posture under gravity rather than forcing a canned fall.
- Near the floor, the existing IK solver recomputes curled leg targets, torso bend, and protective hand targets based on current physical transforms. Guard reach is limited by limb length. Alternating randomized low-effort torso/hip torque and lean generate occasional contact-dependent weight shifts; there is no guaranteed roll angle, body teleportation, or animation clip.
- The desktop panel includes distress and affected region readouts plus Preview downed state, Clear distress and Reset NPC buttons. Preview sets the fictional condition directly, without an impact. Reset NPC respawns the actor; Clear distress clears condition only and does not lift a fallen body.

### V0.4 validation checklist (requires Unity)
1. Import into a fresh Unity 6 project or replace all earlier EuphoriaVR scripts together. Start the desktop lab. Check Console for errors. Verify height menu and punch setup as before.
2. Use Preview downed state and inspect whether balance assistance stops, the legs buckle and the character settles on the floor. Watch for 20 seconds: observe guarding and occasional asymmetric weight shifts. Try different initial orientations and muscle strengths.
3. Reset. Test repeated desktop impulses and ordinary environmental collisions. Distress should accumulate only on qualifying new contacts, decrease after a quiet period while not incapacitated, and stay latched when incapacitated until explicitly cleared or respawned. Ordinary standing contact should not accumulate distress.
4. Confirm the hand goal follows the contacted body as it moves. Test that the limbs stay within joint limits and do not jitter. Adjust rig colliders, drive strength, friction and roll effort after observing actual physics.
5. Test Quest performance and ensure height calibration still disables punch sensing. Maintain a clear physical play space.

Limitations: not compiled or run in Unity here. The torque/IK targets are procedural approximations, not a verified full-body muscle solver. A large single floor collision may cause a fall without reaching the accumulated distress threshold. A full side-to-side roll is not guaranteed by the torque couple; ground friction and joint limits determine motion. The body-part colliders still ignore mutual collisions; protective hands may intersect the body and need further tuning. No anatomical fractures, gore, pain audio, automatic standing-up, physical VR grab/lift mechanics or APK in this release. The source does not yet constitute a complete Unity project.

## V0.3 — procedural active ragdoll

This version supersedes the V0.1 assisted standing controller described in the historical notes below. The original V0.2 height menu and punch scripts are retained. No animation clips, Animator, spawn-point spring or kinematic foot teleportation are used in the NPC. All poses are torque targets, not guaranteed body positions.

- Mass-weighted center of mass and velocity estimate; capture-point-inspired step selection and actual foot collision support.
- Runtime step timing and terrain-aware landing targets, two-link IK for leg joint drive targets, torso counter-lean and ground-supported pelvis/foot torque pairs.
- Impact-dependent arm reactions and bracing toward nearby surfaces; airborne and landing recovery states.
- No fixed punch magnitude forces a limp state; a fall emerges from dynamics. Manual disable/resume muscles remains.
- Desktop panel shows controller state and offers forward/side test impulses.

### V0.3 validation
Import into a Unity 6 3D project and run the desktop lab as below before VR integration. Let the NPC settle, test light then strong forward and side impulses, repeat with different strengths, observe foot contact and recovery, then try a low step/obstacle. Check whether it remains upright for 30 seconds, whether it can recover from a light impact, and whether hard impacts cause a natural fall. If unstable, tune the drives, ground friction, joint limits and balance parameters. Validate the target-rotation convention and actual gait on hardware; no Unity runtime is installed here.

Limitations: first controller implementation, not a validated dynamic walking solution. Support is approximated by foot contact and ankle positions rather than a complete support polygon. Step clearance is heuristic; no obstacle path planning, hand contact force control, autonomous stand-up from the floor, full body self-collision, or learned motor control. The equal/opposite pelvis and foot torque pair is a simplified balance actuator, not a biomechanical muscle model. Raycast support assumes static or slow-moving terrain. No claim of equivalence to proprietary Euphoria or verified frame rate.

## First test (no headset)
1. Create a Unity 6 3D project. Copy the included Assets/EuphoriaVR folder into its Assets folder.
2. Create an empty scene with a GameObject called Euphoria Lab; attach EuphoriaLab. Keep Desktop Test and Create Floor enabled. Delete the default Main Camera if you want the automatic camera framing (or frame the NPC at world 0,1,2 yourself).
3. Press Play. Try the light/strong impulse buttons, muscle slider, disable muscles and reset. In this mode buttons exercise the impact pipeline, not VR tracking.

## Quest integration
1. In Unity install XR Plug-in Management, OpenXR, XR Interaction Toolkit, and Input System. Use Android as target; enable OpenXR and the supported Meta Quest/Touch controller profile. Resolve OpenXR validation items. Install Android build support in Unity Hub.
2. Add a working action-based XR Origin with tracked left/right controllers and camera; configure tracking/input via XRI Starter Assets. Set initial origin on floor. Ensure player/controller layers are excluded from the punch Contact Mask, while NPC and environment remain included.
3. Disable Desktop Test on EuphoriaLab. Place an empty transform at each controller's fist center. Add EuphoriaPunch to each fist (or another dedicated object); assign Tracked Hand to the fist transform, Tracking Origin to the XR tracking-space parent, Hand Node to LeftHand/RightHand respectively. Require Grip uses the XR grip button; turn off only for diagnostics if necessary. Do not put the script on the XR Origin itself. No additional hand collider is needed for this swept sensor. Avoid scaling the tracking origin.
4. Test in a safe, clear play space. Hold grip, swing toward the NPC. Try slow contact, fast contact, glancing contact and stationary overlap. Check that locomotion alone doesn't register hits. Build and run on Quest after configuring Android and XR; this archive does not contain an APK.

## Historical V0.1 implementation (superseded where noted above)
- Procedural 15-body primitive mannequin, 14 limited configurable joints, joint strength slider, assisted upright pelvis and limp state.
- Per-hand contact sweep, grip gating, tracked motion velocity, capped impulse at the hit point, cooldown, overlap latch, and optional controller haptics.
- Desktop room, reset, two test impulses.

## Historical V0.1 limitations (see V0.3 notes above)
- Assisted upright posture uses a spring/torque near the starting position; no walking, recovery steps or get-up animation. Joint limits are approximate and self collisions are disabled to reduce instability. Primitive proportions are not a skinned model.
- Punching is a sweep/impulse sensor, not a solid force-feedback hand. No grabbing, NPC AI, locomotion setup, hit audio, or final VR UI is bundled. Sensor occlusion checks are basic; overlap fallback and XR sampling need headset testing. The desktop buttons do not test XR input.
- Test for jitter, missed contacts, repeated overlap, tunneling, and frame rate before adding more NPCs. Start with 72 Hz headset refresh and test performance; tune physics timestep and solver budgets on hardware. No performance target is verified.

Unity references: https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ConfigurableJoint.html and https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Physics.SphereCastAll.html

## V0.2 — Startup height calibration (VR)
This update adds a runtime world-space menu with controller pointing/trigger selection, live eye height, automatic NPC eye-line matching, +/- 5 cm adjustments, reset, and confirm. The NPC is unchanged; the camera and both tracked hands move together. No UI prefab, EventSystem, or new Unity package is required for this menu. It uses Unity XR device input, so the existing OpenXR controller profile must be configured.

### One-time XR hierarchy setup
In the XR Origin inspector request **Floor** tracking mode. Create an empty `Height Offset` child of the existing `Camera Offset` object (local position and rotation zero, scale one). Move the tracked camera and both controller branches underneath `Height Offset`, preserving local poses. Keep the XR Origin's existing Camera Floor Offset Object assigned to `Camera Offset`, not the new child. Keep all ancestor scales at one. Example:

```
XR Origin                 (floorReference)
  Camera Offset           (existing XRI offset)
    Height Offset         (heightOffset, dedicated empty object)
      Main Camera         (headset)
      Left Controller     (leftController)
        Left Fist         (EuphoriaPunch)
      Right Controller    (rightController)
        Right Fist        (EuphoriaPunch)
```

Attach `EuphoriaHeightMenu` to XR Origin. Drag the five indicated transforms into the matching fields. Set each EuphoriaPunch's Tracking Origin to `Height Offset`. Optionally add locomotion and other gameplay behaviours to Suspend While Open (do not add tracked pose drivers or the height menu). Set EuphoriaLab Desktop Test off. This menu is not shown by the separate desktop physics test. In the current room NPC feet are slightly above the floor; the nominal design eye line is 1.68 m above the NPC feet. You may tune Target Eye Height to 1.70 m for exact room alignment or change it for a different character. The primitive rig has no modeled eyes.

### Controls
The menu opens automatically at startup when headset tracking has stabilized. Stand (or sit) in a comfortable normal playing posture and aim either controller at a label; the pointed-at label highlights. Pull the index trigger to select. Auto Match computes target eye height minus the current unadjusted tracked eye height. Use +/- to adjust further, Reset to remove the offset, Confirm to enter the existing physics sandbox. B (right) or Y (left) reopens the menu. Punch scripts are disabled while the menu is open, then their previous enabled states are restored; optional locomotion can be disabled through the inspector list. Height is fixed after confirming, so crouching and standing still work normally. A new session starts uncalibrated; settings are not persisted. Offset is clamped to +/- 0.90 m by default.

### Verification checklist (run in Unity on Quest)
- At a tracked eye height of 1.40 m, Auto Match should apply +0.28 m for the default 1.68 m target. At 1.88 m, it should apply -0.20 m. Repeat Auto Match without moving: offset should not accumulate.
- Check that both hands follow every adjustment and NPC geometry does not move; confirm and crouch, then stand again. Check that punches resume without false impacts.
- Hold trigger on open, verify release/repress is required; test both controllers, reset, confirm, and reopen with B/Y.
- Test tracking loss and recovery. Verify the menu hides until head tracking returns. Verify optional suspended locomotion restores on confirm.
- This is a vertical offset, not proportional avatar scaling. Real and virtual floor reach can differ; the player body collider (if present) and physical boundary are not automatically recalibrated. Stay within your real clear play area. Do not reach for virtual floors or objects outside safe reach. If tracking origin is reset, reopen and recalibrate. No Unity or Quest runtime was available for validation.
