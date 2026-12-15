# Vertical slice playtest — 11 September 2026 (second pass)

Builds on the movement/character/building playtest of the same morning (see `PLAYTEST_REPORT_2026-09-11_morning.md`). This pass turned the systems into one playable loop: gather → build a powered extractor → crusher → furnace chain → refine a pill → break through → unlock the Qi Leap → pass the Spirit Gate onto the Jade Terrace. Everything below was verified in the running Unity 6000.3.8f1 editor with automated tests and a scripted end-to-end bot; the human-feel items are marked as such.

## What was built

### 1. Gameplay test area (traversal course)
- `Tools → Cultivation → Playtest → Build Traversal Course` places a course east of spawn (origin 356, 0, 246) and saves `Prefab/World/TraversalCourse.prefab`: four stair flights (0.15 / 0.25 / 0.35 / 0.45 m steps, up and down), ramps at 10–50°, ledge drops 0.5 / 1.0 / 1.5 / 0.5 m plus a 4.5 m tower, a 0.6 m beam with a 1.6 m gap flanked by pillars, walls 0.5 / 1.0 / 1.6 m, a 2.2 m tunnel, boulders, a pillar slalom, and a combined gauntlet.
- Movement changes tuned on it: capsule step offset (steps up to 0.48 m without jumping), ground snapping on descents (no Fall flicker downhill), acceleration along the ground plane (40° ramps are now climbable, 50° is a wall), variable jump height (release Space to cut the arc), hard-landing lockout scaled by fall speed, turn-in-place (feet planted until the body faces the input) and a sprint pivot, and the realm-gated Qi Leap (second jump in the air).
- Foot IK is clamped to the capsule floor so stair edges no longer pull a foot through a step.

### 2. Complete factory chain
- Authored data: Iron Powder, Iron Ingot, Copper Ingot, Iron Marrow Pill; recipes Crush Iron Ore (crusher), Smelt Iron / Smelt Copper (furnace), Refine Iron Marrow Pill (hand), Press Iron Marrow Pills (pill press); Brew Qi Pill's dangling ingredients were repointed to Fire/Water Essence. Every machine now has a build cost, a description and a Qi draw; a Qi Conduit machine/prefab exists and is in the catalogue.
- Placement now rejects, with a visible reason: no terrain under the crosshair, occupied cells, obstruction (trees via a terrain-tree spatial index, rocks, the player, enemies, other machines), slope > 14° or > 0.6 m height spread, more than 14 m from the player, realm too low, missing resources (with have/need counts). Dismantling (X) refunds the cost and returns stored items.
- Machine icons and item icons are baked from the prefabs (`Tools → Cultivation → Slice → Bake Machine And Item Icons`). Every placed machine carries a status lamp (green running, red no Qi, amber output full, grey waiting) and a particle stream while working; the interact prompt reads e.g. "Furnace — Waiting for input".
- Save/load: `FactoryChainTests.SaveLoad_RestoresEveryMachinePipeAndBuffer` places extractor, crusher, furnace, storage, conduit and two connected pipes, fills buffers, starts a paid batch, saves, wipes the world, loads, and asserts every machine, pipe connection, recipe, in-flight batch timer, buffer content and grid occupancy came back. Health and the objective index are now saved too.

### 3. Progression loop
- `ObjectiveSequence` asset (`Data/VerticalSliceObjectives.asset`, 12 steps) driven by `ObjectiveSystem`; the HUD shows the current step and hint. Steps: mine ore → gather herbs → conduit → extractor → crusher → furnace → pipes and power → collect ingots → refine pill → consume pill → breakthrough → pass the gate.
- Qi Refinement I grants the Qi Leap (`RealmDefinition.grantsQiLeap`) and a toast announces it. The Spirit Gate (`RealmGate`) dissolves when the realm requirement is met; the Jade Terrace behind it (copper and spirit-stone veins, the Grotto portal) needs a jump onto a 1.2 m step and a jump + Qi Leap up a 2.0 m rise.

