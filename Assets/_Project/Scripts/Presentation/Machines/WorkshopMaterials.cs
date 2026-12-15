using System.Collections.Generic;
using UnityEngine;

namespace CultivationGame.Systems
{
    // One material per authored surface and power level. The Qi graph animates
    // emission using shader time, so no renderer needs a per-frame property block.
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

        public static Material Surface(Material source, int level)
        {
            if (!source || !source.HasProperty("_Activity")) return source;
            if (level == 0 && source.GetFloat("_Activity") == 0f) return source;
            if (Variants.TryGetValue((source, level), out var cached) && cached) return cached;
            var variant = Copy(source);
            variant.SetFloat("_Activity", level == 2 ? 1f : level == 1 ? .35f : 0f);
            return Variants[(source, level)] = variant;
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
