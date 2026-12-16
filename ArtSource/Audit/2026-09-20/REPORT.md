# Game audit and factory improvements — 2026-09-20

## Scope
Reviewed factory routing, machine buffers, pipe rendering/picking, save/load compatibility, inventory inspection, and cultivation/HUD event wiring. Preserved the existing user/Claude work and the project's prefab/script identities. This is a focused source audit plus automated and live validation, not a claim that every game system has been audited.

Unity Project Auditor was unavailable because its package/rules are not installed. No clean Project Auditor result is claimed. Source searches, the existing test suites, additional regression tests, and a protected live preview provide the evidence below.

## Implemented

- Fixed nonfunctional routing junctions. Splitter previously had no pipe output and Merger had no pipe input; their alternate manual routing APIs had no callers. Both now expose a single shared buffer through `PipeJunction`, and all transport travels along real Spirit Pipes.
- Added fair splitter output selection. Scarce items alternate between eligible branches; full, disconnected, disabled and filtered-out branches do not stall other branches. Transfer cadence remains owned by each pipe.
- Preserved old merger saves by restoring legacy output-only inventory entries into the shared buffer. New saves write each shared buffer once. Inspect and dismantle operations also handle shared buffers once.
- Reduced pipe picking geometry independently from rendering. Bounded-error centerline simplification (maximum 4 cm) retains the visible tube inside its picking capsules. Smooth bends, mesh detail, materials, port positions and paid pipe costs remain intact.
- Replaced four-per-second fitting-ownership scans with layout-version invalidation. Stable pipe networks do not repeatedly compare every pipe against earlier pipes. Endpoint movement, connection changes and component activation still invalidate fitting ownership.
- Consolidated deliverable-item selection in SpiritPipe. Full stacks and barrel/pipe filters are respected. A rejected delivery is returned to the source; a regression test covers a destination filled by a source-inventory callback.
- Removed the uncalled Splitter/Merger manual routing APIs and duplicated transfer loops, their obsolete independent tick settings, the now-unused GetFirstItem interface/implementations, and the redundant QiMax event/handler and FullQiMargin constant. Readiness continues to use QiChanged and CultivationChanged.
- Removed read-only inventory snapshot copying from the machine inspector, avoided duplicate shared-buffer display, and renamed the misleading recent-transfer counter.
- Updated the two resolved junction blockers in the project TODO.
- Fixed ore-vein validation creating particle components while Unity was deserializing scenes. Visual refresh now runs through a coalesced, deferred editor callback, safely skips destroyed/persistent assets, and unregisters on destruction.

## Validation

Results are stored beside this report. The focused follow-up validation now includes 27/27 FactoryChainTests, 5/5 authored trail tests, 1/1 deferred vein validation test, the saved-factory review, and the protected terrace movement pass. The full level-design evidence is in `ArtSource/LevelDesign/Sep29/README.md`.

## Next priorities

1. Profile a representative large factory on the target device before making broader rendering or transport changes. Collider counts are structural evidence, not a measured frame-rate gain.
2. Extract placement validation, pipe construction, and resource transactions from PlacementController (currently 1,085 lines), one responsibility at a time behind the existing placement tests.
3. Extract machine/world persistence from SaveManager and terrain generation stages from MinorRealmGenerator; retain migration and seeded-world tests throughout. Class size alone does not justify a rewrite.
4. Add explicit per-socket pipe occupancy and player-facing filter editing if richer junction control is desired. The current pipe endpoints choose the nearest compatible port, and this pass keeps that placement behavior.
