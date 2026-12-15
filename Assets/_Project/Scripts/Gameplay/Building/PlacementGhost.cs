using CultivationGame.Core;
using CultivationGame.Data;
using UnityEngine;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Building
{
    public static class PlacementGhost
    {
        // Instantiate only the Visual subtree. No inventory, clock registration,
        // physics bodies, navigation obstacle or persistent ID on a preview.
        public static GameObject Create(MachineData machine, out float offset)
        {
            var template = machine.prefab;
            var ghost = new GameObject("Ghost_" + machine.machineName);
            ghost.SetActive(false);
            ghost.transform.localScale = template.transform.localScale;
            var visual = template.transform.Find("Visual");
            if (visual) Object.Instantiate(visual.gameObject, ghost.transform, false);
            else throw new System.InvalidOperationException("Machine preview requires a Visual group.");
            offset = template.transform.position.y - MachinePlacement.BottomY(template);
            foreach (var behaviour in ghost.GetComponentsInChildren<Behaviour>(true))
                behaviour.enabled = false;
            foreach (var shape in ghost.GetComponentsInChildren<Collider>(true))
                shape.enabled = false;
            LayerHelper.SetLayerRecursive(ghost, LayerMask.NameToLayer("Ignore Raycast"));
            ghost.SetActive(true);
            return ghost;
        }
    }
}
