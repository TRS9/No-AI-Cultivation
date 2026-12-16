
using CultivationGame.Simulation.Factory;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Factory
{
    /// <summary>Distributes buffered items fairly across connected, accepting output pipes.</summary>
    public sealed class Splitter : PipeJunction
    {
        private SpiritPipe _lastOutput;
        public string LastOutputId => _lastOutput && _lastOutput.TryGetComponent<MachineGuid>(out var id) ? id.Guid : null;
        public void ResumeAfter(SpiritPipe pipe) => _lastOutput = pipe;

        internal bool IsOutputTurn(SpiritPipe requestingPipe) =>
            TransportRules.IsTurn(SpiritPipe.All, _lastOutput, requestingPipe);

        internal void RecordOutput(SpiritPipe pipe) => _lastOutput = pipe;
    }
}
