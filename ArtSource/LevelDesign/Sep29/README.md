# Jade Outpost level pass — 2026-09-29

This pass turns the flat Universe opening area into an authored starting region for the cultivation factory loop. The player now approaches a visible jade-and-timber gate through a broad dirt route, branches into mining and workshop loops, climbs a shallow stone stair to the upper terrace, and reaches a scholar shelter that acts as a visual destination. Existing player-built machines, saved layouts, pipe links, NPCs, pickups, and progression remain in place.

## Art and layout

- Blender-authored assets live in `ArtSource/JadeOutpost/` and are exported to `Assets/_Project/Models/JadeOutpost/`.
- The scene assets are `JadeGate`, `CourtyardWall`, `WayLantern`, `ScholarShelter`, `Cliff0`, and `Cliff1`.
- A cloned terrain data asset carries the authored path paint, with the original terrain asset preserved.
- `AuthoredTrailNetwork` shares the route geometry with terrain grass clearance so the paths remain readable at runtime.
- The old traversal-course presentation, prototype signs, giant gate rocks, and old terrace steps are retired from the playable presentation while their reusable development assets remain available.

## Validation

- 36 saved machines retained their positions after the scene pass.
- 22 saved spirit-pipe connections remained connected.
- The player climbed the terrace route with real movement input: 100/100 grounded samples, ending at `(338.00, 4.20, 327.07)`.
- Five authored-trail EditMode tests pass.
- FactoryChainTests: 27/27 pass, including save/load, pipe routing, extractor snapping, passive Qi, unlimited veins, and deferred vein validation.
- The protected preview restored the real save. Its SHA-256 is `C8DCF57744D35FCC6BB1AC018EFA5E0CC22F7BEAAE5AA111A8E0507D3E4C5B45`.

## Follow-up

The next worthwhile production step is a second art pass on the workshop clearing: add a few authored prop clusters around the shelter, then profile the scene on the target hardware before increasing foliage or post-processing density.
