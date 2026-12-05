# v0.9.2 full-system verification
Status: source audit and new test harness implemented. Unity build, desktop smoke check execution and headset tests NOT yet performed.
## Automatic checks
- Run `python Tools/validate_source.py` for GUIDs, C# delimiter structure, binary mesh, build version and gym geometry.
- Unity build preparation runs EuphoriaBuildChecks.Run, validating the scene/resource assets and exercising same-leg vs mixed-leg grip bookkeeping on the actual rig component.
- In Unity desktop Play Mode, use Tools/Euphoria VR lab setup or open QuestLab and set Desktop Test on the lab, then click Run desktop smoke checks. This resets NPCs, temporarily changes blood quality if necessary, and logs PASS or FAIL. It requires at least 57/60 seconds of upright idle standing, then checks actual rig creation, grip registration, blood painting and cleanup, spawn/remove/reset and finite physics. It does not simulate actual headset inputs.
## Headset acceptance checks (all pending)
| System | Test |
|---|---|
| Build | Android ARM64 OpenXR build; install and launch; visible gym and character |
| Tracking | Both hands and head tracked; unplug/reconnect controllers; pause/resume |
| Locomotion | Walk all directions, wall slide, smooth/snap turn, recenter |
| Hand calibration | Separate pitch/yaw/roll for each hand, save/relaunch/reset |
| Hands | Grip, trigger, fist, pointing, collision, recovery from tracking jumps |
| Grabbing | Single hand, two hands same object, independent release, joint break, no unwanted regrab |
| Wrestling | Same-leg double grip weakens only captured leg; other leg active; release restores resistance; mixed legs and different bots never trigger |
| Balance | Stand 60 seconds, light/strong impact, fall, brace, get-up, no endless collapse or jitter |
| Blood | Impact stain, gravity flow, drips, pooled stains, quality Off/Balanced/High, clear and arena reset |
| Menus | A/X close, B/Y open, lasers, all buttons, height, no overlap, controller reconnect |
| Bots | Spawn up to three; remove; reset while holding; no blocked spawn or duplicate NPC |
| Time | A slow toggle, adjust speed, menu restores normal speed, focus loss restores normal |
| Map | Walls, ring, pads, props, mat, reset, bright visuals |
| Performance | Profile CPU/GPU/physics with one and three bots and High blood; 72 Hz target, not measured |
Do not mark a test passed until actually observed. Record Unity/Quest logs and build commit when failures occur.

## v0.9.2 additional acceptance gates
- Spawn one bot and observe 60 seconds without contact; then three bots for 60 seconds. No spontaneous falls or blood effects.
- Disable Standing Assist and compare native contact-driven balance; re-enable to verify recovery. Assist is deliberate gameplay tuning, not a biomechanical simulation.
- Push, grab and release; confirm the assist yields, then resumes when eligible. Verify double-leg compliance and downed recovery; no teleporting or rising during a grip.

## v0.9.3 spawn tool acceptance (runtime pending)
- Walk to table inside gym; device sits on top and can be grabbed by either hand.
- Trigger while holding, release and press again; one NPC per press, no spawn when unheld or in menu.
- Aim at foundation and both mats; preview matches actual foot placement. Aim at a high wall; bot appears inward and falls under gravity. Check corners, table, other props, other NPCs, player, and three-bot limit reject placement.
- Drop tool, recall, arena reset, focus loss, and switch hands; no duplicated tools or stuck trigger.

## v0.9.4 NPC regression checks (pending Unity)
- Compare sole clearance on floor and mats using both spawn methods; check no initial overlap.
- Verify recovery persists until stable stance or explicit abort; no automatic rise while grabbed.
- Verify no stepping off the only free support foot; check contact expiration after movement, reset and sleeping.
- Desktop smoke additionally checks stable stance following a disturbance and Recover Bots. It does not guarantee the impulse caused a fall.
