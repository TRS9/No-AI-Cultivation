using UnityEngine;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Building
{
    /// <summary>
    /// Small utility for layer operations shared by BuildModeController and SaveService.
    /// </summary>
    public static class LayerHelper
    {
        /// <summary>
        /// Recursively sets the layer on a GameObject and all of its children.
        /// </summary>
        public static void SetLayerRecursive(GameObject obj, int layer)
        {
            if (layer == CultivationGame.Core.PhysicsLayers.Interactable && obj.TryGetComponent<MachineGuid>(out _))
                layer = CultivationGame.Core.PhysicsLayers.Machine;
            bool sensor = layer == CultivationGame.Core.PhysicsLayers.Machine &&
                (obj.name == "Interaction" || (obj.TryGetComponent<Collider>(out var c) && c.isTrigger));
            obj.layer = sensor ? CultivationGame.Core.PhysicsLayers.Interactable : layer;
            foreach (Transform child in obj.transform)
                SetLayerRecursive(child.gameObject, layer);
        }

        /// <summary>
        /// Returns the first layer index from a LayerMask bitmask.
        /// Returns 0 (Default) if no bits are set.
        /// </summary>
        public static int GetLayerFromMask(LayerMask mask)
        {
            int value = mask.value;
            for (int i = 0; i < 32; i++)
                if ((value & (1 << i)) != 0) return i;
            return 0;
        }
    }
}
