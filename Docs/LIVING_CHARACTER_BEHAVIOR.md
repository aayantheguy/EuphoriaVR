# Living characters — autonomous behavior pass

Main branch, registration-only campaign.

- Civilian attention, individual caution/curiosity, locomotion proportions, contextual breathing and facial tension. Local disturbances notify nearby NPCs with distance/visibility and a bounded ray budget; witnesses may hesitate or yield and return to their routine.
- Incoming hand prediction has a finite reaction delay and a chance of response. Protection uses observed contact height and side, with a stronger post-contact reaction. The clerk remains mission-protected.
- Walking uses individual foot spacing, cadence, acceleration lean, ground-normal alignment and swing-only foot roll; seated routine departure completes standing before moving.
- Non-fist contact may produce a light procedural flinch or a physical push. Normal grip converts the existing citizen using the pose-preserving handoff, without making them hostile. Hard punches may initiate a limited confrontation; town actors can cool down, recover and remain aware.
- Physical gaze, breathing and held-limb ownership; a free arm may brace against scenery while a different limb is held. Held limb drives are softened and the active grip remains authoritative. Strong scenery impacts feed procedural balance response, not a new authored clip.

## Runtime acceptance checklist (not yet executed)

1. Observe multiple citizens at first movement, uneven ground, passing, seated departure, turns and after a nearby disturbance. No foot penetration, persistent interruptions or route stalls.
2. Approach from behind/front, wave, lightly touch, push, grip a wrist/leg, release, then punch. Verify no fabricated damage for a normal grip, no duplicate actors or lost mesh, and local protective reactions.
3. Watch a disturbance from behind a wall versus nearby with line of sight. Verify bounded response and return to routine.
4. Hold one limb near a wall and verify the free hand can support without pinning the body or moving a held limb against the grip.
5. Recheck registration, desk, mission clerk, and no alley encounter.
6. Run the Unity Android build/preflight and test the above on Quest 3 and 3S using the existing CampaignPerformance diagnostics. Source checks alone do not prove visual quality, compilation, or device performance.

Tuning values are starting points chosen for the current metre-scale physics, 72 Hz fixed step, and Quest budget; they require device observation.
