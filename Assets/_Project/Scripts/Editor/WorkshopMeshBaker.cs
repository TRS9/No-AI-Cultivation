using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using CultivationGame.Data;

namespace CultivationGame.Editor
{
    /// <summary>Rebuild from the imported workshop meshes. Keep the original socket
    /// transforms and FBX links intact so placement, pipe routing and reimports work.</summary>
    public static class WorkshopMeshBaker
    {
        private const string Destination = "Assets/_Project/Art/WorkshopBakes";

        [MenuItem("Tools/Cultivation/Rebuild workshop meshes")]
        public static void Rebuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first");
            if (!AssetDatabase.IsValidFolder(Destination))
                AssetDatabase.CreateFolder("Assets/_Project/Art", "WorkshopBakes");
            foreach (var guid in AssetDatabase.FindAssets("t:MachineData", new[] { "Assets/_Project/Data/Machines" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<MachineData>(AssetDatabase.GUIDToAssetPath(guid));
                if (!data.prefab) continue;
                var path = AssetDatabase.GetAssetPath(data.prefab);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (Bake(root, data.name)) PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
        }

        private static bool IsStaticPart(MeshRenderer r) => r.name.StartsWith("WorkshopBody") ||
            r.name.StartsWith("SpiritPipe Input") || r.name.StartsWith("SpiritPipe Output");

        private static bool Bake(GameObject root, string id)
        {
            var group = root.transform.Find("Visual").GetComponent<LODGroup>();
            var lods = group.GetLODs();
            var parts = group.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => IsStaticPart(r) && r.GetComponentInParent<CultivationGame.Systems.MachineMechanism>()).ToArray();
            var body = parts.SingleOrDefault(r => r.name.StartsWith("WorkshopBody"));
            if (!body) return false;
            var filter = body.GetComponent<MeshFilter>();
            var byMaterial = new Dictionary<Material, List<CombineInstance>>();
            var origin = body.transform.worldToLocalMatrix;
            foreach (var part in parts)
            {
                var source = part.GetComponent<MeshFilter>();
                var original = PrefabUtility.GetCorrespondingObjectFromOriginalSource(source);
                var mesh = original ? original.sharedMesh : source.sharedMesh;
                var materials = part.sharedMaterials;
                if (part == body && AssetDatabase.GetAssetPath(source.sharedMesh).StartsWith(Destination))
                    materials = OriginalMaterials(part);
                if (!mesh || mesh.subMeshCount != materials.Length)
                    throw new InvalidOperationException(id + " mismatched material count " + part.name);
                for (int i = 0; i < materials.Length; i++)
                {
                    if (!byMaterial.TryGetValue(materials[i], out var list)) byMaterial.Add(materials[i], list = new());
                    list.Add(new CombineInstance
                    {
                        mesh = mesh, subMeshIndex = i,
                        transform = origin * part.transform.localToWorldMatrix
                    });
                }
            }

            var sources = new List<CombineInstance>();
            var packed = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/_Project/Art/Materials/JadeWorkshop/M_WorkshopPacked.mat");
            if (!packed) throw new InvalidOperationException("Missing packed workshop surface");
            try
            {
                foreach (var entry in byMaterial)
                {
                    var partial = new Mesh { indexFormat = IndexFormat.UInt32 };
                    sources.Add(new CombineInstance { mesh = partial });
                    partial.CombineMeshes(entry.Value.ToArray(), true, true);
                    PackSurface(partial, entry.Key);
                }
                var path = Destination + "/" + id + ".asset";
                var baked = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (!baked) baked = new Mesh { name = id };
                baked.indexFormat = sources.Sum(p => p.mesh.vertexCount) > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                baked.Clear(false);
                baked.CombineMeshes(sources.ToArray(), true, false);
                baked.RecalculateBounds();
                baked.RecalculateTangents();
                if (!AssetDatabase.Contains(baked)) AssetDatabase.CreateAsset(baked, path);
                else EditorUtility.SetDirty(baked);
                filter.sharedMesh = baked;
                body.sharedMaterials = new[] { packed };
                PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                PrefabUtility.RecordPrefabInstancePropertyModifications(body);
            }
            finally
            {
                foreach (var source in sources) UnityEngine.Object.DestroyImmediate(source.mesh);
            }

            foreach (var part in parts)
            {
                if (part == body) continue;
                part.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(part);
            }
            for (int i = 0; i < lods.Length; ++i)
                lods[i].renderers = lods[i].renderers.Where(r => r.enabled).ToArray();
            group.SetLODs(lods);
            group.RecalculateBounds();
            return true;
        }

        // WorkshopPacked reads per-surface values instead of using a draw per material.
        // UV1 stays free for the lightmapper. Keep the imported detail UVs in UV0.xy.
        private static void PackSurface(Mesh mesh, Material material)
        {
            if (!material.HasProperty("_AccentColor") || !material.HasProperty("_NoiseScale"))
                throw new InvalidOperationException("Unsupported workshop material " + material.name);
            var tint = material.GetColor("_BaseColor").linear;
            var accent = material.GetColor("_AccentColor").linear;
            var glow = material.GetColor("_EmissionColor");
            accent.a = material.GetFloat("_Metallic");
            glow.a = material.GetFloat("_Smoothness");
            float scale = material.GetFloat("_NoiseScale");
            float dormant = material.GetFloat("_DormantGlow");
            var uv = mesh.uv;
            var coordinates = new Vector4[mesh.vertexCount];
            for (int i = 0; i < coordinates.Length; ++i)
            {
                var point = i < uv.Length ? uv[i] : Vector2.zero;
                coordinates[i] = new Vector4(point.x, point.y, scale, dormant);
            }
            mesh.SetUVs(0, coordinates);
            mesh.SetUVs(2, Enumerable.Repeat((Vector4)accent, mesh.vertexCount).ToArray());
            mesh.SetUVs(3, Enumerable.Repeat((Vector4)glow, mesh.vertexCount).ToArray());
            mesh.SetColors(Enumerable.Repeat(tint, mesh.vertexCount).ToArray());
        }

        private static Material[] OriginalMaterials(MeshRenderer renderer)
        {
            var original = PrefabUtility.GetCorrespondingObjectFromOriginalSource(renderer);
            if (!original) throw new InvalidOperationException(renderer.name + " lost its FBX source");
            return original.sharedMaterials;
        }
    }
}
