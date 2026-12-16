# UI repair — 14 September 2026

Built on the current Claude changes, including the shared jade/gold design tokens, updated progression, storage and machine systems. Existing scene content and gameplay balance were retained.

## Confirmed bugs and fixes

- The factory controller removed its UXML placeholder and attached a replacement directly to the document root. The stylesheet was scoped to the original template, so the replacement had a transparent background, black text and full-screen width. The controller now fills the original element and retains its template parent.
- Factory information is separated into Qi balance, output and issues tabs. The status summary remains visible, and the panel can collapse. It follows the objective card's actual height and reserves room above the build hotbar.
- Periodic refresh reuses output and issue rows, preserving scroll and pointer targets. Output estimates continue to use the active batch, including when the next recipe selection changes.
- UI hit testing prevents factory/hotbar clicks reaching placement and prevents scrolling/orbiting over panels from moving the Spirit Sense camera. Paused Spirit Sense also stops camera input.
- The controls card now has a bounded height and scrolling binding list, keeping its title and footer on screen.
- Machine inspection has a scrollable body with persistent header/actions. The progress percentage has a readable text color, the recipe dropdown arrow uses the supporting text color, and the unsupported Take All glyph is removed. Status says "Running" while the progress bar owns the percentage, avoiding contradictory numbers from different refresh intervals.

## Visual evidence

- `Factory-Before.png`: reproduced missing styles and overlapping text in the live Game view.
- `Factory-After-Qi.png`, `Factory-After-Issues.png`, `Factory-After-Output.png`: repaired overview.
- `Controls-After.png`: bounded help card with scrolling.
- `Inventory-Review-Sep14.png`, `Alchemy-Review-Sep14.png`, `Stats-Review-Sep14.png`: reviewed current screens.
- `Machine-After-Sep14.png`: readable progress and repaired actions. This capture precedes the final removal of the duplicate status percentage.
- `Machine-Narrow-Layout-Sep14.png`: inspector checked in a temporary 960 × 640 logical UI viewport; viewport settings restored afterward.

## Validation

All **47 Play Mode tests passed** in 195.32 seconds. Evidence: `UI-Repair-PlayMode.xml`. The focused runtime regression covers styles, bounds below the objective, tabs, collapse, row reuse, help-card visibility and camera zoom isolation. The full suite also checks factory batch calculations, storage, inventory/alchemy, New Game and scene travel. Final inspector bounds and progress text color were verified in the live editor; its card occupied y=61.33–579.33 within the 640-unit test viewport.

Play previews use CharacterPlaytest's save guard. The original save checksum at the start of this pass was SHA256 `99580D819E47584779833A6C9D57C4378038CBC8A55E2A78F67963A9354CE3F4` and matched after all previews and the full test run.

## Build

Windows build succeeded: `Builds/UIRepair/PrisonRealm.exe`, 602,921,256 bytes total, 53.2 seconds, zero errors and 12 shader warnings (terrain vector truncation and deprecated vegetation/rock shader keywords/includes). The final caption and dropdown style adjustment compiled successfully after the full Play Mode run. Gameplay was exercised in the Unity Editor; the standalone executable was built but not separately launched. Unity was returned to Edit Mode with the Universe scene clean.
