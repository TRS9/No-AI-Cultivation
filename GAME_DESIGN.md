# Game Design — Prison Realm: Alchemy Factory

*How the systems work in detail. Updated 15 December 2026, after the external review.*
*The big picture is in [GAME_CONCEPT.md](GAME_CONCEPT.md); the plan is in [GAME_ROADMAP.md](GAME_ROADMAP.md).*

Every rule carries one of three tags:

- **[Decided]**: the designer has said so.
- **[Proposed]**: a suggestion that follows from the decided points; confirm or change it.
- **[Open]**: still to answer (collected in section 7).

Numbers in examples are placeholders that only show the shape of a rule. Real values come from
balancing.

---

## 1. Design pillars

1. **The factory comes first.** Anything that doesn't feed the factory, or get fed by it, is
   secondary. A bottleneck should push the player to build, never to wait. **[Decided]**
2. **Cultivation is the progression gate,** like Satisfactory's phases and milestones.
   **[Decided]**
3. **Predictable and safe.** Nothing breaks, decays or gets attacked; breakthroughs never fail.
   Hours of automation are never thrown away by bad luck. **[Decided]**
4. **Every major realm changes how you play,** not only the numbers. **[Decided]**
5. **The world feeds the factory.** Exploration and minor realms exist to bring back finds,
   recipes and insights, never to replace production. **[Decided]**

## 2. Qi: cultivation and power in one pool

### 2.1 The pool **[Decided]**

There is **one** Qi pool. It is the player's cultivation and the factory's power at the same
time.

- **Maximum Qi:** the most Qi your body holds, for example 200. Your realm is defined by it.
- **Regeneration:** the pool refills by itself at a rate per minute, faster while you meditate.
- **Machines draw from the pool.** Every running machine uses some Qi per minute, through Qi
  conduits. The factory keeps drawing while you are away, for example in a minor realm.
- **Balance is the goal.** If regeneration covers the machines' use, the pool stays full. If
  you build beyond that, it drains.
- **Abilities cost a very small amount of Qi** (Qi Leap, techniques). In the first hour that asks
  for a little care, never more.

**In Satisfactory terms:** maximum Qi is the battery, regeneration is the power plants, and the
machines are the consumers. The medicine bath (2.6) is the Space Elevator.

### 2.2 Power outage **[Decided]**

- When the pool hits zero, **the whole factory trips off** cleanly, like a blown fuse.
- It **restarts only once the pool has refilled to a set share**, for example 25%. Without that
  threshold the machines would flicker on and off every tick.
- Nothing is lost or damaged; machines continue where they stopped.
- **Mid-game unlock:** priority switches that decide which part of the factory gets Qi first,
  like Satisfactory's Priority Power Switch. Not part of the vertical slice.

### 2.3 Where regeneration comes from **[Decided: both]**

- **The realm gives a base rate.** Climbing always gives you more power, so you never get stuck.
- **Meridian pills raise regeneration permanently** on top of that, up to a hard cap.

**Closing the "build, cap, delete" loophole.** **[Decided]**
With a fixed cap, a player could run a sloppy meridian line once, hit the cap, tear the line
down and never need it again. To prevent that, **each major realm raises the meridian cap** and
needs a better meridian pill. The meridian line has to grow with the factory, like power plants
in Satisfactory.

### 2.4 How pills add Qi **[Decided]**

Most pills give an amount of Qi, and that Qi can go **above** your maximum. Whatever you end up
with becomes your new maximum:

> You have 150 of 200 Qi. A pill gives 70. You now have 220 Qi, and 220 is your new maximum.

- A pill first refills what is missing, and the rest raises the maximum. A balanced factory
  (full pool) therefore cultivates faster, because no pill is spent on refilling.
- The new maximum is permanent. You regenerate back up to it even after the factory drains you.
- **Every major realm has a hard ceiling.** Pills taken by hand carry you through the sub-stages
  up to that ceiling, and no further; above it they only refill. Only the medicine bath (2.6)
  takes you into the next major realm. **[Decided]**

### 2.5 Pill hard caps **[Decided]**

Every cultivation pill stops raising your maximum above a certain value. Low pills can't carry you
through high realms, so every realm needs a better pill and a new production chain.

- **Above its cap, a pill still refills Qi up to your maximum.** Old pills are never dead
  inventory; they are an emergency battery while exploring or expanding the grid. **[Decided]**

### 2.6 The medicine bath: the Space Elevator **[Decided]**

The medicine bath works like Satisfactory's Space Elevator. It is the major-realm breakthrough,
not a power source.

- **Each major breakthrough has a requirement list** in the bath, for example "400 Foundation
  Pills, 1,000 Qi Gathering Pills, 50 Golden Core Nectars". *(placeholder)*
