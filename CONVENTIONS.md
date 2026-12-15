# Project conventions

## Code

- Use the CultivationGame namespace. Use PascalCase for types, methods, properties, events and constants. Use I for interface names and Is, Has or Can for Boolean properties. Keep fields private and use _camelCase.
- Preserve inspector data with FormerlySerializedAs. Never reorder or reuse serialized enum values. Assign persistent IDs before renaming content. Keep scene keys stable.
- Treat destroyed Unity objects as null using the Unity equality operator. Rebind cached player dependencies when a player spawns. Pair subscriptions with unsubscriptions.
- Express Qi sources as a fraction of capacity or a multiple of a rate. Use explicit state for panel visibility. Suppress gameplay hotkeys during text input. Author layout and styling in USS with structure in UXML or C#.
- Hash animator parameters once. Use PascalCase and Is for Boolean animator inputs. Recalculate tangents for generated meshes with UVs.

## Content

Create or move assets through the Unity editor. Keep the metadata paired with the object. Place source files in ArtSource, imported content in Assets/_Project/Art and vendor files in Assets/ThirdParty. Keep the TextMesh Pro package resources at their imported paths. See ASSET_MOVES.md for the change list.

Use PascalCase_Variant without spaces. Use M_, T_, SM_, SK_, A_, AC_, P_, VFX_ and SFX_ in mixed folders. Use Type_Name for data definitions. Keep scene names in PascalCase and treat any existing scene name as a persisted key.

## Verification

Run the EditMode and PlayMode suites and keep real saves outside tests. Check missing references in all four content scenes, including inactive objects. Compare test results with Logs/baseline at tag pre-rework. Validate control feel, cloth and hair, camera, leg contact, UI readability, sound and lighting by hand in the game.
