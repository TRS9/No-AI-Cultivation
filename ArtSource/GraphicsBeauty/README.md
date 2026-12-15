# Anime graphics pass — October 1, 2026

The Universe scene now combines the expanded playable landscape with an anime direction: more defined faces and costumes, softer shadow colours, reflective jade lakes, slimmer grass, and mineral deposits seated in weathered stone. This is an original cast and environment inspired by the requested visual direction.

## Art and lighting

- The main character, guards, casters, and Elder Shen have new tapered faces, layered hair, almond eyes with irises and catchlights, collar trim, and faction costume details. The shirt and sleeves form a continuous surface, with weights transferred from the existing calibrated character. The original controller, action clips, humanoid rest rig, and dialogue/combat systems remain in use. All four cast assets have three mesh LODs and 52 skin bones.
- Iron and copper have irregular mineral chunks; spirit ore has a faceted crystal crown. A separate host rock stays unchanged when a deposit depletes. All 18 authored ore anchors retain their persistent IDs and transforms. The art is also assigned to ore prefabs used by generated realms.
- Blender-authored willows, ferns, wildflowers, lotus pads, and weathered stones dress the exploration routes and lakes. Trees have distance LODs, small plants fade out through LOD groups, and paths remain clear. Grass blades are narrower with the existing vertex/triangle budget.
- Daylight uses soft shadows, four shadow cascades, atmospheric haze, ACES tone mapping, restrained bloom, and SMAA. The lakes use two static HDR cubemap captures stored as Custom reflection probes so the textures remain available in the running game.

## Editable Shader Graphs

`Assets/_Project/Shaders/Beauty` contains five native-node URP graphs, with no Custom Function nodes:

| Graph | Purpose |
| --- | --- |
| AnimeCharacter | Painted palette and vertex tint, soft shadow tone, separate skin/cloth fill, subtle rim, combat emission |
| JadeLake | Crossing wave noise, small displacement, depth colour and shore foam, physical shore mask, interaction ripples, PBR reflections |
| LivingFoliage | Weighted wind, leaf colour variation, restrained transmission fill |
| WeatheredStone | Grain normal, world-oriented moss and stone variation |
| OreCrystal | Mineral colour, metallic/smoothness controls, depletion-aware glow and facet rim |

The existing MeadowWind graph continues to shade the streamed grass. Swimming, wading, buoyancy, and the visible/physical shoreline agreement from the world expansion remain in use. The water is a gameplay volume with surface effects, rather than a fluid simulation. Reflections are static environment captures; moving characters are not reflected by them.

## Blender source and repeatable integration

Art was created through the configured Blender MCP server and `execute_blender_code` in the user's running Blender session. The client is `blender_mcp_client.py`. `BeautyAssets.blend`, `AnimeCast.blend`, and `OreDeposits.blend` contain the editable source. The scripts use their own Blender scenes and save copies, preserving the original open scene. `BeforeCharacters` retains the previous exported cast assets and palettes.

To recreate this pass, execute `build_beauty_assets.py`, `finish_blender_assets.py`, `build_anime_cast.py`, and `build_ore_deposits.py` through the MCP client. Generate `AgentScripts/BeautyGraphs.cs` with `create_graphs_source.py`, then use the connected Unity editor to run `BeautyGraphs.Create`, `StyleCastIntegration.Import`, `StyleCastIntegration.Install`, `BeautyWorld.Apply`, and `BeautyWorld.BakeReflections`, in that order. `BeautyWorld.Characters` reapplies the character materials after any later cast reimport without rebuilding the environment.

## Review and validation

`AgentScripts/BeautyReview.cs` audits graphs, rig/LOD bindings, deposit dimensions, reflection textures, and missing scripts. Its captures use Unity's actual post-processing and an sRGB output target. Character captures bake the current pose to make the model visible independently of first-person body hiding. `StyleStudio.Poses` additionally renders idle, run, jump, attack, and meditation deformation checks.

Live mining checks passed: manual and automated yield, finite depletion and restored colour, unchanged host rock, and reflection availability after entering Play Mode. Universe uses unlimited ore; finite depletion is exercised on a temporary copy. Protected previews restore the user's save, with a byte-for-byte comparison after exit.

Automated reports, final captures, and the graphics audit are in `QA`. Three new editor tests cover imported scale and collider coverage, repeatable deposit construction, and saved depletion appearance. Standalone performance has not yet been profiled across the full world.

Final automated validation: **155/155 EditMode tests**, plus **87/87 unique PlayMode cases across the full run and one focused integration rerun**. The full run passed 86/87 in 473.97 seconds; its remaining check expected the previous character shader. After updating that assertion for the new material, the skeleton/dialogue integration test passed in 6.28 seconds. `QA/play-summary.json` names the source report for every final result. The full report is preserved.

Final layout audit: 1,425 m of new trails, zero steep/submerged route samples, four complete destination routes, and no missing scripts. Final protected preview had zero console warnings or errors; the user save matched its backup byte-for-byte after exit.
