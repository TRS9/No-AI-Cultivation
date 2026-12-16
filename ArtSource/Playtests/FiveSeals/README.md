# The Five Seals

This update adds an optional journey alongside the Spirit Gate tutorial. Existing worlds can begin it without starting over. Earlier saves have no record of the five discoveries, so revisit the locations to register them.

## Playing the update

Press **M** while exploring. Pick a number on the map or select its journal entry. The compass gives a camera-relative bearing and straight-line distance. Follow the gold roads around hills and water. Selecting the same destination again clears it.

* Find the marks at Jade Mirror Lake, Copper Ridge, Cloud Rest, Willow Spring and Herbalist Grove. The first visit restores up to one quarter of your maximum Qi and unlocks a fragment of the prisoners’ story.
* Defeat three enemies and complete twelve automated machine batches. Any order works. Processing a batch with several outputs counts once. Mining and hand crafting do not count.
* Track Elder Shen at the outpost. Press **E** to talk, **Space** to finish a line, then a number to choose a reply. Take the oath to gain 25% more cultivation from meditation. The bonus does not increase machine Qi supply.

During combat, dodge through an incoming hit with **C**. Land a strike before the 1.5-second counter window closes for 50% extra damage. A missed swing leaves the remaining window available.

Press **G** to meditate and inspect the factory. The Output tab separates actual items produced in the last minute from projected items per minute. The history covers the current scene visit. The Qi tab estimates how long the reserve will last if consumption continues at the current rate.

## Implementation notes

* The clock runs through a 20-minute outdoor cycle, pauses with simulation time and resumes from the active save. Lighting uses the scene’s directional light, a runtime sky material and nearby lanterns. The Grotto retains its interior lighting.
* JourneySave adds optional data to the existing save layout. Keep the order of ValleyJourney.Sites stable. Each index corresponds to one bit in the discovery mask. The map uses the scene’s trigger positions, terrain relief, water and authored trails.
* PlayerAnimationDriver.seatedRootOffset is calibrated to the current Prison Alchemist avatar and meditation clip. Recheck foot contact if either changes. Realm levitation is calculated separately.
* CameraSystem.lensResponse scales third-person sprint, dodge and wind-up framing. Zero disables the effect.
* The score uses the music and master volume settings. Day, evening and workshop phrases use a synthesized plucked string. The animated poses use the existing humanoid skeleton and clip library.
* Run the Game.Tests and Game.Movement.Tests assemblies in Unity Test Runner. The edit-mode slot tests and play-mode session and factory tests use temporary storage. Entering Play directly in Universe still uses the active player slot and autosaves on exit.
