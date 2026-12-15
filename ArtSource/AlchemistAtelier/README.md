# Alchemist Atelier — structural, fabric and motion refinement

The editable source is `AlchemistAtelier.blend`. Original references and earlier source checkpoints are preserved. Blender MCP was used on the open source; Unity MCP and the connected Unity editor installed and reviewed the results.

## Character changes

- Five asymmetric, curved, pointed bangs; a fuller crown and raised topknot.
- Strong upper lashes, larger irises and aligned catchlights; nose and lip accents.
- Tapered sleeves/bracers, bent elbows and relaxed finger poses.
- A raised belt, compression folds and separate back robe tails.
- Preserved packed surface UVs, face projection UVs, material-region UVs and normalized bone weights. A fourth UV channel stores fabric constraints.
- The skeleton now has 109 bones: the existing 76 plus 11 independent three-joint hair locks. Hair stiffness, damping and wind vary by lock.

## Actual fabric

Unity uses separate solid and native Cloth surfaces at all three detail levels: six skinned renderers, with two renderers per LOD. Only the visible exterior robe/apron surface is simulated. Hidden overlapping layers, shell backs and loose gold trim were removed from the simulation; embroidery is painted into the atlas instead. Waist pins, tethers, continuous collision, self collision and five animated body capsules constrain the fabric. The solver runs at 240 Hz; only the active LOD simulates. Teleports reset transform motion.

Rebuilding a mesh now recreates its Cloth component, which prevents stale particle topology from tearing a rebuilt garment. Mesh buffer updates explicitly rebuild their vertex streams. Main/medium/far fabric meshes contain 1,336 / 304 / 145 exported vertices.

The saved Blender scene `Alchemist fabric simulation` has an actual Cloth modifier, waist pins, an animated collision mesh, self collision and thickness applied after simulation. It has 1,219 geometric vertices and quality 18. `cloth_preview.py` resets this fitted lab for playback over frames 1–180. `QA/blender-cloth-check.png` shows its running-pose simulation.

## Shading and animation

The editable native Shader Graphs are `AnimeCharacter`, `AlchemistOutline` and `AlchemistEyeLens`, under `Assets/_Project/Shaders/Beauty/`. The surface has a two-step cel ramp, coral skin shadows, facial ink, a projected cheek light mask, face self-shadow suppression and a 0.0019 m inverted hull contour. Material-region UVs keep dark facial ink separate from the skin shading, avoiding atlas-induced patches.

`RefinedMotion.fbx` supplies 26 rebuilt Blender actions. Walk/run use anatomical foot targets, stance and swing phases, counter-rotation, hip compression and bent elbows. Jump, fall and landing use asymmetric airborne poses and landing compression. Existing contact paths inform complex actions; player impact and footstep events are retained, while NPC copies omit player events. The controller uses these clips, and imported foot contact speeds calibrate the locomotion tree. Grounded procedural foot contacts hold the sole on the contacted surface, including moving platforms. Playback also scales beyond the tree's 3.6 m/s sprint threshold.

## Validation on 2026-10-03

- 167/167 editor tests passed, including cloth constraints, LODs, UVs, scale, blend shapes, complete bone bindings and face-light override preservation.
- Both StyleCast gameplay tests passed, including player skeleton ownership and NPC/UI integration.
- The actual input-driven, 100-frame review captured 23 walking frames, 27 sprinting frames, four airborne samples, falling and landing. Every sampled native cloth particle was finite and bounded. Independent secondary joints stayed within the configured limits.
- All 26 action clips received a live pose-and-fabric sanity review, recorded in `QA/action-audit.json` and `QA/action-review.jpg`. This samples poses; it does not establish complete collision coverage throughout every action.
- A settled live clearance sample checked 949 free fabric particles against the leg anatomy: no particles exceeded the 5 mm penetration threshold.
- Front, face, back, closed eyelids and elder were captured with actual game sunlight and post-processing.
- The Windows build result is recorded in `QA/build-report.json`. The playable executable is `Builds/AlchemistAtelier/PrisonRealm.exe` at the project root.
- Protected previews restore the user's save and input preferences. Hash verification is performed after leaving Play Mode.

## Review and reproduction

`QA/character-review.jpg` compares front/face/back. `QA/walk-sprint-review.gif` records walking, sprinting, jumping and landing. Detailed measurements are in `refined-gait-audit.json`, `motion-audit.json`, `playmode-tests.json` and the project `ArtSource/Playtests/Tests-EditMode.xml`.

For the retained source, structural refinement applies once via `refine_structure.py`; `refine_motion.py` rebuilds the action library and `polish_surfaces.py` exports surface refinements. In Unity run `AlchemistGraphs.Create`, `StyleCastIntegration.Import`, `StyleCastIntegration.Install`, `AlchemistAnimation.RefineInstall`, then `AlchemistFabric.Install`. The fabric install must follow mesh installation. Installation uses editor APIs; serialized prefab and scene files are not hand edited.

This pass improves the MC substantially; it is not a finished commercial-quality Genshin character. NPC geometry still needs its own sculpt pass. Facial expressions beyond blinking, accessory attachment during extreme cloth deformation and sustained combat/terrain collision coverage remain further art and QA work. The retained normal map was baked from 38 isolated high/low source pairs before these latest silhouette adjustments; a final production bake should follow any further geometry changes.
