# Jade Workshop — September 14, 2026

Thirteen original Blender models replace the machine placeholders: Furnace, Crusher, Mixer, Distiller, Condenser, Pill Press, Resource Extractor, Storage, Item Barrel, Qi Conduit, Splitter, Merger, and Alchemy Table. The source scene is `JadeWorkshop.blend`; `build_workshop.py` rebuilds the FBXs and the studio lineup.

The visual language uses glazed jade ceramic, bronze bindings, dark iron mechanisms, fitted wood, and rounded stone plinths. Each FBX uses metres and exports -Z forward / Y up. Static geometry is joined by machine; mechanical parts retain separate, deliberately placed pivots. Final models are approximately 6–24 thousand triangles each. UVs, smooth normals, bevels, shared materials, and importer compression are included.

## Editable materials

`Assets/_Project/Art/Shaders/Workshop/WorkshopSurface.shadergraph` and `WorkshopQi.shadergraph` are native URP Lit Shader Graphs, authored through the installed Shader Graph editor API. They expose glaze colour, pigment variation/scale, metallic, polish, emission, and production activity. The Qi graph pulses only the active contribution; dormant glow stays steady. Eight shared materials live under `Assets/_Project/Art/Materials/JadeWorkshop`. Spirit pipes use the same Qi and bronze materials while retaining their dynamic connection geometry.

`AgentScripts/WorkshopShaderGraphs.cs` recreates the graphs using Unity's graph serializer. Run its `Create` entry before `Materials`; wait for asset import to finish between commands. Existing material references and graph asset GUIDs are retained.

## Integration and animation

`AgentScripts/WorkshopIntegration.cs` imports the FBXs and rebuilds only their `WorkshopVisual` children. Root colliders, scripts, machine IDs, recipes, costs, and grid sizes are preserved. Original renderer components are disabled for reversibility. Item Barrel now has its own prefab instead of sharing Storage's visual. The shared obsolete ghost prefab is untouched: actual placement already derives its ghost from the real machine prefab.

`WorkshopMachineVisual` drives gears, paired rollers, mixer paddles, augers, a reciprocating press, and armillary rings. Motion freezes when production is starved, unpowered, blocked, or on standby. Connected passive distribution devices turn slowly. These are gameplay-driven transform animations, not baked FBX clips. Inset status lenses replace the floating prototype lamps. Working particles now rise vertically.

Placement registers a small grass exclusion area; demolition removes it and rebuilds only affected meadow chunks. The authored alchemy table also clears its footprint. This changes presentation only and writes no save data.

## Validation

### Build-mode hover addition

`Assets/_Project/Art/Shaders/Style/MachineHover.shadergraph` provides the build-mode jade edge glow and a faint surface wash. It uses only native Unlit Shader Graph nodes: Fresnel, time-based pulse, colour, alpha, and a small world-space normal offset. Edit the shared `Assets/_Project/Art/Materials/JadeWorkshop/M_BuildHover.mat` controls for colour, edge strength, surface wash, and offset. `AgentScripts/StyleGraphs.cs`, entry `CreateHover`, recreates this graph and material separately from the other style graphs.

`PlacementController` selects the visible machine under the crosshair in third person or under the pointer in Spirit Sense. World geometry blocks selection. Menus, pause, placement ghosts, and leaving build mode clear it. `MachineHoverVisual` adds temporary non-colliding render surfaces under each machine part, so gears follow their existing animation. It preserves the machine's shared materials and production property blocks, excludes particles/lines, and casts no extra shadows. The shared material is included through Resources; no prefab or save-data migration is required.

### Original workshop validation

- Live Unity import and shader validation: all 15 applicable MachineData prefab references use workshop materials; all authored mesh bounds fit the existing placement volumes.
- Actual prefabs exercised in protected Play Mode: six production machine types process; their mechanisms freeze on standby and loss of power.
- Extractor auger runs with a real vein and stops on full output. Qi rings run when connected and stop when disconnected.
- Pill Press build ghost has disabled colliders/behaviours; actual 90-degree placement grounds correctly and retains its production component.
- Grass footprint registrations are released when the preview machinery is destroyed.
- FactoryChainTests: 19/19 passed.
- Realm-generation regression passed across all five biome cases, including meadow mesh cleanup.
- Rendered and inspected the full set, working crusher, press, and the alchemy table in the actual hub. Preview captures are in `ArtSource/Playtests/Workshop-*.png`.
- Windows build: `Builds/JadeWorkshopSep14/PrisonRealm.exe`, succeeded in 117.69 seconds, 503,477,403 bytes, zero errors. Twelve existing warnings concern third-party shaders and the optional Runtime Pipeline configuration; neither new workshop graph produced warnings. The executable was built; gameplay checks ran in the live Editor.
- Final editor state: Universe open, clean, 34 roots, Play Mode stopped. Save SHA-256 remained `D3B4F44FBA660441A398CD77C1CE8650D69EC45610997163DA2E1CBBED604A11`.

The source was authored with background Blender 5.0.1; the user's open Blender document was not modified. User progress was protected throughout Play Mode checks.
