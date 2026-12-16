using System;
using System.Collections.Generic;
using System.IO;
using CultivationGame.Data;
using UnityEditor;
using UnityEngine;

namespace CultivationGame.Editor
{
    /// <summary>
    /// Bakes an inventory icon for every ItemData in the project and assigns it.
    ///
    /// The icons are drawn here rather than modelled: each item is a silhouette built from
    /// signed distance fields, lit from the upper left and shaded from the item's own
    /// authored colour, so a new pill or ore gets an icon that already matches the set.
    /// The shape comes from what the item *is* (ore, ingot, dust, gem, herb, pill, essence,
    /// nectar, paste), which keeps a chest of fifty items readable at a glance.
    /// </summary>
    public static class ItemIconBaker
    {
        private const int Size = 128;          // icon resolution
        private const int Super = 3;           // supersampling factor per axis
        private const string Folder = "Assets/_Project/Art/UI/Icons/Items";

        [MenuItem("Tools/Cultivation/Bake Item Icons")]
        public static void BakeAll() => Bake(false);

        [MenuItem("Tools/Cultivation/Bake Item Icons (missing only)")]
        public static void BakeMissing() => Bake(true);

        private static void Bake(bool missingOnly)
        {
            Directory.CreateDirectory(Folder);
            var items = new List<ItemData>();
            foreach (var guid in AssetDatabase.FindAssets("t:ItemData", new[] { "Assets/_Project" }))
            {
                var item = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
                if (item != null) items.Add(item);
            }
            items.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            var written = new List<string>();
            try
            {
                AssetDatabase.StartAssetEditing();
                for (int i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    if (missingOnly && item.icon != null) continue;
                    EditorUtility.DisplayProgressBar("Baking item icons", item.DisplayName, i / (float)items.Count);
                    string path = $"{Folder}/{item.name}.png";
                    File.WriteAllBytes(path, Render(item).EncodeToPNG());
                    written.Add(path);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                EditorUtility.ClearProgressBar();
            }

            foreach (var path in written)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                if (AssetImporter.GetAtPath(path) is TextureImporter importer)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }
            }