- **Spirit pipes deliver into the bath** until the list is complete. Large volumes and several
  products at once are the point: this is where throughput matters.
- **When the bath is complete,** you get in and break through into the next major realm, like
  launching the Space Elevator. You trigger it yourself, with a visual and audio payoff.
- **The bath does nothing else.** It doesn't feed Qi while you build or explore, and it doesn't
  count as a power plant.

**Two ways of cultivating** **[Decided]**

| | Sub-stages (Initial → Middle → Late → Peak) | Major realm (e.g. Qi Refinement → Foundation) |
|---|---|---|
| Satisfactory analogue | HUB milestones | Space Elevator phase |
| How | Take pills by hand; their Qi raises your maximum | Fill the medicine bath's requirement list, then get in |
| Limit | Up to the major realm's hard ceiling | — |

- **A pill satchel** that takes pills for you from your inventory, so climbing the sub-stages
  doesn't mean clicking "eat" hundreds of times, is a later convenience. **[Deferred]**

### 2.7 Worked example *(placeholder numbers)*

| Moment | Qi / maximum | Regeneration | Machine use | What happens |
|---|---|---|---|---|
| Qi Refinement, Middle | 2,000 / 2,000 | 200/min | 10 machines × 20 = 200/min | Balanced: the pool stays full |
| Two more machines | falling | 200/min | 240/min | Drains 40/min; trips after 50 min, restarts at 25% |
| A meridian pill line runs; you take the pills | rising | 250/min | 240/min | Balanced again with room to spare |
| You take Qi Gathering Pills at a full pool (+10 each) | rising to 3,000 | … | … | Middle → Late → Peak; at 3,000 the Qi Refinement ceiling stops further growth |
| Medicine bath fed by pipe until its list is complete | 3,000 / 3,000 | … | … | You get in: Foundation Establishment |
| Foundation Establishment | 3,000 / 3,000 | higher base | … | Qi Gathering Pills now only refill. Foundation Pills are needed to grow |

## 3. Realms and progression

### 3.1 The ladder **[Decided: 7 major realms]**

The full 23-realm, 79-step ladder is cut. A solo project cannot author 23 truly different factory
tiers, and realms that differ only in numbers lose their magic. Every major realm must change how
the game plays.

**The ladder (7 major realms, 3–4 sub-stages each):** **[Decided]**

The right-hand column is a first draft. What each realm introduces is detailed later, once the
base structure of the game stands. **[Deferred]**

| # | Major realm | What changes in play (draft) |
|---|---|---|
| 1 | Mortal | Carry by hand, gather herbs, first furnace and crusher; tutorial |
| 2 | Qi Refinement | Spirit pipes, splitters and mergers: the first real automation |
| 3 | Foundation Establishment | Spirit fields and farming machines: living resources |
| 4 | Golden Core | By-products and recycling, pill breakdown, more complex chains |
| 5 | Nascent Soul | To be decided (formation arrays as long-range transport is one idea) |
| 6 | Soul Transformation | Flight, sky islands, vertical building |
| 7 | Ascension | Huge endgame arrays and the Realm-Breaking Pill; break the seal |

- **Sub-stages** (for example Initial, Middle, Late, Peak) each need pills too, because only
  pills raise the maximum. **[Decided]**
- **Sub-stage rewards** are the ones that speed up building: movement speed, jump height,
  inventory slots, build reach, pipe-placement reach. **[Decided]**
- **Major breakthroughs** happen in the medicine bath (2.6); sub-stages are reached by taking pills
  by hand. Neither can fail. **[Decided]**
- **Seven major realms are confirmed;** a low number is preferred. **[Decided]**

### 3.2 Unlock timing **[Decided]**

Entering a major realm unlocks the recipe, and if needed the machines, for the pill that carries
you through the *next* one. The player gets the next goal the moment the celebration ends, and
spends each realm building the chain that leads out of it.

### 3.3 Other ways to gain recipes **[Proposed]**

| Satisfactory | Here |
|---|---|
| M.A.M. research | **Insight:** study a found herb, ore or relic to learn a new or alternate recipe |
| Hard drives at crash sites | **Ancient manuals / inheritance fragments** found in minor realms, giving alternate recipes **[Decided]** |

## 4. Pills

### 4.1 Pill families

| Family | Purpose | Status |
|---|---|---|
| Cultivation pills | Give Qi that raises the maximum, up to their hard cap; refill above it | [Decided] |
| Meridian pills | Raise regeneration permanently, up to a cap that rises with each major realm | [Decided] |
| Utility pills | Temporary boosts: speed, mining, combat, production | [Decided] |

