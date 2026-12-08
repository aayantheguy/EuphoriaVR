# Frontier graphical detail — map only

## What changed

- Ten separate, deterministic environment material profiles (albedo and packed relief/roughness/AO): timber, painted boards, brick, stone, metal, shingle roofing, canvas, dry earth, compacted dirt and damp ground. Build-time 512/1024 px textures, mipmaps, Android ASTC compression. The existing WesternMaterials bank and ink character shaders are unchanged.
- Map materials are cloned by shared source/profile/edge class. Approved props retain their original albedo, UVs and normal maps; they receive bounded weathering and contour accents. Characters, horses, physical rigs and the title scene are excluded.
- Selected cube architectural frames use world-width antialiased face-border ink, not a fullscreen postprocess or a second geometry pass. Thin near-black strokes fade between 12 and 32 metres; broad walls, terrain and foliage are not outlined.
- Dirt/weather variation is anchored to world coordinates, not camera movement. Threshold wear stamps conform to actual static floor/porch collision and are grouped into local meshes; no new colliders or per-frame stamping.
- Fixed layout version validation to accept the version-2 layout from the prior map commit; the previous loader only accepted version 1.

## Verification needed in Unity/Quest

Run Prepare Quest Build (the map texture baker and shader preflight are wired in). Verify the actual baked map material imports, stereo shader compilation, texture clarity on near/far geometry, ink thickness from close and distant viewing angles, no unexpected UV borders or flicker, decal alignment, and frame performance. Compare character meshes and materials before/after; no character source or texture asset changes in this update. Validate registration and free exploration. GitHub source checks are not Unity gameplay testing. The exact visual intensity and texture scales are initial artistic choices.
