using UnityEngine;
using UnityEngine.Audio;
using CultivationGame.Core;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Audio
{
    [CreateAssetMenu(menuName = "Cultivation/Soundscape")]
    public sealed class Soundscape : ScriptableObject
    {
        public AudioMixer mixer;
        public AudioMixerGroup score, world, ambience, ui, machines;
        public AudioClip ridge, shore, hollow, canopy;
        public AudioClip kiln, mill, still;
        public AudioClip stepRock, stepLeaf, stepWood;

        public AudioClip Habitat(BiomeType biome) => biome switch
        {
            BiomeType.SpiritForest or BiomeType.Plains => canopy,
            BiomeType.NebulaBeach or BiomeType.StarSea => shore,
            BiomeType.DeepVoid => hollow,
            _ => ridge
        };

        public AudioClip Motor(MachineType type) => type switch
        {
            MachineType.Furnace => kiln,
            MachineType.Crusher or MachineType.PillPress or MachineType.ResourceExtractor => mill,
            MachineType.Distiller or MachineType.Condenser or MachineType.Mixer => still,
            _ => null
        };

        public AudioClip Surface(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            bool Has(string part) => name.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (Has("wood") || Has("plank") || Has("timber")) return stepWood;
            if (Has("stone") || Has("rock") || Has("slate") || Has("paving") || Has("peak")) return stepRock;
            if (Has("forest") || Has("grass") || Has("plains") || Has("leaf")) return stepLeaf;
            return null;
        }
    }
}
