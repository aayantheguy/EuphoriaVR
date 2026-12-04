# V0.6.0 verification checklist

All runtime tests below are **pending**. Use the Desktop lab for basic comparisons and repeat on both Quest models where possible.

| Test | Expected behavior |
|---|---|
| Build | Unity 6000.0.66f2 opens without compile errors; Android OpenXR validation passes; APK installs and launches |
| Standing | 60 seconds without unexplained collapse or growing jitter |
| Light impulse | Brief upper-body yield, limited steps if balance requires, smooth release |
| Side/strong impulse | Contact-driven recovery or fall; no repeated hopping or limb separation |
| Knee limits | Knees flex in correct direction; no gross sideways bends; adjust joint axes if necessary |
| Landing | Feet stay planted when supported; no unexplained bounce or hovering |
| Bracing | Hands attempt nearby reachable support; no teleportation or locking to scenery |
| Downed | No standing support forces, procedural guarding/weight shifting |
| Reset | Hold both thumbstick clicks; one replacement NPC per press; old colliders disabled |
| Tracking interruption | No hits during focus loss/recenter/calibration; release grip before resuming |
| Frame pacing | Profile CPU, GPU, physics and missed frames separately at headset refresh; 72 Hz budget ~13.9 ms; 90 Hz ~11.1 ms |
| Solver comparison | Compare 12/4 vs 16/6 on desktop, repeat on headset by changing defaults if needed |
| Height | Test seated, short and tall profiles; verify head/hands offset together |

The thresholds are QA targets, not measured results. Record first error from cloud build if unsuccessful.

## V0.6.1 body tests
- Look down: torso, thighs, shins and feet visible; no head clipping in normal standing.
- Bend arms, reach, crouch and stand: visual IK follows, tracked fists remain unchanged.
- Move and snap turn: foot placement updates, no persistent floating or extreme stretching.
- Lose controller tracking: affected arm disappears; punches suspended. Reconnect and release grip before striking.
- Lose headset tracking: body hides and height menu cannot confirm stale data.
- Compare NPC physics with and without player visuals: no new colliders or rigidbodies.
- Test short/tall calibration and real floor reach; body proportions are inferred, not measured.
