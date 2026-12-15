# Exploration world — 1 October 2026

Universe now has two connected exploration loops extending beyond the Jade Outpost. The new trail network is approximately 1,425 metres long, across the western grove, northern rest point, eastern mining ridge and two lake basins. Existing courtyard architecture, factory terrain and progression gate remain in their authored positions.

## Play

From the outpost, follow the southern trail junction east to Jade Mirror Lake and Copper Ridge, or west toward Herbalist Grove and Willow Spring. The northern route connects the loops through Cloud Rest. Lanterns, engraved waystones and destination signs identify the routes. Discovery messages explain the resources available at each destination.

The extension contains 12 persistent ore nodes and 24 regrowing spirit-herb pickups. Two optional ridge patrols guard resource sites. Shelters offer recognizable rest points; a baked navigation mesh connects all four checked destinations to the outpost.

Walk into shallow water to wade. In deeper water the character floats and swims using normal movement input. Hold Jump to rise. Walk toward a gently sloping bank to return to dry ground. Buoyant cedar logs float beside the jetties. Water queries do not depend on the visual mesh or trigger callbacks; machines require dry ground beneath the entire sampled footprint. Generated minor realms use the same water physics.

## Art and implementation

- `ShoreProps.blend` and `build_shore_props.py` are the Blender source for the cedar jetty, cattails, engraved waystone and floating log. Exports are in `Assets/_Project/Models/WorldExpansion`. New imports retain Blender's original unit conversion and axis correction inside a separate gameplay root. The user's open Blender file is not modified.
- The original outpost terrain is preserved. The scene references `Assets/_Project/World/Exploration/ExplorationTerrain.asset`; the pre-expansion scene snapshot is `Universe-before.unity` beside this document.
- `AgentScripts/WorldExpansion.cs` reproduces the terrain, trails, props, landmarks, resource nodes and navigation in the live editor. Run `WorldExpansion.Apply` in Universe edit mode. It replaces only its own extension root and derives the terrain from the original outpost baseline.
- `LakeWater.shader` provides shallow/deep coloring from the authored terrain height map, animated surface normals and vertices, shore foam, fog, sun highlights and local movement rings. This water is an opaque stylized surface with Rigidbody buoyancy and character swimming, not a volumetric fluid simulation. Exposed colors and wave strength are editable in the two lake materials.
- Streamed grass excludes submerged terrain, trail surfaces, workshop footprints, jetties and rest shelters. Shoreline audio follows master/SFX volume and pauses with the game.

## Verification

Evidence is stored in `QA/`. The live save is backed up by the project's existing `CharacterPlaytest.SaveGuard` tooling during scene previews and restored after leaving Play Mode. Lifecycle and factory regression tests also preserve saves through their own setup/teardown routines.

Input-driven PlayMode tests require the Unity Game view to be focused. With the default Input System editor setting, keyboard and pointer events are routed away from the game when another editor panel has focus. Save the scene before running the suite so a save dialog does not steal that focus. A focused movement run passed all 14 tests, including the three new water cases.

Final automated results: **152/152 EditMode tests** and **87/87 unique PlayMode cases across the final runs**. The focused full run passed 83/87; its four traversal input failures passed when that fixture was rerun, with all ten traversal tests passing. The traversal fixture now temporarily allows background test input and restores the previous settings after each test. `play-summary.json` identifies the source report for every final case; the original run reports remain available.

Live checks also verified both trail approaches without jumping, stable swimming, a walkable bank exit, buoyant logs, and the existing factory: 37 machines retained their saved positions and 22 pipes remained connected. The final shoreline uses matching visual and physics boundaries; old terrain trees are excluded from both lake basins.

See `layout.txt`, `swim.txt`, `walking.txt`, `save-check.txt`, `edit-tests.json`, `play-summary.json` and the rendered world views for results. A full build and a standalone-player performance benchmark are separate work; editor measurements do not establish shipping frame rates.

