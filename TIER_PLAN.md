# Tier Plan: tiers 0–3 (Mortal → Golden Core)

*Phase 3 of [GAME_ROADMAP.md](GAME_ROADMAP.md). Written 16 December 2026.*
*Rules: [GAME_DESIGN.md](GAME_DESIGN.md). Everything below is **[Proposed]** unless marked otherwise; the numbers are what
is in the data today, so the hand test can judge them directly.*

A tier is one major realm. Each tier should change how the game plays, add one production chain on top of the old ones,
and end in a bath list that the factory has to scale for.

## How the numbers are measured

- **One machine:** total machine time through the whole recipe tree of a bath list, as if one machine of each kind did
  everything in turn (`ProductionPlan.TotalMachineSeconds`).
- **15-minute line:** how many machines a line needs so that every step finishes within 15 minutes
  (`ProductionPlan.MachinesFor(900)`).
- Only recipes unlocked at the realm's last step count; herbs come from Spirit Fields from Foundation on.
- **Pills by hand:** (realm ceiling − Qi at entry) ÷ Qi per cultivation pill, with a full pool.
- `ProgressionRulesTests` checks that each of these grows from tier to tier.

## Overview

| Tier | Realm | New way to play | Cultivation pill (Qi / cap / by hand) | Meridian pill (cap) | Bath: one machine / 15-min line |
|---|---|---|---|---|---|
| 0 | Mortal | Mine, hand-craft, run a 2-machine chain by hand | Iron Marrow (150 / 400 / 2) | none | 1 min / 3 machines (tutorial) |
| 1 | Qi Refinement | **Pipes, splitter, merger.** Passive regeneration, Qi Leap | Qi Gathering (85 / 3,000 / ~31) | Meridian Opening (11.75 Qi/s) | 1.9 h / 8 |
| 2 | Foundation | Spirit stone chain, first nectar, spirit fields, crash sites with alternates | Foundation (240 / 15,000 / 50) | Earth Vein (60 Qi/s) | 4.4 h / 23 |
| 3 | Golden Core | Jade and lightning, nectar on nectar, the first big line | Golden Core (600 / 60,000 / 75) | Golden Channel (244 Qi/s) | 10.5 h / 48 |

Sub-stage perks rise by +1.5% move speed, +2% jump height, +0.5 m build reach and +1 m pipe reach per step, so
Golden Core Peak (step 12) has +18%, +24%, +6 m and +12 m.

## Tier 0: Mortal (tutorial) **[Built]**

- **Machines:** Qi Conduit, Resource Extractor, Crusher, Furnace, Mixer, Distiller, Condenser, Pill Press, Storage,
  Item Barrel, Medicine Bath. No pipes: Take All and Insert in the machine panel move goods.
- **Recipes:** Crush Iron Ore, Smelt Iron / Copper, Refine / Press Iron Marrow Pill, Brew / Press Basic Pill. The Qi
  Gathering line opens here too (Mix Spirit Powder, Distill Iron Essence, Press Qi Gathering Pill), so it is ready
  before Qi Refinement needs it.
- **Bath:** 6 Iron Ingots + 1 Iron Marrow Pill.
- **Goal:** learn mining, a machine chain, Qi as power, and the bath, within the vertical slice.

## Tier 1: Qi Refinement (steps 1–4)

