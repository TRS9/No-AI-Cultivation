using UnityEngine;
using CultivationGame.Core;

namespace CultivationGame.Data
{
    [CreateAssetMenu(fileName = "NewMachine", menuName = "Cultivation/Machine Data")]
    public class MachineData : ScriptableObject
    {
        [SerializeField, HideInInspector] private string machineId;
        public string MachineId => string.IsNullOrEmpty(machineId) ? name : machineId;
        [SerializeField, HideInInspector] private string[] _previousMachineIds = System.Array.Empty<string>();
        public System.Collections.Generic.IReadOnlyList<string> PreviousMachineIds => _previousMachineIds;
        public bool MatchesSaveId(string value) => !string.IsNullOrEmpty(value) &&
            (value == MachineId || System.Array.IndexOf(_previousMachineIds, value) >= 0);
#if UNITY_EDITOR
        private void OnValidate() => SaveIdentity.Assign(this, ref machineId);
#endif
        [Header("Identity")]
        public string machineName;
        [TextArea] public string description;
        public Sprite icon;
        public MachineType machineType;

        [Header("Prefabs")]
        public GameObject prefab;
        public GameObject ghostPrefab;

        [Header("Grid")]
        public Vector2Int gridSize = new Vector2Int(1, 1);

        [Header("Build Cost")]
        public RecipeIngredient[] buildCost;

        [Header("Requirements")]
        public RealmDefinition requiredCultivationRealm;

        [Header("Machine Stats")]
        public float processingSpeed = 1f;
        public int inputSlots = 1;
        public int outputSlots = 1;
        [Tooltip("Recipe assigned when a machine is placed. Existing recipe choices are preserved on load.")]
        public RecipeData defaultRecipe;

        [Header("Qi")]
        [Tooltip("Qi consumed per second while processing. 0 = no Qi consumption.")]
        public float qiConsumptionRate = 1f;
    }
}
