# Alchemist garment fitting

Open AlchemistFitting.blend for the fitted rig, separate quad collar, shoulders and skirt lining, and three corrected body meshes. The original source is unchanged. The production character uses the six Player*SimV2 mesh assets on PrisonAlchemistVisual, sharing the existing material atlas, eye pass, contour and blink shape.

The Blender source is reproduced by running fit_garments.py once in a fresh copy of the original AlchemistAtelier.blend. Fitting.json contains the repaired strand weights in Blender space and the extra pattern pieces. Unity's split render vertices use reflected X and the four existing Spring_Coat chains. Cloth simulation stays on the separate fabric meshes. Keep the four panel roots pinned to the waist.

Locomotion.png shows samples of the Unity prefab in Idle, Walk and Run, with the animation graph and spring chains evaluated. It does not show real-time Cloth, IK on terrain or camera movement. Check the back hem, pouch, boots and apron at maximum stride, during a quick stop and on landing.