- **New:** Spirit Pipe, Splitter, Merger (decided). This is the first time throughput can be planned.
- **Recipes opened on entry:** Distill Fire Essence, Crush Spirit Stone, Condense Earth Essence, Mix Marrow Base,
  Refine Foundation Nectar, Press Foundation Pill (next tier's pill, per the unlock rule), Press Meridian Opening Pill.
  Step 2 adds Distill Water Essence.
- **Cultivation:** ~31 Qi Gathering Pills from 400 to the 3,000 ceiling. The Basic Pill (85 Qi, cap 1,700) is the cheaper
  early alternative.
- **Meridian:** Meridian Opening Pill = 2 Spirit Powder + 1 Fire Essence (Pill Press, 8 s); 10 doses fill the cap.
- **Bath:** 60 Qi Gathering Pills + 60 Iron Essence + 120 Copper Ingots.
  - 113 machine-minutes. The slowest step is Distill Iron Essence at 40 minutes, so two distillers are the first real
    ratio decision.
  - Raw: 400 Iron Ore, 360 Copper Ore.
- **Feel to test:** does a two-branch pipe layout (iron → essence, copper → ingot) with one splitter appear naturally?

## Tier 2: Foundation Establishment (steps 5–8)

- **New:** spirit stone and nectar chains; minor realms open (Barren Wastes at step 5) with alternate recipes in their
  wreckage.
- **Recipes opened on entry:** Refine Jade, Refine Golden Core Nectar, Press Golden Core Pill, Press Earth Vein Meridian
  Pill. Step 6 adds the Warrior Pill (utility). Step 8 adds Condense Lightning Essence.
- **Cultivation:** 50 Foundation Pills from 3,000 to 15,000.
- **Meridian:** Earth Vein Meridian Pill = 2 Spirit Powder + 1 Earth Essence + 1 Marrow Base (12 s).
- **Bath:** 40 Foundation Pills + 30 Marrow Base + 30 Earth Essence.
  - 266 machine-minutes. The slowest step is Condense Earth Essence at 70 minutes, closely followed by Crush Spirit
    Stone at 61 minutes. The 80 herbs take 13 field-minutes.
  - Raw: 453 Iron Ore, 307 Spirit Stone, 80 Copper Ore, and one herb as the first seed.
- **Spirit Field** (decided; built 16 December with a placeholder look): Plant Spirit Herb = 1 Spirit Herb + 2 Spirit Stone
  Dust → 4 herbs (30 s); Plant Spirit Grass = 1 Spirit Grass + 2 Iron Dust → 3 grass. Part of the harvest goes back in
  as seed. The bath numbers below already count field time for herbs.

## Tier 3: Golden Core (steps 9–12)

- **New:** jade and lightning; nectars refined from nectars (Foundation → Golden Core → Soul Nourishing).
- **Recipes opened on entry:** Refine Soul Nourishing / Divine Sea Nectar, Press Divine Sea / Soul Nourishing Pill,
  Press Golden Channel Pill.
- **Cultivation:** 75 Golden Core Pills from 15,000 to 60,000.
- **Meridian:** Golden Channel Pill = 2 Spirit Powder + 1 Refined Jade + 1 Lightning Essence (16 s).
- **Bath:** 60 Golden Core Pills + 40 Refined Jade + 30 Lightning Essence.
  - 627 machine-minutes. The slowest steps are Crush Spirit Stone (140 minutes), Refine Jade (93 minutes) and
    Condense Earth Essence (90 minutes). The 300 herbs take 50 field-minutes.
  - Raw: 560 Iron Ore, 700 Spirit Stone, 320 Jade Fragment, 120 Copper Ore, 60 Crystal Shard.

## Open questions for the hand test

1. **Machine tiers.** Every production machine is available from Mortal at speed 1. Faster variants (Mk II from
   Foundation, Mk III from Golden Core) would turn "build 42 machines" into "upgrade and rebuild". This is the next
   structural decision.
2. **Spirit Field look.** It reuses the Mixer body with sprouts on top; it needs its own model in the art pass.
3. **Meridian dose count.** 10 doses per tier is cheap. Lowering `meridianShare` to 0.04 (25 doses) would keep the
   meridian line running longer.
4. **Pill clicks.** About 31, 50 and 75 hand-taken pills per tier are tolerable. Beyond Golden Core the pill satchel
   (deferred) becomes necessary.
5. **Lightning Essence at step 8.** It opens on the last Foundation step and is only needed from Golden Core on, so it
   could move to the Golden Core entry to keep tier 2 smaller.
6. **Inventory slots as a perk.** The player's bag has no slot limit today, so that perk has nothing to grow. Either the
   bag gets a limit or the perk is dropped.
