using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Editor
{
    /// <summary>
    /// Replaces the coloured-cube placeholder machines with readable silhouettes
    /// built from primitives in a shared palette (dark iron, jade, copper, warm
    /// glow). Each prefab keeps one BoxCollider on the root sized to its footprint;
    /// behaviour components are added at runtime by MachineWiring.
    /// </summary>
    public static class MachineArtBuilder
    {
        public const string Folder = "Assets/_Project/Prefabs/Machines";

        private static Material Iron => SliceMaterials.Get("MachineIron", new Color(0.24f, 0.25f, 0.28f), 0.7f, 0.45f);
        private static Material DarkIron => SliceMaterials.Get("MachineDarkIron", new Color(0.14f, 0.14f, 0.16f), 0.6f, 0.35f);
        private static Material Copper => SliceMaterials.Get("MachineCopper", new Color(0.72f, 0.42f, 0.22f), 0.85f, 0.6f);
        private static Material Jade => SliceMaterials.Get("MachineJade", new Color(0.2f, 0.55f, 0.4f), 0.1f, 0.55f);
        private static Material JadeGlow => SliceMaterials.Get("MachineJadeGlow", new Color(0.35f, 0.9f, 0.65f), 0f, 0.7f, new Color(0.25f, 0.9f, 0.55f) * 1.4f);
        private static Material Ember => SliceMaterials.Get("MachineEmber", new Color(1f, 0.45f, 0.15f), 0f, 0.6f, new Color(1f, 0.35f, 0.08f) * 1.8f);
        private static Material Wood => SliceMaterials.Get("MachineWood", new Color(0.42f, 0.3f, 0.2f), 0f, 0.3f);
        private static Material Stone => SliceMaterials.Get("MachineStone", new Color(0.5f, 0.48f, 0.45f), 0f, 0.35f);

        [MenuItem("Tools/Cultivation/Slice/Build Machine Art")]
        public static void BuildAll()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Project/Prefabs", "Machines");
            var machines = new Dictionary<string, GameObject>
            {
                ["ResourceExtractor"] = BuildExtractor(),
                ["Crusher"] = BuildCrusher(),
                ["Furnace"] = BuildFurnace(),
                ["Storage"] = BuildStorage(),
                ["SpiritPipe"] = BuildPipe(),
                ["QiConduit"] = BuildConduit(),
                ["Splitter"] = BuildRouter(true),
                ["Merger"] = BuildRouter(false),
                ["Mixer"] = BuildMixer(),
                ["Distiller"] = BuildDistiller(),
                ["Condenser"] = BuildCondenser(),
                ["PillPress"] = BuildPillPress(),
            };
            foreach (var kv in machines)
            {
                string path = $"{Folder}/{kv.Key}.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(kv.Value, path);
                Object.DestroyImmediate(kv.Value);
                var data = AssetDatabase.LoadAssetAtPath<MachineData>($"Assets/_Project/Data/Machines/{kv.Key}.asset");
                if (data != null)
                {
                    data.prefab = prefab;
                    if (data.ghostPrefab == null)
                        data.ghostPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/CraftingStations/P_MachineGhost.prefab");
                    EditorUtility.SetDirty(data);
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Machine art built: {machines.Count} prefabs in {Folder}.");
        }

        // ------------------------------------------------------------------ //
        //  Individual machines (footprint in metres; grid cell = 2 m)
        // ------------------------------------------------------------------ //

        private static GameObject BuildExtractor()
        {
            var root = Root("ResourceExtractor", new Vector3(3.6f, 3.2f, 3.6f), new Vector3(0f, 1.6f, 0f));
            Part(root, PrimitiveType.Cube, "Base", new Vector3(0f, 0.2f, 0f), new Vector3(3.2f, 0.4f, 3.2f), DarkIron);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f * Mathf.Deg2Rad;
                var leg = Part(root, PrimitiveType.Cube, $"Leg{i}", new Vector3(Mathf.Cos(a) * 1.1f, 1.6f, Mathf.Sin(a) * 1.1f), new Vector3(0.22f, 2.6f, 0.22f), Iron);
                leg.transform.LookAt(root.transform.position + new Vector3(0f, 3.1f, 0f));
                leg.transform.Rotate(90f, 0f, 0f);
            }
            Part(root, PrimitiveType.Cube, "Head", new Vector3(0f, 3f, 0f), new Vector3(1.4f, 0.5f, 1.4f), Iron);
            Part(root, PrimitiveType.Cylinder, "Shaft", new Vector3(0f, 1.6f, 0f), new Vector3(0.3f, 1.3f, 0.3f), Copper);
            Part(root, PrimitiveType.Cylinder, "DrillBit", new Vector3(0f, 0.55f, 0f), new Vector3(0.7f, 0.25f, 0.7f), DarkIron);
            Part(root, PrimitiveType.Cube, "Hopper", new Vector3(1.3f, 0.75f, -1.2f), new Vector3(0.9f, 0.7f, 0.9f), Jade);
            return root;
        }

        private static GameObject BuildCrusher()
        {
            var root = Root("Crusher", new Vector3(3.6f, 2.4f, 3.6f), new Vector3(0f, 1.2f, 0f));
            Part(root, PrimitiveType.Cube, "Body", new Vector3(0f, 0.9f, 0f), new Vector3(3.2f, 1.8f, 2.4f), Iron);
            Part(root, PrimitiveType.Cube, "Frame", new Vector3(0f, 0.2f, 0f), new Vector3(3.4f, 0.4f, 3.4f), DarkIron);
            Part(root, PrimitiveType.Cylinder, "DrumL", new Vector3(-0.55f, 2.05f, 0f), new Vector3(1f, 1.1f, 1f), Copper).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Part(root, PrimitiveType.Cylinder, "DrumR", new Vector3(0.55f, 2.05f, 0f), new Vector3(1f, 1.1f, 1f), Copper).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Part(root, PrimitiveType.Cube, "InChute", new Vector3(-1.5f, 1.3f, 0f), new Vector3(0.5f, 0.7f, 1.4f), Jade);
            Part(root, PrimitiveType.Cube, "OutChute", new Vector3(1.5f, 0.6f, 0f), new Vector3(0.5f, 0.5f, 1.4f), Jade);
            return root;
        }

        private static GameObject BuildFurnace()
        {
            var root = Root("Furnace", new Vector3(3.6f, 3.4f, 3.6f), new Vector3(0f, 1.7f, 0f));
            Part(root, PrimitiveType.Cube, "Body", new Vector3(0f, 1.1f, 0f), new Vector3(2.8f, 2.2f, 2.8f), Stone);
            Part(root, PrimitiveType.Cube, "Bands", new Vector3(0f, 1.1f, 0f), new Vector3(2.9f, 0.3f, 2.9f), Copper);
            Part(root, PrimitiveType.Cube, "Mouth", new Vector3(0f, 0.7f, 1.42f), new Vector3(1.2f, 0.8f, 0.1f), Ember);
            Part(root, PrimitiveType.Cylinder, "Chimney", new Vector3(0.7f, 2.9f, -0.7f), new Vector3(0.7f, 0.7f, 0.7f), DarkIron);
            Part(root, PrimitiveType.Cube, "Roof", new Vector3(0f, 2.3f, 0f), new Vector3(3f, 0.2f, 3f), DarkIron);
            Part(root, PrimitiveType.Cube, "OutTray", new Vector3(1.7f, 0.35f, 0f), new Vector3(0.6f, 0.3f, 1.2f), Jade);
            return root;
        }

        private static GameObject BuildStorage()
        {
            var root = Root("Storage", new Vector3(3.6f, 2.2f, 3.6f), new Vector3(0f, 1.1f, 0f));
            Part(root, PrimitiveType.Cube, "Crate", new Vector3(0f, 1f, 0f), new Vector3(3.2f, 2f, 3.2f), Wood);
            Part(root, PrimitiveType.Cube, "BandA", new Vector3(0f, 0.5f, 0f), new Vector3(3.3f, 0.2f, 3.3f), Copper);
            Part(root, PrimitiveType.Cube, "BandB", new Vector3(0f, 1.5f, 0f), new Vector3(3.3f, 0.2f, 3.3f), Copper);
            Part(root, PrimitiveType.Cube, "Seal", new Vector3(0f, 1.1f, 1.62f), new Vector3(0.8f, 0.8f, 0.08f), JadeGlow);
            return root;
        }

        private static GameObject BuildPipe()
        {
            var root = Root("SpiritPipe", new Vector3(1.6f, 1.4f, 1.6f), new Vector3(0f, 0.7f, 0f));
            Part(root, PrimitiveType.Cylinder, "Post", new Vector3(0f, 0.5f, 0f), new Vector3(0.3f, 0.5f, 0.3f), DarkIron);
            Part(root, PrimitiveType.Sphere, "Node", new Vector3(0f, 1.1f, 0f), new Vector3(0.7f, 0.7f, 0.7f), JadeGlow);
            Part(root, PrimitiveType.Cube, "Ring", new Vector3(0f, 1.1f, 0f), new Vector3(0.95f, 0.12f, 0.95f), Copper);
            return root;
        }

        private static GameObject BuildConduit()
        {
            var root = Root("QiConduit", new Vector3(1.6f, 3.2f, 1.6f), new Vector3(0f, 1.6f, 0f));
            Part(root, PrimitiveType.Cylinder, "Pole", new Vector3(0f, 1.4f, 0f), new Vector3(0.25f, 1.4f, 0.25f), DarkIron);
            Part(root, PrimitiveType.Cube, "Foot", new Vector3(0f, 0.15f, 0f), new Vector3(0.9f, 0.3f, 0.9f), Stone);
            Part(root, PrimitiveType.Sphere, "Orb", new Vector3(0f, 3f, 0f), new Vector3(0.8f, 0.8f, 0.8f), JadeGlow);
            Part(root, PrimitiveType.Cube, "Cradle", new Vector3(0f, 2.55f, 0f), new Vector3(0.6f, 0.15f, 0.6f), Copper);
            return root;
        }

        private static GameObject BuildRouter(bool splitter)
        {
            var root = Root(splitter ? "Splitter" : "Merger", new Vector3(1.8f, 1.6f, 1.8f), new Vector3(0f, 0.8f, 0f));
            Part(root, PrimitiveType.Cube, "Box", new Vector3(0f, 0.6f, 0f), new Vector3(1.4f, 1.2f, 1.4f), Iron);
            Part(root, PrimitiveType.Cube, "Lid", new Vector3(0f, 1.25f, 0f), new Vector3(1.5f, 0.1f, 1.5f), Copper);
            var a = Part(root, PrimitiveType.Cube, "PortA", new Vector3(splitter ? 0.85f : -0.85f, 0.6f, 0.4f), new Vector3(0.3f, 0.4f, 0.4f), Jade);
            var b = Part(root, PrimitiveType.Cube, "PortB", new Vector3(splitter ? 0.85f : -0.85f, 0.6f, -0.4f), new Vector3(0.3f, 0.4f, 0.4f), Jade);
            Part(root, PrimitiveType.Cube, "PortC", new Vector3(splitter ? -0.85f : 0.85f, 0.6f, 0f), new Vector3(0.3f, 0.5f, 0.5f), JadeGlow);
            return root;
        }

        private static GameObject BuildMixer()
        {
            var root = Root("Mixer", new Vector3(3.6f, 3f, 5.6f), new Vector3(0f, 1.5f, 1f));
            Part(root, PrimitiveType.Cube, "Base", new Vector3(0f, 0.3f, 1f), new Vector3(3.2f, 0.6f, 5.2f), DarkIron);
            Part(root, PrimitiveType.Cylinder, "Vat", new Vector3(0f, 1.6f, 1f), new Vector3(2.4f, 1f, 2.4f), Iron);
            Part(root, PrimitiveType.Cylinder, "Paddle", new Vector3(0f, 2.9f, 1f), new Vector3(0.2f, 0.5f, 0.2f), Copper);
            Part(root, PrimitiveType.Cube, "Arm", new Vector3(0f, 3.3f, 1f), new Vector3(1.6f, 0.15f, 0.15f), Copper);
            Part(root, PrimitiveType.Cube, "Tank", new Vector3(0f, 1.4f, -1.2f), new Vector3(1.4f, 1.6f, 1.2f), Jade);
            return root;
        }

        private static GameObject BuildDistiller()
        {
            var root = Root("Distiller", new Vector3(3.6f, 3.6f, 5.6f), new Vector3(0f, 1.8f, 1f));
            Part(root, PrimitiveType.Cube, "Base", new Vector3(0f, 0.3f, 1f), new Vector3(3.2f, 0.6f, 5.2f), DarkIron);
            Part(root, PrimitiveType.Sphere, "Boiler", new Vector3(0f, 1.9f, 0f), new Vector3(2.2f, 2.2f, 2.2f), Copper);
            Part(root, PrimitiveType.Cylinder, "Neck", new Vector3(0f, 3.2f, 0.9f), new Vector3(0.3f, 0.9f, 0.3f), Copper).transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
            Part(root, PrimitiveType.Cylinder, "Condenser", new Vector3(0f, 1.6f, 2.4f), new Vector3(1f, 1.2f, 1f), Jade);
            Part(root, PrimitiveType.Cube, "Flame", new Vector3(0f, 0.75f, 0f), new Vector3(0.8f, 0.3f, 0.8f), Ember);
            return root;
        }

        private static GameObject BuildCondenser()
        {
            var root = Root("Condenser", new Vector3(3.6f, 3f, 3.6f), new Vector3(0f, 1.5f, 0f));
            Part(root, PrimitiveType.Cube, "Base", new Vector3(0f, 0.3f, 0f), new Vector3(3.2f, 0.6f, 3.2f), DarkIron);
            for (int i = 0; i < 4; i++)
                Part(root, PrimitiveType.Cylinder, $"Coil{i}", new Vector3(-1.05f + i * 0.7f, 1.7f, 0f), new Vector3(0.5f, 1.1f, 0.5f), Copper);
            Part(root, PrimitiveType.Cube, "Manifold", new Vector3(0f, 2.9f, 0f), new Vector3(3f, 0.25f, 0.9f), Iron);
            Part(root, PrimitiveType.Cube, "Basin", new Vector3(0f, 0.85f, 1.2f), new Vector3(2.6f, 0.5f, 0.6f), Jade);
            return root;
        }

        private static GameObject BuildPillPress()
        {
            var root = Root("PillPress", new Vector3(5.6f, 3.4f, 5.6f), new Vector3(1f, 1.7f, 1f));
            Part(root, PrimitiveType.Cube, "Base", new Vector3(1f, 0.3f, 1f), new Vector3(5.2f, 0.6f, 5.2f), DarkIron);
            Part(root, PrimitiveType.Cube, "Pillar", new Vector3(1f, 1.8f, -0.6f), new Vector3(1.2f, 2.4f, 1f), Iron);
            Part(root, PrimitiveType.Cube, "Beam", new Vector3(1f, 3.1f, 1f), new Vector3(1.2f, 0.4f, 3.6f), Iron);
            Part(root, PrimitiveType.Cylinder, "Ram", new Vector3(1f, 2.3f, 1.8f), new Vector3(0.6f, 0.7f, 0.6f), Copper);
            Part(root, PrimitiveType.Cylinder, "Die", new Vector3(1f, 0.85f, 1.8f), new Vector3(1.4f, 0.25f, 1.4f), Jade);
            Part(root, PrimitiveType.Cube, "Tray", new Vector3(-0.8f, 0.85f, 1.8f), new Vector3(1.4f, 0.3f, 1.2f), JadeGlow);
            return root;
        }

        // ------------------------------------------------------------------ //
        //  Helpers
        // ------------------------------------------------------------------ //

        private static GameObject Root(string name, Vector3 colliderSize, Vector3 colliderCenter)
        {
            var root = new GameObject(name);
            var col = root.AddComponent<BoxCollider>();
            col.size = colliderSize;
            col.center = colliderCenter;
            int layer = LayerMask.NameToLayer("Interactable");
            if (layer >= 0) root.layer = layer;
            return root;
        }

        private static GameObject Part(GameObject root, PrimitiveType type, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.layer = root.layer;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return go;
        }
    }
}
