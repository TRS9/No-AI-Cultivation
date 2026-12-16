using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.UI;
using CultivationGame.Gameplay.Combat;
using CultivationGame.Gameplay.Effects;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Gameplay.Interaction;
using CultivationGame.Gameplay.Progression;
using CultivationGame.Persistence;
using CultivationGame.Presentation.UI;
using CultivationGame.Presentation.UI.Building;
using CultivationGame.Presentation.UI.Combat;
using CultivationGame.Presentation.UI.Feedback;

namespace CultivationGame.Editor
{
    /// <summary>
    /// One-click authoring of the vertical-slice hub in Universe: a cleared
    /// clearing around the spawn, the Alchemy Table on the ground, iron veins,
    /// spirit-herb pickups, the Spirit Gate + Jade Terrace (realm-gated reward
    /// area), guard enemies with a baked NavMesh, camera de-occlusion, lighting
    /// and post-processing, UI feedback components, objectives, audio and icons.
    /// Idempotent: re-running rebuilds the authored objects in place.
    /// </summary>
    public static class VerticalSliceSetup
    {
        private static readonly Vector3 Spawn = new Vector3(339f, 0f, 270f);
        private const string HubName = "VerticalSliceHub";

        [MenuItem("Tools/Cultivation/Slice/Build Vertical Slice (all steps)")]
        public static void BuildAll()
        {
            ValleyAuthoring.RequireUniverse();
            if (Application.isPlaying) { Debug.LogWarning("Stop Play Mode first."); return; }
            MachineArtBuilder.BuildAll();
            MachineIconBaker.BakeAll();
            AudioBaker.Bake();
            BuildHub();
            TraversalCourseMenu.Build();
            InspectorAutoSetup.RunFullSetup();
            WireScene();
            BakeNavMesh();
            EditorSceneManager.MarkSceneDirty(SceneManager());
            EditorSceneManager.SaveScene(SceneManager());
            AssetDatabase.SaveAssets();
            Debug.Log("Vertical slice built. Enter Play Mode in Universe to test.");
        }

        private static UnityEngine.SceneManagement.Scene SceneManager() => UnityEngine.SceneManagement.SceneManager.GetActiveScene();

        // ------------------------------------------------------------------ //
        //  World hub
        // ------------------------------------------------------------------ //

