using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;

namespace CultivationGame.Systems
{
    /// <summary>
    /// Place in the main world. On interact, sends the player to a freshly generated
    /// minor realm.
    ///
    /// The destination is drawn only from biomes that are actually configured and that
    /// the player's realm permits. Both matter: the BiomeType enum has more values than
    /// there are authored configs, so a blind roll landed on an unconfigured biome a
    /// third of the time and fell back with a warning; and without a realm gate a Mortal
    /// could be dropped into the biome that spawns a Realm Boss.
    /// </summary>
    public class RealmPortal : MonoBehaviour, IInteractable, IInteractPrompt
    {
        [Tooltip("Every realm this portal can open. Only configured biomes are reachable, " +
                 "and each may require a cultivation realm of its own.")]
        [SerializeField] private MinorRealmConfig[] realmConfigs;

        [Tooltip("Legacy fallback used only when no configs are assigned above.")]
        [SerializeField] private BiomeType[] availableBiomes;

        [SerializeField] private string minorRealmScene = "MinorRealm";

        private readonly List<MinorRealmConfig> _eligible = new();

        public string InteractPrompt
        {
            get
            {
                int count = CollectEligible();
                if (realmConfigs == null || realmConfigs.Length == 0) return "Realm Portal — enter";
                if (count == 0) return "Realm Portal — no realm will admit you yet";
                return $"Realm Portal — {count} realm{(count == 1 ? "" : "s")} open";
            }
        }

        public void Interact(GameObject user)
        {
            if (CultivationGame.Core.UniverseLayers.Loading) return;
            var config = PickConfig();
            BiomeType biome;

            if (config != null)
            {
                biome = config.biome;
                NotificationEvent.Publish($"The portal opens onto {config.DisplayName}.", NotificationKind.Info);
            }
            else if (realmConfigs != null && realmConfigs.Length > 0)
            {
                // Configured, but the player has not earned any destination yet.
                var next = CheapestLocked();
                NotificationEvent.Publish(
                    next != null
                        ? $"No realm will admit you yet — {next.DisplayName} opens at {next.requiredRealm.realmName}."
                        : "No realm will admit you yet.",
                    NotificationKind.Warning);
                return;
            }
            else
            {
                biome = LegacyPick();
            }

            // The hub owns the objective system. Record the accepted journey while
            // that listener is alive, then include its progress in the departure save.
            WorldTriggerReachedEvent.Publish("minor_realm_entered");
            SceneTransitionData.CaptureBeforeTransition();
            SceneTransitionData.SetRealm(biome, Random.Range(0, int.MaxValue));
            SceneTransitionData.SetReturn(
                SceneManager.GetActiveScene().name,
                user.transform.position,
                user.transform.eulerAngles.y);

            SceneLoader.Load(minorRealmScene);
        }

        private int CollectEligible()
        {
            _eligible.Clear();
            if (realmConfigs == null) return 0;

            int realmIndex = CurrentRealmIndex();
            foreach (var config in realmConfigs)
                if (config != null && config.IsUnlockedAt(realmIndex))
                    _eligible.Add(config);
            return _eligible.Count;
        }

        private MinorRealmConfig PickConfig()
        {
            int count = CollectEligible();
            return count == 0 ? null : _eligible[Random.Range(0, count)];
        }

        /// <summary>The locked realm the player is closest to earning, for a useful refusal.</summary>
        private MinorRealmConfig CheapestLocked()
        {
            MinorRealmConfig best = null;
            int realmIndex = CurrentRealmIndex();
            foreach (var config in realmConfigs)
            {
                if (config == null || config.requiredRealm == null) continue;
                if (config.IsUnlockedAt(realmIndex)) continue;
                if (best == null || config.requiredRealm.realmIndex < best.requiredRealm.realmIndex)
                    best = config;
            }
            return best;
        }

        private static int CurrentRealmIndex()
        {
            var stats = PlayerPersistence.Current != null
                ? PlayerPersistence.Current.GetComponent<PlayerStats>() : null;
            return stats != null && stats.currentRealm != null ? stats.currentRealm.realmIndex : 0;
        }

        private BiomeType LegacyPick()
        {
            if (availableBiomes != null && availableBiomes.Length > 0)
                return availableBiomes[Random.Range(0, availableBiomes.Length)];

            var values = (BiomeType[])System.Enum.GetValues(typeof(BiomeType));
            return values[Random.Range(0, values.Length)];
        }
    }
}
