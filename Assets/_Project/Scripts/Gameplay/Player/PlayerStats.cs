using CultivationGame.Gameplay;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using UnityEngine.InputSystem;
using CultivationGame.Simulation.Factory;

namespace CultivationGame.Player
{
    /// <summary>
    /// The player's one Qi pool: cultivation and factory power at once.
    ///
    /// <para><b>Maximum Qi</b> is stored and only ever rises. A cultivation pill refills the pool and
    /// its overflow becomes new maximum (150/200 + 70 → 220/220), up to the pill's own cap and the
    /// major realm's ceiling. Regeneration, essences and every other source only refill.</para>
    /// <para><b>Sub-stages</b> follow maximum Qi automatically. Only the medicine bath carries the
    /// player across a major-realm ceiling (<see cref="EnterNextMajorRealm"/>).</para>
    /// <para><b>Regeneration</b> is the step's base rate plus the permanent meridian bonus.</para>
    /// <para><b>The breaker</b> trips the factory when the pool runs dry and closes again at
    /// <see cref="QiBreaker.RestartFraction"/> of maximum.</para>
    /// </summary>
    public class PlayerStats : MonoBehaviour, IQiReceiver, IPlayerVitals
    {
        double IPlayerVitals.currentQi => currentQi;
        bool IPlayerVitals.isMeditating => isMeditating;
        RealmDefinition IPlayerVitals.currentRealm => currentRealm;
        [Header("Current Status")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("currentRealm")]
        private RealmDefinition _serializedCurrentRealm;
        public RealmDefinition currentRealm { get => _serializedCurrentRealm; set => _serializedCurrentRealm = value; }
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("currentQi")]
        private double _serializedCurrentQi;
        public double currentQi { get => _serializedCurrentQi; set => _serializedCurrentQi = value; }
        [Tooltip("Stored maximum Qi. Never below the current step's threshold.")]
        [SerializeField] private double _serializedMaxQi;
        [Tooltip("Permanent regeneration (Qi/s) added by meridian pills.")]
        [SerializeField] private double _serializedMeridianBonus;

