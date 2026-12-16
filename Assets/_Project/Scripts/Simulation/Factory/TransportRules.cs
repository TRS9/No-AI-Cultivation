using CultivationGame.Data;

namespace CultivationGame.Simulation.Factory
{
    // One decision for both live pipes and unloaded graphs. The adapter exposes
    // endpoints only. No scene object is needed to evaluate a whole chain.
    public interface ITransportRoute
    {
        object Origin { get; }
        bool Connected { get; }
        IItemBuffer Feed { get; }
        IItemBuffer Target { get; }
        ItemData Filter { get; }
        ITransportRoute Next { get; }
        bool AcceptsAtEnd(ItemData item);
    }

    public static class TransportRules
    {
        // A live splitter scans the pipe registry. An unloaded one scans just its outgoing
        // edges. Both skip full or filtered branches and resume after the last successful send.
        public static bool IsTurn<T>(System.Collections.Generic.IReadOnlyList<T> routes, T previous, T request)
            where T : class, ITransportRoute
        {
            int start = 0;
            if (previous != null)
                for (int i = 0; i < routes.Count; ++i)
                    if (ReferenceEquals(routes[i], previous)) { start = i + 1; break; }

            for (int i = 0; i < routes.Count; ++i)
            {
                var route = routes[(start + i) % routes.Count];
                if (ReferenceEquals(route.Origin, request.Origin) && Candidate(route))
                    return ReferenceEquals(route, request);
            }
            return false;
        }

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
