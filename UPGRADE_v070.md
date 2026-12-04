# Euphoria VR 0.7.0 — experimental arena update

Open in Unity 6000.0.66f2 with Android Build Support. Select Android, run Tools > Euphoria VR > Prepare Quest Build, then build APK (or use the existing cloud pre-export hook). This source archive is not an APK. No Unity executable or headset was available; compile, runtime and performance remain unverified.

## Quest controls
- Grip + swing: existing velocity-based punching. Trigger: hold/release physical grab independently per hand, NPC or dynamic prop. No finger tracking or guaranteed lift.
- A (right primary): toggle 35% slow motion. HMD pose remains live; restore normal time on menu, tracking loss or disabling player. Left stick: horizontal locomotion; right stick: snap turn (disabled during grab). Both stick clicks: NPC reset. B/Y: calibration menu/recenter. Grabs release on menu, tracking loss, reset or excessive separation.
- NPC automatically attempts to recover after quiet period, contact permitting. No animation clips, teleportation, or guaranteed stand-up; attempts time out and retry. Manual limp remains manual.
- A kinematic torso proxy pushes NPCs/props and sweeps artificial locomotion. Real tracked head is never forcibly moved; physical room-scale movement can still clip. No solid limbs or vertical stair locomotion yet.
- New original procedural mannequin appearance uses colored ellipsoid volumes attached to physics bones; NOT photorealistic, skinned or a scan. Optional external human rig binding remains available. First-person player remains prior inferred IK avatar.
- Arena: training mat, stairs and ramp for NPC/prop tests, landing guard rails, foam blocks, crates, bench, padded wall. Player artificial movement remains horizontal on ground level.

## Before distributing
1. Clean import, check Console errors and OpenXR validation. Build APK; verify headset launches and controllers track. Check material/shader inclusion and font legibility.
2. Verify menu opens at startup; confirm height and test all controls. Verify grabbing releases on tracking loss and resets. Test two hands on same limb, props and obstruction.
3. Test slow motion and normal time after headset sleep/menu. Check NPC recovery from back, side, prone and stairs; ensure no explosive forces. Test proxy wall/prop collision, physical movement versus artificial locomotion and reset.
4. Profile CPU/GPU/frame timing on Quest 3/3S; monitor body joints, dynamic props, draw calls and sustained thermal load. No performance guarantee. Existing Unity cloud instructions apply only after uploading these updated files to your repo.

Preview geometry JSON files describe the exact initial arena and mannequin volumes, external geometry renders are not Unity screenshots.
