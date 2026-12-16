using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CultivationGame.Systems;

namespace CultivationGame.Editor
{
    /// <summary>
    /// Places the traversal test course east of the Universe spawn, clears the
    /// terrain trees under it and saves it as a prefab for reuse.
    /// </summary>
    public static class TraversalCourseMenu
    {
        public const string PrefabPath = "Assets/_Project/Prefabs/World/TraversalCourse.prefab";
        public static readonly Vector3 CourseOrigin = new Vector3(356f, 0f, 246f);

        [MenuItem("Tools/Cultivation/Playtest/Build Traversal Course")]
        public static void Build()
        {
            if (Application.isPlaying) { Debug.LogWarning("Stop Play Mode first."); return; }
            var workshop = ValleyAuthoring.EnsureLayer(ValleyAuthoring.Workshop);
            foreach (var existing in workshop.GetRootGameObjects())
                if (existing.name == "TraversalCourse") Undo.DestroyObjectImmediate(existing);

            int layer = LayerMask.NameToLayer("Terrain");
            if (layer < 0) layer = 0;
            var stone = SliceMaterials.Get("CourseStone", new Color(0.56f, 0.53f, 0.49f), 0f, 0.85f);
            var accent = SliceMaterials.Get("CourseAccent", new Color(0.62f, 0.36f, 0.25f), 0f, 0.8f);

            // No floating measurement labels in the shipped world; tests build their own course.
            var course = TraversalCourseBuilder.Build(CourseOrigin, layer, stone, accent, false);
            SceneManager.MoveGameObjectToScene(course, workshop);
            Undo.RegisterCreatedObjectUndo(course, "Build traversal course");
            // Terrain colliders are static; keep the course static for batching.
            foreach (var t in course.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.NavigationStatic);

            ClearTrees(new Bounds(CourseOrigin + new Vector3(TraversalCourseBuilder.Length / 2f, 0f, TraversalCourseBuilder.Depth / 2f),
                new Vector3(TraversalCourseBuilder.Length + 6f, 100f, TraversalCourseBuilder.Depth + 6f)));

            PrefabUtility.SaveAsPrefabAssetAndConnect(course, PrefabPath, InteractionMode.AutomatedAction);
            EditorSceneManager.MarkSceneDirty(course.scene);
            EditorSceneManager.SaveScene(course.scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"Traversal course built at {CourseOrigin} with {course.GetComponentsInChildren<Collider>().Length} colliders.");
        }

        /// <summary>Removes terrain tree instances inside the given world bounds (trees carry colliders that block the course).</summary>
        public static int ClearTrees(Bounds worldBounds)
        {
            int removed = 0;
            foreach (var terrain in Terrain.activeTerrains)
            {
                var data = terrain.terrainData;
                var keep = new List<TreeInstance>();
                foreach (var tree in data.treeInstances)
                {
                    Vector3 world = Vector3.Scale(tree.position, data.size) + terrain.transform.position;
                    world.y = worldBounds.center.y;
                    if (worldBounds.Contains(world)) removed++; else keep.Add(tree);
                }
                if (removed > 0)
                {
                    Undo.RecordObject(data, "Clear trees");
                    data.SetTreeInstances(keep.ToArray(), true);
                    EditorUtility.SetDirty(data);
                    terrain.Flush();
                }
            }
            return removed;
        }
    }

    /// <summary>Shared URP material factory for procedurally built slice content.</summary>
    public static class SliceMaterials
    {
        public const string Folder = "Assets/_Project/Art/Materials/Slice";

        public static Material Get(string name, Color color, float metallic = 0f, float smoothness = 0.5f, Color? emission = null)
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/_Project/Art/Materials", "Slice");
            string assetName = name.StartsWith("Guard") || name.StartsWith("M_") ? name : "M_" + name;
            string path = $"{Folder}/{assetName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                mat = new Material(shader) { name = assetName };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                mat.SetColor("_EmissionColor", emission.Value);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material GetTransparent(string name, Color color)
        {
            var mat = Get(name, color, 0f, 0.2f);
            mat.SetFloat("_Surface", 1);
            mat.SetFloat("_Blend", 0);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
