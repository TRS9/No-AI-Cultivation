# Qi progression and player stats — 11 September 2026

## Changes

- Qi Leap is retained from Qi Refinement onward. Previously only Qi Refinement I serialized `grantsQiLeap`; later stages silently lost it. One air jump is also available after stepping off a ledge, and further presses cannot grant extra jumps. Mortal still has no air jump.
- The alchemy table's visual parts were authored with local offsets passed to a world-position helper. The live station was at (346, 0, 266), while its tabletop was at (0, 0.9, 0). The scene geometry is now aligned with the station and its interaction collider; the setup script is corrected too.
- Passive Qi uses the existing realm `baseQiRate`, starting at Qi Refinement. Mortal gains none passively. Qi Refinement I gives 1.2 Qi/s, II gives 1.4 Qi/s, and VI gives 2.2 Qi/s. Subsequent configured rates continue increasing. Meditation adds the player's existing meditation rate, including meditation pill bonuses, on top. Regeneration uses game time, respects pause and clamps at capacity. Machines continue to consume Qi while processing, independent of meditation.
- Inventory → Stats is a live, scrollable player page. It shows realm, stored Qi, passive regeneration, meditation bonus, active machine consumption, net balance while exploring, current balance, estimated depletion time, health, stamina, attack damage, defense, movement bonus, Qi Leap and breakthrough chance.

## Validation

33/33 Play Mode tests passed in one full run: `Qi-Progression-PlayMode.xml` (18:53 UTC). New checks cover stage-II air jumping and rejection of a third jump; passive regeneration sustaining affordable factory demand away from its fixed source and draining under excess demand; Mortal regeneration gating; rising realm rates; the Stats tab, meditation refresh and return to All; repaired table geometry.

Direct mouse inspection in a protected preview verified the Stats tab, scrollbar, body/ability fields and close button. The table is visibly present at the interaction point. With the existing Qi Refinement VI character and running machines, the page showed 2.2 Qi/s passive regeneration, 1.4 Qi/s active consumption and +0.8 Qi/s while exploring. Stored Qi increased without meditation. These values demonstrate current running-machine consumption; idle or blocked machines can change the balance, as the page explains.

The Editor preview used the existing save under the save-protection guard. Test resources and preview progression are not retained. The standalone executable from the earlier stabilization pass has not been rebuilt for this update; these changes are in the Unity project.
