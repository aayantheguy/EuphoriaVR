# EUPHORIA VR — Geometry-first anime frontier art direction

## Non-negotiable visual rules
- Model features that alter silhouette, occlusion, parallax or interaction: lapped siding, window reveals, door leaves and hinges, roof edges, rails, beams, iron brackets and mounted fixtures.
- Use world-scale grain, roughness, packed normal/occlusion and color variation for microstructure only. Keep original cast materials unchanged.
- Ink silhouettes and structural edges, reduce ink on tiny surface features and fade distant edges. Preserve warm golden light and cool colored shade.
- Use a single directional soft-shadow light, real terrain receivers, static contact occlusion and bounded spatial interior fill. Do not darken the entire scene to imitate shadow.
- Keep visual relief separate from simplified collision; do not obstruct doors, windows, navigation, or registration anchors.

## Modular kit / district plan
| District | Real geometry | Texture and lighting |
|---|---|---|
| Registration | Recessed entry, carved casing, panelled counter, shelves and brass hardware | Cream plaster, walnut, paper, warm doorway light |
| Main street | Boardwalks, false-front cornices, brackets, layered roof edges, window sashes | Painted siding, worn wood, golden directional shade |
| Saloon and hotel | Balcony, railings, mullions, stairs, lantern cages | Red brick, dark timber, amber interior |
| Workshops and freight | Timber frames, masonry reveals, loading doors, workbench fixtures | Soot, iron, oil, worn boards |
| Residential | Lapped siding, porch trim, shutters, chimney caps | Sage, ochre, off-white, softer shade |
| Service lanes | Repair planks, stacked crates, gutters, drainage and wall-mounted fixtures | Damp dirt, weathered brick, restrained cooler shadows |
| Market and stables | Canvas supports, stalls, rails, feed troughs | Canvas, straw, leather and aged timber |

## Quest production constraints
- Keep one or a few combined meshes per material and local sector; preserve frustum culling. No separate rigidbody/collider for each board.
- Share materials and compressed mipmapped textures; use existing atlas import workflow. Use existing cheap fog, not full-screen raymarching.
- Keep moving props out of static batches. Limit active physics and animated objects by proximity.
- 72 Hz frame budget: 13.89 ms; optional 90 Hz: 11.11 ms. These are target budgets, not measured performance.
- Test headset frame pacing, CPU/GPU timings, draw calls, memory, thermal stability, and collision with NPCs and effects. Use representative interior/exterior walkthroughs and combat in the current frontier or lab.
- Do not reactivate the retired alley story sequence or move registration interaction anchors.

## This revision
Source changes: real lapped siding on eligible wooden wall panels, map ink pass includes the relief, ground shadow receiving, increased contact AO and adjusted balanced shadow range. Remaining district kit upgrades and full headset validation are not represented as complete.