        [MenuItem("Tools/Cultivation/Slice/Build Hub Only")]
        public static void BuildHub()
        {
            ValleyAuthoring.RequireUniverse();
            var old = GameObject.Find(HubName);
            if (old != null) Undo.DestroyObjectImmediate(old);
            var hub = new GameObject(HubName);
            Undo.RegisterCreatedObjectUndo(hub, "Build slice hub");

            // Clear trees from the clearing (spawn/factory area) and the gate/terrace strip.
            TraversalCourseMenu.ClearTrees(new Bounds(Spawn + new Vector3(0f, 0f, 8f), new Vector3(64f, 200f, 60f)));
            TraversalCourseMenu.ClearTrees(new Bounds(Spawn + new Vector3(0f, 0f, 48f), new Vector3(40f, 200f, 40f)));

            int interactable = LayerMask.NameToLayer("Interactable");
            int terrain = LayerMask.NameToLayer("Terrain");

            // --- Alchemy Table (crafting station + Qi source) on the ground east of spawn ---
            var oldSphere = GameObject.Find("Sphere");
            if (oldSphere != null && oldSphere.GetComponent<CraftingStation>() != null) Undo.DestroyObjectImmediate(oldSphere);
            var table = BuildAlchemyTable(hub.transform, Spawn + new Vector3(7f, 0f, -4f), interactable);

            // Move floating scene props down to ground level so the world reads as one place.
            foreach (var name in new[] { "P_RockDesert_Hoodoo05", "P_RockDesert_Hoodoo06", "P_RockDesert_Hoodoo01" })
            {
                var rock = GameObject.Find(name);
                if (rock == null) continue;
                Undo.RecordObject(rock.transform, "Ground rock");
                var p = rock.transform.position; p.y = 0f; rock.transform.position = p;
                var portal = rock.GetComponent<RealmPortal>();
                if (portal != null) Undo.DestroyObjectImmediate(portal); // one exploration exit is enough for the slice
                rock.layer = terrain;
            }
            var grottoPortal = GameObject.Find("Portal");
            if (grottoPortal != null)
            {
                Undo.RecordObject(grottoPortal.transform, "Move portal to terrace");
                grottoPortal.transform.position = Spawn + new Vector3(8f, 3.0f, 62f);
                grottoPortal.transform.localScale = Vector3.one * 0.25f;
            }
            var systems = GameObject.Find("CraftingSystem"); if (systems != null) { Undo.RecordObject(systems.transform, "Ground"); systems.transform.position = table.transform.position; }
            var plane = GameObject.Find("Plane"); if (plane != null) Undo.DestroyObjectImmediate(plane);
            var cliff = GameObject.Find("P_CubicCliffPiece04");
            if (cliff != null)
            {
                var stone = SliceMaterials.Get("TerraceStone", new Color(0.36f, 0.4f, 0.38f), 0f, 0.3f);
                foreach (var r in cliff.GetComponentsInChildren<Renderer>()) { Undo.RecordObject(r, "Cliff material"); var mats = r.sharedMaterials; for (int i = 0; i < mats.Length; i++) mats[i] = stone; r.sharedMaterials = mats; }
                cliff.layer = terrain;
            }

            // --- Extra iron veins so the extractor and manual mining don't fight over one node ---
            var veinPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/World/P_IronOreVein.prefab");
            var ironVein = AssetDatabase.LoadAssetAtPath<OreVeinData>("Assets/_Project/Data/Items/OreVeins/IronVein.asset");
            if (ironVein != null) { ironVein.requiredRealm = null; ironVein.yieldPerExtraction = 3; ironVein.totalYield = 240; EditorUtility.SetDirty(ironVein); }
            if (veinPrefab != null)
            {
                foreach (var offset in new[] { new Vector3(-14f, 0f, 3f), new Vector3(-12f, 0f, 12f), new Vector3(-16f, 0f, -6f) })
                {
                    var vein = (GameObject)PrefabUtility.InstantiatePrefab(veinPrefab, hub.transform);
                    vein.transform.position = Spawn + offset + Vector3.up * 0.18f;
                    vein.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    vein.name = "Iron Ore Vein (slice)";
                    SetLayerRecursive(vein, interactable); // the prefab sits on Default — E would never find it
                }
            }
            // Copper + spirit stone veins on the terrace (reward for the gate)
            var copperVein = AssetDatabase.LoadAssetAtPath<OreVeinData>("Assets/_Project/Data/Items/OreVeins/CopperVein.asset");
            var stoneVein = AssetDatabase.LoadAssetAtPath<OreVeinData>("Assets/_Project/Data/Items/OreVeins/SpiritStoneVein.asset");

            // --- Spirit herb pickups scattered around the clearing ---
            var herb = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/_Project/Data/Items/RawMaterials/SpiritHerb.asset");
            var herbMat = SliceMaterials.Get("SpiritHerb", new Color(0.55f, 0.95f, 0.7f), 0f, 0.4f, new Color(0.2f, 0.8f, 0.45f) * 0.9f);
            var herbSpots = new[] { new Vector3(-6f, 0f, 10f), new Vector3(3f, 0f, 14f), new Vector3(12f, 0f, 6f), new Vector3(-9f, 0f, -9f), new Vector3(14f, 0f, -12f), new Vector3(-2f, 0f, -14f), new Vector3(20f, 0f, 14f), new Vector3(-20f, 0f, 16f) };
            for (int i = 0; i < herbSpots.Length; i++)
            {
                var node = new GameObject($"SpiritHerb_{i}");
                node.transform.SetParent(hub.transform, false);
                node.transform.position = Spawn + herbSpots[i] + Vector3.up * 0.35f;
                node.layer = interactable;
                for (int leaf = 0; leaf < 3; leaf++)
                {
                    var l = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    Object.DestroyImmediate(l.GetComponent<Collider>());
                    l.name = "Leaf"; l.transform.SetParent(node.transform, false);
                    l.transform.localRotation = Quaternion.Euler(28f, leaf * 120f, 0f);
                    l.transform.localPosition = l.transform.localRotation * Vector3.up * 0.2f;
                    l.transform.localScale = new Vector3(0.12f, 0.32f, 0.12f);
                    l.GetComponent<Renderer>().sharedMaterial = herbMat; l.layer = interactable;
                }
                var col = node.AddComponent<SphereCollider>(); col.radius = 0.6f;
                var pickup = node.AddComponent<ItemPickup>();
                pickup.Initialize(herb, 1, 75f, $"slice_herb_{i}");
            }

            PlaceSpiritGrass(hub.transform, interactable);

            // --- Spirit Gate + Jade Terrace to the north ---
            BuildGateAndTerrace(hub.transform, table, copperVein, stoneVein, veinPrefab, interactable, terrain);

            // --- Guards ---
            var guardPrefab = BuildGuardPrefab();
            var guardData = AssetDatabase.LoadAssetAtPath<EnemyData>("Assets/_Project/Data/Enemies/PrisonGuard.asset");
            if (guardData != null)
            {
                guardData.maxHealth = 40f; guardData.damage = 12f; guardData.attackCooldown = 1.4f; guardData.moveSpeed = 3.2f;
                guardData.detectionRange = 9f; guardData.attackRange = 1.9f; guardData.patrolRadius = 4f; guardData.leashRange = 18f;
                guardData.windupTime = 0.6f; guardData.strikeTime = 0.12f; guardData.recoverTime = 0.7f; guardData.attackArc = 100f; guardData.hitStagger = 0.25f;
                guardData.minimumRealm = null; guardData.prefab = guardPrefab;
                var ironOre = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/_Project/Data/Items/RawMaterials/IronOre.asset");
                var herbItem = herb;
                guardData.lootTable = new[] {
                    new LootDrop { item = ironOre, minAmount = 2, maxAmount = 4, dropChance = 1f },
                    new LootDrop { item = herbItem, minAmount = 1, maxAmount = 1, dropChance = 0.5f } };
                EditorUtility.SetDirty(guardData);
            }
            foreach (var (offset, name) in new[] { (new Vector3(-8f, 0f, 30f), "GuardSpawn_West"), (new Vector3(9f, 0f, 33f), "GuardSpawn_East") })
            {
                var spawn = new GameObject(name);
                spawn.transform.SetParent(hub.transform, false);
                spawn.transform.position = Spawn + offset;
                spawn.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                var spawner = spawn.AddComponent<EnemySpawner>();
                spawner.Configure(guardPrefab, guardData, 45f);
            }

            // Signposts pointing at the veins, table and gate
            Sign(hub.transform, Spawn + new Vector3(-6f, 0f, 0f), "IRON VEINS  ←", 90f);
            Sign(hub.transform, Spawn + new Vector3(4f, 0f, -1f), "ALCHEMY TABLE  →", -90f);
            Sign(hub.transform, Spawn + new Vector3(0f, 0f, 22f), "SPIRIT GATE  ↑  (guards patrol ahead)", 180f);
            Sign(hub.transform, Spawn + new Vector3(15f, 0f, -20f), "TRAVERSAL COURSE  →", -90f);

            var player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                if (player.GetComponent<PlayerEffects>() == null) Undo.AddComponent<PlayerEffects>(player);
                var visual = player.GetComponentInChildren<Animator>();
            }
            Debug.Log("Slice hub built.");
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
        }

