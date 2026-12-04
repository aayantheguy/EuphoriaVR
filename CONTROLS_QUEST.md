# Euphoria VR v0.8.7 Quest controls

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