### 4.2 Volume: the factory must be worth scaling **[Decided]**

If a realm needs only 10–50 pills, one slow pill press and a 20-minute walk solve it, and ratios,
splitters and throughput never matter. So:

- **Pill counts grow fast.** From about the second or third major realm, a single slow machine
  would need hours, while a well-balanced line finishes in about 15 minutes.
- **Old products are consumed in volume,** not only occasionally broken down: older pills and
  intermediates go into higher recipes, building materials and machine upgrades.
- **The medicine bath** (2.6) is the big volume sink: its requirement lists are what the factory
  scales for.

## 5. The factory

### 5.1 Resources **[Proposed grouping of existing content]**

| Group | Examples in the project | Source |
|---|---|---|
| Ores | Copper Ore, Iron Ore, Spirit Stone, deep nodes | Ore veins and extractors |
| Herbs | Spirit Herb, Spirit Grass | Gathered by hand early; spirit fields with farming machines from Foundation Establishment **[Decided]** |
| Minerals | Jade Fragment, Crystal Shard | Veins in specific biomes |
| Essences | Fire, Water, Earth, Iron, Lightning | Distilled or condensed from materials |
| Intermediates | Ingots, dusts, Spirit Powder, Refined Jade, Marrow Base, Breakthrough Base | Machines |
| Nectars | Realm nectars | Refining stage before pills |
| Pills | Cultivation, meridian and utility pills | Pill Press, the end of most chains |

### 5.2 Machines and logistics

- **Today:** 13 machine types (Furnace, Crusher, Mixer, Distiller, Condenser, Pill Press,
  Resource Extractor, Storage, Item Barrel, Spirit Pipe, Splitter, Merger, Qi Conduit) on a 2 m
  build grid.
- **New:** the medicine bath (2.6), farming machines, a pill-breakdown machine, priority switches.
- **Transport:** spirit pipes play the role of conveyor belts; items visibly flow. Carry by hand
  first, unlock pipes in Qi Refinement. **[Decided]**
- **The factory is safe.** Nothing breaks, decays or gets attacked. **[Decided]**
- **Growth per realm** **[Proposed]**: faster or larger machine variants, new processes, by-products
  that must be routed or reused, building materials and machine upgrades made from older products.
- **Later conveniences** **[Open]**: blueprints, vertical building and foundations, drones.

### 5.3 Minor realms: the crash sites **[Decided]**

Minor realms work like Satisfactory's crash sites. They are places to explore and loot, not
places to mine or build.

- **What you find:** ready-made pills, bundles of ingredients, and **alternate recipes** (ancient
  manuals, inheritance fragments) for pills and intermediates.
- **No ongoing mining, no outposts, no portal pipes.** What you find, you carry home.
- **All production happens in the prison valley.**

### 5.4 Resources are not the gate **[Decided]**

- **Every raw material is already on the map** from the start.
- **The gate is machines and recipes.** Without the right extractor you can't mine a deposit, and
  without the recipe you can't use what you have. Some deposits may need a special way of mining.
- So progress is never "find the new ore"; it is "unlock the machine and recipe that make the ore
  useful".

## 6. World, characters, combat, story and art

| Place | Role | Status |
|---|---|---|
| Prison valley ("Universe" today) | Main base and largest factory site | Exists |
| Grotto workshop | Early, sheltered workshop and tutorial space | Exists |
| Minor realms | Procedural biomes behind portals; crash-site style loot: pills, ingredient bundles, alternate recipes | Exists; role changed |
| Higher places | Sky islands reachable only by flying; an idea for later, not a resource gate | [Deferred] |

- **Combat:** very light, not an action RPG. It never threatens the factory and is never a
  progression path of its own. **[Decided]**
- **Players and platform:** solo, PC only. Co-op maybe later. **[Decided]**
- **Fellow prisoners:** 5–8 named NPCs who stay in place and handle trade, lore and recipe
  unlocks. They do not staff machines or run errands. **[Decided]**
- **Story:** light. Prison-escape premise and ending, then free play. Told through short scenes
  at major realms, found notes, and the visibly weakening prison seal. **[Decided; delivery
  Proposed]**
- **Art:** a simplified anime style inspired by Genshin Impact: flat painted gradients, clean
  silhouettes, few textures. Not chasing Genshin's density of detail. Characters made by hand.
  **[Decided]** Soft toon or ramp lighting and gradient skies; the palettes in `ART_DIRECTION.md`
  stay. Machines show their state through glowing Qi lines, steam, embers and a status light.
  Cyan is reserved for Qi. **[Proposed]**

## 7. Open questions

Nothing blocks the base structure right now. Deferred to the detail phase, after the base stands:

