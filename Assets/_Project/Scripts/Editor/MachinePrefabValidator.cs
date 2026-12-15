using System.Collections.Generic;
using System.Linq;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;
using UnityEditor;
using UnityEngine;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Simulation.Factory;

namespace CultivationGame.Editor
{
    public static class MachinePrefabValidator
    {
        [MenuItem("Tools/Cultivation/Validate Prefabs")]
        public static void ValidateAll()
        {
            var issues = Inspect().ToArray();
            if (issues.Length == 0) Debug.Log("All workshop prefabs passed.");
            else Debug.LogError(string.Join("\n", issues));
        }

        public static IEnumerable<string> Inspect()
        {
            var ids = AssetDatabase.FindAssets("t:MachineData", new[] { "Assets/_Project/Data/Machines" });
            if (ids.Length == 0) yield return "Machine catalog is empty.";
            foreach (string guid in ids)
            {
                var data = AssetDatabase.LoadAssetAtPath<MachineData>(AssetDatabase.GUIDToAssetPath(guid));
                if (!data || !data.prefab) { yield return guid + " has no prefab."; continue; }
                foreach (string issue in Inspect(data)) yield return data.name + " — " + issue;
            }
        }

        private static IEnumerable<string> Inspect(MachineData data)
        {
            var obj = data.prefab;
            if (!obj.GetComponent<MachineBehaviour>() || !obj.GetComponent<MachineGuid>() ||
                obj.GetComponents<IMachineDataReceiver>().Length != 1 ||
                obj.GetComponent<IMachineConnectable>()?.MachineData != data)
                yield return "Machine behaviour or catalog binding missing.";
            var root = obj.transform;
            var required = new[] { "Visual", "Collision", "Interaction", "Sockets", "FX" };
            foreach (string name in required)
            {
                var group = root.Find(name);
                if (!group) { yield return "Missing " + name; yield break; }
                int layer = name == "Interaction" ? PhysicsLayers.Interactable : PhysicsLayers.Machine;
                if (group.GetComponentsInChildren<Transform>(true).Any(t => t.gameObject.layer != layer))
                    yield return "Unexpected layer in " + name;
            }
            if (obj.layer != PhysicsLayers.Machine) yield return "Invalid root layer.";
            var solids = root.Find("Collision").GetComponentsInChildren<Collider>(true);
            var sensors = root.Find("Interaction").GetComponentsInChildren<Collider>(true);
            if (solids.Length < 2 || solids.Length > 6 || solids.Any(c => !c.enabled || c.isTrigger))
                yield return "Expected two to six solid primitives.";
            if (sensors.Length != 1 || !sensors[0].isTrigger || !sensors[0].enabled)
                yield return "Expected one active interaction trigger.";
            if (obj.GetComponentsInChildren<Collider>(true).Length != solids.Length + sensors.Length)
                yield return "Collider outside Collision or Interaction.";
            if (obj.GetComponentsInChildren<MachinePipeSocket>(true).Any(p => !p.transform.IsChildOf(root.Find("Sockets"))))
                yield return "Socket outside Sockets.";
            if (Mathf.Abs(MachinePlacement.BottomY(obj) - root.position.y) > .01f)
                yield return "Pivot not on ground.";
            var renderers = root.Find("Visual").GetComponentsInChildren<Renderer>(true)
                .Where(r => r.enabled && r.gameObject.activeSelf).ToList();
            if (renderers.Count == 0) { yield return "No active model."; yield break; }
            var b = renderers[0].bounds;
            foreach (var renderer in renderers) b.Encapsulate(renderer.bounds);
            const float cell = 2;
            if (data.gridSize.x < 1 || data.gridSize.y < 1 ||
                b.size.x > data.gridSize.x * cell + .05f || b.size.z > data.gridSize.y * cell + .05f)
                yield return "Model exceeds grid footprint.";
            // Upper bound for collision volume vs. the visible model's bounding box.
            float volume = 0;
            foreach (var shape in solids)
            {
                if (shape is BoxCollider box) volume += box.size.x * box.size.y * box.size.z;
                else if (shape is CapsuleCollider cap)
                    volume += Mathf.PI * cap.radius * cap.radius * (cap.height - 2 * cap.radius / 3);
                else yield return "Unsupported collider " + shape.name;
            }
            if (volume > b.size.x * b.size.y * b.size.z * 1.15f)
                yield return "Excessive collision volume.";
        }
    }
}