### 4. Combat
- Player damage lands on the attack clip's contact frame (`OnAttackImpact` animation event at 45 % of the clip, with a timed fallback), in a 110° arc; hits spawn sparks. Dodge: 2.8 m over 0.33 s, i-frames from 0.04 s to 0.26 s, 20 stamina, 0.6 s cooldown. Being hit knocks the player back with a short grace period and a hurt burst.
- Prison Guard: procedural placeholder body, NavMesh patrol/chase (with a direct-steering fallback when no NavMesh exists), telegraphed attack (0.6 s wind-up with a red pulse and raised club, 0.12 s strike, 0.7 s recovery, 100° arc), stagger on hit (at most once per 1.2 s; an early wind-up is interrupted), death topple and loot (iron ore, sometimes a herb). Two guards patrol the gate approach and respawn after 45 s.
- 22 placeholder sounds are synthesised into `Audio/SFX` and wired to every event (footsteps, landings, swing/hit/hurt/dodge, telegraph, death, pickup, pill, meditation, breakthrough, Qi Leap, objective, machine start/complete/stall/placed, denied, UI).

### 5. Character control
- New Blender clips TurnLeft / TurnRight / Pivot (headless pipeline `add_turn_clips.py`, see the character README) wired into the animator; landing clip speed scales with fall strength (`LandRate`).
- Camera: `CinemachineDeoccluder` pulls the camera in front of terrain, trees, rocks and machines; the orbit rig sits higher and closer.

### 6. Visual readability
- Twelve machine prefabs built from primitives in one palette (dark iron, copper, jade, ember glow) replace the coloured cubes; the Alchemy Table, herbs, gate, terrace and signposts use the same palette.
- Lighting: warmer key light, trilight ambient, lighter fog, desaturated ground layer, ACES tonemapping, lower bloom, motion blur off, slight desaturation/contrast in the volume.

### 7. Onboarding and UI
- Controls card on a fresh start (dismisses after moving; F1 toggles), objective card, toasts (missing resources, placement reasons, objective completions, unlocks), placement panel next to the crosshair (what is being placed, cost, Qi draw, why it is blocked, key hints), catalogue slots show cost and Qi/s, the machine panel is in English and shows power, have/need per input and reasons, the crafting button explains why it is disabled, panels close with Escape/E.
- Interact changed from a 0.4 s hold to a press — the hold made "press E" feel dead and is what stopped the first bot runs.

## Tests and direct inspection

- EditMode: **74 passed, 0 failed** (`Tests-EditMode.xml`).
- PlayMode: **14 passed, 0 failed** (`Tests-PlayMode.xml`): the four earlier movement tests, seven traversal-course tests (every stair height climbed and descended without jumping or launching, ramps ≤ 40° climbed and 50° refused, 30° descent stays grounded, ledge drops soft and the 4.5 m tower hard with a lockout, beam with gap crossed with one held jump, turn-in-place reverses facing with < 0.6 m drift, a 0.5 m wall blocks walking and is jumped), and three factory tests (chain produces ingots when powered and stalls without Qi; placement rejects obstruction, range, slope, occupied cells and missing resources and dismantling refunds; save/load round trip).
- Scripted vertical-slice bot (`Tools → Cultivation → Playtest → Run Vertical Slice Bot`, report `VERTICAL_SLICE_RUN.md`, screenshots in `slice/`): from a fresh save it completed **12/12 objectives in 1.6 minutes** of game time in the final run (2.4 minutes in the run before the stagger fix), defeated the guards on the gate approach, took one hit (10 damage), no deaths. It drives the real player with keyboard state events (walk, sprint, jump, E, G, C, attack) and NavMesh path following; placement confirmation, pipe connection, "Take all" and crafting go through the same public methods the UI buttons call. Bot timings exclude reading, aiming and hesitation, so a human run will be several times longer.
- The user's save file was backed up before every bot run and restored afterwards (hash-identical).

