using System.IO;
using UnityEditor;
using UnityEngine;
using CultivationGame.Data;

namespace CultivationGame.Editor
{
    /// <summary>
    /// Renders every MachineData prefab (and item placeholders) into 128×128
    /// sprites for the catalogue, hotbar and inventory. Re-run after art changes.
    /// </summary>
    public static class MachineIconBaker
    {
        public const string Folder = "Assets/_Project/Art/UI/Icons/Buildings";
        public const string ItemFolder = "Assets/_Project/Art/UI/Icons/Items";

        [MenuItem("Tools/Cultivation/Slice/Bake Machine And Item Icons")]
        public static void BakeAll()
        {
            Directory.CreateDirectory(Folder);
            Directory.CreateDirectory(ItemFolder);
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:MachineData", new[] { "Assets/_Project/Data/Machines" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<MachineData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data == null || data.prefab == null) continue;
                var sprite = RenderPrefab(data.prefab, $"{Folder}/{data.name}.png");
                if (sprite != null) { data.icon = sprite; EditorUtility.SetDirty(data); count++; }
            }
            foreach (string guid in AssetDatabase.FindAssets("t:ItemData", new[] { "Assets/_Project/Data/Items" }))
            {
                var item = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
                if (item == null) continue;
                var sprite = RenderItem(item, $"{ItemFolder}/{item.name}.png");
                if (sprite != null) { item.icon = sprite; EditorUtility.SetDirty(item); count++; }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Baked {count} icons.");
        }

        private static Sprite RenderPrefab(GameObject prefab, string path)
        {
            var preview = new PreviewRenderUtility();
            try
            {
                var instance = Object.Instantiate(prefab);
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                preview.AddSingleGO(instance);
                Bounds b = new Bounds(Vector3.zero, Vector3.one);
                bool first = true;
                foreach (var r in instance.GetComponentsInChildren<Renderer>())
                { if (!r.enabled) continue; if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
                float radius = Mathf.Max(b.extents.x, b.extents.y, b.extents.z);
                preview.camera.transform.position = b.center + new Vector3(1f, 0.85f, -1.2f).normalized * radius * 3.1f;
                preview.camera.transform.LookAt(b.center);
                preview.camera.orthographic = true;
                preview.camera.orthographicSize = radius * 1.15f;
                preview.camera.nearClipPlane = 0.01f;
                preview.camera.farClipPlane = 100f;
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                preview.camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                preview.lights[0].intensity = 1.6f;
                preview.lights[0].transform.rotation = Quaternion.Euler(35f, 200f, 0f);
                preview.lights[1].intensity = 0.9f;
                preview.ambientColor = new Color(0.4f, 0.42f, 0.4f);
                preview.BeginStaticPreview(new Rect(0, 0, 256, 256));
                preview.Render(true);
                var tex = preview.EndStaticPreview();
                return SaveSprite(tex, path);
            }
            finally { preview.Cleanup(); }
        }

        private static Sprite RenderItem(ItemData item, string path)
        {
            // Simple flat glyphs: ore = rough nugget, ingot = bar, pill = orb, herb = leaf, essence = gem.
            Color color = item is RawMaterialData raw ? raw.materialColor : item is PillData pill ? pill.pillColor : item is EssenceData ess ? ess.essenceColor : Color.white;
            var go = new GameObject("IconItem");
            var preview = new PreviewRenderUtility();
            try
            {
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_Smoothness", item.name.Contains("Ingot") ? 0.75f : 0.35f);
                mat.SetFloat("_Metallic", item.name.Contains("Ingot") ? 0.8f : 0.1f);
                GameObject shape;
                if (item is PillData) { shape = GameObject.CreatePrimitive(PrimitiveType.Sphere); shape.transform.localScale = Vector3.one * 0.9f; }
                else if (item.name.Contains("Ingot")) { shape = GameObject.CreatePrimitive(PrimitiveType.Cube); shape.transform.localScale = new Vector3(1.1f, 0.4f, 0.6f); shape.transform.rotation = Quaternion.Euler(0f, 30f, 0f); }
                else if (item.name.Contains("Herb") || item.name.Contains("Grass")) { shape = GameObject.CreatePrimitive(PrimitiveType.Capsule); shape.transform.localScale = new Vector3(0.35f, 0.6f, 0.35f); shape.transform.rotation = Quaternion.Euler(0f, 0f, 25f); }
                else if (item is EssenceData) { shape = GameObject.CreatePrimitive(PrimitiveType.Cube); shape.transform.localScale = Vector3.one * 0.7f; shape.transform.rotation = Quaternion.Euler(45f, 45f, 0f); }
                else if (item.name.Contains("Dust")) { shape = GameObject.CreatePrimitive(PrimitiveType.Sphere); shape.transform.localScale = new Vector3(1.1f, 0.5f, 1.1f); }
                else { shape = GameObject.CreatePrimitive(PrimitiveType.Cube); shape.transform.localScale = new Vector3(0.8f, 0.7f, 0.9f); shape.transform.rotation = Quaternion.Euler(20f, 40f, 10f); }
                Object.DestroyImmediate(shape.GetComponent<Collider>());
                shape.GetComponent<Renderer>().sharedMaterial = mat;
                shape.transform.SetParent(go.transform, false);
                preview.AddSingleGO(go);
                preview.camera.transform.position = new Vector3(1f, 1f, -1.3f).normalized * 3f;
                preview.camera.transform.LookAt(Vector3.zero);
                preview.camera.orthographic = true;
                preview.camera.orthographicSize = 0.85f;
                preview.camera.nearClipPlane = 0.01f; preview.camera.farClipPlane = 50f;
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                preview.camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                preview.lights[0].intensity = 1.6f; preview.lights[0].transform.rotation = Quaternion.Euler(35f, 200f, 0f);
                preview.lights[1].intensity = 0.8f; preview.ambientColor = new Color(0.45f, 0.45f, 0.45f);
                preview.BeginStaticPreview(new Rect(0, 0, 96, 96));
                preview.Render(true);
                var tex = preview.EndStaticPreview();
                var sprite = SaveSprite(tex, path);
                Object.DestroyImmediate(mat);
                return sprite;
            }
            finally { preview.Cleanup(); Object.DestroyImmediate(go); }
        }

        private static Sprite SaveSprite(Texture2D tex, string path)
        {
            if (tex == null) return null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
