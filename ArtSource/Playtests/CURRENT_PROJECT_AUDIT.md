# Current project audit — 11 September 2026

Follow-up implementation status: [STABILIZATION_REPORT.md](STABILIZATION_REPORT.md). The gaps below describe the initial audit; the follow-up records subsequent fixes and validation.

## Assessment

The project has a connected prototype of **Prison Realm: Alchemy Factory**: gathering feeds an extractor → crusher → furnace chain, Spirit Pipes automate transport, pills support cultivation, and the first breakthrough opens the Spirit Gate. This matches GAMEPLAN.md's imprisoned chemist/alchemist theme and factory-led progression. It is ready for a focused usability and reliability pass; the presence of scripts alone does not make every system finished.

This audit reviews the current working tree, including Claude's uncommitted work. It preserves those changes. The old TODO.md is dated July 2025 and should not be treated as an accurate current backlog.

## What exists now

| Area | Current implementation and evidence | Remaining validation |
| --- | --- | --- |
| Character | Prison Alchemist FBX imports as Humanoid, scale 1; gameplay animation driver and turn/pivot/landing clips exist. | Human evaluation of foot contact, turning, jump transitions and clothing deformation. |
| Movement | Traversal course; step handling, ground snapping, variable jump height, landing recovery, sprint pivot and realm-gated Qi Leap. Automated tests exercise stairs, ramps, ledges and turns. | Play through the gate approach and traversal course at several frame rates using the real character and camera. |
| Factory | Placement previews, costs/refunds, terrain/obstacle/vein validation, conduit coverage feedback, graphical Spirit Pipes, machine buffers, in-flight production and save restoration. | Use the entire mouse-driven placement/pipe/inspection flow without bot/API assistance; test a larger factory. |
| Cultivation | Qi, meditation, pills, breakthroughs and ability unlocks. Save registry contains 79 realm definitions. | Balance the time spent meditating versus operating machines; verify progression beyond the first breakthrough. |
| Combat | Guard encounters, melee contact timing, telegraphs, hit reactions, dodge and loot. | Readability, difficulty, camera obstruction, repeated deaths and recovery. |
| Onboarding | Twelve objectives from mining to the Spirit Gate; controls overlay, interaction prompts and notifications. | Fix inaccurate completion logic; verify that a new player can discover each interaction. |
| Content | 20 item definitions with no duplicate item IDs, 15 machine definitions, eight recipes passing their validity checks. | Validate unlock availability and economic balance, not just asset validity. |
| Scenes | Universe, Grotto and MinorRealm are enabled in build settings. Universe has zero missing MonoBehaviour scripts. | Full portal round trips and save/load in every destination, including a generated realm. |
| Environment | Universe terrain is 1,000 × 1,000 m, with 9,920 trees. Current scene view includes the factory area, gate and traversal test structures. | Built-player CPU/GPU/memory baseline, collision cleanup and coherent environment presentation. Tree count alone is not a performance diagnosis. |

## Bugs reproduced and corrected in this pass

1. **New Game showed the previous cultivation level and inventory.** The old player survived until deferred destruction, allowing fresh-scene queries to see it. More importantly, discarded duplicate UI controllers unsubscribed shared ScriptableObject data sources that belonged to the surviving UI. The actual new player could be Mortal with an empty inventory while the HUD still showed Qi Refinement I. The player is now deactivated before reload, duplicate UI teardown only releases subscriptions it owns, and the surviving HUD/inventory bind to the fresh player and publish reset values.
2. **Fresh tutorials could inherit apparent late progression.** Deactivating the outgoing player prevents the new ObjectiveSystem from observing that player's old realm during restart.
3. **Tutorial progress was not restored on ordinary scene reloads.** Restoration was inside the optional player-load block; it now also runs when the player persists across travel.
4. **Crafting lost its player after scene reload.** Its serialized reference pointed to the scene's discarded duplicate. Crafting now binds to PlayerPersistence.Current. The same scene-reference pattern was corrected for breakthrough and building, with regression assertions for all three systems.
5. **Loading graphical pipes occupied additional build-grid cells.** Pipes now restore their connections and geometry without claiming machine footprints. The save/load regression compares the entire occupied-cell set before and after loading.
6. **Navigation obstacle bounds could use the pre-settling collider pose.** Physics transforms are synchronized before deriving a newly placed machine's navigation obstacle, with a placement regression checking its center.
7. **Save warnings incorrectly reported missing player references when no objective system existed.** The warning now belongs to the player-reference check.
8. **Interrupted hand crafting could leave the persistent UI marked busy.** The crafting data source now resets when a replacement scene loads; the restart/travel test seeds an in-progress craft UI state and verifies it clears.

