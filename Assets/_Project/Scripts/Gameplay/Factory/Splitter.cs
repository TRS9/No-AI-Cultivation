namespace CultivationGame.Systems
{
    /// <summary>Distributes buffered items fairly across connected, accepting output pipes.</summary>
    public sealed class Splitter : PipeJunction
    {
        private SpiritPipe _lastOutput;
        public string LastOutputId => _lastOutput && _lastOutput.TryGetComponent<MachineGuid>(out var id) ? id.Guid : null;
        public void ResumeAfter(SpiritPipe pipe) => _lastOutput = pipe;

        internal bool IsOutputTurn(SpiritPipe requestingPipe)
        {
            var pipes = SpiritPipe.All;
            int start = 0;
            for (int i = 0; i < pipes.Count; i++)
                if (pipes[i] == _lastOutput) { start = i + 1; break; }

            // Skip disconnected, filtered-out and full branches, without allocating
            // a list or letting the first Unity Update callback monopolize the output.
            for (int offset = 0; offset < pipes.Count; offset++)
            {
                var candidate = pipes[(start + offset) % pipes.Count];
                if (ReferenceEquals(candidate.Source, this) && candidate.isActiveAndEnabled &&
                    candidate.FindTransferableItem() != null)
                    return candidate == requestingPipe;
            }
            return false;
        }

        internal void RecordOutput(SpiritPipe pipe) => _lastOutput = pipe;
    }
}
