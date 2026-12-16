using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Simulation.Factory;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Building
{
    internal sealed class MachineDismantler
    {
        private readonly BuildModeController build;
        internal MachineDismantler(BuildModeController build) => this.build = build;

        /// <summary>Dismantles a machine or pipe: refund, item return, grid free, destroy.</summary>
        public void Dismantle(IMachineConnectable connectable, SpiritPipe pipe)
        {
            MachineData data;
            MonoBehaviour mb;
            int costUnits = 1;

            if (connectable != null)
            {
                mb = connectable as MonoBehaviour;
                data = connectable.MachineData;
            }
            else
            {
                if (pipe == null) return;
                mb = pipe;
                data = pipe.MachineData;
                costUnits = pipe.CostUnits;
                build.Costs.ReturnStoredItems(pipe);      // cargo still inside the run goes back to the player
                build.Pipes.DetachChainNeighbours(pipe);
                pipe.Disconnect();
            }

            if (mb == null || data == null) return;

            Vector3 position = mb.transform.position;

            // Disconnect any pipes attached to the removed machine so they don't
            // keep transferring items into the destroyed machine's orphaned inventory.
            if (connectable != null)
            {
                // Backwards: dismantling a pipe removes it from the shared registry.
                var pipes = SpiritPipe.All;
                for (int i = pipes.Count - 1; i >= 0; i--)
                {
                    var attachedPipe = pipes[i];
                    if (attachedPipe == null) continue;
                    if (ReferenceEquals(attachedPipe.Source, connectable) ||
                        ReferenceEquals(attachedPipe.Destination, connectable))
                        Dismantle(null, attachedPipe); // a dangling pipe is useless: refund it too
                }
                build.Costs.ReturnStoredItems(connectable);

                // Free the grid cells (pipes never occupy any)
                int rot = Mathf.RoundToInt(mb.transform.eulerAngles.y / 90f) % 4;
                build.buildGrid.FreeCells(position, data.gridSize, rot);
            }

            build.Costs.RefundBuildResources(data, costUnits);

            // Notify the rest of the game
            MachineRemovedEvent.Publish(data, position);
            NotificationEvent.Publish($"{data.machineName} dismantled" + (costUnits > 1
                ? $" ({BuildCostService.CostText(data, costUnits)} refunded)" : ""), NotificationKind.Info);

            // Destroy the machine
            Object.Destroy(mb.gameObject);
        }
    }
}
