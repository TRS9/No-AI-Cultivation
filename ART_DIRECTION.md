# Visual direction · The prison alchemist

## Character and camera

Use the supplied alchemist turnaround for construction and the painted field portrait for color and silhouette. Keep the raised knot, bronze pin, asymmetric pointed fringe, long separated locks and crossed lapels. From the gameplay camera, the jade collar, warm skin and brass fittings should read before embroidery. The apron must cover the waist from below and behind even in a long stride. Keep the two robe tails independent. Check profile, three-quarter rear, overhead and a low camera on stairs.

Use two lit bands and warm coral shadows for skin. Keep eyelids and the near iris readable at conversational distance. Reserve the strongest outline for the outer silhouette. Use brushed textile highlights, broken edge wear on bronze and a small bright reflection on glass. Avoid an all-over glossy finish. Keep the world one value step quieter than the character.

## Biome palette

| Place | Shadow | Midtone | Light | Landmark |
| --- | --- | --- | --- | --- |
| Universe | #203344 | #4E7958 | #E9CF96 | Amber lanterns along the workshop path |
| Grotto | #162131 | #36525D | #F2A75F | Warm furnace pools against cool rock |
| Plains | #30483B | #93AD58 | #EFE0A8 | Pale seed heads and open sky |
| Spirit Forest | #142F39 | #367F72 | #AFEFCC | Jade rim light under dark crowns |
| Stone Mountain | #34394C | #717F84 | #D9C8AF | Pale seams in fractured stone |
| Barren Wastes | #523C42 | #AD7051 | #F0CC8D | Copper dust and bleached grass |
| Celestial Peak | #373856 | #8B96BA | #FFEBD0 | Cloud edges in low sunlight |

Keep water edges translucent and the deep channel cool. Ore should read as a vein growing out of host rock, with color concentrated on fracture faces. Reserve bright cyan for moving Qi. Highlight build validity with shape and value in addition to hue.

## Acceptance checks

Check sun and shade, the workshop interior, the lake shore, the grotto entrance and a fully loaded factory. Compare idle, walk, sprint, a sharp turn and a jump side by side. Record waist openings, limb intersections, floating accessories, synchronized hair movement, popping outlines, foot sliding and camera clipping. Keep the current art until a replacement has passed these checks.


## World shader families

| Family | Active project shaders | Role |
| --- | --- | --- |
| Environment | LandscapeSurface, WeatheredStone, OreCrystal, OreVeinSurface | Terrain, stone, mineral surfaces and crystals |
| Foliage | LivingFoliage, MeadowWind | Canopy movement and ground cover |
| Water | JadeLake, RealmWater | Valley shores and generated realm water |
| Machine | WorkshopSurface, WorkshopQi, WorkshopPacked, MachineGlow | Workshop solids, powered inlays and pipe nodes |
| Qi flow | QiFlow, FlowLine | Tubes and connections |
| Hologram | PlacementHologram, MachineHover | Construction preview and selection |
| Sky | Realm Sky | Outdoor atmosphere |
| VFX | QiBolt, QiRune, RealmPortal, SpiritOrb | Gameplay cues |

These are authoring families. Distinct passes and vertex streams still require separate shaders. Character, eye, outline and enemy shaders remain independent. Imported foliage packs retain their own materials. Rebuild machine bodies with **Tools → Cultivation → Rebuild workshop meshes** after an FBX update. Keep the original socket transforms and all motion pivots.