            int assigned = 0;
            foreach (var item in items)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}/{item.name}.png");
                if (sprite == null || item.icon == sprite) continue;
                var so = new SerializedObject(item);
                so.FindProperty("icon").objectReferenceValue = sprite;
                so.ApplyModifiedPropertiesWithoutUndo();
                assigned++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[ItemIconBaker] Baked {written.Count} icon(s), assigned {assigned}.");
        }

        /// <summary>Writes every baked icon into one grid image, for eyeballing the set as a whole.</summary>
        [MenuItem("Tools/Cultivation/Bake Item Icons (contact sheet)")]
        public static void BakeSheet()
        {
            var sprites = new List<Texture2D>();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder }))
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guid));
                if (tex != null) sprites.Add(tex);
            }
            sprites.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            int columns = 8, rows = Mathf.CeilToInt(sprites.Count / (float)columns);
            var sheet = new Texture2D(columns * Size, rows * Size, TextureFormat.RGBA32, false);
            var clear = new Color[Size * Size];
            for (int i = 0; i < clear.Length; i++) clear[i] = new Color(.12f, .13f, .15f, 1f);
            for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
                sheet.SetPixels(x * Size, (rows - 1 - y) * Size, Size, Size, clear);
            for (int i = 0; i < sprites.Count; i++)
            {
                string path = AssetDatabase.GetAssetPath(sprites[i]);
                var readable = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                readable.LoadImage(File.ReadAllBytes(path));
                var pixels = readable.GetPixels();
                for (int k = 0; k < pixels.Length; k++)
                    pixels[k] = new Color(
                        pixels[k].r * pixels[k].a + .12f * (1f - pixels[k].a),
                        pixels[k].g * pixels[k].a + .13f * (1f - pixels[k].a),
                        pixels[k].b * pixels[k].a + .15f * (1f - pixels[k].a), 1f);
                sheet.SetPixels((i % columns) * Size, (rows - 1 - i / columns) * Size, Size, Size, pixels);
                UnityEngine.Object.DestroyImmediate(readable);
            }
            sheet.Apply();
            string outPath = Path.Combine(Path.GetTempPath(), "item_icon_sheet.png");
            File.WriteAllBytes(outPath, sheet.EncodeToPNG());
            Debug.Log($"[ItemIconBaker] Contact sheet: {outPath} ({sprites.Count} icons)");
        }

        // ---------------------------------------------------------------- //
        //  Item → shape and palette
        // ---------------------------------------------------------------- //

        private enum Shape { Ore, Ingot, Dust, Gem, Herb, Pill, Essence, Nectar, Paste, Stone }

        private static Shape ShapeFor(ItemData item)
        {
            string n = item.name.ToLowerInvariant();
            if (item is PillData) return Shape.Pill;
            if (item is EssenceData) return Shape.Essence;
            if (n.Contains("nectar")) return Shape.Nectar;
            if (n.Contains("base")) return Shape.Paste;
            if (n.Contains("dust") || n.Contains("powder")) return Shape.Dust;
            if (n.Contains("ingot")) return Shape.Ingot;
            if (n.Contains("ore") || n.EndsWith("iron") || n.EndsWith("copper")) return Shape.Ore;
            if (n.Contains("grass") || n.Contains("herb")) return Shape.Herb;
            if (n.Contains("crystal") || n.Contains("jade") || n.Contains("shard")) return Shape.Gem;
            if (n.Contains("stone")) return Shape.Stone;
            return Shape.Ore;
        }

        /// <summary>
        /// The item's authored colour. Nectars ship pure white, so each takes the hue of the
        /// pill it brews into — otherwise thirteen of them would be one indistinguishable white blob.
        /// </summary>
        private static Color ColorFor(ItemData item)
        {
            Color color = item switch
            {
                PillData pill => pill.pillColor,
                EssenceData essence => essence.essenceColor,
                RawMaterialData material => material.materialColor,
                _ => Color.grey
            };

            if (color.maxColorComponent <= 0.001f) color = new Color(.6f, .6f, .62f);
            bool colourless = color.r > .97f && color.g > .97f && color.b > .97f;
            if (colourless && item.name.EndsWith("Nectar", StringComparison.OrdinalIgnoreCase))
            {
                string pillName = item.name.Replace("Nectar", "Pill");
                foreach (var guid in AssetDatabase.FindAssets($"{pillName} t:PillData", new[] { "Assets/_Project" }))
                {
                    var pill = AssetDatabase.LoadAssetAtPath<PillData>(AssetDatabase.GUIDToAssetPath(guid));
                    if (pill != null && pill.name == pillName) return Lift(pill.pillColor);
                }
                return new Color(.93f, .86f, .55f);   // honey, for a nectar with no pill
            }
            return color;
        }

        /// <summary>Pulls a colour away from white so a liquid still reads as tinted.</summary>
        private static Color Lift(Color c) => new Color(c.r * .85f, c.g * .85f, c.b * .85f);

        // ---------------------------------------------------------------- //
        //  Rasteriser
        // ---------------------------------------------------------------- //

        private static Texture2D Render(ItemData item)
        {
            var shape = ShapeFor(item);
            var tint = ColorFor(item);
            int grade = item is PillData pill ? Mathf.Clamp((int)pill.grade, 0, 3) : 0;

            int hi = Size * Super;
            var accum = new Color[Size * Size];
            // Deterministic speckle, so re-baking an icon never shuffles its grain.
            var random = new System.Random(item.name.GetHashCode());
            var grains = new Vector3[24];
            for (int i = 0; i < grains.Length; i++)
                grains[i] = new Vector3((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());

            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                Color sum = Color.clear;
                for (int sy = 0; sy < Super; sy++)
                for (int sx = 0; sx < Super; sx++)
                {
                    // Centre the icon on a -1..1 square with y up.
                    float px = ((x * Super + sx + .5f) / hi) * 2f - 1f;
                    float py = 1f - ((y * Super + sy + .5f) / hi) * 2f;
                    sum += Sample(new Vector2(px, py), shape, tint, grade, grains);
                }
                var c = sum / (Super * Super);
                accum[(Size - 1 - y) * Size + x] = c;   // texture origin is bottom-left
            }

            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            texture.SetPixels(accum);
            texture.Apply();
            return texture;
        }

        /// <summary>
        /// One sample: the silhouette's distance field decides coverage, and everything else
        /// (fill, shading, rim light, outline, ground shadow) is layered on top of it.
        /// </summary>
        private static Color Sample(Vector2 p, Shape shape, Color tint, int grade, Vector3[] grains)
        {
            float d = Distance(p, shape);            // < 0 inside the item
            const float outline = .045f;

            // Soft contact shadow under the item, so icons sit on a shelf rather than float.
            float shadow = 1f - Mathf.Clamp01((new Vector2(p.x * .8f, (p.y + .72f) * 2.1f).magnitude - .28f) / .26f);
            Color result = new Color(0f, 0f, 0f, shadow * .28f);

            float aa = .012f;
            float inside = 1f - Mathf.Clamp01((d + aa) / (aa * 2f));
            float edge = 1f - Mathf.Clamp01((d - outline + aa) / (aa * 2f));   // includes the dark rim

            if (edge > 0f)
            {
                Color line = new Color(tint.r * .18f, tint.g * .18f, tint.b * .2f);
                result = Over(new Color(line.r, line.g, line.b, edge), result);
            }

            if (inside > 0f)
            {
                // Lambert-ish shading from a light up and to the left, using the distance
                // field's own gradient as a stand-in for a surface normal.
                Vector2 normal = Gradient(p, shape);
                float lambert = Mathf.Clamp01(Vector2.Dot(normal, new Vector2(-.55f, .84f)) * .5f + .5f);
                float depth = Mathf.Clamp01(-d * 3.2f);                 // brighter towards the middle
                float shade = Mathf.Lerp(.52f, 1.18f, lambert) * Mathf.Lerp(.86f, 1.06f, depth);

                Color body = tint * shade;

                // Grain, facets and gloss per family.
                switch (shape)
                {
                    case Shape.Ore:
                    case Shape.Stone:
                    case Shape.Paste:
                        body *= 1f + Speckle(p, grains) * (shape == Shape.Paste ? .10f : .20f);
                        break;
                    case Shape.Dust:
                        body *= 1f + Speckle(p * 1.8f, grains) * .28f;
                        break;
                    case Shape.Gem:
                        // Facet bands: a couple of straight cuts across the crystal.
                        float facet = Mathf.Sin((p.x * 2.1f + p.y * 3.4f) * 3.1f);
                        body *= 1f + Mathf.Sign(facet) * .12f;
                        break;
                    case Shape.Pill:
                    case Shape.Essence:
                    case Shape.Nectar:
                        float glow = Mathf.Clamp01(-d * 2.4f);
                        body = Color.Lerp(body, body * 1.35f + Color.white * .1f, glow * .45f);
                        break;
                }

                // Specular highlight, tight for glossy things and broad for matte ones.
                float gloss = shape is Shape.Pill or Shape.Gem or Shape.Essence or Shape.Nectar ? 22f : 7f;
                var highlightAt = new Vector2(-.3f, .34f);
                float spec = Mathf.Exp(-(p - highlightAt).sqrMagnitude * gloss) * (gloss > 10f ? .85f : .35f);
                body += Color.white * spec * inside;

                // Rim light along the lower right edge separates the icon from dark slots.
                float rim = Mathf.Clamp01(1f - Mathf.Abs(d + .035f) / .05f) *
                            Mathf.Clamp01(Vector2.Dot(Gradient(p, shape), new Vector2(.7f, -.7f)));
                body += new Color(.55f, .7f, .85f) * rim * .5f;

                body.a = 1f;
                result = Over(new Color(body.r, body.g, body.b, inside), result);
            }

            // Grade aura: a soft ring behind heaven/divine pills, so rarity reads instantly.
            if (shape == Shape.Pill && grade >= 2)
            {
                float ring = Mathf.Clamp01(1f - Mathf.Abs(p.magnitude - .82f) / .10f);
                Color aura = grade == 2 ? new Color(1f, .86f, .45f) : new Color(.72f, .92f, 1f);
                result = Over(new Color(aura.r, aura.g, aura.b, ring * .5f), result);
            }
            return result;
        }

        private static float Speckle(Vector2 p, Vector3[] grains)
        {
            float value = 0f;
            foreach (var g in grains)
            {
                var centre = new Vector2(g.x * 1.3f - .65f, g.y * 1.3f - .65f);
                value += (g.z - .5f) * Mathf.Exp(-(p - centre).sqrMagnitude * 90f);
            }
            return Mathf.Clamp(value, -.6f, .6f);
        }

        private static Vector2 Gradient(Vector2 p, Shape shape)
        {
            const float e = .004f;
            float dx = Distance(p + Vector2.right * e, shape) - Distance(p - Vector2.right * e, shape);
            float dy = Distance(p + Vector2.up * e, shape) - Distance(p - Vector2.up * e, shape);
            var g = new Vector2(dx, dy);
            return g.sqrMagnitude < 1e-8f ? Vector2.up : -g.normalized;   // points into the light
        }

        private static Color Over(Color src, Color dst)
        {
            float a = src.a + dst.a * (1f - src.a);
            if (a <= 0f) return Color.clear;
            var rgb = (new Vector3(src.r, src.g, src.b) * src.a +
                       new Vector3(dst.r, dst.g, dst.b) * dst.a * (1f - src.a)) / a;
            return new Color(rgb.x, rgb.y, rgb.z, a);
        }

        // ---------------------------------------------------------------- //
        //  Silhouettes
        // ---------------------------------------------------------------- //

        private static float Distance(Vector2 p, Shape shape)
        {
            switch (shape)
            {
                case Shape.Pill:    return Circle(p + new Vector2(0f, .04f), .58f);
                case Shape.Essence: return EssenceWisp(p);
                case Shape.Nectar:  return Flask(p);
                case Shape.Ingot:   return Ingot(p);
                case Shape.Dust:    return DustPile(p);
                case Shape.Gem:     return Gem(p);
                case Shape.Herb:    return Sprig(p);
                case Shape.Stone:   return Pebble(p);
                case Shape.Paste:   return Dollop(p);
                default:            return OreChunk(p);
            }
        }

        private static Vector2 Rotate(Vector2 p, float radians)
        {
            float c = Mathf.Cos(radians), s = Mathf.Sin(radians);
            return new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
        }

        private static float Circle(Vector2 p, float r) => p.magnitude - r;

        private static float Box(Vector2 p, Vector2 half, float round)
        {
            var d = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half + Vector2.one * round;
            return new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - round;
        }

        private static float Union(float a, float b) => Mathf.Min(a, b);

        /// <summary>
        /// Distance to a convex polygon given counter-clockwise, rounded by <paramref name="round"/>.
        /// Straight-edged silhouettes (a cast bar, a cut crystal, a poured heap) read far better
        /// than blobs of circles at icon size.
        /// </summary>
        private static float Poly(Vector2 p, Vector2[] vertices, float round)
        {
            float d = float.NegativeInfinity;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector2 a = vertices[i], edge = vertices[(i + 1) % vertices.Length] - a;
                var outward = new Vector2(edge.y, -edge.x).normalized;
                d = Mathf.Max(d, Vector2.Dot(p - a, outward));
            }
            return d - round;
        }

        /// <summary>Smooth union: two lumps that melt into one body rather than overlapping.</summary>
        private static float Blend(float a, float b, float k)
        {
            float h = Mathf.Clamp01(.5f + .5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        private static float Segment(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        /// <summary>A rough nugget: three lumps melted together and flattened at the base.</summary>
        private static float OreChunk(Vector2 p)
        {
            p += new Vector2(0f, .06f);
            float d = Circle(p + new Vector2(.2f, .1f), .33f);
            d = Blend(d, Circle(p + new Vector2(-.24f, .02f), .30f), .16f);
            d = Blend(d, Circle(p + new Vector2(-.02f, -.26f), .26f), .16f);
            return Mathf.Max(d, -(p.y + .52f));   // rest the nugget on a flat base
        }

        /// <summary>A cast bar seen at a three-quarter angle: front face plus the top face.</summary>
        private static readonly Vector2[] IngotFace =
            { new(-.52f, -.42f), new(.52f, -.42f), new(.4f, .06f), new(-.4f, .06f) };
        private static readonly Vector2[] IngotTop =
            { new(-.4f, .06f), new(.4f, .06f), new(.54f, .34f), new(-.26f, .34f) };

        private static float Ingot(Vector2 p) => Union(Poly(p, IngotFace, .06f), Poly(p, IngotTop, .05f));

        private static readonly Vector2[] Mound =
            { new(-.5f, -.4f), new(.5f, -.4f), new(.12f, .16f), new(-.16f, .16f) };

        /// <summary>A poured heap with a couple of loose grains beside it.</summary>
        private static float DustPile(Vector2 p)
        {
            float heap = Poly(p, Mound, .18f);
            heap = Blend(heap, Circle(p + new Vector2(.26f, .16f), .12f), .12f);
            float spilled = Union(Circle(p + new Vector2(-.56f, .46f), .07f), Circle(p + new Vector2(.6f, .44f), .055f));
            return Union(heap, spilled);
        }

        // Counter-clockwise, like every other silhouette here: Poly takes the outward
        // normal from the winding, and a clockwise loop turns the shape inside out.
        private static readonly Vector2[] Crystal =
            { new(0f, .66f), new(-.3f, .26f), new(-.24f, -.44f), new(.24f, -.44f), new(.3f, .26f) };

        /// <summary>A cut shard with a smaller one growing beside it.</summary>
        private static float Gem(Vector2 p)
        {
            float main = Poly(Rotate(p + new Vector2(.1f, -.04f), .12f), Crystal, .05f);
            float small = Poly(Rotate(p + new Vector2(-.36f, .2f), -.42f) * 2.1f, Crystal, .05f) / 2.1f;
            return Union(main, small);
        }

        private static float Sprig(Vector2 p)
        {
            p += new Vector2(0f, .08f);
            float stem = Segment(p, new Vector2(.05f, -.62f), new Vector2(-.02f, .1f), .07f);
            float leafA = Circle(new Vector2((p.x + .26f) * 1.05f, (p.y - .1f) * .74f).Rot(-.5f), .32f);
            float leafB = Circle(new Vector2((p.x - .28f) * 1.05f, p.y * .74f).Rot(.5f), .3f);
            float leafC = Circle(new Vector2(p.x * 1.0f, (p.y - .44f) * .8f), .26f);
            return Blend(Blend(Blend(stem, leafA, .13f), leafB, .13f), leafC, .13f);
        }

        /// <summary>A drop of essence with a wisp curling off it.</summary>
        private static float EssenceWisp(Vector2 p)
        {
            float orb = Circle(p + new Vector2(0f, .12f), .42f);
            float tail = Segment(p, new Vector2(.26f, .3f), new Vector2(.42f, .52f), .055f);
            tail = Union(tail, Segment(p, new Vector2(.42f, .52f), new Vector2(.3f, .7f), .035f));
            return Blend(orb, tail, .1f);
        }

        /// <summary>A worn, rounded stone — no facets, so it never reads as a crystal.</summary>
        private static float Pebble(Vector2 p)
        {
            p += new Vector2(0f, .04f);
            float d = Circle(new Vector2(p.x * .94f, p.y * 1.12f), .5f);
            d = Blend(d, Circle(p + new Vector2(.24f, .16f), .26f), .22f);
            return Mathf.Max(d, -(p.y + .46f));
        }

        /// <summary>A dollop of worked paste: spread wide, drawn up to a soft peak.</summary>
        private static float Dollop(Vector2 p)
        {
            p += new Vector2(0f, .12f);
            // A kneaded lump: broad, slightly slumped, with one fold pressed into it.
            float lump = Circle(new Vector2(p.x * .82f, (p.y + .06f) * 1.18f), .5f);
            float fold = Circle(p + new Vector2(-.22f, -.2f), .22f);
            return Blend(lump, fold, .26f);
        }

        /// <summary>A stoppered flask, because a nectar is a measured dose, not a lump.</summary>
        private static float Flask(Vector2 p)
        {
            p += new Vector2(0f, .06f);
            float body = Circle(new Vector2(p.x, (p.y + .18f) * 1.02f), .42f);
            float neck = Box(p + new Vector2(0f, -.42f), new Vector2(.13f, .2f), .04f);
            float cork = Box(p + new Vector2(0f, -.66f), new Vector2(.18f, .09f), .04f);
            return Union(Blend(body, neck, .07f), cork);
        }
    }

    internal static class IconVectorExtensions
    {
        public static Vector2 Rot(this Vector2 p, float radians)
        {
            float c = Mathf.Cos(radians), s = Mathf.Sin(radians);
            return new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
        }
    }
}
