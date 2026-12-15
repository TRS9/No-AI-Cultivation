using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Systems
{
    /// <summary>
    /// Applies temporary pill buffs to the shared CultivationBuffs state.
    /// Buffs are tracked as timestamped records (not coroutines) so they are
    /// reliably reverted when they expire — and force-reverted in OnDestroy,
    /// which prevents permanently stuck buffs when a scene change destroys
    /// this system mid-buff.
    /// </summary>
    public class PillBuffSystem : MonoBehaviour
    {
        private static PillBuffSystem _instance;

        /// <summary>Live instance, or null once destroyed. A plain auto-property here is unsafe:
        /// callers use Instance?.Foo(), and ?. is reference equality, so a torn-down object
        /// from the previous scene would still be called. See CraftingSystem.</summary>
        public static PillBuffSystem Instance => _instance != null ? _instance : null;

        private enum BuffType { Meditation, Breakthrough, Damage, Defense, Speed }

        private class ActiveBuff
        {
            public BuffType Type;
            public float Delta;
            public float EndTime;
            public string BuffName;
            public string PillName;
        }

        // Tolerance tracking: pill asset name → session use count
        private readonly Dictionary<string, int> _useCount = new();
        private readonly Dictionary<string, long> _toleranceWindows = new();
        private readonly List<ActiveBuff> _activeBuffs = new();

        private void Awake()
        {
            if (_instance != null && _instance != this) { enabled = false; Destroy(this); return; }
            _instance = this;
            // This system is the sole owner of CultivationBuffs — start from a clean slate.
            CultivationBuffs.ResetAll();
        }

        private void OnEnable()  => EventBus<PillConsumedEvent>.Subscribe(ReceivePillConsumed);
        private void OnDisable() => EventBus<PillConsumedEvent>.Unsubscribe(ReceivePillConsumed);

        private void OnDestroy()
        {
            if (_instance != this) return;
            // Revert everything still active so the static buff state never leaks
            // into the next scene with no system left to expire it.
            for (int i = _activeBuffs.Count - 1; i >= 0; i--)
                ExpireBuff(i);

            if (_instance == this)
                _instance = null;
        }

        private void Update()
        {
            float now = Time.time;
            for (int i = _activeBuffs.Count - 1; i >= 0; i--)
            {
                if (now >= _activeBuffs[i].EndTime)
                    ExpireBuff(i);
            }
        }

        private void ReceivePillConsumed(PillConsumedEvent value) => HandlePillConsumed(value.Pill);

        private void HandlePillConsumed(PillData pill)
        {
            if (pill == null) return;
            string key = pill.ItemId;
            long now = System.DateTime.UtcNow.Ticks;
            if (!_toleranceWindows.TryGetValue(key, out long start) || now - start >= System.TimeSpan.TicksPerDay)
            {
                _toleranceWindows[key] = now;
                _useCount[key] = 0;
            }
            _useCount.TryGetValue(key, out int used);

            float effectiveness = pill.maxDailyUses <= 0
                ? 1f
                : Mathf.Max(0f, 1f - (float)used / pill.maxDailyUses);

            _useCount[key] = used + 1;

            if (pill.qiBoost > 0)
                AddQiEvent.Publish(pill.qiBoost * effectiveness);

            var player = CultivationGame.Player.PlayerPersistence.Current;
            if (player != null && pill.cultivationBoost > 0)
                player.GetComponent<CultivationGame.Player.PlayerStats>()?.AddCultivation(pill.cultivationBoost);

            if (pill.cultivationSpeedMultiplier > 1f && pill.buffDuration > 0f)
                StartBuff(BuffType.Meditation, "Meditation",
                    (pill.cultivationSpeedMultiplier - 1f) * effectiveness, pill);

            if (pill.breakthroughBonus > 0f && pill.buffDuration > 0f)
                StartBuff(BuffType.Breakthrough, "Breakthrough",
                    pill.breakthroughBonus * effectiveness, pill);

            // Combat buffs (Phase 8)
            if (pill.damageBoost > 0f && pill.buffDuration > 0f)
                StartBuff(BuffType.Damage, "Damage", pill.damageBoost * effectiveness, pill);

            if (pill.defenseBoost > 0f && pill.buffDuration > 0f)
                StartBuff(BuffType.Defense, "Defense", pill.defenseBoost * effectiveness, pill);

            if (pill.speedBoost > 0f && pill.buffDuration > 0f)
                StartBuff(BuffType.Speed, "Speed", pill.speedBoost * effectiveness, pill);

            PillEffectsAppliedEvent.Publish(pill, effectiveness);
        }

        private void StartBuff(BuffType type, string buffName, float delta, PillData pill)
        {
            if (delta <= 0f) return;
            ApplyDelta(type, delta);

            _activeBuffs.Add(new ActiveBuff
            {
                Type = type,
                Delta = delta,
                EndTime = Time.time + pill.buffDuration,
                BuffName = buffName,
                PillName = pill.pillName,
            });

            BuffStartedEvent.Publish(buffName, pill.pillName, pill.buffDuration);
        }

        private void ExpireBuff(int index)
        {
            var buff = _activeBuffs[index];
            _activeBuffs.RemoveAt(index);
            ApplyDelta(buff.Type, -buff.Delta);
            BuffExpiredEvent.Publish(buff.BuffName, buff.PillName);
        }

        private static void ApplyDelta(BuffType type, float delta)
        {
            switch (type)
            {
                case BuffType.Meditation:   CultivationBuffs.MeditationRateMultiplier += delta; break;
                case BuffType.Breakthrough: CultivationBuffs.BreakthroughBonus        += delta; break;
                case BuffType.Damage:       CultivationBuffs.DamageMultiplier         += delta; break;
                case BuffType.Defense:      CultivationBuffs.DefenseMultiplier        += delta; break;
                case BuffType.Speed:        CultivationBuffs.SpeedMultiplier          += delta; break;
            }
        }

        public static PillBuffSystem EnsureInstance(Transform sessionParent)
        {
            if (_instance != null) return _instance;
            var root = new GameObject("Pill effects");
            root.transform.SetParent(sessionParent, false);
            return root.AddComponent<PillBuffSystem>();
        }

        public List<PillBuffSaveEntry> CaptureBuffs()
        {
            var result = new List<PillBuffSaveEntry>();
            foreach (var buff in _activeBuffs)
                if (buff.EndTime > Time.time) result.Add(new PillBuffSaveEntry { type = buff.Type.ToString(),
                    delta = buff.Delta, remaining = buff.EndTime - Time.time, buffName = buff.BuffName, pillName = buff.PillName });
            return result;
        }

        public List<PillToleranceSaveEntry> CaptureTolerance()
        {
            var result = new List<PillToleranceSaveEntry>();
            foreach (var pair in _useCount)
                result.Add(new PillToleranceSaveEntry { pillId = pair.Key, count = pair.Value,
                    windowStartUtcTicks = _toleranceWindows.TryGetValue(pair.Key, out long start) ? start : System.DateTime.UtcNow.Ticks });
            return result;
        }

        public int UseCount(PillData pill) => pill != null && _useCount.TryGetValue(pill.ItemId, out int n) ? n : 0;

        public void ResetSession()
        {
            for (int i = _activeBuffs.Count - 1; i >= 0; i--) ExpireBuff(i);
            _useCount.Clear();
            _toleranceWindows.Clear();
            CultivationBuffs.ResetAll();
        }

        public void RestoreState(List<PillBuffSaveEntry> buffs, List<PillToleranceSaveEntry> tolerance)
        {
            ResetSession();
            if (tolerance != null) foreach (var entry in tolerance)
            {
                if (entry == null || string.IsNullOrEmpty(entry.pillId) || System.DateTime.UtcNow.Ticks - entry.windowStartUtcTicks >= System.TimeSpan.TicksPerDay) continue;
                _useCount[entry.pillId] = Mathf.Max(0, entry.count);
                _toleranceWindows[entry.pillId] = entry.windowStartUtcTicks;
            }
            if (buffs != null) foreach (var entry in buffs)
            {
                if (entry == null || entry.remaining <= 0 || float.IsNaN(entry.remaining) || float.IsInfinity(entry.remaining) ||
                    entry.delta <= 0 || float.IsNaN(entry.delta) || float.IsInfinity(entry.delta) || !System.Enum.TryParse(entry.type, out BuffType type)) continue;
                ApplyDelta(type, entry.delta);
                _activeBuffs.Add(new ActiveBuff { Type = type, Delta = entry.delta, EndTime = Time.time + entry.remaining,
                    BuffName = entry.buffName, PillName = entry.pillName });
            }
            PublishActiveBuffs();
        }

        public void PublishActiveBuffs()
        {
            foreach (var buff in _activeBuffs)
                if (buff.EndTime > Time.time) BuffStartedEvent.Publish(buff.BuffName, buff.PillName, buff.EndTime - Time.time);
        }
    }
}
