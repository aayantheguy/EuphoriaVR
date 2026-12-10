# EUPHORIA VR — Quest release gate

Source regression success is not a Unity compilation or headset test. Before public distribution:

- Build the exact main revision with Unity 6000.0.66f2, Android ARM64 IL2CPP, OpenXR, using the existing Quest APK workflow or Unity Cloud Build. Retain logs, revision and APK checksum. Run editor preflight, inspect compiler errors and XR validation; no ignored build errors.
- Install on Quest 3 and Quest 3S. Test cold start, menu navigation, pause/resume, focus loss, controller reconnect, height calibration, signing with every pencil, medal 369 pickup and satchel storage, return to title, and chapter restart.
- Verify grab acquisition, release, one/two hand lifting, throws and collision against walls; verify fall protection, recovery and tracking under repeated impacts. Check sustained frame timing and thermal performance on device.
- Import the supplied eight sand footsteps and four completed punch recordings into their Resources folders. Confirm loaded clip counts, actual playback and no consecutive repeats. Replace the old clerk recording if it announces B-637.
- For public distribution, verify rights to all music, voices, sounds, fonts, art and third-party franchise names/imagery. Use an appropriate release signing key (never commit credentials), distribution configuration, version code and store-required materials; the manual CI APK uses debug signing and is for testing.
- Do not publish until the exact candidate passes these gates. Record defects and retest after each fix.
