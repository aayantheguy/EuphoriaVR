# Frontier atmosphere and full-map ink

Warm pale yellow-white sunlight shafts, clearer foreground air, subdued beige dust at distance, and strongly reduced indoor fog. The same distance fog response is used for the ground, decals and surface materials. The existing character meshes, texture assets and outline shader are unchanged; their atmospheric tint follows the world.

The map graphics pass applies ink contours to all eligible opaque environmental meshes, including vegetation and previously excluded architecture. Cube-face edges and a world-space inverted hull reinforce silhouettes; ground strips and grass use their own ink treatment, while continuous terrain avoids outlining mesh tile seams. Text, transparent weathering and lighting effects remain separate from opaque mesh outline rendering. No full-screen postprocess. Extra geometry pass increases GPU work; assess on Quest 3/3S before calling this final. No Unity shader compilation or actual headset test in the editing environment.

The pooled beam now tests actual authored openings against the sun direction and raycasts for exterior shadowing and interior obstructions. It is hidden if no nearby aperture transmits direct sunlight, and the existing particle budget is preserved. This is an inexpensive approximation to volumetric scattering, not a ray-marched volume.
