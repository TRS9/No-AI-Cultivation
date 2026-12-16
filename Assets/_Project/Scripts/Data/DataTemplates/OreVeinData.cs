using UnityEngine;

namespace CultivationGame.Data
{
    /// <summary>
    /// Configuration for an ore vein / resource deposit in the overworld.
    /// Defines what resource it yields, how much, and respawn behavior.
    /// </summary>
    /// <summary>
    /// How much a vein holds. Serialized by ordinal like every enum in the project —
    /// APPEND ONLY, never insert.
    /// </summary>
    public enum OreVeinKind
    {
        /// <summary>Holds <see cref="OreVeinData.totalYield"/> and then depletes.</summary>
        Limited = 0,
        /// <summary>Never runs dry. The backbone a factory can be built on.</summary>
        Unlimited = 1,
    }

    [CreateAssetMenu(fileName = "NewOreVein", menuName = "Cultivation/Ore Vein Data")]
    public class OreVeinData : ScriptableObject
    {
        [Header("Identity")]
        public string veinName;
        [TextArea] public string description;
        public Sprite icon;
        public Color veinColor = Color.gray;

        [Header("Resource")]
        [Tooltip("The raw material this vein produces")]
        public RawMaterialData resource;

        [Header("Yield")]
        [Tooltip("Limited veins hold a finite amount and deplete. Unlimited veins never " +
                 "run dry — use them as the permanent anchors a factory can be built around, " +
                 "so automation has somewhere stable to feed from.")]
        public OreVeinKind kind = OreVeinKind.Limited;

        [Tooltip("Total amount of resource in this vein before depletion. Ignored by Unlimited veins.")]
        public int totalYield = 100;

        [Tooltip("Amount extracted per extraction cycle")]
        public int yieldPerExtraction = 1;

        /// <summary>Convenience for the many call sites that only care whether it can run out.</summary>
        public bool IsUnlimited => kind == OreVeinKind.Unlimited;

        [Header("Respawn")]
        [Tooltip("If true, the vein regenerates over time after depletion. " +
                 "Has no effect on Unlimited veins, which never deplete in the first place.")]
        public bool canRespawn = true;

        [Tooltip("Time in seconds to fully respawn after depletion")]
        public float respawnTimeSeconds = 600f;

        [Header("Prefab")]
        [Tooltip("Prefab with OreVein component used for spawning in the world")]
        public GameObject prefab;

        [Header("Requirements")]
        [Tooltip("Minimum cultivation realm to interact with this vein")]
        public RealmDefinition requiredRealm;
    }
}
