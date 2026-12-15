# Character and Shader Graph pass — September 14, 2026

## Shader choices

The active project uses the simplest appropriate shader for each surface:

| Surface | Choice | Reason |
| --- | --- | --- |
| Stone/wood workshop props, creature surfaces | Built-in Universal Render Pipeline/Lit | Standard lighting, shadows, metallic and smoothness are sufficient. |
| Player, humanoid enemies, Elder Shen | CharacterSurface.shadergraph | Palette texture, controlled polish, silhouette rim and existing combat emission. |
| Generated trees, mossy outcrops and waystones | LandscapeSurface.shadergraph | World-space moss, vertex colours and masked vertex wind. |
| Streamed grass and flowers | MeadowWind.shadergraph | Height-weighted sway and distance shrink; uses the mesh's existing vertex-colour/UV contract. |
| Realm water | RealmWater.shadergraph | Terrain-height-driven depth colour and shoreline foam, animated ripples and a Fresnel reflection tint. |
| Realm portals | RealmPortal.shadergraph | Animated translucent rings and soft edges. |
| Sky | Existing RealmSky.shader | Its procedural skybox clouds/sun/gradient are useful; URP Shader Graph has no direct skybox target. |

The five new graphs live in `Assets/_Project/Shaders/Style`. All use native nodes, without Custom Function/HLSL blocks. The two existing Jade Workshop graphs remain in use. Terrain, UI and particle package shaders are unchanged. Previous surface/meadow/water/gate `.shader` files remain as unused source references; materials have been migrated. The older art builders now select the graph replacements.

Open a `.shadergraph` in Unity to edit it. Exposed controls include palette/base tint and rim strength, moss and wind strength, portal flow speed, and shallow/deep/foam water colours. Preserve `_BaseColor` and `_EmissionColor` for combat feedback and `_RealmHeightmap`, `_RealmSize`, `_WaterHeight` for generated water.

## Character assets

- `StyleCast.blend`: four humanoid outfits based on the existing 52-bone skeleton, with authored faces, eyes, hair and role-specific accessories.
- `SpiritBeasts.blend`: spirit wolf and coiled stone serpent with separate animated parts.
- `build_cast.py` and `build_beasts.py`: reproducible Blender authoring/export scripts.
- Runtime FBXs and palette textures: `Assets/_Project/Characters/StyleCast`.
- Runtime enemy/NPC visuals: `Assets/_Project/Prefabs/Characters/StyleCast`.
- Player: the original visual prefab/controller/avatar retains its gameplay setup; its three skin meshes and palette material were replaced.

The humanoid cast has three mesh detail levels. The NPC prefabs share the original calibrated Humanoid avatar so existing clips retain the correct arm reference pose. Cast animation copies omit player-only events; EnemyAI remains responsible for attack timing and damage. Enemy locomotion uses actual movement, while windup/strike/hurt/death follow AI events. Beasts use distance-driven articulated legs/head/tail.

Player binding is intentionally scoped to the active Animator hierarchy. The player still contains disabled legacy character models with duplicate bone names; resolving against the entire player would bind the new face and limbs to those old skeletons.

Elder Shen uses the existing dialogue system near the alchemy station. Dialogue now binds the styled UXML panel and responds to the common close-panel lifecycle.

These are an original stylized cast and a foundation for further art direction, not a finished high-budget character pipeline. Dedicated cloth simulation, facial animation, and creature-specific skeletal attack clips are future work.

## Rebuild and inspect

Run the Blender scripts in background Blender, then use the live Unity CLI with `StyleCastIntegration.Import`, `StyleCastIntegration.Install`, and `BeastIntegration` as needed. Generate graphs with `StyleGraphs.Create`; `StyleGraphs.Migrate` is a one-time migration from the previous shader names. Do not run asset builders during Play Mode, builds or tests.

`StyleReview` and `StyleStudio` produce Unity pose/variant captures. The protected live preview uses the existing CharacterPlaytest save guard and restores the user's save on returning to Edit Mode. `SessionLifecycleTests.StyleCast_*` covers active-rig ownership, dialogue placement/closing, variant selection, material restoration and lethal-hit/death behaviour.

Validation completed: all 60 Play Mode tests passed (252.74 seconds), including the five-biome generated-realm checks, player movement, traversal, factory chains and session lifecycle. Live guard QA confirmed approach/locomotion, windup, strike and hurt feedback. All five new Shader Graphs are supported without compiler errors. The final asset audit found no material references to the four superseded custom shader names. The user's save was restored byte-for-byte after preview; the authored Universe scene is saved and clean.

Windows build: `Builds/StyleCastSep14/PrisonRealm.exe` succeeded in 120.406 seconds, 524,194,875 bytes, zero errors. Its 12 warnings are the existing optional Pipeline runtime configuration warning and third-party rock/vegetation/terrain shader warnings; none comes from the five new graphs.
