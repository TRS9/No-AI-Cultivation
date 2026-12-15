# Gameplay improvements — 14 September 2026

This pass builds on the current Claude/user working tree. No existing project changes have been reset or committed.

## Factory and cultivation

- Individual production machines have a standby control. It preserves a paid batch and stops its timer and Qi demand. Standby survives saving/loading, including empty machines.
- Automatic recipes respect their required cultivation realm. Waiting machines react to a breakthrough and begin without another interaction.
- Factory issues open the relevant machine controls directly, including keyboard submission.
- Meditation healing only charges for the health actually missing.

## Inventory and discovery

- The Recipes tab searches recipe names, ingredients and outputs, filters stations and realm unlocks, and shows inventory ingredient counts and possible batches.
- Ingredient links lead to producing recipes; Back returns through the chain. Items without a producing recipe point players toward gathering/mining/exploration.
- Inventory item details link to related recipes. Slots show authored item names and keep quantities above icons.
- Recipe and item details scroll within the inventory. Recipe view gets more vertical room.

## Exploration

- Return guidance locates actual exit portals, including procedurally placed portals, and reports distance and camera-relative direction.
- Guidance hides for menus, meditation and controls help, and clears when scenes change.
- Mountain arrival selection checks a walkable neighbourhood instead of one flat point, and synchronizes generated colliders before checking clearance. The previously problematic Stone Mountain seed `438516744` now settles on a broad plateau: 2.4 cm drift over 2.5 seconds, grounded.
- Realm entry is recorded in the departure save while the hub's objective listener still exists. Previously the generator announced it after that listener had been unloaded.

## Combat

- Heavy strikes have a live charge meter and an insufficient-stamina message.
- Blocking/disabling attack input cancels a held charge instead of releasing a swing into a menu. Scene changes, death, dodges and component shutdown clear pending combat state.
- Perfect dodges refund stamina once per roll and only within the dodge's own invulnerability window. Post-hit protection cannot earn that reward.
- Backstabs use the attacker's position behind the target, rather than matching character facing directions.
- Late or duplicate animation impact events cannot repeat or revive a canceled attack.
- Ranged bolts retain elevation when aiming. Tests cover an elevated target and intervening solid cover.

## Validation

- Factory regression subset: 19/19 passed, including new standby save/load, realm unlock and healing tests.
- Movement/combat subset: 11/11 passed, including all four new combat regressions.
- Final combined Play Mode suite: **57/57 passed** in 220.78 seconds. Results: `Gameplay-Sep14-PlayMode.xml`.
- Edit Mode data/save suite: **77/77 passed** in 0.81 seconds. Results: `Gameplay-Sep14-EditMode.xml`.
- Real Game-view images under `ArtSource/Playtests/Gameplay-*.png`.
- Live input reached full heavy charge; guidance was visible in both Grotto and MinorRealm. Expanded recipe layout and standby controls were visually inspected.
- Windows build **succeeded** at `Builds/GameplaySep14/PrisonRealm.exe`: 0 errors, 12 existing terrain/vegetation shader warnings, 51.17 seconds. The standalone executable was built; live gameplay validation was performed in the Editor.
- Real-save baseline SHA256: `99580D819E47584779833A6C9D57C4378038CBC8A55E2A78F67963A9354CE3F4`.
- Protected previews restore the current save byte-for-byte on leaving Play Mode.
- Final save hash matches the baseline after all tests, previews and building.