## Findings from the bot runs (fixed in this pass unless noted)

1. Interact used a Hold interaction (0.4 s) — every "press E" failed. Changed to press.
2. The first objective asked for 6 ore but the first two builds cost 8; the player would have hit "Need 6 Iron (have 4)" immediately. First objective is now 10 ore, hints mention costs, and the crusher hint suggests taking ore from the extractor.
3. Pressing E next to an extractor standing on the vein you want to mine opens the machine instead and freezes the player until the panel is closed with the mouse. Panels now close with Escape/E; the machine-placement footprint also keeps the veins reachable, but this still needs a manual check.
4. With the crusher and furnace running, meditation at 1 Qi/s could never out-pace 3.5 Qi/s of draw; Qi stayed at 0 and the pill recipe (5 Qi) was uncraftable. Meditation is now 3 Qi/s and the two machines draw 1.4 Qi/s total; the breakthrough hint says machines slow it down.
5. The crafting button was silently disabled; it now says why ("Need 5 Qi (have 0) — meditate with G").
6. Guards never landed a hit because each player hit interrupted their wind-up (stagger lock). Stagger is now limited to once per 1.2 s and only interrupts the first 40 % of a wind-up. Re-measured: in the final bot run a guard landed one strike (10 damage) before dying.
7. The bot needed NavMesh path following to walk around its own machines; placed machines now carve the NavMesh, which also keeps guards from clipping through them.
8. Course labels were mirrored; they now face the approach direction.
9. The Factory Dashboard overlapped the objective card while meditating; the dashboard now sits below it (confirmed in `slice/objective_07.png` of the final run).

## Known limits

- Human feel of turn-in-place, pivot, hard landings, dodge timing and the guard fight has not been checked by hand; the numbers are from tests and the bot.
- The bot occasionally reports "wedged" near the Spirit Gate before the guards engage; it recovered by hopping. Whether a human gets caught on the gate pillars needs a manual check.
- Machine and enemy art are readable placeholders, not final assets; particle and audio feedback are synthesised.
- The Grotto portal on the terrace and the minor-realm portals were moved/grounded but the trips themselves were not re-tested in this pass.
- Frame time was not measured; the 10 000 terrain trees and 124 course colliders were not profiled.

## Third pass — fixes from the hand playtest (11 September, afternoon)

The user's hand playtest reported seven problems. Each was reproduced or traced in code, fixed, and re-verified with the automated tests, a scripted key-press probe in the real scene, and the bot.

