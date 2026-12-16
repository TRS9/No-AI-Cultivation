# Stabilization pass — 11 September 2026

This pass follows CURRENT_PROJECT_AUDIT.md and preserves the existing working tree, including Claude's changes. The game remains a connected prototype of Prison Realm: Alchemy Factory. This report distinguishes automated checks, direct UI inspection and remaining design work.

## Corrections

- **Inventory All tab:** the controller rebuilt the grid while its panel was still hidden, so its visibility guard discarded the update. Opening now shows the panel before rebuilding. Reopening resets to All, quantities update immediately, selection follows item identity, and empty categories explain their state.
- **Alchemy:** recipe selection survives availability updates; ingredient rows show available/required quantities; cost, duration and chance are separate from the Refine button. Qi and realm changes refresh readiness. Completion clears the crafting flag before notifying the UI, allowing another craft immediately. Loading cancels unfinished hand crafting before restoring inventory. Closing/reopening and scene changes no longer leave a stale progress state. The controls card hides when panels open.
- **Readability:** alchemy, inventory, controls and machine-inspection cards have opaque backgrounds. Machine ingredient rows wrap and separate machine stock, batch requirements and player stock. The recipe dropdown stays within its card. The dashboard hides during panel interactions and pause, and the interaction prompt hides behind panels.
- **Duplicate-looking pill timers:** the four timers from two Iron Marrow Pills were separate Meditation and Defense effects for each dose. The HUD now groups them into one `Iron Marrow Pill ×2` card, names both effects and shows the next stack expiry. Gameplay stacking and tolerance remain intact.
- **Development recipes:** the blank-named EssenceTest recipe and the Basic Pill recipe (whose output has no implemented effect) are hidden from the player menu. Their assets and save compatibility are retained. The usable Iron Marrow Pill recipe remains available.
- **Save/load world snapshots:** pickups, essences, gate barriers and ore-vein timers are reapplied on same-scene load. Collected essence objects are retained inactive so an older snapshot can restore them. An old vein respawn coroutine cannot refill a vein restored from another snapshot.
- **Tutorial:** progress is recorded by objective ID and actual matching events. Future evidence is retained without skipping unfinished earlier steps. Partial counts survive saving. Owning a recipe's output does not count as crafting that recipe; an unrelated buff does not count as consuming the required pill.
- **Pills:** active effects, remaining duration and per-pill tolerance windows survive load and scene travel. HUD effects are republished after player rebinding. New Game clears these session effects.
- **Save identities:** persisted item, machine, recipe and objective IDs replace rename-sensitive references. Existing names remain accepted as legacy aliases. Version 0 saves migrate to version 1 with a retained pre-migration copy; unreadable/future-version saves are protected against automatic overwrite. Migration preserves stored world coordinates.
- **Landing:** impact strength uses the preceding airborne velocity because collision resolution may already have cancelled vertical velocity. Hard landings stop horizontal motion during recovery; movement resumes afterward.
- **Resource lifetime:** machine feedback now destroys its owned runtime materials when the machine is destroyed.
- **Standalone VFX:** a retained Resources material keeps the additive particle shader and transparent variant in builds. Previously `Shader.Find` succeeded in the Editor but returned null in the built game, interrupting player/enemy effects. Machines now share the particle material.
- **Procedural realm:** an unconfigured biome falls back to an available configuration and records the actual biome, avoiding an empty scene without terrain or an exit. The authored hub deliberately exposes Grotto only; this pass does not add a new exploration entrance.

The earlier New Game fix remains: retire the old player immediately, rebind persistent UI to the fresh player, and prevent discarded duplicate UI objects from unsubscribing the surviving UI. Restart also closes panels and resets the persistent Spirit Sense display. The dashboard now removes its obsolete UXML template before creating its owned panel, avoiding duplicate names and ambiguous visibility checks.

## Validation

Direct visual and mouse checks completed in a protected Editor preview:

- Inventory opens populated without clicking All, shows item details, updates after a craft, and removes consumed items immediately.
- Two actual Refine-button clicks produced two Iron Marrow Pills, consuming the expected ingots, herbs and Qi. The button re-enabled after each craft.
- Two actual inventory Use-button clicks resulted in one stacked pill card, with the second dose's reduced potency notification.
- Mouse placement rejected a Crusher overlapping the player, accepted it on clear ground, and accepted a linked Qi Conduit. The real Insert inputs button supplied one batch; the Crusher produced three Iron Powder; Take all cleared the output.
- Setup helpers supplied test ingredients, entered Spirit Sense/placement and opened panels. These checks do not constitute a completely unassisted keyboard/mouse playthrough. Native automation key taps were not reliably reaching this Game view, so no conclusion about keyboard usability is drawn from those failed taps.

Automated validation:

- 77/77 Edit Mode tests passed (`Stabilization-EditMode.xml`).
- The final full Play Mode run passed 29/30 (`Stabilization-Full-PlayMode.xml`). Its remaining machine-inspector test correctly checked the open layout, but its synthetic ClickEvent did not activate Unity's Button.clicked handler. The test now sends a navigation-submit event through the real button handler and verifies that the panel closes; its targeted rerun passed 1/1 (`Stabilization-MachineInspector.xml`). All 30 distinct gameplay tests therefore passed across these runs; the full XML intentionally retains the original test failure rather than being rewritten.
- The full run includes repeated New Game while meditating, inventory first-open/reopen synchronization, timed alchemy completion and cancellation on load, pill stacks and persistence, partial tutorial progress, world snapshots, procedural realm travel, factory production and hard-landing recovery.

Standalone build succeeded with zero build errors (671,936,787 bytes). The final executable is `Builds/Validation/PrisonRealm.exe`. The completed run in `StandaloneProfile-Final` logged no runtime exceptions or error messages; the earlier stripped-particle-shader exceptions are absent. The factory screenshot was visually inspected.

| Final standalone sample | Baseline | 48-machine factory |
| --- | ---: | ---: |
| Frames sampled over 15 seconds | 3,640 | 2,865 |
| Median frame time | 3.83 ms | 5.04 ms |
| 95th-percentile frame time | 6.59 ms | 7.76 ms |
| Median main-thread time | 3.82 ms | 5.01 ms |
| Median GC allocation/frame | 32 bytes | 260 bytes |
| Used memory | 1,010.3 MiB | 1,024.5 MiB |

Conditions: Windows Development build, 1280×720, vSync off, uncapped, Ryzen 5 3600, RTX 3070. The synthetic factory contains 24 Crusher/Furnace pairs, 24 conduits and 24 pipes; 46 of 48 machines were powered and processing at capture. The harness feeds inputs and clears outputs to sustain production, with that work included in timings. Its dense layout overlaps authored course props and is a performance fixture, not a validated player-built layout. This short sample establishes a baseline, not a long-session or minimum-spec guarantee. Earlier `StandaloneProfile` measurements had broken particle effects and are superseded by this final run.

The empty-buff HUD refresh now exits without constructing LINQ groups, eliminating recurring allocations when there are no effects to show. Idle Unity import workers were released using Unity's own asset-database API before launching the benchmark, preserving the configured worker preference and leaving the Editor open.

Save protection: the final user save matches `Library/CharacterPlaytest/saveBefore.json` byte for byte (SHA-256 `F0E1253E3B92685FE9E7A44F4729C0C0A334DAA0A07534586B8991D6FBFE09B7`). The standalone benchmark used its own temporary save path. Unity was returned to the Universe scene outside Play Mode.

## Design work still requiring iteration

- Decide the intended alchemy interaction beyond the existing recipe-and-inventory system. This pass preserves the existing ingredient, Qi, success-chance and timing rules; it does not invent a refining minigame.
- Complete production recipes and recipe/unlock/economy balancing through later cultivation realms. Development recipes are now hidden from the hand-crafting menu.
- Decide when the Minor Realm entrance should become available. Its procedural systems are currently outside the authored hub's normal route.
- Finish environment composition and character animation polish through player feedback, including sustained combat and camera-obstruction testing.
