# Game Roadmap — Prison Realm: Alchemy Factory

*Where the project stands and where it goes next. Updated 16 December 2026 (after WP-1…WP-9 and the tier rules).*
*What the game is: [GAME_CONCEPT.md](GAME_CONCEPT.md). How it works: [GAME_DESIGN.md](GAME_DESIGN.md).*

Each phase ends with something you can play and judge yourself.

## Where the project stands

| Area | Today | Target | Gap |
|---|---|---|---|
| Factory | 13 production machines plus the medicine bath, spirit pipes, splitter and merger, Qi network, production continues while travelling | Satisfactory-depth chains, machine tiers, by-products, spirit fields | Content depth, machine tiers, farming |
| Recipes | 15 cultivation pills with hard caps, 6 meridian pills (one per major realm, each capped at its own tier), 1 utility pill. Entering a major realm unlocks the pill for the next; 3 alternate recipes hidden in crash sites | Old products consumed in volume | High-volume sinks, more meridian and utility pills |
| Cultivation | 7 major realms, 25 steps. One Qi pool: pill overflow raises the maximum up to the pill's cap and the realm's ceiling; sub-stages follow automatically; the medicine bath crosses each major boundary | Same | Balancing by hand test |
| Qi power | Regeneration = realm base + meridian bonus (capped per major realm); machines draw from the pool; at 0 Qi the factory trips and restarts at 25% | Same | Balance by realm |
| Rewards | A realm raises stats and Qi capacity; each step adds move speed, jump height, build and pipe reach; pipes open at Qi Refinement | Recipes and machines per major realm | Machine tiers, inventory-slot perk |
| World | Valley with iron, copper, spirit stone, crystal and jade veins; grotto; minor realms are crash sites (no veins, no building, loot caches with alternate recipes); 3 working NPCs | Same, wider | Extractor tiers, more caches and alternates |
| Art | Mixed styles; character being redone by hand | One anime look | Toon world shading, fewer shaders |

## Phases

1. **Base structure is settled.** The core rules in GAME_DESIGN.md are decided; the details in
   its section 7 are deliberately left for later.
2. **Prove the new loop (vertical slice): Mortal → Foundation Establishment.** Work packages in
   [DESIGN_GAP_PLAN.md](DESIGN_GAP_PLAN.md). *Code and data done; waiting for the hand test.*
   - one Qi pool, pills that raise the maximum, two cultivation pills with hard caps
   - sub-stages by taking pills by hand, up to the Qi Refinement ceiling
   - the medicine bath with a requirement list, fed by pipe, and the breakthrough in it
   - machines drawing on regeneration, the outage with its restart threshold
   - 3–4 production chains carried by hand in Mortal, pipes right after the first breakthrough, one minor realm as a
     crash site with an alternate recipe
   - pill counts large enough that throughput matters

   Goal: "breaking through by producing" feels satisfying, and balancing the pool feels like
   managing a power grid.
3. **Define the tier structure.** Cut the realm data to the new ladder. For each major realm,
   decide what it introduces, its machines, recipes, bath list and pills (with hard cap and Qi
   amount). *Draft for tiers 0–3 in [TIER_PLAN.md](TIER_PLAN.md); the data already matches it.*
4. **Build tiers 1–3 as content.** Machines, recipes and meridian pills, plus balancing.
5. **Art pass to the anime look.** Toon world shading; one biome brought to final quality as the
   reference for the rest.
6. **Expand.** Further tiers, spirit fields and farming machines, NPC scenes and recipe unlocks, blueprints and other
   conveniences, story beats toward the escape.

## Not planned now

- Co-op (maybe later).
- Heavier combat, gear or an action-RPG layer.
- Factory damage, decay or attacks.
- Breakthrough failure.
- NPCs that staff machines or run errands.
- Controller support.
