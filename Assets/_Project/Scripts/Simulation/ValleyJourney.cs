using System;
using UnityEngine;

namespace CultivationGame.Data
{
    [Serializable]
    public sealed class JourneySave
    {
        public int seals;
        public int victories;
        public int batches;
        public bool oath;
        public string tracked;
        public float daylight;
    }

    /// <summary>Stable bit positions in save files. Add new destinations at the end.</summary>
    public static class ValleyJourney
    {
        public readonly struct Site
        {
            public readonly string Id, Name, Clue, Memory;
            public Site(string id, string name, string clue, string memory)
            {
                Id = "explore-" + id;
                Name = name;
                Clue = clue;
                Memory = memory;
            }
        }

        public static readonly System.Collections.Generic.IReadOnlyList<Site> Sites = Array.AsReadOnly(new[]
        {
            new Site("jade-mirror-lake", "Jade Mirror Lake", "East of the outpost, find the wooden jetty.",
                "A chain hangs beneath the jetty. Someone has filed through every third link."),
            new Site("copper-ridge", "Copper Ridge", "Follow the eastern mine road to the shelter.",
                "The miners cast a key in five pieces. The guards never thought to search the slag."),
            new Site("cloud-rest", "Cloud Rest", "Climb the northern pass between the lakes.",
                "From here the walls form a single array. Its centre lies under our own furnace."),
            new Site("willow-spring", "Willow Spring", "Look for a jetty on the northwest shore.",
                "A list of names curls around the last piling. Shen is the youngest of the five."),
            new Site("herbalist-grove", "Herbalist Grove", "Take the western herb trail to the shelter.",
                "Under a hollow root, a note in Shen’s hand. If one of us gets out, we all get out.")
        });

        public const int VictoryGoal = 3;
        public const int BatchGoal = 12;
        public const float CycleSeconds = 1200f;
        public static JourneySave State { get; private set; } = new();
        public static bool Found(int index) => index >= 0 && index < Sites.Count && (State.seals & (1 << index)) != 0;
        public static int Count
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Sites.Count; ++i) if (Found(i)) ++count;
                return count;
            }
        }

        public static bool Ready => Count == Sites.Count && State.victories >= VictoryGoal && State.batches >= BatchGoal;
        public static int IndexOf(string id)
        {
            for (int i = 0; i < Sites.Count; ++i) if (Sites[i].Id == id) return i;
            return -1;
        }

        public static bool Discover(string id)
        {
            int index = IndexOf(id);
            if (index < 0 || Found(index)) return false;
            State.seals |= 1 << index;
            if (State.tracked == id) State.tracked = null;
            return true;
        }

        public static bool TakeOath()
        {
            if (!Ready || State.oath) return false;
            State.oath = true;
            return true;
        }

        public static JourneySave Capture() => new()
        {
            seals = State.seals, victories = State.victories, batches = State.batches,
            tracked = State.tracked, oath = State.oath, daylight = State.daylight
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset() => Restore(null);

        public static void Restore(JourneySave save)
        {
            save ??= new JourneySave();
            State = new JourneySave
            {
                seals = save.seals & ((1 << Sites.Count) - 1),
                victories = Mathf.Clamp(save.victories, 0, VictoryGoal),
                batches = Mathf.Clamp(save.batches, 0, BatchGoal),
                tracked = IndexOf(save.tracked) >= 0 || save.tracked == "shen" ? save.tracked : null,
                daylight = save.daylight >= 0 && save.daylight < CycleSeconds ? save.daylight : 0
            };
            State.oath = save.oath && Ready;
        }
    }
}
