using CultivationGame.Core;
using UnityEngine;

namespace CultivationGame.Data
{
    [CreateAssetMenu(menuName = "Cultivation/VFX Library")]
    public sealed class VfxLibrary : ScriptableObject
    {
        [System.Serializable]
        public struct WorkEntry
        {
            public MachineType type;
            public GameObject prefab;
        }

        public WorkEntry[] work;
        public GameObject WorkEffect(MachineType type)
        {
            if (work != null)
                foreach (var entry in work)
                    if (entry.type == type) return entry.prefab;
            return null;
        }
    }
}