        [Header("Meditation")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("isMeditating")]
        private bool _serializedIsMeditating;
        public bool isMeditating { get => _serializedIsMeditating; set => _serializedIsMeditating = value; }
        [Tooltip("Bonus Qi recovery as a multiple of the realm rate.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("meditationQiRate")]
        private float _serializedMeditationQiRate = 1f;
        public float meditationQiRate { get => _serializedMeditationQiRate; set => _serializedMeditationQiRate = value; }
        [Tooltip("Floor on meditation's Qi/s. Mortals have no passive regen at all, so without " +
                 "this the very first breakthrough would be unreachable.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("meditationFloorRate")]
        private float _serializedMeditationFloorRate = 1f;
        public float meditationFloorRate { get => _serializedMeditationFloorRate; set => _serializedMeditationFloorRate = value; }
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("meditationEssenceMultiplier")]
        private float _serializedMeditationEssenceMultiplier = 1.2f;
        public float meditationEssenceMultiplier { get => _serializedMeditationEssenceMultiplier;
        set => _serializedMeditationEssenceMultiplier = value;
        }

        [Header("Meditation Healing")]
        [Tooltip("Health restored per second while meditating. Nothing else in the game heals, " +
                 "so without this the only way back to full is to die.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("meditationHealRate")]
        private float _serializedMeditationHealRate = 8f;
        public float meditationHealRate { get => _serializedMeditationHealRate; set => _serializedMeditationHealRate = value; }
        [Tooltip("Share of maximum Qi that mending the whole health bar costs. A share rather than a " +
                 "flat Qi-per-health price, so healing weighs the same in every realm. Must stay well " +
                 "under the death penalty (deathQiLossFraction), or dying is the cheaper way to heal.")]
        [SerializeField, Range(0f, 1f)] private float _serializedHealCostShare = 0.1f;
        public float healCostShare { get => _serializedHealCostShare; set => _serializedHealCostShare = Mathf.Clamp01(value); }

        /// <summary>Qi burned per point of health mended at the current maximum Qi.</summary>
        public double QiPerHealth => _health != null && _health.MaxHealth > 0f
            ? MaxQi * System.Math.Max(0f, healCostShare) / _health.MaxHealth : 0d;

        [Header("Input References")]
        [SerializeField] private InputActionReference meditate;

        private readonly QiBreaker _breaker = new();

        // --- Qi pool ---
        /// <summary>Stored maximum, floored at the step's threshold so a fresh or edited realm is never below its own entry.</summary>
        public double MaxQi
        {
            get
            {
                double floor = currentRealm != null ? System.Math.Max(1, currentRealm.qiThreshold) : 10;
                return System.Math.Max(floor, _serializedMaxQi);
            }
            set => _serializedMaxQi = System.Math.Max(0, value);
        }
        /// <summary>Maximum Qi cannot pass this until the medicine bath opens the next major realm.</summary>
        public double RealmCeiling => currentRealm != null ? currentRealm.MajorCeiling : double.PositiveInfinity;
        /// <summary>The goal the HUD shows: the next sub-stage threshold, or the ceiling on the last step.</summary>
        public double NextTarget
        {
            get
            {
                if (currentRealm == null) return MaxQi;
                var next = currentRealm.nextRealm;
                if (next != null && next.majorRealm == currentRealm.majorRealm) return next.qiThreshold;
                return double.IsInfinity(RealmCeiling) ? MaxQi : RealmCeiling;
            }
        }
        /// <summary>True on the last step of a major realm once maximum Qi has reached the ceiling.</summary>
        public bool AtRealmCeiling => currentRealm != null && currentRealm.IsLastStep && currentRealm.nextRealm != null &&
            MaxQi >= RealmCeiling - 1e-6;

        public string RealmName => currentRealm != null ? currentRealm.realmName : "Unknown";
        public string SubStage => currentRealm != null && currentRealm.realmIndex > 0 ? currentRealm.subStage.ToString() : "";
        public bool HasQiLeap => currentRealm != null && (currentRealm.realmIndex >= 1 || currentRealm.grantsQiLeap);

        // --- Regeneration ---
        public double MeridianBonus
        {
            get => _serializedMeridianBonus;
            set => _serializedMeridianBonus = System.Math.Max(0, value);
        }
        /// <summary>Most meridian regeneration allowed in the current major realm.</summary>
        public double MeridianCap => currentRealm != null ? currentRealm.MeridianCap : 0;
        /// <summary>The step's base rate plus the meridian bonus. The cap limits new gains, never what was earned.</summary>
        public double PassiveQiRate => currentRealm != null ? System.Math.Max(0, currentRealm.baseQiRate) + MeridianBonus : 0;
        /// <summary>
        /// Qi/s meditation adds on top of passive regen. Proportional to the realm's own
        /// rate so it scales with the ladder, with a flat floor for the very start.
        /// </summary>
        public double MeditationBonusRate
        {
            get
            {
                double proportional = PassiveQiRate * System.Math.Max(0, meditationQiRate);
                double bonus = System.Math.Max(proportional, System.Math.Max(0, meditationFloorRate));
                return bonus * CultivationBuffs.MeditationRateMultiplier;
            }
        }
        public double CurrentQiRegenRate => PassiveQiRate + (isMeditating ? MeditationBonusRate : 0);

        // --- Factory breaker ---
        public bool FactoryTripped => _breaker.Tripped;

        private const float RegenBroadcastInterval = 0.1f;
        private float _nextRegenBroadcast;
        private HealthSystem _health;
        private float _pendingHeal;
        private float _nextHealFlush;

        private void Start()
        {
            QiChangedEvent.Publish(currentQi, MaxQi);
            RealmChangedEvent.Publish(RealmName, SubStage);
            BroadcastMaxQi();
        }

        private void Update()
        {
            if (meditate != null && meditate.action.WasPressedThisFrame())
            {
                ToggleMeditation();
            }
            if (CurrentQiRegenRate > 0 && currentQi < MaxQi)
                ApplyQi(CurrentQiRegenRate * Time.deltaTime, immediate: false);

            if (isMeditating) MendBody(Time.deltaTime);
        }

        /// <summary>
        /// Circulating Qi mends the body from the usable reserve. Maximum Qi is
        /// untouched, so healing and running machines never undo a pill.
        /// </summary>
        private void MendBody(float deltaTime)
        {
            if (meditationHealRate <= 0f) return;
            _health ??= GetComponent<HealthSystem>();
            if (_health == null || _health.IsDead) return;
            if (_health.CurrentHealth >= _health.MaxHealth) { _pendingHeal = 0f; return; }

            // Accrue silently and apply in steps. Heal() raises OnHealthChanged, which the
            // HUD rebuilds from, so healing per frame would wake the whole health chain
            // sixty times a second for a change no one can see.
            _pendingHeal += meditationHealRate * deltaTime;
            if (Time.unscaledTime < _nextHealFlush) return;
            _nextHealFlush = Time.unscaledTime + RegenBroadcastInterval;

            float amount = Mathf.Min(_pendingHeal, _health.MaxHealth - _health.CurrentHealth);
            _pendingHeal = 0f;
            if (amount <= 0f) return;

            // Only mend what the reserve can actually pay for.
            double perHealth = QiPerHealth;
            double cost = amount * perHealth;
            if (cost > currentQi)
            {
                if (currentQi <= 0.0) return;
                amount = (float)(currentQi / System.Math.Max(1e-6, perHealth));
                cost = amount * perHealth;
            }

            _health.Heal(amount);
            if (cost > 0) ApplyQi(-cost, immediate: false);
        }

        private void OnEnable()
        {
            Services.Register(this);
            Services.Register<IPlayerVitals>(this);
            EventBus<AddQiEvent>.Subscribe(ReceiveAddQi);
            EventBus<PlayerDamagedEvent>.Subscribe(ReceivePlayerDamaged);
        }

        private void OnDisable()
        {
            Services.Unregister(this);
            Services.Unregister<IPlayerVitals>(this);
            EventBus<AddQiEvent>.Unsubscribe(ReceiveAddQi);
            EventBus<PlayerDamagedEvent>.Unsubscribe(ReceivePlayerDamaged);
        }

        private void ReceivePlayerDamaged(PlayerDamagedEvent value) => HandleDamaged(value.Damage, value.SourcePosition);

        /// <summary>
        /// A blow breaks your concentration. Meditation restores Qi and health,
        /// so it should not be something you can sit in while being
        /// hit — you have to break off and deal with the threat first.
        /// </summary>
        private void HandleDamaged(float damage, Vector3 source)
        {
            if (!isMeditating) return;
            ToggleMeditation();
            NotificationEvent.Publish("Your meditation is broken!", NotificationKind.Warning);
        }

        public void ToggleMeditation()
        {
            isMeditating = !isMeditating;
            MeditationToggledEvent.Publish(isMeditating);
        }

        private void ReceiveAddQi(AddQiEvent value) => AddQi(value.Amount);

        /// <summary>Refills or drains the pool. Never changes maximum Qi.</summary>
        public void AddQi(double amount) => ApplyQi(amount, immediate: true);

        public void BroadcastMaxQi() =>
            MaxQiChangedEvent.Publish(MaxQi, NextTarget, currentRealm != null && currentRealm.IsLastStep);

        /// <summary>
        /// A cultivation pill's Qi: it refills the pool and whatever overflows raises maximum Qi,
        /// up to <paramref name="cap"/> and the realm's ceiling. Returns the maximum gained.
        /// </summary>
        public double AbsorbCultivationQi(double amount, double cap)
        {
            if (currentRealm == null || !(amount > 0) || double.IsInfinity(amount)) return 0;
            double before = MaxQi;
            double total = System.Math.Max(0, currentQi) + amount;
            double limit = System.Math.Min(RealmCeiling, cap > 0 ? cap : double.PositiveInfinity);
            if (total > before && limit > before) MaxQi = System.Math.Min(total, limit);
            double gained = MaxQi - before;
            ApplyQi(System.Math.Min(total, MaxQi) - currentQi, immediate: true);
            if (gained > 0)
            {
                QiChangedEvent.Publish(currentQi, MaxQi);
                AdvanceSubStages();
                BroadcastMaxQi();
            }
            return gained;
        }

        /// <summary>A meridian pill: permanent regeneration up to the realm's meridian cap. Returns the regen gained.</summary>
        /// <param name="reach">The pill's own ceiling (its tier's meridian cap); the realm's cap applies as well.</param>
        public double AddMeridian(double amount, double reach = double.PositiveInfinity)
        {
            if (!(amount > 0) || double.IsInfinity(amount)) return 0;
            double before = MeridianBonus;
            double limit = System.Math.Min(MeridianCap, reach);
            MeridianBonus = System.Math.Max(before, System.Math.Min(before + amount, limit));
            return MeridianBonus - before;
        }

        /// <summary>
        /// Steps through every sub-stage maximum Qi has already passed. Stops at the major realm's
        /// last step; the next major realm only opens in the medicine bath.
        /// </summary>
        public void AdvanceSubStages()
        {
            if (currentRealm == null) return;
            var from = currentRealm;
            for (int guard = 0; guard < 64; guard++)
            {
                var next = currentRealm.nextRealm;
                if (next == null || next.majorRealm != currentRealm.majorRealm || MaxQi < next.qiThreshold) break;
                currentRealm = next;
            }
            if (currentRealm == from) return;
            CultivationGame.Gameplay.Progression.RealmAdvance.Announce(this, from, currentRealm, major: false);
        }

        /// <summary>
        /// The medicine bath's breakthrough: crosses the ceiling into the next major realm's first
        /// step and refills the pool. Returns false when the player is not at the ceiling.
        /// </summary>
        public bool EnterNextMajorRealm()
        {
            if (!AtRealmCeiling) return false;
            var from = currentRealm;
            currentRealm = from.nextRealm;
            MaxQi = System.Math.Max(MaxQi, currentRealm.qiThreshold);
            ApplyQi(MaxQi - currentQi, immediate: true);
            CultivationGame.Gameplay.Progression.RealmAdvance.Announce(this, from, currentRealm, major: true);
            // A breakthrough can land on a threshold the next sub-stage already asks for.
            AdvanceSubStages();
            BroadcastMaxQi();
            return true;
        }

        /// <summary>Restores the pool from a save without announcing anything.</summary>
        public void RestorePool(RealmDefinition realm, double maxQi, double current, double meridian, bool tripped)
        {
            currentRealm = realm;
            MaxQi = maxQi;
            MeridianBonus = meridian;
            currentQi = System.Math.Min(System.Math.Max(0, current), MaxQi);
            _breaker.Restore(tripped);
            QiChangedEvent.Publish(currentQi, MaxQi);
            QiBreakerChangedEvent.Publish(tripped);
            RealmChangedEvent.Publish(RealmName, SubStage);
            BroadcastMaxQi();
        }

        /// <param name="immediate">
        /// Discrete changes (pills, crafting, machine drain) publish at once. Passive
        /// regen passes false: it moves the bar a sliver per frame, so its broadcasts
        /// are coalesced to <see cref="RegenBroadcastInterval"/> instead of waking every
        /// listener 60 times a second for a change no one can see.
        /// </param>
        private void ApplyQi(double amount, bool immediate)
        {
            if (currentRealm == null || double.IsNaN(amount)) return;

            double capacity = MaxQi;
            bool wasFull = currentQi >= capacity;
            double previous = currentQi;

            // Clamp both ends — network drain and crafting costs must never push qi negative.
            currentQi = System.Math.Min(System.Math.Max(currentQi + amount, 0.0), capacity);
            bool breakerChanged = _breaker.Update(currentQi, capacity);
            if (breakerChanged)
            {
                QiBreakerChangedEvent.Publish(_breaker.Tripped);
                NotificationEvent.Publish(_breaker.Tripped
                        ? "Qi exhausted — the factory has tripped. It restarts at 25% Qi."
                        : "Qi restored — the factory is running again.",
                    _breaker.Tripped ? NotificationKind.Warning : NotificationKind.Info);
            }
            if (currentQi == previous && !breakerChanged) return;

            // Rising edge only — meditation at full qi would otherwise fire this every frame.
            bool becameFull = !wasFull && currentQi >= capacity;

            if (immediate || becameFull || breakerChanged || Time.unscaledTime >= _nextRegenBroadcast)
            {
                _nextRegenBroadcast = Time.unscaledTime + RegenBroadcastInterval;
                QiChangedEvent.Publish(currentQi, MaxQi);
            }
        }
    }
}