        private static GameObject BuildAlchemyTable(Transform parent, Vector3 position, int layer)
        {
            var root = new GameObject("Alchemy Table");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            root.layer = layer;
            var wood = SliceMaterials.Get("MachineWood", new Color(0.42f, 0.3f, 0.2f), 0f, 0.3f);
            var copper = SliceMaterials.Get("MachineCopper", new Color(0.72f, 0.42f, 0.22f), 0.85f, 0.6f);
            var jadeGlow = SliceMaterials.Get("MachineJadeGlow", new Color(0.35f, 0.9f, 0.65f), 0f, 0.7f, new Color(0.25f, 0.9f, 0.55f) * 1.4f);
            Prim(root, PrimitiveType.Cube, "Top", new Vector3(0f, 0.9f, 0f), new Vector3(2.6f, 0.15f, 1.4f), wood, layer);
            foreach (var (x, z) in new[] { (-1.1f, -0.55f), (1.1f, -0.55f), (-1.1f, 0.55f), (1.1f, 0.55f) })
                Prim(root, PrimitiveType.Cube, "Leg", new Vector3(x, 0.42f, z), new Vector3(0.14f, 0.85f, 0.14f), wood, layer);
            Prim(root, PrimitiveType.Sphere, "Cauldron", new Vector3(-0.6f, 1.25f, 0f), new Vector3(0.7f, 0.55f, 0.7f), copper, layer);
            Prim(root, PrimitiveType.Cylinder, "Vial", new Vector3(0.5f, 1.15f, -0.3f), new Vector3(0.14f, 0.18f, 0.14f), jadeGlow, layer);
            Prim(root, PrimitiveType.Cylinder, "Vial2", new Vector3(0.8f, 1.13f, 0.2f), new Vector3(0.12f, 0.15f, 0.12f), jadeGlow, layer);
            Prim(root, PrimitiveType.Cube, "Book", new Vector3(0.1f, 1.02f, 0.4f), new Vector3(0.5f, 0.08f, 0.35f), wood, layer);
            Prim(root, PrimitiveType.Sphere, "QiCore", new Vector3(0f, 2.2f, 0f), new Vector3(0.45f, 0.45f, 0.45f), jadeGlow, layer);
            // Prim accepts world positions; these table parts were authored as offsets.
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
                renderer.transform.position += position;
            var col = root.AddComponent<BoxCollider>(); col.center = new Vector3(0f, 0.6f, 0f); col.size = new Vector3(2.8f, 1.5f, 1.6f);
            root.AddComponent<CraftingStation>();
            var light = new GameObject("QiLight").AddComponent<Light>();
            light.transform.SetParent(root.transform, false); light.transform.localPosition = new Vector3(0f, 2.3f, 0f);
            light.type = LightType.Point; light.color = new Color(0.4f, 1f, 0.7f); light.intensity = 2.5f; light.range = 7f;
            // The Qi network seeds its source on the first CraftingStation; make the radius generous.
            var net = Object.FindFirstObjectByType<QiNetwork>();
            if (net == null) { var go = new GameObject("QiNetwork"); go.transform.SetParent(parent, false); net = go.AddComponent<QiNetwork>(); }
            var so = new SerializedObject(net);
            so.FindProperty("qiSourcePoint").objectReferenceValue = root.transform;
            so.FindProperty("qiSourceRadius").floatValue = 12f;
            so.ApplyModifiedProperties();
            return root;
        }

