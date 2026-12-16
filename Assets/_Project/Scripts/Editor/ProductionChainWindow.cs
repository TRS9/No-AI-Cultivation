using System.Collections.Generic;
using System.Linq;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;
using UnityEditor;
using UnityEngine;
using CultivationGame.Simulation.Factory;

namespace CultivationGame.Editor
{
    /// <summary>Trace an output back to harvestable ingredients and inspect ideal undisturbed rates.</summary>
    public sealed class ProductionChainWindow : EditorWindow
    {
        private RecipeData[] _recipes;
        private MachineData[] _stations;
        private PillData[] _pills;
        private string[] _labels;
        private int _selected;
        private Vector2 _scroll;

        [MenuItem("Tools/Cultivation/Production Chains")]
        public static void Open() => GetWindow<ProductionChainWindow>("Production Chains");

        private static T[] Catalog<T>() where T : Object =>
            AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets/_Project/Data" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(asset => asset).OrderBy(asset => asset.name).ToArray();

        private void OnEnable() => Refresh();

        private void Refresh()
        {
            _recipes = Catalog<RecipeData>().Where(r => r.IsValid && !r.hideFromPlayerMenu).ToArray();
            _stations = Catalog<MachineData>();
            _pills = Catalog<PillData>();
            _labels = _pills.Select(p => p.DisplayName).ToArray();
            _selected = Mathf.Clamp(_selected, 0, Mathf.Max(0, _pills.Length - 1));
        }

        private void OnGUI()
        {
            if (GUILayout.Button("Reload catalog")) Refresh();
            if (_pills.Length == 0) return;
            _selected = EditorGUILayout.Popup("Product", _selected, _labels);
            EditorGUILayout.HelpBox("Each branch shows one way to produce its parent. Rates assume continuous supply and full power.",
                MessageType.Info);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            Draw(_pills[_selected], new HashSet<ItemData>(), 0);
            EditorGUILayout.EndScrollView();
        }

        private void Draw(ItemData item, HashSet<ItemData> path, int depth)
        {
            EditorGUI.indentLevel = depth;
            EditorGUILayout.ObjectField(item.DisplayName, item, typeof(ItemData), false);
            if (!path.Add(item))
            {
                EditorGUILayout.HelpBox("Cycle at " + item.DisplayName, MessageType.Warning);
                return;
            }
            var sources = _recipes.Where(r => r.outputs.Any(output => output.item == item)).ToArray();
            if (sources.Length == 0)
                EditorGUILayout.LabelField(item is PillData ? "Missing recipe" : "Gather or extract", EditorStyles.miniLabel);
            foreach (var recipe in sources)
            {
                EditorGUI.indentLevel = depth + 1;
                var machine = _stations.FirstOrDefault(m => m.machineType == recipe.requiredMachine);
                double seconds = RecipeExecutor.Duration(recipe, machine ? machine.processingSpeed : 1);
                int units = recipe.outputs.Where(output => output.item == item).Sum(output => output.amount);
                double rate = seconds > 0 ? 60 * units / seconds : 0;
                if (!machine) rate *= Mathf.Clamp01(recipe.successRate);
                string station = machine ? machine.machineName : "Manual";
                string realm = recipe.requiredRealm ? recipe.requiredRealm.realmName : "Any realm";
                EditorGUILayout.ObjectField($"{station} · {rate:0.##}/min", recipe, typeof(RecipeData), false);
                EditorGUILayout.LabelField($"{recipe.Category} · {realm} · {seconds:0.##} s/batch", EditorStyles.miniLabel);
                foreach (var row in recipe.inputs.GroupBy(input => input.item))
                {
                    EditorGUI.indentLevel = depth + 1;
                    EditorGUILayout.LabelField($"└─ {row.Sum(input => input.amount)} × {row.Key.DisplayName}");
                    Draw(row.Key, path, depth + 2);
                }
            }
            path.Remove(item);
            EditorGUI.indentLevel = 0;
        }
    }
}
