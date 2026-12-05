# Euphoria VR v0.9.4 Quest controls

- Left stick: head-relative analog movement. Right stick: snap turn (disabled while holding objects).
- A: toggle slow motion. Settings cycles 20%, 35%, 65%. Opening settings or losing tracking restores normal time.
- X hold 0.8 seconds: return to spawn and face forward. Releases grabs.
- B/Y: open or close sandbox menu. A/X closes an open menu. Either trigger selects a pointed-at menu option.
- Grip: grab; keep grip held to acquire an object when entering reach; release grip to let go. Trigger curls index finger; grip curls other fingers.
- Hold both stick clicks 0.8 seconds: reset NPC and release grabs.
- Release each button or center each stick after closing menu or recovering tracking to rearm that control independently. Artificial walking is reduced during slow motion to limit hand lag.

Device tests required: confirm A toggle on/off at all speeds; B/Y open/close; trigger selection; X hold spawn; both stick reset; diagonal wall slide; grip acquire/release; headset focus loss resets slow motion and releases grabs. No headset test was performed by this source change.

Sandbox menu: Spawn Bot adds one NPC up to three total, Reset NPCs returns to one, Reset Arena clears floor stains and returns to one. First-launch muscle setting migrates to 82% once. Existing controls unchanged.

Options: snap/smooth turning (snap default), haptics, player body visibility, blood Off/Balanced/High (Balanced default), clear blood, remove last bot, restore defaults. Blood quality and comfort settings persist. Menu rays show the selection direction; trigger selects. Blood uses capped pooled world objects and gravity-driven skinned vertex flow. Test in headset before raising quality.

Hand calibration: B/Y > Options > Hand Angles. Select Left Hand or Right Hand; adjust pitch, yaw or roll in 15-degree increments; pitch/yaw limited to +/-60 degrees, roll +/-90 degrees. Changes are saved independently and previewed with non-colliding hands while the menu is open. Menu aiming still uses the raw controller pose. Reset Hands restores both to neutral. Thumbstick bindings are unchanged. Test on Quest.

Training gym replaces the former lab, with a central wrestling mat, open-entry practice ring, wall pads, benches and movable foam props. Existing controls and map bounds remain. Grips are independent; both hands can hold the same prop or NPC and share load. Release either grip independently. Physics limits release excessively stretched joints and release on tracking loss, reset or menu. NPC automatic rise waits until released. No headset performance or lifting behavior is verified.

Single-leg wrestling: two independent valid grips on the same NPC leg (thigh, shin or foot, including different segments) trigger temporary partial compliance. The captured leg keeps 32% of its normal joint-drive effort at full compliance and 22% of normal stance assistance. Other limbs remain active. No automatic takedown impulse or pose snapping. Release either grip to restore strength gradually; different legs or different NPCs do not trigger the mechanic. Verify single grip, same-leg double grip, mixed-leg grip, joint break, release, reset and tracking-loss cases in Unity/Quest.

0.9.0 stability: destroyed/broken grips must release before reacquiring; captured-leg support and recovery use the free foot; strength reaches exact default after release; bot reset/spawn checks multiple clear locations; controller reconnection requires trigger release; turning re-arms after releasing a held turn stick; height offset saves and restores after valid tracking; blood quality caps apply immediately. Test both hands on same leg, different legs and different bots, release, reset, controller reconnect, menu and slow motion. No Unity compile or Quest runtime validation performed.

0.9.1 audit: actual physical hand collisions notify balance reflexes without applying a second impulse; saved height survives early menu closure; blood flow caps apply after quality changes; build preflight checks required assets and grip bookkeeping. Desktop smoke button is destructive to the test scene and intended for editor-only testing. See TEST_CHECKLIST.md.

0.9.2: Sandbox > NPC Physics: standing assist (default on), automatic recovery, recover bots, muscle strength. Standing assist is bounded force-based gameplay assistance and disengages during grabs, strong impacts and loss of near-ground support. Recover Bots clears distress and requests procedural recovery; no teleport. Flat foot colliders replace rounded capsules. Desktop smoke check now observes 60 seconds of idle standing before other checks. Runtime not yet verified.

Spawn tool: dedicated table at (4.35, 0, -2.65), about 5.1 m diagonally right/behind player origin. Grip its handle, aim, and squeeze index trigger once. Green wire box = valid; red = blocked or bot limit. Ground hits use surface height plus sole clearance; wall hits place the bot inward with feet at the hit height (or just above ground if low). Static gym floors and walls only; no spawning through other colliders. Three bots max. Recall via NPC Physics, or reset arena. Tool is a non-weapon sandbox device; no projectile or damage action.

0.9.4: persistent recovery until upright, flat reference soles, shared ground-relative spawn/ankle constants, stale contact expiry, prevent stepping off sole free support, limited joint separation correction and distributed stance assistance. NPC Physics shows bot state. Runtime pending.