## Highest-priority remaining work

### 1. Make save/load a consistent world snapshot

`SaveManager.Load()` restores machines, ore veins, player data and static WorldState in the same scene. `ItemPickup` and `EssenceSpawner` only read respawn state in Start; their existing availability/coroutines do not refresh on Load. `RealmGate` can open but cannot restore a closed state after loading an earlier realm. Thus player progress can rewind while the live world still reflects later actions. This is a code-confirmed gap; it is not covered by the New Game fix.

Add explicit world-state restoration hooks or a controlled scene reconstruction. Regression scenarios: save → gather herb → load; save before breakthrough → open gate → load; save during node cooldown → wait → load; repeat twice. Verify visuals, colliders, timers and inventory together.

### 2. Correct tutorial completion and persistence

`ObjectiveSystem.Update()` finds the furthest later objective with a satisfied state and completes every intervening step. An early breakthrough can therefore mark mining, construction and pill tasks complete without those actions. Its pill check accepts any active meditation/breakthrough buff, and the recipe check accepts a held output item. Only the objective index is saved, not partial event progress.

Track completion/evidence for individual objectives, accept out-of-order actions explicitly, and persist partial progress. Do not infer that all prerequisites happened from one late milestone. Test building early, consuming the wrong pill, loading halfway through a multi-item objective and returning through a portal.

### 3. Define pill persistence across travel and saves

`PillBuffSystem` is scene-local. Awake resets global buffs; destruction expires active buffs. Its tolerance/use-count dictionary is not saved. Travel can remove active effects and reset tolerance. Decide whether effects and tolerance are session/day state, then persist or transfer them accordingly. UI timers must agree with gameplay effects.

### 4. Run a human-controlled first-session playtest

Claude's recorded bot run completed 12/12 objectives in 1.7 minutes, with eight attacks, zero dodges, two hits and two stuck events. It used public methods for parts of construction/crafting/transfer, so it does not demonstrate mouse usability, discovery, pacing or combat quality. The earlier report also acknowledges gate wedging and extractor art intersecting vein rocks.

Play gathering → construction → pipe connection → collection → pill crafting/consumption → breakthrough → gate entirely through player controls. Record confusion and stuck points. Fix camera/selection issues, gate collision and jump/landing foot sliding before adding more content.

Direct viewport inspection in this audit confirmed a fresh Mortal HUD at 10/100 Qi, objective 1/12 and an empty inventory. It also exposed presentation work: the controls card stays visible behind the translucent inventory, empty inventory has no explanatory message, and labels mix German and English. Hide/dim onboarding while another panel is open, add empty states, and choose one UI language.

### 5. Establish a stable save format and performance budget

SaveData has no schema version; machine and recipe lookup still depends on asset names. Grid footprint semantics have also changed since older saves. Add versioned migrations and stable IDs before meaningful long-term progress accumulates.

Profile a standalone build with the current environment and a representative busy factory. Measure frame times, allocations, machine/pipe update cost and memory. Then optimize measured hotspots; avoid choosing targets from scene size alone.

## Recommended next milestone

A reliable first-session vertical slice: a new player can complete the full factory-to-breakthrough loop through normal controls, save and load at each stage, travel away and return, and start a genuinely fresh game twice without stale state or broken UI. Prioritize that milestone before more machines, realms, enemies or final environment art.

## Validation record

- Full Edit Mode suite: **74 passed, 0 failed** (`Audit-Full-EditMode.xml`).
- Full Play Mode suite after the player/UI ownership, scene binding, objective restore and machine fixes: **20 passed, 0 failed** (`Audit-Full-PlayMode.xml`).
- Final targeted lifecycle rerun including interrupted crafting: **1 passed, 0 failed** (`Audit-SessionLifecycle.xml`).
- The lifecycle test submits the actual New Game UI button event twice after seeding a higher realm, Qi and inventory. It checks the player, save coordinator, visible data sources, tutorial, pause state, continued Qi/inventory/crafting events, and an ordinary Universe reload with the persistent player.
- Factory restoration checks buffers, recipes, paid in-flight batches, pipe connections, cost units and unchanged grid occupancy. Placement checks navigation obstacle alignment.
- These are automated Play Mode tests plus direct Unity inspection. No new claim of a complete human-controlled combat/building/movement playthrough is made.
- Save protection confirmed the original on-disk save was absent; the tests and protected preview restore that absence. A separate snapshot of the live player state before test seeding remains at `Library/SessionAudit/liveBeforeNewGame.json`.
