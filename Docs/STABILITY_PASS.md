# Stability pass — Chapter I

Based on development head d07d70c. Fixed a concrete shader compile blocker: the four strike/reunion uniforms were accidentally part of the preceding line comment. Prevented uncontrolled movement/input while loading, made transition locks explicit, ensured chapter teardown restores timescale, guarded missing mission equipment and invalid pencil positions, prevented environmental fracture during initial settling and dormant wake, selected legal CCD before making fractured bodies kinematic, and hardened XR dialogue rearm against controller tracking loss. Existing StopVoice already cancels both lines and response choices; no independent second dialogue state was added.

Validation: source scripts are not C# or GLES shader compilation. Added a Unity editor smoke check for actual Rigidbody/Collider setup, environmental prop sleep/wake, hold ownership, compound colliders, and slot math, invoked by preflight. It is not yet executed in Unity in this environment. No actual APK or headset profiling. Manual workflow requires a configured Unity license; no automatic billed workflow is enabled. Use the redevelopment branch for Unity Cloud Build and the EuphoriaQuestBuild.PreExport hook. Do not merge to main until actual build and gameplay checks pass.


## Follow-up stability refinements (0.17.1 / Android code 171)
- Lost purse recovery checks 24 candidate floor positions across three rings, without moving legitimate dropped items. When there is no safe visible location, the objective requests moving to a clear spot. Missing required object components return to the checkpoint rather than trapping the chapter.
- Deputy spawning retries independently after a two-second delay and retains the surviving deputy rather than destroying and respawning the pair every frame.
- Editor smoke-check resources use edit-mode-safe cleanup; shader checks still need the Unity compiler.
- Save Benchmark exports a bounded local runtime diagnostics text alongside CSV and device data, even without headset frame samples. This is opt-in local file creation only; nothing is uploaded.

## Required actual build/playtest acceptance
1. Build the redevelopment branch in Unity 6000.0.66f2, Android ARM64 GLES3, OpenXR, with EuphoriaQuestBuild.PreExport; verify the exact commit and version on the artifact. Do not reuse an earlier APK.
2. Cold boot, calibrate height and reach the menu; toggle graphics and reopen settings, return from Quest sleep, confirm slow motion resets and hands rearm without spontaneous grabbing.
3. Enter registration; verify speech bubble, response selection, pencil presentation, handwriting, signing and the transition into the flashback. Reload during a response and ensure no stale UI.
4. Fight the old friend, confirm active balance and bracing, focus effect restoration on contact/pause, defeated purse unlock, insertion/retrieval and railway exit rejection when purse not stored. Drop purse normally, attempt near-boundary loss and verify recovery.
5. Test doors, window sash, drawer, bottle fracture, chair and two-handed table in both areas. Verify no initial shattering, grab joint release, no stuck debris and no persistent jitter.
6. Test checkpoint restart, menu return and repeated area reloads. Export benchmark and runtime diagnostics from the graphics menu; inspect warnings/errors and actual headset refresh/CPU/GPU timings. Comfort 72 Hz target is a budget target, not a measured performance claim.
