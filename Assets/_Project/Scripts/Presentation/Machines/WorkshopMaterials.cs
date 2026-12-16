using System.Collections.Generic;
using UnityEngine;

namespace CultivationGame.Systems
{
    // One shared lens material per status. The Qi graph animates
    // emission using shader time, instead of setting colors per frame.
    internal static class WorkshopMaterials
    {
        private static readonly Dictionary<(Material, int), Material> Variants = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear()
        {
            foreach (var value in Variants.Values)
                if (value) Object.Destroy(value);
            Variants.Clear();
        }

        public static Material Lamp(Material source, MachineView.Status status, Color color, float emission)
        {
            if (!source) return null;
            int key = 10 + (int)status;
            if (Variants.TryGetValue((source, key), out var cached) && cached) return cached;
            var variant = Copy(source);
            variant.SetColor("_BaseColor", color);
            variant.SetColor("_AccentColor", color);
            variant.SetColor("_EmissionColor", color * emission);
            variant.SetFloat("_Activity", 1f);
            bool pulse = status == MachineView.Status.Running || status == MachineView.Status.Unpowered;
            if (variant.HasProperty("_PulseDepth")) variant.SetFloat("_PulseDepth", pulse ? .4f : 0f);
            return Variants[(source, key)] = variant;
        }

        private static Material Copy(Material source) => new(source)
        {
            hideFlags = HideFlags.HideAndDontSave,
            enableInstancing = true
        };
    }
}
