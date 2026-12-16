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

        [System.Serializable]
        public struct ParticleEntry
        {
            public string key;
            public GameObject prefab;
        }

        public Material additive;
        public ParticleEntry[] particles;

        public GameObject Particle(string key)
        {
            if (particles != null)
                foreach (var entry in particles)
                    if (entry.key == key) return entry.prefab;
            return null;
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
