using CultivationGame.Data;

namespace CultivationGame.Systems
{
    // One decision for both live pipes and unloaded graphs. The adapter exposes
    // endpoints only. No scene object is needed to evaluate a whole chain.
    public interface ITransportRoute
    {
        bool Connected { get; }
        IItemBuffer Feed { get; }
        IItemBuffer Target { get; }
        ItemData Filter { get; }
        ITransportRoute Next { get; }
        bool AcceptsAtEnd(ItemData item);
    }

    public static class TransportRules
    {
        public static ItemData Candidate(ITransportRoute route)
        {
            if (!route.Connected) return null;
            var source = route.Feed;
            var target = route.Target;
            if (source == null || target == null || ReferenceEquals(source, target)) return null;
            var filter = route.Filter;
            if (filter) return source.HasItem(filter) && Accepts(route, filter, target) ? filter : null;
            foreach (var row in source.Items)
                if (row.Key && row.Value > 0 && Accepts(route, row.Key, target)) return row.Key;
            return null;
        }

        private static bool Accepts(ITransportRoute pipe, ItemData item, IItemBuffer target)
        {
            if (!target.HasSpaceFor(item)) return false;
            for (int i = 0; i < 512; i++)
            {
                var next = pipe.Next;
                if (next == null) return pipe.AcceptsAtEnd(item);
                if (!next.Connected || (next.Filter && next.Filter != item)) return false;
                pipe = next;
            }
            return false;
        }

        public static ItemData TransferOne(ITransportRoute pipe)
        {
            var item = Candidate(pipe);
            return item && TransportModel.Transfer(pipe.Feed, pipe.Target, item, 1) == 1 ? item : null;
        }

        public static void Drain(IItemBuffer input, IItemBuffer output)
        {
            if (input.TotalCount() == 0 || !output.HasSpace()) return;
            foreach (var entry in input.GetSnapshot())
            {
                TransportModel.Transfer(input, output, entry.Key, entry.Value);
                if (!output.HasSpace()) return;
            }
        }
    }
}
