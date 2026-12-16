# Design vs. Game: Comparison and Plan

*15 December 2026. Compares [GAME_DESIGN.md](GAME_DESIGN.md) with the code as it is today and
lays out the work for the vertical slice (phase 2 of [GAME_ROADMAP.md](GAME_ROADMAP.md)).*

Paths are relative to `Assets/_Project/`. Numbers are placeholders for balancing.

## Status (15 December 2026)

All nine work packages are implemented and covered by automated tests. **The hand tests are still
open.** WP-1 was done in a separate pass; WP-2…WP-9 followed in one pass.

| WP | Where it landed |
|---|---|
| WP-1 | 25 `RealmDefinition` assets, 7 major realms; `qiThreshold`, `qiCeiling` on last steps |
| WP-2 | `PlayerStats` (`MaxQi`, `AbsorbCultivationQi`, `AdvanceSubStages`, `EnterNextMajorRealm`), `RealmAdvance`, `MaxQiChangedEvent`; Mortal regenerates now (base rate 1/s) |
| WP-3 | `PillData.kind` (Utility / Cultivation / Meridian), `qiAmount` + `qiCap`, `meridianShare` (share of the realm's `meridianCap`); tolerance on utility pills only; Breakthrough Pill chain deleted; new Meridian Opening Pill |
| WP-4 | `Simulation/Factory/QiBreaker` (trips at 0, restarts at 25%), shared by live and background factory, saved as `factoryTripped` |
| WP-5 | `Gameplay/Factory/MedicineBath` + `Data/Machines/MedicineBath.asset` + `P_MedicineBath.prefab` (lotus basin with a rear inlet, dedicated icon and liquid surface), bath lists on each realm's last step, bath panel in `BreakthroughController` |
| WP-6 | HUD goal line (`QiGoalLabel`) and power line (`PowerLabel`: regen vs. factory draw, outage); pill notification lists max-Qi / regen / refill gains |
| WP-7 | No veins and no building in minor realms; `LootCache` wreckage (`realm_<seed>_cache_<i>`, `P_WreckageCache` with a removable lid); alternate recipes (`isAlternate`, `RecipeUnlocks`, saved as `foundRecipeIds`); crystal and jade veins moved to the valley terrace, flowering `P_SpiritGrass` pickups in the clearing; a PlayMode test checks every recipe input is craftable or found in the valley |
| WP-8 | Slice chain: … consume the pill → reach the Mortal ceiling → build a bath → break through in the bath. Recipe gates follow "entering realm k unlocks the pill for k+1" |
| WP-9 | Save version 4 (no migration); this status; GAMEPLAN.md marked superseded |
| Qi scaling (16 Dec) | `MachineData.QiDraw(recipe)` = rate × `RecipeData.QiScale` (base regen of the unlocking realm), billed in `Processor`; `RecipeData.ScaledQiCost` for hand-crafting; `PlayerStats.healCostShare` (full heal = 10% of max Qi). Tests: `QiScalingTests`, `FactoryChainTests.TierRecipe_*` |
| Transport gate (16 Dec) | SpiritPipe / Splitter / Merger `requiredCultivationRealm` = Qi Refinement I; `MachineData.IsUnlockedAt` used by `PlacementValidator`, `PipeRouter` (both pipe entry points) and the build menu; slice step 7 is now "Run the chain by hand", "Connect the chain with Spirit Pipes" follows the bath breakthrough |
| Sub-stage perks (16 Dec) | `RealmDefinition.perkMoveSpeed/perkJumpHeight/perkBuildReach/perkPipeReach` (running totals); applied in `PlayerLocomotion` (speed, jump force ×√(1+h)) and `BuildModeController.BuildRange` / `EffectivePipeLength`; announced by `RealmAdvance`, listed on the inventory stats page |
| Meridian tiers (16 Dec) | `PillData.meridianTier` + `MeridianReach`; `PlayerStats.AddMeridian(amount, reach)`; 5 new pills (Earth Vein, Golden Channel, Soul Channel, Four Axis, Heavenly) with Pill Press recipes gated at each realm's first step |
| Volume (16 Dec) | `Data/DataTemplates/ProductionPlan` (machine-seconds per recipe, raw materials, machines for a time window); cultivation pill `qiAmount` rescaled, Qi Refinement bath ×3. Tests: `ProgressionRulesTests` |
| Spirit Field (16 Dec) | `MachineType.SpiritField` (appended), `Data/Machines/SpiritField.asset`, `P_SpiritField.prefab` (Mixer body + sprouts, placeholder), recipes `PlantSpiritHerb` / `PlantSpiritGrass`; `ProductionPlan` nets out self-seeding inputs; background production runs it |

---

## 1. Summary

The factory side is in good shape and mostly stays. The cultivation side has to be rebuilt.

- **Stays:** factory simulation, machines, spirit pipes, splitters and mergers, Qi conduits, the
  factory drawing on the player's Qi (also while away), recipes gated by realm, crafting, light
  combat, meditation healing.
- **Changes:** maximum Qi becomes a value the player grows with pills, not a fixed number per
  realm. The Qi network gets a proper outage with a restart threshold. Pills get a hard cap.
- **Removed:** the separate cultivation bar, breakthrough odds, failure and insight, the
  Breakthrough Pill, most of the 79 realm assets (they become about 25), mining and building in
  minor realms.
- **New:** the medicine bath, meridian pills, realm ceilings, loot caches and alternate recipes
  in minor realms.

The biggest risk is the realm cut. 45 of the 49 recipes, 15 of the 17 pills and 4 minor-realm
biome configs point at a realm asset, and **a missing realm reference means "unlocked from the start"**
(`RecipeData.IsUnlockedAt`). Deleting realm assets without remapping those references would
silently unlock the whole late game.

## 2. Comparison

### 2.1 Qi and cultivation

| Design rule | Today | Verdict | Where |
|---|---|---|---|
| One Qi pool for cultivation and power | Two values: `currentQi` (power) and `cultivationProgress` (a separate bar toward the next realm) | **Change:** remove `cultivationProgress` | `Gameplay/Player/PlayerStats.cs` |
| Maximum Qi grows with pills, permanently | `MaxQi` is read from the realm asset (`qiCapacity`) | **Change:** store maximum Qi on the player | `PlayerStats.cs`, `Data/DataTemplates/RealmDefinition.cs` |
| Pill Qi above the maximum becomes the new maximum (150/200 + 70 → 220/220) | `ApplyQi` clamps every gain to the capacity | **Change** | `PlayerStats.ApplyQi` |
| Realm is defined by maximum Qi | Realm is an explicit field changed by a breakthrough roll | **Change:** sub-stage follows maximum Qi; major realm changes only in the bath | `PlayerStats`, `Gameplay/Progression/BreakthroughSystem.cs` |
| Each major realm has a hard ceiling | Not present (cultivation overflow is capped at 2× the requirement) | **New** | `RealmDefinition` |
| Regeneration = realm base rate | `baseQiRate` per realm asset, meditation as a multiple of it, flat floor for Mortal | **Keep** | `PlayerStats.PassiveQiRate` |
| + meridian pills raise regeneration permanently, cap rises per major realm | Not present | **New** | `PlayerStats`, `PillData` |
| Meditation: faster regen, healing | Yes, plus slow permanent cultivation (`meditationCultivationRate`) | **Keep**, remove the cultivation part | `PlayerStats.Update` |
| Breakthroughs never fail | Success chance per realm (0.9 above Foundation), bottleneck penalty, Qi loss on failure, insight | **Remove** | `BreakthroughSystem.cs`, `Presentation/UI/Breakthrough/BreakthroughController.cs` |
| Abilities cost a tiny amount of Qi | Qi Leap costs a flat 4 Qi | **Keep** (4 of 100 early, negligible later, as designed) | `Gameplay/Player/Movement/PlayerLocomotion.cs` |
| Death | Costs 20% of current Qi | **Keep:** with a permanent maximum it now costs power, never progress | `PlayerCombatController.Survival.cs` |

### 2.2 Pills

| Design rule | Today | Verdict |
|---|---|---|
| Cultivation pills give Qi that raises the maximum | `cultivationBoost` feeds the separate bar; `qiBoost` refills only | **Change:** one `qiAmount` that can overflow |
| Hard cap per pill; above it the pill only refills | Only a *minimum* realm (`requiredRealm`) exists | **New** field; keep or drop the minimum (decision D4) |
| Meridian pills | None | **New** pill kind |
| Utility pills with temporary boosts | Warrior, Iron Marrow etc. via `PillBuffSystem` | **Keep** |
| Breakthrough odds bonus | `breakthroughBonus`, Breakthrough Pill, `CultivationBuffs.BreakthroughBonus` | **Remove** |
| Daily tolerance (`maxDailyUses`) | Exists | **Keep for utility pills;** cultivation pills should have none, or the bath and large volumes stop working |

Today's 17 pills: 14 cultivation pills spread over the 79-step ladder, 2 utility pills, 1
Breakthrough Pill. For the slice we need two cultivation pills (Qi Gathering, Foundation), one
meridian pill and the existing utility pills.

### 2.3 Factory power

| Design rule | Today | Verdict | Where |
|---|---|---|---|
| Machines draw Qi per minute from the pool | Yes, charged per factory tick | **Keep** | `Gameplay/Factory/QiNetwork.cs` (`RecordWork`, `EndStep`) |
| Also while the player is away | Yes, scenes not loaded keep running | **Keep** | `Persistence/BackgroundProduction.cs` |
| Empty pool: the whole factory trips | Machines lose power as soon as Qi is 0 | **Keep** | `QiNetwork.HandleQiChanged` |
| ...and restarts only at a refill threshold (~25%) | Power returns at Qi > 0, so machines flicker on and off | **Change:** add the threshold, shared by live and background production, saved | `QiNetwork`, `BackgroundProduction`, `Simulation/Factory/FactoryWorld.cs` |
| Priority switches (mid-game) | None | Later, not in the slice | |

### 2.4 Progression and realms

| Design rule | Today | Verdict |
|---|---|---|
| 7 major realms, 3–4 sub-stages each (~25 steps) | 79 realm assets in 23 major realms | **Change:** cut and re-author; remap every reference (see section 1) |
| Major breakthrough in the medicine bath | Breakthrough button with odds | **New** building; **remove** the button flow |
| Bath requirement list per major realm | None | **New** data on the realm asset |
| Next pill's recipe unlocks on entering a major realm | Recipes have `requiredRealm` | **Keep** the mechanism, re-author the data |
| Sub-stage rewards: speed, jump, inventory, reach | Realms give damage, defense, stamina, spirit sense, Qi Leap | **Change** later; the slice keeps today's rewards |
| Vertical slice objectives | Chain ends with "Consume the pill", "Break through to Qi Refinement I" | **Change:** extend to filling the bath and reaching Foundation |

### 2.5 World

| Design rule | Today | Verdict |
|---|---|---|
| All raw materials on the map from the start | Valley ore veins exist; `OreVeinData` has an optional `requiredRealm`, unused today | **Keep;** later use it only for "needs a better extractor" |
| Minor realms are crash sites: pills, ingredient bundles, alternate recipes | Minor realms spawn ore veins, essences and enemies; machines can be built there and keep running from home | **Change:** no veins, no building; add loot caches |
| Alternate recipes | None | **New:** a recipe flag plus a "found" unlock that is saved |
| NPCs stay in place | They do | **Keep** |

## 3. Decisions needed before coding

| # | Question | Recommendation |
|---|---|---|
| D1 | **Old saves.** The save format changes a lot (no cultivation bar, stored maximum Qi, bath contents). | **Decided:** no backwards compatibility. Old saves and test worlds may break; no migration code. |
| D2 | **Sub-stage advance:** automatic when the maximum crosses the threshold, or a press while meditating? | Automatic for the slice, with a notification. The design defers this detail. |
| D3 | **Realm cut timing:** cut all 79 assets now, or only author the slice's realms? | Cut now. Everything keys off realm assets, and two ladders side by side would double the work. Higher realms get placeholder data. |
| D4 | **Pill minimum realm:** keep `requiredRealm` ("too strong for you yet") next to the new hard cap? | Drop it. The recipe unlock already decides when a pill appears. |
| D5 | **Machines already built in minor realms** (existing saves). | Covered by D1: a fresh start. |

## 4. Plan

Each work package ends with automated tests (written by Claude) and a short hand test (done by
you). Size: S ≈ a session, M ≈ 2–3, L ≈ 4+.

### WP-1 Cut the realm ladder (M)

- Create 7 major realms with their sub-stages (~25 assets) and chain them with `nextRealm`.
- Remap every reference before deleting the old assets: recipes, pills, minor realm biome
  configs, `VerticalSliceObjectives.asset`. Use a one-off editor script that maps each old realm
  to its new equivalent and reports anything it can't map.
- Remove `breakthroughSuccessRate`, `cultivationRequired` and `meditationCultivationRate` from
  `RealmDefinition`; add `qiThreshold` (maximum Qi needed to reach this step) and, on the last
  sub-stage of a major realm, the **ceiling**.
- **Tests:** every recipe, pill and config that pointed at a realm still points at one; the
  chain has 7 major realms and no gaps; thresholds rise strictly.
- **Hand test:** the recipe book shows the same early recipes as before, nothing late is open.

### WP-2 One Qi pool (M)

- `PlayerStats`: store maximum Qi; pill Qi overflows into the maximum; regeneration fills up to it;
  the sub-stage follows the maximum (D2); growth stops at the major realm's ceiling.
- Remove `cultivationProgress`, `AddCultivation`, `CultivationChangedEvent` and meditation
  cultivation. Meditation keeps faster regeneration and healing.
- Save: maximum Qi in place of cultivation progress (D1).
- **Tests:** 150/200 + 70 → 220/220; at full pool +70 → 270; machines drain current Qi but never
  the maximum; growth stops at the ceiling; save round trip.
- **Hand test:** eat a pill at full Qi and at half Qi, watch the maximum.

### WP-3 Pills: hard caps and meridian pills (S–M)

- `PillData`: `qiAmount`, `qiCap` (above it: refill only), a pill kind (cultivation, meridian,
  utility), `regenAmount` for meridian pills.
- `RealmDefinition`: a meridian cap per major realm. `PlayerStats`: a stored regeneration bonus up
  to that cap.
- Remove `breakthroughBonus`, the Breakthrough Pill asset and `CultivationBuffs.BreakthroughBonus`.
  No daily tolerance on cultivation and meridian pills.
- **Tests:** a pill above its cap refills but never raises the maximum; meridian bonus stops at
  the cap and grows again in the next major realm; utility buffs unchanged.
- **Hand test:** eat a Qi Gathering Pill above its cap; it only refills.

### WP-4 Power outage with a restart threshold (S)

- One shared breaker state: trips at 0 Qi, closes again at 25% of the maximum. Used by
  `QiNetwork` (live) and `FactoryWorld.Tick` / `BackgroundProduction` (away), and saved.
- Machine status shows "Outage" distinct from "Not connected".
- **Tests:** demand above regeneration produces one clean trip and one restart, never flicker;
  live and background production behave the same; the state survives a save.
- **Hand test:** overbuild, watch the factory go dark and come back at 25%.

### WP-5 The medicine bath (L)

- New machine type `MedicineBath`, **appended at the end of `MachineType`** (the enum is stored by
  number in every machine asset). Accepts items by spirit pipe and by hand, consumes no Qi.
- `RealmDefinition`: a requirement list (item + amount) on each major boundary.
- The bath stores deliveries toward the list, shows progress, and offers the breakthrough when the
  list is complete and the player is at the ceiling. Stepping in moves the player into the next
  major realm, empties the bath and starts the next list.
- Replace `BreakthroughSystem`'s roll with this flow; strip odds, insight and failure from the
  system, the UI and the save.
- **Tests:** partial deliveries persist through a save; wrong items are refused; no breakthrough
  below the ceiling or with an incomplete list; the realm changes exactly once.
- **Hand test:** pipe pills into the bath, fill it, step in.

### WP-6 HUD and power readout (S–M)

- One Qi display: current / maximum, the next sub-stage threshold and the major realm ceiling.
- A power line: regeneration vs. machine demand, so balance is visible at a glance.
- Remove the cultivation bar and the odds panel.
- **Tests:** UI binding tests for the new values; the Escape and visibility rules from earlier bugs
  still hold.
- **Hand test:** read your power balance while adding machines.

### WP-7 Minor realms as crash sites (M)

- Remove ore veins from minor realm configs; block building in minor realms.
- Loot caches placed by the generator, guarded by the existing enemies: ready-made pills,
  ingredient bundles, sometimes an alternate recipe. Reuse `Data/LootSystem.cs`.
- Alternate recipes: a flag on `RecipeData`, unlocked by a found manual, saved, shown in the recipe
  book.
- **Tests:** generated realms contain caches and no veins; loot is deterministic per seed;
  placement is refused in a minor realm; a found recipe survives a save.
- **Hand test:** loot a cache, learn an alternate recipe, use it at home.

### WP-8 Slice content and balance (M)

- Two cultivation pills with caps (Qi Gathering for Qi Refinement, Foundation for Foundation
  Establishment), one meridian pill, the bath list for Foundation Establishment.
- Pill counts large enough that throughput matters: a single slow machine should take hours, a
  balanced line about 15 minutes.
- Objective chain: extend it past "Consume the pill" to building and filling the bath.
- **Tests:** an economy test that simulates the slice and checks the time targets.
- **Hand test:** play Mortal to Foundation Establishment.

### WP-9 Clean-up (S)

- Remove dead code and fields, update `ARCHITECTURE.md` and the memory notes, mark `GAMEPLAN.md`
  as superseded.

**Order:** WP-1 → WP-2 → WP-3 → WP-4 → WP-5 → WP-6 → WP-7 → WP-8 → WP-9. WP-4 and WP-7 are
independent of the pill work and can move earlier if useful.

## 5. Traps to keep in mind

- **A null realm reference unlocks content.** Remap before deleting (WP-1).
- **`MachineType` is append-only.** The bath goes at the end.
- **Qi sources must stay proportional** to the maximum over the ladder. With player-grown maximum
  Qi this matters more: pill amounts, regeneration and machine draw should be authored per realm,
  not as flat numbers that decay.
- **Healing must cost less Qi than dying** (`qiPerHealth × 100` < 20% of the smallest pool). Check
  again once maximum Qi values change.
- **Large volumes** need the bath and cultivation pills free of daily tolerance, or the volume
  rules can't work.