1. **What each major realm introduces** (section 3.1), including Nascent Soul.
2. **Pill satchel** (2.6).
3. **Outage restart threshold:** 25% to start with; a balancing value.
4. **Numbers:** Qi amounts, pill caps, bath lists, machine Qi use. All balancing.

## 8. Decision log

| Date | Decision |
|---|---|
| 2026-12-15 | Factory building is the top priority; cultivation is the progression gate, like Satisfactory's phases. |
| 2026-12-15 | Story stays light: prison-escape premise and ending, then free play. |
| 2026-12-15 | Breakthroughs never fail. Combat stays very light. Solo. |
| 2026-12-15 | Herbs are gathered early and farmed with machines later. |
| 2026-12-15 | The factory never breaks, decays or gets attacked. |
| 2026-12-15 | One Qi pool for cultivation and factory power. Machines draw Qi per minute, also while the player is away. |
| 2026-12-15 | Regeneration: a base rate from the realm, plus meridian pills that raise it permanently. |
| 2026-12-15 | Pills give Qi; Qi above the maximum becomes the new maximum (150/200 + 70 → 220/220). Every step needs pills. Each pill has a hard cap. |
| 2026-12-15 | Three pill families: cultivation, meridian, utility. The next pill's recipe is unlocked on entering a major realm. |
| 2026-12-15 | Abilities such as Qi Leap cost a very small amount of Qi. |
| 2026-12-16 | Qi prices scale with the ladder. A machine draws its rate × the tier of the recipe it runs (the base regeneration of the realm that unlocks the recipe, Mortal = 1); hand-crafting costs scale the same way; a full heal costs 10% of maximum Qi. Qi Leap stays a small flat cost, as decided above. |
| 2026-12-16 | Implemented as decided, numbers **[Proposed]**: pipes, splitter and merger unlock at Qi Refinement I (Mortal hand-carries with Take All / Insert). Sub-stage perks per step: +1.5% move speed, +2% jump height, +0.5 m build reach, +1 m pipe reach (Ascension Peak: +36%, +48%, +12 m, +24 m). Inventory slots are not a perk yet: the bag has no slot limit. |
| 2026-12-16 | One meridian pill per major realm (Qi Refinement → Ascension); each fills only up to its own realm's meridian cap, a tenth of that cap per dose. **[Proposed]** recipes in TIER_PLAN.md. |
| 2026-12-16 | Volume, numbers **[Proposed]**: hand-taken cultivation pills per major realm 30 → 50 → 75 → 100 → 125 → ~170; the Qi Refinement bath list tripled so every bath from the second major realm needs at least ~2 machine-hours. Measured by `ProductionPlan` (machine-seconds through the whole recipe tree). |
| 2026-12-16 | Spirit Field (appended `MachineType.SpiritField`), unlocked at Foundation: plants one herb or grass with fertiliser and harvests 4 or 3, so herbs are farmed instead of gathered. Numbers and look **[Proposed]**. |
| 2026-12-15 | Review accepted: |
| | • Cut the ladder from 23 major realms to 5–7, each a change in how the game plays. Replaces "keep all 23". |
| | • Outage trips the whole factory and restarts at a refill threshold; priority switches come mid-game. |
| | • Medicine bath for the breakthrough (refined below). |
| | • Pills above their cap still refill Qi. |
| | • Pill counts scale hard; old pills and intermediates are consumed in volume. |
| | • Sub-stage rewards: movement speed, jump height, inventory slots, build and pipe reach. |
| | • NPCs stay in place (trade, lore, recipe unlocks); no machine staffing. |
| | • Simplified anime look; PC only. |
| 2026-12-15 | Medicine bath = Space Elevator: a requirement list filled by pipe; when complete you get in and break into the next major realm. It does not feed Qi while you are away. |
| 2026-12-15 | Every major realm has a hard ceiling. Sub-stages are climbed by taking pills by hand; only the bath crosses into the next major realm. |
| 2026-12-15 | Seven major realms confirmed. |
| 2026-12-15 | Minor realms are crash sites: ready-made pills, ingredient bundles, alternate recipes. No mining, outposts or portal logistics there. |
| 2026-12-15 | The meridian cap rises with each major realm, so the meridian line stays useful. |
| 2026-12-15 | All raw materials exist on the map from the start; machines and recipes are the gate. |
| 2026-12-15 | Base structure first; what each realm introduces, the pill satchel and all numbers are detailed later. |
| 2026-12-15 | Dropped along the way: eating a fixed list of pills for every step (a list now exists only for the bath), generator buildings, a natural limit that pills exceed, two separate resources, keeping all 23 major realms, the bath as a power source, minor-realm mining and portal logistics, new deposits opened by region. |
