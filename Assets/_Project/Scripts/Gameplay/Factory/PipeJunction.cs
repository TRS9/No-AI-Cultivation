using CultivationGame.Core;
using CultivationGame.Data;
using UnityEngine;
using CultivationGame.Simulation.Factory;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Factory
{
    /// <summary>
    /// Shared storage for pipe routing nodes. Pipes own transport and its cadence;
    /// a junction never teleports items directly between machines.
    /// </summary>
    public abstract class PipeJunction : MonoBehaviour, IInteractable, IMachineConnectable, IMachineDataReceiver
    {
        // Preserve the field names serialized on existing Splitter/Merger prefabs.
        [SerializeField] private MachineData machineData;
        [SerializeField, Min(1)] private int bufferCapacity = 50;
        private MachineInventory _buffer;

        public IItemBuffer InputInventory => _buffer;
        public IItemBuffer OutputInventory => _buffer;
        public MachineData MachineData => machineData;

        protected virtual void Awake() => _buffer = new MachineInventory(Mathf.Max(1, bufferCapacity));
        public void SetMachineData(MachineData data) => machineData = data;
        public void Interact(GameObject user) => MachineInteractedEvent.Publish(this);
    }
}
