# Seated meditation and locomotion — 14 September 2026

Rebuilt `Meditate`, `Walk` and `Run` in `ArtSource/PrisonAlchemist/PrisonAlchemist.blend` and exported the Humanoid FBX into the existing character asset. Other actions, mesh materials and LODs are retained.

- Meditation: crossed legs, relaxed hands in the lap, four-second breathing loop; 0.65-second sit blend and 0.4-second return. The Blender export keeps the seated mesh above the floor.
- Levitation begins at Foundation Establishment (progression index 10), at approximately 0.35 m. Each subsequent sub-stage adds 0.015 m, capped at 0.65 m, with a small breathing bob. Only the Animator visual child moves; the player Rigidbody, capsule and camera anchor stay grounded. Cancellation, disabling the visual, death and respawn clear its offset.
- Walk/run: reachable planted ankle targets, heel-to-toe motion, swing clearance, hip compression and lateral weight transfer, torso counter-rotation and relaxed elbows. Blender export rejects unreachable planted contacts. The blend tree adjusts playback to the authored stance distance and the configured movement speeds.

Reproduction: use `add_action_clips.py -- export Meditate Walk Run`, then Unity's **Tools > Cultivation > Character > Apply Animation Clips Only**. `MeditationMovementReview.Import` invokes the same narrow setup.

Validation evidence is stored alongside this note: Humanoid pose sheets, live seated/hover screenshots, `live.txt`, and test result JSON. `../MeditationMovement-gait.csv` records actual walk, sprint, jump, land and stop input through the live player controller. The previews use `CharacterPlaytest`'s save guard, and the session test independently restores the save bytes.

Final regression results: 27 Animator tests, 11 player movement tests and one scene-based meditation/hover test passed (39 total). All exported planted gait contacts are reachable within 12 mm by the rig, without limb stretching. Humanoid preview samples are finite for all three clips.

This pass changes the existing character's animation and meditation presentation. Its stylized geometry and clothing topology are retained; deep folded poses still show the existing angular coat panels.