        private static void BuildGateAndTerrace(Transform parent, GameObject table, OreVeinData copper, OreVeinData stone, GameObject veinPrefab, int interactable, int terrainLayer)
        {
            var wall = SliceMaterials.Get("TerraceStone", new Color(0.36f, 0.4f, 0.38f), 0f, 0.3f);
            var jade = SliceMaterials.GetTransparent("SpiritBarrier", new Color(0.3f, 0.95f, 0.65f, 0.45f));
            var jadeSolid = SliceMaterials.Get("MachineJadeGlow", new Color(0.35f, 0.9f, 0.65f), 0f, 0.7f, new Color(0.25f, 0.9f, 0.55f) * 1.4f);

            Vector3 gate = Spawn + new Vector3(0f, 0f, 40f);
            // Boundary wall with a 6 m opening in the middle, spanning the clearing.
            Prim(parent.gameObject, PrimitiveType.Cube, "GateWall_W", gate + new Vector3(-16f, 2.2f, 0f), new Vector3(26f, 4.4f, 1.2f), wall, terrainLayer);
            Prim(parent.gameObject, PrimitiveType.Cube, "GateWall_E", gate + new Vector3(16f, 2.2f, 0f), new Vector3(26f, 4.4f, 1.2f), wall, terrainLayer);
            Prim(parent.gameObject, PrimitiveType.Cube, "GatePillar_W", gate + new Vector3(-3.4f, 3f, 0f), new Vector3(1f, 6f, 1.6f), wall, terrainLayer);
            Prim(parent.gameObject, PrimitiveType.Cube, "GatePillar_E", gate + new Vector3(3.4f, 3f, 0f), new Vector3(1f, 6f, 1.6f), wall, terrainLayer);
            Prim(parent.gameObject, PrimitiveType.Cube, "GateLintel", gate + new Vector3(0f, 5.6f, 0f), new Vector3(7.8f, 0.8f, 1.6f), wall, terrainLayer);
            Prim(parent.gameObject, PrimitiveType.Sphere, "GateOrb", gate + new Vector3(0f, 6.4f, 0f), Vector3.one * 0.9f, jadeSolid, terrainLayer);

            var gateGo = new GameObject("Spirit Gate");
            gateGo.transform.SetParent(parent, false);
            gateGo.transform.position = gate;
            gateGo.layer = interactable;
            var barrier = Prim(gateGo, PrimitiveType.Cube, "Barrier", gate + new Vector3(0f, 2.6f, 0f), new Vector3(5.8f, 5.2f, 0.3f), jade, interactable, keepCollider: true);
            var gateComp = gateGo.AddComponent<RealmGate>();
            var so = new SerializedObject(gateComp);
            so.FindProperty("requiredRealm").objectReferenceValue = AssetDatabase.LoadAssetAtPath<RealmDefinition>("Assets/_Project/Data/Realms/QiRefinement_Initial.asset");
            so.FindProperty("barrier").objectReferenceValue = barrier;
            so.FindProperty("gateName").stringValue = "Spirit Gate";
            so.ApplyModifiedProperties();
            var trigger = new GameObject("GateInteractZone"); trigger.transform.SetParent(gateGo.transform, false);
            trigger.transform.position = gate + new Vector3(0f, 1f, -1.5f); trigger.layer = interactable;
            var tcol = trigger.AddComponent<BoxCollider>(); tcol.isTrigger = true; tcol.size = new Vector3(6f, 3f, 2f);

            // Jade Terrace: a 3.2 m raised plateau 14 m beyond the gate, reachable by Qi Leap (or the side ramp for testing).
            Vector3 terrace = gate + new Vector3(0f, 0f, 18f);
            Prim(parent.gameObject, PrimitiveType.Cube, "Terrace", terrace + new Vector3(0f, 1.6f, 6f), new Vector3(30f, 3.2f, 18f), wall, terrainLayer);
            Prim(parent.gameObject, PrimitiveType.Cube, "TerraceLip", terrace + new Vector3(0f, 3.3f, -3f), new Vector3(30f, 0.2f, 0.6f), jadeSolid, terrainLayer);
            // Approach: a 1.2 m step (a normal jump clears it), then a 2.0 m rise onto the terrace
            // that only a jump + Qi Leap (~3.2 m) reaches — the ability gate made physical.
            Prim(parent.gameObject, PrimitiveType.Cube, "TerraceStep", terrace + new Vector3(0f, 0.6f, -4.4f), new Vector3(10f, 1.2f, 3f), wall, terrainLayer);
            // Steep fallback ramp on the far east side (45°) so the area is reachable if the leap is missed.
            var ramp = Prim(parent.gameObject, PrimitiveType.Cube, "TerraceRamp", terrace + new Vector3(16f, 1.6f, 0f), new Vector3(0.4f, 4.6f, 3f), wall, terrainLayer);
            ramp.transform.rotation = Quaternion.Euler(-44f, 0f, 0f);
            ramp.transform.position = terrace + new Vector3(16f, 1.55f, -1.8f);

            var zone = new GameObject("JadeTerraceTrigger"); zone.transform.SetParent(parent, false);
            zone.transform.position = terrace + new Vector3(0f, 4.5f, 5f);
            var zcol = zone.AddComponent<BoxCollider>(); zcol.isTrigger = true; zcol.size = new Vector3(28f, 3f, 14f);
            zone.AddComponent<WorldTrigger>().Initialize("jade_terrace", "You reached the Jade Terrace.");

            if (veinPrefab != null)
            {
                // Minor realms are crash sites without veins, so every raw material is mined at home:
                // crystal and jade sit on the terrace beside the copper and spirit stone.
                var crystalVein = AssetDatabase.LoadAssetAtPath<OreVeinData>("Assets/_Project/Data/Items/OreVeins/CrystalVein.asset");
                var jadeVein = AssetDatabase.LoadAssetAtPath<OreVeinData>("Assets/_Project/Data/Items/OreVeins/JadeVein.asset");
                foreach (var (data, offset, name) in new[] { (copper, new Vector3(-8f, 3.38f, 8f), "Copper Vein"), (copper, new Vector3(-4f, 3.38f, 12f), "Copper Vein"), (stone, new Vector3(6f, 3.38f, 10f), "Spirit Stone Vein"),
                    (crystalVein, new Vector3(10f, 3.38f, 6f), "Crystal Vein"), (crystalVein, new Vector3(1f, 3.38f, 11f), "Crystal Vein"),
                    (jadeVein, new Vector3(-11f, 3.38f, 4f), "Jade Vein"), (jadeVein, new Vector3(11f, 3.38f, 11f), "Jade Vein") })
                {
                    if (data == null) continue;
                    var vein = (GameObject)PrefabUtility.InstantiatePrefab(veinPrefab, parent);
                    vein.transform.position = terrace + offset;
                    vein.name = name;
                    SetLayerRecursive(vein, interactable);
                    var ov = vein.GetComponent<OreVein>();
                    var vso = new SerializedObject(ov); vso.FindProperty("_veinData").objectReferenceValue = data; vso.ApplyModifiedProperties();
                    if (data.requiredRealm != null) { data.requiredRealm = null; EditorUtility.SetDirty(data); }
                }
            }
            Sign(parent, terrace + new Vector3(0f, 3.2f, 2f), "JADE TERRACE — copper, spirit stone, portal to the Grotto", 180f);
        }

