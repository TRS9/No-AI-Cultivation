# Building and perspective pass — 29 September 2026

## Player controls
- F3 switches first-person / third-person, saved as a profile preference.
- First-person stays at capsule eye height without animated head bob. Looking up/down is limited to 80 degrees. Strafing keeps the body facing the view.
- Player meshes cast shadows but are hidden from the first-person view; original rendering and near clipping are restored on exit.
- Meditation still uses Spirit Sense, then returns to the selected perspective.
- Perspective input is blocked by open panels, pause and camera blends.
- Shift-click places a machine and retains the selected ghost/rotation for another placement. Resources and occupancy are checked again.
- V shows/hides the world grid during placement.

## Visuals and factory inspection
- World grid follows terrain at half-metre intervals, fades near its edges and skips missing ground/cliffs.
- Two reusable meshes replace the previous 36 line renderers. Existing FlowLine Shader Graph supplies transparent vertex colours; no new custom shader.
- Green/red ground footprint communicates whether a placement is valid.
- Grid hides on cancellation, missing ground, pause or obstructing UI.
- Pipe interaction now opens its inspector. Route, length, live flow status and one transit buffer replace duplicated input/output columns.
- Filters can be set/cleared; duplicate display names are distinguished, current filter and recipe ingredients remain available, reopening preserves selection.

## Validation
- BuildViewPolishTests: 5 passed (eye height, pitch, rendering restoration, player replacement, pipe interaction, terrain following/fading/mesh orientation, missing ground).
- FactoryChainTests: 30 passed, including repeat placement, no double charging on an occupied position, pipelines, resources and save/load.
- Protected live playtest: real F3, G and V keyboard inputs; pause blocking; meditation round trip; first-person build preview; camera switch retains placement; pipe filter selection/clearing/reopening.
- Screenshots inspected: FirstPerson.png, ThirdPerson.png, FirstPerson-BuildGrid.png, ThirdPerson-BuildGrid.png, PipeInspector.png.
- Original save restored and SHA-256 matched the pre-test backup.

This implements a world-view first-person mode. It does not add dedicated first-person hand/weapon animations.