| Reported | Cause found | Fix |
|---|---|---|
| Spirit Pipes were a block you place and then "draw lines" from; interacting with one needed E, Escape, E, E | Pipe = grid block + connection panel; Escape was bound to both the pipe/machine panels and the pause menu (UI map), so one Escape closed the panel *and* paused, and the pause swallowed the next inputs | New pipe tool (Satisfactory style): select Spirit Pipe → click the source machine (hover tint, run preview follows the aim) → click the destination. The run is real geometry (jade tube, copper couplings, a trigger for E/X), costs 1 Iron Ore per started 4 m, max 24 m, never occupies grid cells, pulses when an item travels, is rebuilt on load. The connection panel and the line visualiser are gone; E on a pipe shows a toast. |
| "Interact multiple times" on machines too | Same Escape double-binding | One Escape does one thing, in order: cancel a placement → close the open panel → pause. E closes the panel it opened (never on the opening frame). Verified frame by frame: E opens the machine panel, Escape closes it without pausing, E reopens it. The BuildMode map no longer binds Escape itself. |
| Extractor could not be placed on the ore vein ("cannot overlap") | Vein colliders counted as obstructions | Extractors ignore vein colliders and now *require* a live vein within 4 m (reason shown otherwise); other machines still cannot sit on a vein. Also found: six veins (the three slice iron veins and the three terrace veins) were on the Default layer and could not be mined with E — fixed in the scene and in the slice builder. |
| Speed "amplified 50×" on stairs | The step-up ran every physics tick, teleporting the capsule up to 0.45 m forward each time — a whole flight in a few frames | Step-ups are limited to one per 0.18 s (≈2.5 treads/s). All seven traversal tests still pass (every step height climbed and descended). |
| Objective "Build a Qi Conduit" stuck; machines "not registering" a nearby conduit | Objective only counted placements *after* the step became current; a conduit outside the source radius (12 m from the Alchemy Table) was silently unlinked, so nearby machines had no Qi | Placement steps also count machines that already exist. Conduits draw a ground ring (green = linked, red = unlinked) and a beam to what they draw from; the ghost shows the ring and whether the spot links; toasts on placement say "linked" or exactly how far from the table/another conduit it must be; consuming machines warn (amber) when the spot has no Qi. |
| Interact prompt hidden behind the build hotbar | Prompt at 80 px, hotbar ~90 px tall | Prompt moved above the hotbar. |
| Building in Qi Sense did not work; should use a cursor | Qi Sense kept the cursor locked and placement aimed from the screen centre; range was tied to the body (14 m) | Qi Sense frees the cursor (crosshair hidden); placement, dismantling and the pipe tool aim where the mouse points, the feedback panel follows the cursor, build range is 40 m there, and the cursor policy is central so closing the catalogue or a panel never re-locks it mid-meditation. Verified: G → free cursor, B → conduit ghost under the mouse with "Links to the Qi source", click placed it, Escape paused/resumed without locking the cursor, G → locked again. |

Other changes: the controls card explains the pipe tool and Qi Sense building; objective hints updated (12 m source radius, pipe cost, "already built one? it counts"); dismantling a machine now removes and refunds its dangling pipes.

Tests and runs: EditMode **74/74**, PlayMode **17/17** (three new factory tests: extractor on/near vein rule, pipe cost per length / duplicate rejection / refund / item flow / dangling-pipe removal, conduit link and power-coverage reporting; save/load now also checks the pipe run geometry and cost units). Bot from a fresh save: **12/12 objectives in 1.5 min** (pipes laid 4.4 m for 2 ore and 0.3 m for 1 ore; one guard hit taken). A first bot run took 5.6 min because the bot's "wedged" detector fired on slow walking at high frame rates and kept hopping; the detector now judges movement over a 2 s window, and the final run with that fix completed 12/12 in 1.7 min with zero false wedges (two guard hits, no deaths). The user's save was restored after every run (hash-identical).

Known limits of this pass: the pipe tool's hover/click path was exercised through the same methods the tool calls and through the placement probe, not with a mouse in the tool itself; the source tint drops while hovering empty ground (the preview run still shows the source); the extractor art intersects the vein rock it sits on.

## Fourth pass — after the second hand playtest (11 September, evening)

Reported: no machine could be placed at all, the inventory still showed the previous run's items after New Game, and stairs stuttered differently per step height. Verified in code and with the automated suites only (the hand playtest is the user's).

| Reported | Cause | Fix |
|---|---|---|
| Nothing could be placed; inventory showed old items after New Game | New Game reloads the scene, but the UI object survives it (DontDestroyOnLoad). The hotbar and catalogue kept references to the *old* scene's placement controller (destroyed, so the ghost never moved and clicks did nothing) and the inventory panel kept the old, destroyed player inventory (so its list never refreshed). Pre-existing, exposed by using New Game. | The player raises a "player spawned" event once its scene is ready; the hotbar, catalogue, inventory panel and machine panel rebind to the new placement controller / player inventory and rebuild. Hotbar and catalogue also re-resolve on use as a fallback. A new scene also resets the Spirit Sense cursor mode, so a New Game started while meditating no longer leaves a free cursor in third person. |
| Placement aim | Third-person aiming used the cursor-lock state to decide between crosshair and mouse; in the editor the cursor reads "unlocked" until the Game view is clicked, so the ghost followed the (possibly off-screen) mouse instead of the crosshair. | Aim is decided by the explicit mode: crosshair in third person, mouse only in Spirit Sense. |
| Stair stutter | The rate-limited step-up still teleported the body forward and up once per 0.18 s, so every tread was a jolt whose size depended on the step height. | Steps are now climbed smoothly: when the feet are blocked with clearance above, the body is lifted at 4.5 m/s over a few physics ticks while normal walking velocity carries it onto the tread; it counts as grounded meanwhile (no Fall flicker, no snap-down) and nothing is teleported forward, so stairs are walked at walking speed. All stair/slope/ledge tests still pass. |

