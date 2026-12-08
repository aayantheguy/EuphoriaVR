# Animation ownership and transition quality — main

## Current pipeline

The project uses custom sampled motion banks and procedural constraints, not Unity Animator blend-tree controllers or imported root-motion playback. Civilian route movement is the sole root owner and foot IK owns planted legs. Dialogue/gesture references affect upper-body targets; physical actors use joint drives, not transform animation. The source motion bank is sampled once per pose and interrupted crossfades start from the actual previously blended output.

## Handoff

On civilian contact: capture pose and recent measured movement before disabling the kinematic owner; transfer the existing skinned mesh and facial state; reconstruct joint-compatible world rotations parent-first; align connected anchors; derive the child's linear velocity from the parent's anchor velocity and its own angular velocity; seed joint targets from the actual pose. The collision impulse already resolved against the retired proxy is transferred once within a bounded limit. No re-freezing the new physical actor. Manual limp-to-active recovery ramps drive strength from 20%; kinematic-to-active starts at 42%. Existing assisted recovery remains contact-gated.

## Fixed-step order

- Condition queues and resolves preceding contact distress before behavior.
- Foot/hand support refresh precedes combat intent.
- Combat intent precedes balance/IK targets.
- Rig drive tuning occurs after balance targets, in the same fixed tick.
- Civilian pose generation runs before facial visual updates.
- Scaled fixed step remains configured by the Quest player; no new global frame rate or time scale ownership.

Motor targets use a joint-local twist/swing constraint, damped target interpolation and an angular slew bound. Per-limb bend planes carry continuity through near-singular positions. Foot lift and horizontal progression use continuous endpoint envelopes. Distant civilian route integration is bounded and lower frequency; distant physical town actors use reduced solver quality with hysteresis, restoring priority for nearby, grabbed, striking, guarding or recovering actors. No physics simulation is skipped for a dynamic rig.

## Runtime acceptance (requires Unity and a device)

1. Walk, stop, turn, talk and turn while near terrain edges; feet must not drift or twist abruptly. Compare multiple movement speeds and slow motion.
2. Make contact while a civilian is walking, turning or mid-step; appearance and position should remain continuous, no duplicate renderer, no kinematic freeze, no joint anchor jump.
3. Verify weak/strong impacts, asymmetric guard, furniture support, grabs and release, then recover from prone and supine positions. Full limp has zero drive; resume should ramp without resetting to standing.
4. Check at least 5 active physical civilians and the complete ambient town on Quest 3 and 3S. Record frame interval, CPU/GPU time and missed frame budgets using CampaignPerformance. Check distant quality hysteresis and restore close interaction quality.
5. Confirm registration-only progression, continuous soundtrack and no automatic alley sequence.

Source regression checks and editor preflight mathematical assertions are not a substitute for Unity compilation or headset performance measurements.
