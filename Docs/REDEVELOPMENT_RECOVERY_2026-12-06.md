# Chapter I redevelopment recovery — 2026-12-06

This is a continuation checkpoint, not a replacement design or a new game.
Always inspect the live main HEAD before editing; preserve existing assets, scenes, GUIDs, mechanics and commits. Do not force-push or reset main. Save meaningful changes as small commits and verify the resulting CI for the exact revision.

## Recovered state

- v0.17.0, Android ARM64/OpenXR, standalone Quest 3/3S APK; startup TitleScreen -> ChapterOne, existing QuestLab remains available.
- Original recovered revision: 7769c944b06a0587f768185c8af9911b704a0cb5 (source CI #256 passed).
- Additional prior-work checkpoint: e69b7bc8f06e04691fe4e6683a1211571529003c (source CI #257 passed). This preserves actual approved architecture clearance tests, post-fight expanded town routes/purse recovery, and distance/quality-bounded horse LODs.
- New recovery fixes: e146e3a0215a80e20dd0347ca171f4307c654f07 (APK cleanup before preflight and on failed export; source CI #258 passed); 8c9725b923d88f93ccce07db0088f8e5007c90ba (smoothed horse awareness and cached blend weights on active LOD; source CI #259 passed); 9f522a6460cff017f7c5be5851a812f2907a1af5 (source regression guards for both fixes; check run #260).
- Google Drive search returned build links, not the original separate model archives. No additional local-only prior-chat files were recovered; do not assume they exist or claim approval for new substitutions.

## Saved approved transfers

- Tools/ApprovedArt/BayHorse.zip — SHA256 50456debedbfe9eeb677bc3b6670ef37827304c49db2c994be1da419dd8df844; 80,225 / 30,405 triangles, four material groups, nine deformation channels per group and LOD. Native editor bake, existing physical proxy, no riding/mounting system.
- Tools/ApprovedArt/WesternProps.zip — SHA256 a6acc9e40f030a3fb89097dd9ce5c00f123add5f1e955bd0838ee13917fccd22; 39 props, 28 shared textures.
- Tools/ApprovedArt/WesternEnvironments.zip — SHA256 6eb02f372eb8250f8a7b72aa0b943cd549d5866da011ffd425d34bf81c37fd6b; race camp, flashback town and coastal title; separate collision geometry.
- Original split actor packages: Rider, Clerk, Stranger, Deputy; 48 facial morphs and 84 source motion clips. Exact hashes and geometry counts are in Tools/validate_source.py.
- Preserve imported models and authored motions; no replacement by placeholder geometry in a shipping build. Do not modify original binary packages without explicit approval.

## Recovered creative and mechanical direction

One excellent, detailed chapter rather than many unfinished levels. 1890 Western environment with cinematic Steel Ball Run identity, grounded architecture, believable pedestrians, high-quality textures and shadows, living facial/turning/walking/combat animations, Quest performance and restrained unobtrusive HUD/dialogue. No voice acting requested. Maintain existing player body collision, hands/grab/physics, active ragdoll, balance/stepping, bracing, recovery, wound coverage, physical punches with forward drive and resistance to trivial knockdown, pause and checkpoint behavior.

Preserve the existing Chapter I (A Borrowed Future) flow: San Diego Beach registration, Sept 23 1890, indoor counter, physical pencil signature tracking on paper, $1,200 entry fee / $50 million prize, medal/badge, blackout and three-month flashback, different outfit, alley confrontation and physical fistfight, waist purse retrieval, deputy pursuit and escape. Preserve the expanded routes after the confrontation, not a premature bypass of the encounter. Do not replace authored sequences with generic menus or automated completion.

## Verification boundary / next acceptance gates

The exact asset checksum and offline structural/clearance checks are real, but they do not compile C# or execute Unity physics. Next: validate the clean latest revision with Unity 6000.0.66f2 Android import and build, run editor preflight and shader checks, export a fresh nonempty APK and associate it with its actual commit. Then play the complete sequence on Quest 3/3S: signing and release, head/body collisions, combat turns and punch drive, sustained balance and recovery, purse detachment and side-route recovery, escape, checkpoint/retry, UI/lighting/animation, frame rate and memory. Document observed defects separately from untested risks. Do not claim a polished release or a successful APK before those gates have evidence.

Run `python Tools/validate_source.py` and `python Tools/check_campaign_clearance.py` as available, with Unity compilation/device testing as separate gates. Keep this checkpoint updated or append a new dated one after future changes.
