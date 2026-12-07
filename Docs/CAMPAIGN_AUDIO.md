# Campaign audio — ordered integration list

| Order | Asset | Placement | Playback |
|---|---|---|---|
| 01 | 01_Startup_Menu.mp3 | Startup, title screen and its settings pages | Continuous loop; short crossfade at chapter entry; restart on return to title |
| 02 | 02_Chapter_One_Opening.mp3 | Immediately on starting a new Chapter I from the menu | One play only; 0.35 s crossfade from 01; natural end; no loop |

Track 01 is the exact user-converted stereo MP3 (320524 bytes, 44.1 kHz, approximately 14.89 s). SHA-256: cb688fec6c7d042abac5f727f80ef4d20ce6976d1c7a5db60bdb90cbd99115a3. Existing menu music and master volume settings retained; nonspatial stereo. Original procedural theme retained only as missing-asset fallback. No chapter music or voice lines changed. No added tracks. Unity import and audible loop seam need headset testing; no claim of gapless playback or new APK.

Track 02: extracted from the supplied MOV, encoded stereo MP3 at 44.1 kHz, 22.33 s, 463250 bytes. SHA-256: 77019d74b9f2b307180ae6d02337007fbffa9523d7f47fd7a0db2c32d4f18f87. Separate nonspatial source remains active through area loading; the old opening chord is suppressed while the new track is playing. Music and master volume remain adjustable. Chosen nominal crossfade is 350 ms at full music setting (shorter if gain is lower); fade steps use unscaled frame time and actual timing can vary with loading frame stalls. Fresh start only, not Continue, flashback replay or checkpoint restart. Return to menu, checkpoint reload or chapter end fades the opening cue out. No changes to subsequent score or voice cues. Unity audio import, audible transition and headset test pending.
