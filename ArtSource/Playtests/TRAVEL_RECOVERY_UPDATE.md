# Tutorial, factory startup and Grotto recovery — 11 September 2026

## Changes

- The tutorial completion card hides after five seconds. Repeated completion events do not bring it back. Starting a new tutorial resets that behavior.
- Loading a save in a side scene restores the tutorial HUD before the bootstrap scene unloads, preventing a completed tutorial from displaying objective one.
- Production machines select their configured default recipe when machine data is assigned. Five existing machine assets now have defaults. Machines placed from Spirit Sense can process supplied ingredients when powered without opening their inspection panel. Saved recipe selections still override defaults.
- The complete camera rig, UI input module and pause manager survive portal travel. Arrival clears meditation/build camera state and camera smoothing from the old position. New Game replaces the old player and camera rig and returns to Universe.
- Startup redirection waits for the bootstrap player, camera and UI to initialize. Loading a saved position no longer leaves a pending teleport that overrides the exit portal. Grotto saves retain their return ticket to Universe.
- Interaction queries use bounds for collider types that do not support Collider.ClosestPoint. Grotto terrain rocks use a separate prefab with a capsule collider and valid renderer LOD, leaving the original art prefab intact. Unity documents the terrain-tree collider restriction in its [Terrain Tree Colliders manual](https://docs.unity.cn/6000.0/Documentation/Manual/terrain-Tree-Colliders.html).

## Validation

- Full Play Mode suite: **36/36 passed**, `Travel-Final-PlayMode.xml` (19:22–19:24 UTC).
- After the additional saved tutorial HUD correction: targeted cold-load regression **1/1 passed**, `Travel-ColdLoad-PlayMode.xml` (19:31 UTC). This test also verifies completion hides after loading Grotto, camera/ground availability, preserved return ticket, and return to Universe.
- Travel tests exercise entering from meditation, a real Input System Escape key event, Resume, and the pause menu's New Game button inside Grotto.
- Factory regression places a machine with Spirit Sense/build events enabled, supplies it without opening its inspector, and verifies default recipe processing plus passive Qi balance.
- Native Unity viewport inspection of the existing Qi Refinement VII Grotto save confirmed a rendered camera view with ground, rocks and ores, and that the completed tutorial card disappears. Preview sessions protect and restore the original save bytes. Native keyboard automation did not toggle the controls card reliably; pause and return behavior were verified by the Play Mode input/interaction tests above.

## Remaining limits

Validation was performed in the Unity Editor, not a newly built standalone executable. Transient duplicate EventSystem/control-scheme initialization warnings still appear during some reloads; the stable travel assertions verify a single main camera and functioning pause input. Unity's unrelated AI account/API errors also remain in the editor log.
