using CultivationGame.Gameplay;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using UnityEngine.InputSystem;

namespace CultivationGame.Player
{
    public class PlayerStats : MonoBehaviour, IQiReceiver, IPlayerVitals
    {
        double IPlayerVitals.currentQi => currentQi;
        double IPlayerVitals.cultivationProgress => cultivationProgress;
        bool IPlayerVitals.isMeditating => isMeditating;
        RealmDefinition IPlayerVitals.currentRealm => currentRealm;
        [Header("Current Status")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("currentRealm")]
        private RealmDefinition _serializedCurrentRealm;
        public RealmDefinition currentRealm { get => _serializedCurrentRealm; set => _serializedCurrentRealm = value; }
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("currentQi")]
        private double _serializedCurrentQi;
        public double currentQi { get => _serializedCurrentQi; set => _serializedCurrentQi = value; }
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("cultivationProgress")]
        private double _serializedCultivationProgress;
        public double cultivationProgress { get => _serializedCultivationProgress; set => _serializedCultivationProgress = value; }

        [Header("Cultivation")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("isMeditating")]
        private bool _serializedIsMeditating;
        public bool isMeditating { get => _serializedIsMeditating; set => _serializedIsMeditating = value; }
        [Tooltip("Bonus usable Qi recovery as a multiple of passive regeneration. Permanent " +
            "cultivation uses the realm's separate meditation rate.")]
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
        [Tooltip("Qi burned per point of health mended. Must stay well under the death penalty " +
                 "(deathQiLossFraction), or dying is the cheaper way to heal and the whole " +
                 "mechanic backfires.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("qiPerHealth")]
        private float _serializedQiPerHealth = 0.15f;
        public float qiPerHealth { get => _serializedQiPerHealth; set => _serializedQiPerHealth = value; }

        [Header("Input References")]
        [SerializeField] private InputActionReference meditate;

        public double MaxQi => currentRealm != null ? currentRealm.qiCapacity : 10;
        public double CultivationRequired => currentRealm != null ? System.Math.Max(1, currentRealm.cultivationRequired) : 300;
        public double MeditationCultivationRate => currentRealm != null && currentRealm.nextRealm != null
            ? System.Math.Max(0, currentRealm.meditationCultivationRate) * (ValleyJourney.State.oath ? 1.25 : 1) : 0;
        public bool CultivationReady => currentRealm != null && currentRealm.nextRealm != null &&
            cultivationProgress >= CultivationRequired;
        public double BreakthroughQiCost => MaxQi * 0.2;
        public bool CanBreakthrough => CultivationReady && currentQi >= BreakthroughQiCost;
        public string RealmName => currentRealm != null ? currentRealm.realmName : "Unknown";
        public string SubStage => currentRealm != null && currentRealm.realmIndex > 0 ? currentRealm.subStage.ToString() : "";
        public bool HasQiLeap => currentRealm != null && (currentRealm.realmIndex >= 1 || currentRealm.grantsQiLeap);
        public double PassiveQiRate => currentRealm != null && currentRealm.realmIndex >= 1 ? System.Math.Max(0, currentRealm.baseQiRate)
            : 0;
        /// <summary>
        /// Qi/s meditation adds on top of passive regen. Proportional to the realm's own
        /// rate so it scales with the ladder, with a flat floor for the Mortal realm where
        /// passive regen is zero by design.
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

        private const float RegenBroadcastInterval = 0.1f;
        private float _nextRegenBroadcast;
        private HealthSystem _health;
        private float _pendingHeal;
        private float _nextHealFlush;

        private void Start()
        {
            QiChangedEvent.Publish(currentQi, MaxQi);
            RealmChangedEvent.Publish(RealmName, SubStage);
            BroadcastCultivation();
        }

        private void Update()
        {
            if (meditate != null && meditate.action.WasPressedThisFrame())
            {
                ToggleMeditation();
            }
            if (CurrentQiRegenRate > 0 && currentQi < MaxQi)
                ApplyQi(CurrentQiRegenRate * Time.deltaTime, immediate: false);

            if (isMeditating)
            {
                AddCultivation(MeditationCultivationRate * Time.deltaTime, false);
                MendBody(Time.deltaTime);
            }
        }

        /// <summary>
        /// Circulating Qi mends the body from the usable reserve. Permanent cultivation
        /// is preserved, so healing and running machines do not erase crafted progress.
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
            float cost = amount * Mathf.Max(0f, qiPerHealth);
            if (cost > currentQi)
            {
                if (currentQi <= 0.0) return;
                amount = (float)(currentQi / Mathf.Max(0.0001f, qiPerHealth));
                cost = amount * qiPerHealth;
            }

            _health.Heal(amount);
            if (cost > 0f) ApplyQi(-cost, immediate: false);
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

        public void AddQi(double amount) => ApplyQi(amount, immediate: true);

        private float _nextCultivationBroadcast;
        public void BroadcastCultivation() => CultivationChangedEvent.Publish(cultivationProgress, CultivationRequired);

        public void AddCultivation(double amount, bool immediate = true)
        {
            if (currentRealm == null || currentRealm.nextRealm == null || double.IsNaN(amount) || double.IsInfinity(amount) || amount <= 0)
                return;
            double previous = cultivationProgress;
            // Keep one threshold of overflow, so the last dose is useful without stockpiling
            // cheap pills for the whole ladder. A breakthrough still requires an explicit attempt.
            cultivationProgress = System.Math.Min(CultivationRequired * 2, System.Math.Max(0, previous) + amount);
            if (cultivationProgress == previous) return;
            if (immediate || (previous < CultivationRequired && CultivationReady) || Time.unscaledTime >= _nextCultivationBroadcast)
            {
                _nextCultivationBroadcast = Time.unscaledTime + RegenBroadcastInterval;
                BroadcastCultivation();
            }
        }

        /// <param name="immediate">
        /// Discrete changes (pills, crafting, machine drain) publish at once. Passive
        /// regen passes false: it moves the bar a sliver per frame, so its broadcasts
        /// are coalesced to <see cref="RegenBroadcastInterval"/> instead of waking every
        /// listener 60 times a second for a change no one can see.
        /// </param>
        private void ApplyQi(double amount, bool immediate)
        {
            if (currentRealm == null) return;

            double capacity = currentRealm.qiCapacity;
            bool wasFull = currentQi >= capacity;
            double previous = currentQi;

            // Clamp both ends — network drain and crafting costs must never push qi negative.
            currentQi = System.Math.Min(System.Math.Max(currentQi + amount, 0.0), capacity);
            if (currentQi == previous) return;

            // Rising edge only — meditation at full qi would otherwise fire this every frame.
            bool becameFull = !wasFull && currentQi >= capacity;

            if (immediate || becameFull || Time.unscaledTime >= _nextRegenBroadcast)
            {
                _nextRegenBroadcast = Time.unscaledTime + RegenBroadcastInterval;
                QiChangedEvent.Publish(currentQi, MaxQi);
            }

        }
    }
}
