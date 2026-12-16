# Workshop gameplay and presentation — September 29, 2026

## Gameplay

- Pipe aiming now includes the trigger colliders used by laid pipes. It skips unrelated interaction volumes and the player's body, and stops at solid walls. Common picks reuse a raycast buffer instead of allocating every frame.
- Automatic production inputs accept ingredients for the selected recipe. A machine without a recipe waits instead of accumulating unrelated cargo.
- Chained pipes check their final destination and downstream filters before admitting cargo. Storage remains general purpose.
- Machines reserve input capacity for missing ingredients of one complete batch, preventing one abundant ingredient from filling the whole machine.
- Pipe interaction text distinguishes waiting for stock, a missing filtered item, and a blocked destination.

## Presentation

- Furnaces emit warm, stretched embers; crushers emit short mineral sparks; distillers and condensers emit soft spirit vapour; presses emit sparse jade and gold motes.
- Effect counts are bounded at 32 particles per machine, with 4–10 particles per second for specialised effects, down from the shared 60-particle cap / 18 per second. Off-screen loops pause instead of catching up.
- Mechanical parts ease into motion on startup and still stop immediately on standby or loss of production.
- Blender-authored distiller neck now joins its dome and cooling coil with fitted collars. Only Distiller.fbx was re-exported; existing prefab references and shared Shader Graph materials were checked after import. Source: `ArtSource/JadeWorkshop/DistillerRefined.blend`; repeatable builder: `refine_distiller.py`.

## Validation

- Unity compiled without errors.
- WorkshopGameplayTests: 8/8 passed, covering picking, occlusion, mixed cargo, chaining, no recipe, full destinations, and capacity reserved for multiple ingredients.
- FactoryChainTests: 29/29 passed, including powered production, chained transport, costs/refunds and save/load.
- Live prefab validation: furnace, crusher, distiller and pill press process and animate; all stop motion and particle emission on standby.
- Unity captures: `Furnace.png`, `Crusher.png`, `Distiller.png`, `PillPress.png`.
- Current player progress was saved before testing and backed up in `Library/WorkshopPolish/saveBefore.json`. Protected preview scenes are discarded; they are not game progress.

This pass does not profile total frame time or claim a measured FPS improvement.
