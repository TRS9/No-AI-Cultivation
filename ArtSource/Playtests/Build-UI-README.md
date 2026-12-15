# Build UI and machine hover — September 14, 2026

- Build controls are docked above the hotbar in both camera modes, with wrapping and bounded widths. They hide under menus. The hotbar can shrink on narrow panels.
- The realm HUD has one realm/stage label; the redundant numeric substage label and its binding were removed.
- Breakthrough uses the common exclusive-panel lifecycle. The factory overview hides while confirmation/results are visible and returns on close. The dialog is centered without inheriting the shared panel's extra positional offset, fits narrow panels, and cancels superseded result timers.
- Machine hover uses the native-node `MachineHover.shadergraph` and shared `M_BuildHover.mat`. Third-person crosshair and Spirit Sense pointer aim both work; walls and UI block hover. Temporary overlays follow moving parts without changing their materials, collisions, or production feedback.

## Verification

Unity 6000.3.8f1 compiled without errors; the new Shader Graph imported successfully. All 26 `SessionLifecycleTests` passed in 158.01 seconds, including three new build-UI tests. These cover 390×582/700, 900×560, and 1280×720 logical UI layouts, modal exclusivity/centering, stale result timers, ray occlusion, material preservation, and hover cleanup. Existing inventory, crafting, pause, New Game, realm travel, and factory UI checks passed in the same run.

Protected live preview captured actual Game View sizes 390×700, 900×560 and 1280×720. The project's PanelSettings scales these from a 1280-unit UI width; the tests additionally exercise narrow logical panels. Live hover was checked using the real placement controller in both camera modes, including moving the pointer onto the factory overview to clear hover.

Captures: `Build-UI-*.png`, `Breakthrough-UI-*.png`, `Machine-Hover-Off.png`, `Machine-Hover-On.png`, and `Machine-Hover-SpiritSense.png`. Layout measurements: `Build-UI-layout.txt`. The existing authored hotbar defaults are empty; shortcuts assigned only in an earlier Play session are not persisted by the existing game.

No standalone executable was rebuilt for this UI pass. Testing and visual inspection used the live Editor. The protected preview restores the player's original save on returning to Edit Mode.
