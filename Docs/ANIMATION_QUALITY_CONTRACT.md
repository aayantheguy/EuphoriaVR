# EUPHORIC VR animation quality contract — 2026-12-06
## Design rules recovered from the project
- Quality over quantity: smooth, springy, grounded, human movement with weight transfer, anticipation, follow-through, subtle breathing and realistic variation. Reference BONELAB physical interactions and Euphoria-style behavioral response; do not claim equivalence.
- Keep authored clips as bounded targets for physical joint drives. Contacts, grabs, injuries, bracing, loss of balance, unconsciousness and recovery override authored motion. Never make impact reactions prerecorded or teleport a dynamic body.
- Protect planted soles, knee direction, terrain clearance, physical grip ownership and player tracking. No animation-driven root translation or arbitrary vertical bounce.
- Preserve the existing approved actor/prop/horse/environment packages, campaign, scenes, UI and user-approved design. Do not remove existing functionality to hide a defect.
- For every change, inspect affected paths, add regression checks, run source checks and review failures. Unity import/compile, APK and headset playtests are separate gates. Never label untested behavior as verified.
## This integration change
- Combat reference sampling now supplies bounded wrist, elbow, hip, upper-body and swing-leg hints to existing IK and torque targets. Guard/locomotion reference and single-strike phase are fed by opponent AI. Source motion releases immediately when contact/recoil/injury state makes blending unsafe.
- Each combo attack uses one authored single strike and one existing contact window. The previous repeated three-punch clip was not synchronized to physical hit events; the original clip remains preserved.
- Foot heading is retained in stance and interpolated during free swing, with terrain and step clearance unchanged. Recovery and reaction hints are limited to free hands; actual support is not displaced.
- Source checks added for integration and valid motion timing. These are structural checks, not visual or physics tests.
## Still required
Audit every archive clip name and role, ambient full-body performance and turn variety, facial quality, transition behavior, opponent strength and hand/foot collisions in Unity and Quest. The source clips remain intact; no new models, animations, or shipping APK claimed. Playtest turning 90/180 degrees, push/grab/release, single-leg capture, knockdown, recovery and both punch arms; compare frame timing and pose quality on Quest 3/3S. Revisit blend strength only after device evidence.
