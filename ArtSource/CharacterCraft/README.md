# Character craft pass — 2 October 2026

The playable character, prison guards, cultivator casters, and elder now use the revised Blender cast. The existing player skeleton and avatar remain the animation source; the new meshes add 24 secondary bones for split coat panels, a sash, temple locks, and tied hair. The new cast keeps the original asset identities and save data.

## Editable art

- `CharacterCraft.blend`: separate character studio scene with the complete cast. Other open Blender scenes are preserved.
- `build_characters.py`: builds the revised faces, fitted tunics, layered hair, continuous boots, connected palms/fingers, and secondary skin weights in Blender; exports the three distance meshes per character. Knuckles blend across the original finger bones.
- `bake_contact_occlusion.py`: real Cycles contact-occlusion bake into the surface maps.
- `Before/`: first-pass asset backups.
- Game assets: `Assets/_Project/Art/Characters/StyleCast/` and `Assets/_Project/Prefabs/Characters/StyleCast/`.

UV0 contains packed surface islands, with padding and texture-edge dilation for mipmaps. UV1 retains semantic region information for further art work. Each character has 2048-pixel albedo, tangent-space detail normal, and surface-mask textures. Surface RGBA stores skin fill, metallic response, contact occlusion, and smoothness. The normal textures describe surface detail; they are not high-poly sculpt bakes. The native `AnimeCharacter.shadergraph` consumes these maps and retains combat hit-flash properties.

## Animation

`CharacterSecondaryMotion` runs length-preserving, damped spring chains after the authored animation. It constrains hair and cloth deflection, uses animated body capsules for approximate tip collision, and resets on teleports, long stalls, and distance transitions. It does not move the gameplay collision body. Distant actors stop secondary simulation and use reduced meshes.

`CharacterPosePolish` adds restrained acceleration/turn reactions and periodically deforms the eyelids with the Blink shape. Authored attack and action poses retain priority. NPC walk/run clip cadence now matches their movement thresholds.

The garment system is bone-driven secondary motion, not a full cloth solver. Capsule-tip constraints reduce penetration but do not guarantee that every cloth triangle stays clear during every possible combat pose. Medium and far meshes retain a static face silhouette without the close-up Blink deformation.

## Review and validation

`AgentScripts/CharacterCraftReview.cs` audits imported avatars, skin bindings, textures, and LODs; captures imported Unity poses and face portraits; and records actual walking/sprinting frames in a protected play session. Motion reports are in `QA/motion-audit.json`, portraits and pose captures in `QA/`, and live frames in `QA/Motion/`.

The three secondary-motion tests cover sprinting/turning stability, teleport and stalled-frame resets, pause behavior, and restoration of the rest pose. See `QA-edit-tests.json` for the complete editor test run. Existing StyleCast play tests check player-owned bone bindings, NPC dialogue, combat colour restoration, and death animation behavior.

All protected play reviews restore the user's existing save bytes. Build smoke tests also restore the save and check startup errors. A headless startup test does not measure rendered frame rate or certify graphics performance.

Final pass: 164/164 editor tests and both StyleCast live scene tests passed. The final movement review recorded 23 walking frames, 27 sprinting frames, and 24 secondary joints with bounded deflection. All four imported avatars are valid, with complete skin bindings and three distance meshes. The Windows build at `Builds/CharacterCraftOct02/PrisonRealm.exe` succeeded with zero errors; its 12 warnings concern the existing optional player pipeline configuration and vendor shaders. The protected 20-second startup smoke test reported no startup errors and restored the save byte for byte.

`unity-cast-review.jpg` compares all four characters using Unity-rendered images. `walk-sprint-review.gif` shows the real live movement capture with the recorded timing. `QA/build-summary.json` and `QA/windows-smoke.json` contain compact final build checks.