Tests: EditMode **74/74**, PlayMode **18/18** (new: a test that drives the real placement path — ghost from the camera aim, confirm places the machine, pipe tool hovers and picks a machine as source). One PlayMode run had a single timing flake (a test's floor collider not yet in the physics scene); the fixture now syncs physics before the first raycast.

Not verified by hand: the feel of the new stair climb (lift speed is `stepClimbSpeed` on PlayerMovement, 4.5 m/s) and the New Game flow in the running game.

## Fifth pass — after the third hand playtest (11 September, late)

| Reported | Cause | Fix |
|---|---|---|
| Machines hover above the ground | Every machine asset still pointed at the old "proto" ghost prefab, whose pivot is at its centre; the ghost's height offset was applied to the real prefab, which has its pivot at the base — so machines were placed half a metre up. | The ghost is now the real prefab in the ghost material, the offset is read from the collider's own shape, and every placed *and loaded* machine is settled so the bottom of its collider sits on the terrain (old saves self-correct on load). |
| Extractor sits corner-aligned on the vein | A machine's position was its first cell, with the footprint extending to +X/+Z, so a 2x2 body was a metre off its footprint. | A machine's position is now the centre of its footprint (2x2 snaps to a cell corner); placement, occupancy, save/load and dismantling all derive the cells from that centre. Saves made before this pass can shift a placed machine by one cell on load. |
| Tutorial stuck after breaking through early | Steps only reacted to events that happened while they were current. | Every poll looks for the furthest step whose *state* is already true (realm reached, items held, machine built/powered, pill buff active, recipe output in the bag, ingots produced) and completes everything up to it. The breakthrough step now names its target realm (`realm` on the step). |
| Alchemy table ✕ does nothing | The close button is absolute-positioned before the labels in the panel, so the labels laid out after it received the click. | Close buttons are brought to the front on all three panels (crafting, inventory, machine). |
| Breakthrough "mostly doesn't work" | Running machines draw Qi every frame, so a full pool reads 99.98/100 and the strict "Qi ≥ capacity" check failed silently (the success rate is 100 %). | Qi within 1 of the cap counts as full, for the attempt and for the button's ready glow; a toast now says why an attempt was refused or failed. |

Tests: EditMode **74/74**, PlayMode **19/19** (new: grid centring test; the placement-tool test also asserts the machine stands on the floor at its footprint centre). Compilation had to be retried twice because the C# compiler process could not start with 0.4 GB of RAM free on the machine (three Unity processes, the main editor at 2.8 GB plus two import workers); this is environmental, not a code problem.

Not verified by hand: how the centred extractor looks on the vein, and the catch-up toasts when several objectives complete at once.

## Remaining priorities

1. Play the slice by hand for 10–15 minutes from a fresh save and time each objective; watch the E-at-extractor-vs-vein case, the gate approach, and the guard fight after the stagger change.
2. Replace the primitive guard with an animated enemy and give the Prison Guard a second attack pattern; add a small hit-stop or camera impulse on player hits.
3. Add pipe connection feedback in the world (which machine is source/destination while choosing) and a "Take ore from extractor" prompt in the extractor's interact text.
4. Profile the clearing with ~20 machines and reduce terrain tree density around the hub if needed.
5. Turn the objective sequence into the first quest and hand the Grotto/minor-realm trips a matching objective chain.