        /// <summary>Spirit grass tufts around the clearing: the hand-refined Spirit Pill needs them and
        /// every raw material has to exist in the valley (minor realms are crash sites now).
        /// Idempotent, so it can also be run on its own against the open scene.</summary>
        internal static void PlaceSpiritGrass(Transform hub, int interactable)
        {
            var grass = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/_Project/Data/Items/RawMaterials/SpiritGrass.asset");
            if (grass == null || hub == null) return;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/World/P_SpiritGrass.prefab");
            if (!prefab) throw new System.InvalidOperationException("Missing Spirit Grass prefab.");
            var spots = new[] { new Vector3(-4f, 0f, 5f), new Vector3(8f, 0f, -4f), new Vector3(16f, 0f, 2f),
                new Vector3(-11f, 0f, -1f), new Vector3(6f, 0f, 18f), new Vector3(-18f, 0f, 8f) };
            int terrainMask = 1 << LayerMask.NameToLayer("Terrain");
            for (int i = 0; i < spots.Length; i++)
            {
                string id = $"slice_grass_{i}";
                var old = hub.Find("SpiritGrass_" + i);
                if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
                var node = new GameObject("SpiritGrass_" + i);
                Undo.RegisterCreatedObjectUndo(node, "Spirit grass");
                node.transform.SetParent(hub, false);
                var top = Spawn + spots[i] + Vector3.up * 40f;
                float ground = Physics.Raycast(top, Vector3.down, out var hit, 80f, terrainMask) ? hit.point.y : Spawn.y;
                node.transform.position = new Vector3(top.x, ground + 0.05f, top.z);
                node.layer = interactable;
                var plant = (GameObject)PrefabUtility.InstantiatePrefab(prefab, node.transform);
                plant.transform.localRotation = Quaternion.Euler(0f, 137f * i, 0f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(plant.transform);
                var col = node.AddComponent<SphereCollider>(); col.radius = 0.55f; col.center = Vector3.up * 0.25f;
                node.AddComponent<ItemPickup>().Initialize(grass, 2, 75f, id, animated: false);
            }
        }

        private static GameObject BuildGuardPrefab()
        {
            const string path = "Assets/_Project/Prefabs/World/PrisonGuard.prefab";
            var root = new GameObject("PrisonGuard");
            int enemyLayer = LayerMask.NameToLayer("Enemy"); if (enemyLayer < 0) enemyLayer = 0;
            root.layer = enemyLayer;
            var cloth = SliceMaterials.Get("GuardCloth", new Color(0.35f, 0.18f, 0.2f), 0f, 0.35f);
            var armor = SliceMaterials.Get("GuardArmor", new Color(0.3f, 0.32f, 0.36f), 0.8f, 0.5f);
            var skin = SliceMaterials.Get("GuardSkin", new Color(0.8f, 0.6f, 0.48f), 0f, 0.4f);
            var eyes = SliceMaterials.Get("GuardEyes", new Color(1f, 0.3f, 0.2f), 0f, 0.8f, new Color(1f, 0.2f, 0.1f) * 2f);
            var body = new GameObject("Body"); body.transform.SetParent(root.transform, false); body.layer = enemyLayer;
            Prim(body, PrimitiveType.Capsule, "Torso", new Vector3(0f, 1f, 0f), new Vector3(0.7f, 0.55f, 0.55f), cloth, enemyLayer);
            Prim(body, PrimitiveType.Cube, "Chestplate", new Vector3(0f, 1.15f, 0.12f), new Vector3(0.62f, 0.5f, 0.35f), armor, enemyLayer);
            Prim(body, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.75f, 0f), Vector3.one * 0.42f, skin, enemyLayer);
            Prim(body, PrimitiveType.Cube, "Helm", new Vector3(0f, 1.9f, 0f), new Vector3(0.48f, 0.2f, 0.48f), armor, enemyLayer);
            Prim(body, PrimitiveType.Sphere, "EyeL", new Vector3(-0.09f, 1.78f, 0.19f), Vector3.one * 0.07f, eyes, enemyLayer);
            Prim(body, PrimitiveType.Sphere, "EyeR", new Vector3(0.09f, 1.78f, 0.19f), Vector3.one * 0.07f, eyes, enemyLayer);
            Prim(body, PrimitiveType.Capsule, "LegL", new Vector3(-0.16f, 0.4f, 0f), new Vector3(0.22f, 0.4f, 0.22f), cloth, enemyLayer);
            Prim(body, PrimitiveType.Capsule, "LegR", new Vector3(0.16f, 0.4f, 0f), new Vector3(0.22f, 0.4f, 0.22f), cloth, enemyLayer);
            var arm = new GameObject("WeaponArm"); arm.transform.SetParent(body.transform, false); arm.transform.localPosition = new Vector3(0.42f, 1.3f, 0f); arm.layer = enemyLayer;
            Prim(arm, PrimitiveType.Capsule, "Arm", new Vector3(0f, -0.25f, 0f), new Vector3(0.18f, 0.28f, 0.18f), skin, enemyLayer);
            Prim(arm, PrimitiveType.Cube, "Club", new Vector3(0f, -0.55f, 0.35f), new Vector3(0.12f, 0.12f, 0.9f), armor, enemyLayer);
            var col = root.AddComponent<CapsuleCollider>(); col.center = new Vector3(0f, 1f, 0f); col.height = 2f; col.radius = 0.4f;
            var agent = root.AddComponent<NavMeshAgent>(); agent.radius = 0.4f; agent.height = 2f; agent.speed = 3.2f; agent.angularSpeed = 360f; agent.acceleration = 12f;
            var health = root.AddComponent<HealthSystem>();
            var ai = root.AddComponent<EnemyAI>(); ai.healthSystem = health;
            root.AddComponent<EnemyLoot>();
            var visual = root.AddComponent<EnemyVisual>();
            var vso = new SerializedObject(visual); vso.FindProperty("body").objectReferenceValue = body.transform; vso.FindProperty("weapon").objectReferenceValue = arm.transform; vso.ApplyModifiedProperties();
            // World-space health bar
            var bar = new GameObject("HealthBar"); bar.transform.SetParent(root.transform, false); bar.transform.localPosition = new Vector3(0f, 2.3f, 0f);
            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(bg.GetComponent<Collider>()); bg.name = "Background"; bg.transform.SetParent(bar.transform, false); bg.transform.localScale = new Vector3(1.1f, 0.14f, 1f);
            bg.GetComponent<Renderer>().sharedMaterial = SliceMaterials.Get("HealthBarBg", new Color(0.05f, 0.05f, 0.05f), 0f, 0f);
            var fillPivot = new GameObject("FillPivot"); fillPivot.transform.SetParent(bar.transform, false); fillPivot.transform.localPosition = new Vector3(-0.52f, 0f, -0.01f);
            var fill = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(fill.GetComponent<Collider>()); fill.name = "Fill"; fill.transform.SetParent(fillPivot.transform, false); fill.transform.localPosition = new Vector3(0.52f, 0f, 0f); fill.transform.localScale = new Vector3(1.04f, 0.1f, 1f);
            fill.GetComponent<Renderer>().sharedMaterial = SliceMaterials.Get("HealthBarFill", new Color(0.85f, 0.15f, 0.12f), 0f, 0.2f, new Color(0.6f, 0.05f, 0.05f));
            var barUi = root.AddComponent<EnemyHealthBarUI>();
            var bso = new SerializedObject(barUi); bso.FindProperty("fillBar").objectReferenceValue = fillPivot.transform; bso.FindProperty("container").objectReferenceValue = bar.transform; bso.ApplyModifiedProperties();
            foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = enemyLayer;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------ //
        //  Scene wiring: UI components, systems, camera, lighting
        // ------------------------------------------------------------------ //

        [MenuItem("Tools/Cultivation/Slice/Wire Scene (UI, camera, lighting, objectives)")]
        public static void WireScene()
        {
            var ui = Object.FindFirstObjectByType<UIManager>();
            if (ui != null)
            {
                var go = ui.gameObject;
                if (go.GetComponent<NotificationUI>() == null) Undo.AddComponent<NotificationUI>(go);
                if (go.GetComponent<PlacementFeedbackUI>() == null) Undo.AddComponent<PlacementFeedbackUI>(go);
                if (go.GetComponent<ObjectiveHUD>() == null) Undo.AddComponent<ObjectiveHUD>(go);
                var overlay = go.GetComponent<ControlsOverlayUI>() ?? Undo.AddComponent<ControlsOverlayUI>(go);
                var input = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/_Project/Settings/Input/InputSystem_Actions.inputactions");
                var controlsRef = ActionRef(input, "UI", "Controls");
                var oso = new SerializedObject(overlay); oso.FindProperty("toggleAction").objectReferenceValue = controlsRef; oso.ApplyModifiedProperties();
            }

            // Objective system
            var objectives = Object.FindFirstObjectByType<ObjectiveSystem>();
            if (objectives == null) { var go = new GameObject("ObjectiveSystem"); objectives = go.AddComponent<ObjectiveSystem>(); Undo.RegisterCreatedObjectUndo(go, "Objectives"); }
            var oso2 = new SerializedObject(objectives);
            oso2.FindProperty("sequence").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ObjectiveSequence>("Assets/_Project/Data/VerticalSliceObjectives.asset");
            oso2.ApplyModifiedProperties();

            // Placement rules + remove action + QiConduit ghost
            var placement = Object.FindFirstObjectByType<BuildModeController>();
            if (placement != null)
            {
                var so = new SerializedObject(placement);
                int mask = ~0;
                mask &= ~(1 << LayerMask.NameToLayer("Terrain"));
                mask &= ~(1 << LayerMask.NameToLayer("Ignore Raycast"));
                mask &= ~(1 << LayerMask.NameToLayer("UI"));
                mask &= ~(1 << LayerMask.NameToLayer("Water"));
                mask &= ~(1 << LayerMask.NameToLayer("TransparentFX"));
                so.FindProperty("obstructionLayers").intValue = mask;
                so.FindProperty("maxSlopeAngle").floatValue = 14f;
                so.FindProperty("maxHeightSpread").floatValue = 0.6f;
                so.FindProperty("maxBuildDistance").floatValue = 14f;
                var input = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/_Project/Settings/Input/InputSystem_Actions.inputactions");
                so.FindProperty("removeAction").objectReferenceValue = ActionRef(input, "Build", "Remove");
                so.ApplyModifiedProperties();
            }
            // SaveService machine list includes every MachineData
            var save = Object.FindFirstObjectByType<SaveService>();
            if (save != null)
            {
                save.allMachines = AssetDatabase.FindAssets("t:MachineData").Select(g => AssetDatabase.LoadAssetAtPath<MachineData>(AssetDatabase.GUIDToAssetPath(g))).Where(m => m != null).ToList();
                save.recipeDatabase = AssetDatabase.LoadAssetAtPath<RecipeDatabase>("Assets/_Project/Data/Recipes/RecipeDatabase.asset");
                EditorUtility.SetDirty(save);
            }
            // Machine inspect / catalogue references
            foreach (var cat in Object.FindObjectsByType<MachineCatalogueController>(FindObjectsSortMode.None))
            {
                var so = new SerializedObject(cat);
                so.FindProperty("catalogueSource").objectReferenceValue = AssetDatabase.LoadAssetAtPath<BuildMenuDataSource>("Assets/_Project/Data/UI/BuildMenuDataSource.asset");
                so.FindProperty("hotbarData").objectReferenceValue = AssetDatabase.LoadAssetAtPath<HotbarDataSource>("Assets/_Project/Data/UI/HotbarDataSource.asset");
                so.FindProperty("playerInventory").objectReferenceValue = Object.FindFirstObjectByType<PlayerInventory>();
                var input = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/_Project/Settings/Input/InputSystem_Actions.inputactions");
                so.FindProperty("catalogueToggleAction").objectReferenceValue = ActionRef(input, "UI", "Cataloge");
                so.ApplyModifiedProperties();
            }

            // Camera: de-occlusion so trees/walls never hide the player; slightly higher orbit.
            var freeLook = GameObject.Find("FreeLook Camera");
            if (freeLook != null)
            {
                var deoccluder = freeLook.GetComponent<CinemachineDeoccluder>() ?? Undo.AddComponent<CinemachineDeoccluder>(freeLook);
                deoccluder.CollideAgainst = 1 | (1 << PhysicsLayers.Terrain) | (1 << PhysicsLayers.Environment) |
                    (1 << PhysicsLayers.Interactable);
                deoccluder.TransparentLayers = 1 << LayerMask.NameToLayer("Enemy");
                deoccluder.MinimumDistanceFromTarget = 0.6f;
                deoccluder.AvoidObstacles.Enabled = true;
                deoccluder.AvoidObstacles.DistanceLimit = 0f;
                deoccluder.AvoidObstacles.CameraRadius = 0.25f;
                deoccluder.AvoidObstacles.Strategy = CinemachineDeoccluder.ObstacleAvoidance.ResolutionStrategy.PullCameraForward;
                deoccluder.AvoidObstacles.SmoothingTime = 0.15f;
                deoccluder.AvoidObstacles.Damping = 0.3f;
                var orbital = freeLook.GetComponent<CinemachineOrbitalFollow>();
                if (orbital != null)
                {
                    Undo.RecordObject(orbital, "Tune orbit");
                    orbital.Orbits.Top = new Cinemachine3OrbitRig.Orbit { Height = 5.5f, Radius = 3f };
                    orbital.Orbits.Center = new Cinemachine3OrbitRig.Orbit { Height = 2.6f, Radius = 4.6f };
                    orbital.Orbits.Bottom = new Cinemachine3OrbitRig.Orbit { Height = 0.4f, Radius = 3f };
                }
                var composer = freeLook.GetComponent<CinemachineRotationComposer>();
                if (composer != null) { Undo.RecordObject(composer, "Tune composer"); composer.TargetOffset = new Vector3(0f, 1.1f, 0f); }
                EditorUtility.SetDirty(freeLook);
            }

            // Lighting: warmer key, lifted shadows, no crushed greens.
            var light = GameObject.Find("Directional Light")?.GetComponent<Light>();
            if (light != null)
            {
                Undo.RecordObject(light, "Tune light");
                light.color = new Color(1f, 0.93f, 0.82f);
                light.intensity = 1.55f;
                light.shadowStrength = 0.72f;
                light.transform.rotation = Quaternion.Euler(42f, 320f, 0f);
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.7f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.55f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.26f, 0.22f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogDensity = 0.0045f;
            RenderSettings.fogColor = new Color(0.72f, 0.78f, 0.8f);
            foreach (var terrain in Terrain.activeTerrains)
            {
                var data = terrain.terrainData;
                foreach (var layer in data.terrainLayers)
                {
                    if (layer == null) continue;
                    Undo.RecordObject(layer, "Desaturate ground");
                    layer.diffuseRemapMax = new Vector4(0.8f, 0.78f, 0.66f, 1f); // tame the saturated green
                    layer.diffuseRemapMin = new Vector4(0.08f, 0.09f, 0.07f, 0f);
                    EditorUtility.SetDirty(layer);
                }
            }
            var volume = GameObject.Find("Global Volume")?.GetComponent<UnityEngine.Rendering.Volume>();
            if (volume != null && volume.sharedProfile != null)
            {
                var profile = volume.sharedProfile;
                Undo.RecordObject(profile, "Tune post");
                if (profile.TryGet(out UnityEngine.Rendering.Universal.ColorAdjustments ca))
                { ca.saturation.Override(-8f); ca.contrast.Override(8f); ca.postExposure.Override(0.15f); }
                if (profile.TryGet(out UnityEngine.Rendering.Universal.Tonemapping tm))
                    tm.mode.Override(UnityEngine.Rendering.Universal.TonemappingMode.ACES);
                if (profile.TryGet(out UnityEngine.Rendering.Universal.Bloom bloom))
                { bloom.threshold.Override(1.1f); bloom.intensity.Override(0.35f); bloom.scatter.Override(0.6f); }
                if (profile.TryGet(out UnityEngine.Rendering.Universal.Vignette vg)) vg.intensity.Override(0.22f);
                if (profile.TryGet(out UnityEngine.Rendering.Universal.MotionBlur mb)) mb.active = false;
                EditorUtility.SetDirty(profile);
            }

            // Player effects + cultivation tuning: meditation (3 Qi/s) must out-pace the first
            // crusher + furnace chain (0.6 + 0.8 Qi/s) or Qi can never accumulate for the breakthrough.
            var player = GameObject.FindWithTag("Player");
            if (player != null && player.GetComponent<PlayerEffects>() == null) Undo.AddComponent<PlayerEffects>(player);
            var stats = player != null ? player.GetComponent<PlayerStats>() : null;
            if (stats != null) { Undo.RecordObject(stats, "Tune meditation"); stats.meditationQiRate = 3f; EditorUtility.SetDirty(stats); }
            Debug.Log("Scene wired.");
        }

        [MenuItem("Tools/Cultivation/Slice/Bake NavMesh")]
        public static void BakeNavMesh()
        {
            ValleyAuthoring.RequireUniverse();
            foreach (var layer in UniverseLayers.Names)
                ValleyAuthoring.EnsureLayer(ValleyAuthoring.LayerPath(layer));
            var surfaceGo = GameObject.Find("NavMeshSurface");
            if (surfaceGo == null) { surfaceGo = new GameObject("NavMeshSurface"); Undo.RegisterCreatedObjectUndo(surfaceGo, "NavMesh"); }
            var surface = surfaceGo.GetComponent<NavMeshSurface>() ?? surfaceGo.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            // Include the east ridge patrols, their patrol radius and the route back to the courtyard.
            surface.center = new Vector3(425f, 12f, 300f) - surfaceGo.transform.position;
            surface.size = new Vector3(310f, 48f, 180f);
            surface.layerMask = 1 | (1 << PhysicsLayers.Terrain) | (1 << PhysicsLayers.Environment) |
                    (1 << PhysicsLayers.Interactable);
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideVoxelSize = true; surface.voxelSize = 0.2f;
            var scenePath = surfaceGo.scene.path;
            if (string.IsNullOrEmpty(scenePath))
                throw new System.InvalidOperationException("Save the scene before baking navigation.");
            string folder = System.IO.Path.GetDirectoryName(scenePath).Replace('\\', '/');
            string path = $"{folder}/NavMesh_{surfaceGo.scene.name}.asset";
            var saved = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            surface.BuildNavMesh();
            var baked = surface.navMeshData;
            if (!baked) throw new System.InvalidOperationException("Navigation bake produced no data.");
            if (saved)
            {
                surface.RemoveData();
                EditorUtility.CopySerialized(baked, saved);
                surface.navMeshData = saved;
                surface.AddData();
                Object.DestroyImmediate(baked);
            }
            else AssetDatabase.CreateAsset(baked, path);
            surface.navMeshData.name = $"NavMesh_{surfaceGo.scene.name}";
            EditorUtility.SetDirty(surface.navMeshData);
            EditorUtility.SetDirty(surface);
            AssetDatabase.SaveAssetIfDirty(surface.navMeshData);
            EditorSceneManager.MarkSceneDirty(surfaceGo.scene);
            Debug.Log($"NavMesh baked: {NavMesh.CalculateTriangulation().vertices.Length} vertices.");
        }

        // ------------------------------------------------------------------ //
        //  Helpers
        // ------------------------------------------------------------------ //

        private static GameObject Prim(GameObject root, PrimitiveType type, string name, Vector3 worldPos, Vector3 scale, Material mat, int layer, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            if (!keepCollider && root.GetComponent<Collider>() != null) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(root.transform, true);
            go.transform.position = worldPos;
            go.transform.localScale = scale;
            go.transform.rotation = Quaternion.identity;
            go.layer = layer;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void Sign(Transform parent, Vector3 position, string text, float yaw)
        {
            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.name = "Signpost"; post.transform.SetParent(parent, false);
            post.transform.position = position + Vector3.up * 0.9f; post.transform.localScale = new Vector3(0.12f, 0.9f, 0.12f);
            post.GetComponent<Renderer>().sharedMaterial = SliceMaterials.Get("MachineWood", new Color(0.42f, 0.3f, 0.2f), 0f, 0.3f);
            Object.DestroyImmediate(post.GetComponent<Collider>());
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Board"; board.transform.SetParent(post.transform, true);
            board.transform.position = position + Vector3.up * 1.7f; board.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            board.transform.localScale = new Vector3(0.12f / 0.12f * 2.2f, 0.5f / 0.9f, 0.08f / 0.12f);
            board.GetComponent<Renderer>().sharedMaterial = SliceMaterials.Get("MachineWood", new Color(0.42f, 0.3f, 0.2f), 0f, 0.3f);
            Object.DestroyImmediate(board.GetComponent<Collider>());
            var label = new GameObject("Text"); label.transform.SetParent(post.transform, true);
            label.transform.position = position + Vector3.up * 1.7f + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, -0.06f);
            label.transform.rotation = Quaternion.Euler(0f, yaw + 180f, 0f);
            var tm = label.AddComponent<TextMesh>(); tm.text = text; tm.characterSize = 0.08f; tm.fontSize = 40; tm.anchor = TextAnchor.MiddleCenter; tm.color = new Color(1f, 0.92f, 0.7f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if (font != null) { tm.font = font; label.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
        }

        private static UnityEngine.InputSystem.InputActionReference ActionRef(UnityEngine.InputSystem.InputActionAsset asset, string map, string action)
        {
            if (asset == null) return null;
            var act = asset.FindActionMap(map)?.FindAction(action);
            if (act == null) return null;
            string path = $"Assets/_Project/Settings/Input/AutoGenerated/{map}_{action}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionReference>(path);
            if (existing != null) return existing;
            var created = UnityEngine.InputSystem.InputActionReference.Create(act);
            AssetDatabase.CreateAsset(created, path);
            return created;
        }
    }
}
