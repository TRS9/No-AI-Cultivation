# Spirit pipes — 15 September 2026

Replaced the straight primitive pipe with a swept jade tube, rounded bends, beveled bronze unions, dark gaskets and six fasteners at each machine connection. Expansion bands follow the length of the run. The mesh uses one renderer with three shared materials; its owned mesh is released when dismantled. Pick colliders follow the curved run and remain triggers.

Twelve machine prefabs now carry `MachinePipeSocket` markers aligned to the existing Blender socket/lens geometry. Chest and barrel seals serve as their connections. Endpoints account for model scaling and machine rotation. Custom machines without markers fall back to visible geometry bounds rather than oversized gameplay colliders. The routing checks the two endpoint housings, choosing a clear side route or an overhead connection for tight layouts; it is not a general obstacle-avoidance solver for every object in the world.

Preview, length limits, price and built geometry use the same rounded route. Saved pipes reconnect through the same path. Moving a machine updates the geometry while preserving the original paid cost/refund. Pipes sharing a socket share one union; if its first pipe is removed, another connected pipe takes over that fitting.

`QiFlow.shadergraph` uses native Shader Graph nodes and arc-length UVs. Transfer pulses drive the flowing bands; idle pipes retain a subtle jade glaze. The generator is `ArtSource/ShaderGraphGen/spirit_pipe_flow.py`; run the two extraction scripts first after a clean Temp folder. The main `gen.py` calls the new generator too.

Reapply socket markers and the material after a workshop prefab rebuild with `AgentScripts/SpiritPipeSetup.cs`, entry `SpiritPipeSetup.Apply`, in Edit Mode. Existing geometry, gameplay colliders, inventories and recipe logic are preserved.

Visual evidence: `Workshop.png`, `Socket-Closeup.png`, and `live.txt`. The protected preview inspects restored pipes and restores the user's save on exit. Factory regression results are in `factory-tests.json`.

Final validation: all 15 saved connections matched their socket positions and produced finite mesh geometry. The factory suite passed 21 cases; the additional shared-socket test initially placed its fixture outside build range, then passed after correcting that fixture (`shared-socket-test.json`). All 22 distinct checks passed, including transfers, save/load, pricing/refunds, rotated/moved sockets and mesh cleanup. No gameplay code change was needed for the fixture correction.
