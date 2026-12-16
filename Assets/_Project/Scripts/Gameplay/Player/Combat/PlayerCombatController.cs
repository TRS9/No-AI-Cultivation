using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System.Collections.Generic;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Player
{
    public partial class PlayerCombatController : MonoBehaviour, IDamageable
    {
        [Header("References")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("playerStats")]
        private PlayerStats _serializedPlayerStats;
        public PlayerStats playerStats { get => _serializedPlayerStats; set => _serializedPlayerStats = value; }
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("healthSystem")]
        private HealthSystem _serializedHealthSystem;
        public HealthSystem healthSystem { get => _serializedHealthSystem; set => _serializedHealthSystem = value; }

        [Header("Attack")]
        [Tooltip("Radius of the attack hit detection sphere")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("attackRadius")]
        private float _serializedAttackRadius = 1.6f;
        public float attackRadius { get => _serializedAttackRadius; set => _serializedAttackRadius = value; }
        [Tooltip("Offset in front of the player for the attack sphere center")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("attackForwardOffset")]
        private float _serializedAttackForwardOffset = 1.1f;
        public float attackForwardOffset { get => _serializedAttackForwardOffset; set => _serializedAttackForwardOffset = value; }
        [Tooltip("Seconds between attacks")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("attackCooldown")]
        private float _serializedAttackCooldown = 0.5f;
        public float attackCooldown { get => _serializedAttackCooldown; set => _serializedAttackCooldown = value; }
        [Tooltip("Seconds after the swing starts until the damage lands. Overridden by the clip's OnAttackImpact event when present.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("attackImpactDelay")]
        private float _serializedAttackImpactDelay = 0.18f;
        public float attackImpactDelay { get => _serializedAttackImpactDelay; set => _serializedAttackImpactDelay = value; }
        [Tooltip("Seconds the attack occupies the character (no dodge/second attack).")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("attackDuration")]
        private float _serializedAttackDuration = 0.36f;
        public float attackDuration { get => _serializedAttackDuration; set => _serializedAttackDuration = value; }
        [Tooltip("Targets more than this many degrees off the facing direction are not hit.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("attackArc")]
        private float _serializedAttackArc = 110f;
        public float attackArc { get => _serializedAttackArc; set => _serializedAttackArc = value; }
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("enemyLayer")]
        private LayerMask _serializedEnemyLayer;
        public LayerMask enemyLayer { get => _serializedEnemyLayer; set => _serializedEnemyLayer = value; }


        [Header("Dodge Roll")]
        [Tooltip("Distance covered during a dodge roll")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("dodgeDistance")]
        private float _serializedDodgeDistance = 2.8f;
        public float dodgeDistance { get => _serializedDodgeDistance; set => _serializedDodgeDistance = value; }
        [Tooltip("Duration of the dodge roll in seconds")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("dodgeDuration")]
        private float _serializedDodgeDuration = 0.33f;
        public float dodgeDuration { get => _serializedDodgeDuration; set => _serializedDodgeDuration = value; }
        [Tooltip("Cooldown between dodge rolls in seconds")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("dodgeCooldown")]
        private float _serializedDodgeCooldown = 0.6f;
        public float dodgeCooldown { get => _serializedDodgeCooldown; set => _serializedDodgeCooldown = value; }
        [Tooltip("Stamina cost per dodge roll")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("dodgeStaminaCost")]
        private float _serializedDodgeStaminaCost = 20f;
        public float dodgeStaminaCost { get => _serializedDodgeStaminaCost; set => _serializedDodgeStaminaCost = value; }
        [Tooltip("Invulnerability starts this many seconds into the dodge.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("dodgeInvulnerableStart")]
        private float _serializedDodgeInvulnerableStart = 0.04f;
        public float dodgeInvulnerableStart { get => _serializedDodgeInvulnerableStart; set => _serializedDodgeInvulnerableStart = value; }
        [Tooltip("Invulnerability ends this many seconds into the dodge.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("dodgeInvulnerableEnd")]
        private float _serializedDodgeInvulnerableEnd = 0.26f;
        public float dodgeInvulnerableEnd { get => _serializedDodgeInvulnerableEnd; set => _serializedDodgeInvulnerableEnd = value; }

        [Header("Hit Reaction")]
        [Header("Heavy Attack")]
        [Tooltip("Hold shorter than this and it is an ordinary swing.")]
        [SerializeField] private float tapThreshold = 0.18f;
        [Tooltip("Hold time for a full-power strike.")]
        [SerializeField] private float maxChargeTime = 0.9f;
        [Tooltip("Damage multiplier at full charge.")]
        [SerializeField] private float maxChargeDamage = 2.2f;
        [Tooltip("Extra swing radius at full charge, so a heavy blow also sweeps wider.")]
        [SerializeField] private float maxChargeRadiusBonus = 0.6f;
        [Tooltip("Stamina a full-power strike costs. Partial charges cost proportionally less.")]
        [SerializeField] private float heavyStaminaCost = 25f;

        /// <summary>0-1 wind-up progress, for HUD or animation to read.</summary>
        public float ChargeProgress { get; private set; }
        public float ChargeStaminaCost => heavyStaminaCost * ChargeProgress;

        private float _chargeStart = -1f;
        private float _chargeScale = 1f;
        private float _chargeRadiusBonus;
        private bool _lowHealthWarned;

        [Header("Falling")]
        [Tooltip("Metres a Mortal can drop without harm. Covers a jump plus Qi Leap off a chest or machine.")]
        [SerializeField] private float safeFallHeight = 6f;
        [Tooltip("Extra harmless metres per realm index: a tempered body shrugs off higher drops.")]
        [SerializeField] private float safeFallHeightPerRealm = 1f;
        [Tooltip("Share of max health lost per metre fallen beyond the safe height, before defense.")]
        [SerializeField] private float fallDamagePerMetre = 0.04f;
        [Tooltip("A single fall never takes more than this share of max health.")]
        [Range(0f, 1f)] [SerializeField] private float maxFallDamageFraction = 0.6f;

        [Header("Finesse")]
        [Tooltip("Bonus damage multiplier for striking an enemy from behind.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("backstabMultiplier")]
        private float _serializedBackstabMultiplier = 1.6f;
        public float backstabMultiplier { get => _serializedBackstabMultiplier; set => _serializedBackstabMultiplier = value; }
        [Tooltip("Degrees of arc behind a target that counts as its back.")]
        [SerializeField] private float backstabArc = 110f;
        [Tooltip("Stamina returned when a dodge's invulnerability actually negates a hit.")]
        [SerializeField] private float perfectDodgeRefund = 15f;
        [Tooltip("Fraction of health below which a warning is raised.")]
        [Range(0f, 1f)] [SerializeField] private float lowHealthFraction = 0.25f;

        [Header("Hit Reaction")]
        [Tooltip("Defense value that halves incoming damage. Higher = defense matters less per point.")]
        [SerializeField] private float defenseHalvingPoint = 80f;
        [Tooltip("Horizontal knockback speed applied when the player is hit.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("hitKnockback")]
        private float _serializedHitKnockback = 3f;
        public float hitKnockback { get => _serializedHitKnockback; set => _serializedHitKnockback = value; }
        [Tooltip("Seconds after being hit during which further hits are ignored.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("hitInvulnerability")]
        private float _serializedHitInvulnerability = 0.35f;
        public float hitInvulnerability { get => _serializedHitInvulnerability; set => _serializedHitInvulnerability = value; }

        [Header("Input References")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("attackAction")]
        private InputActionReference _serializedAttackAction;
        public InputActionReference attackAction { get => _serializedAttackAction; set => _serializedAttackAction = value; }
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("dodgeAction")]
        private InputActionReference _serializedDodgeAction;
        public InputActionReference dodgeAction { get => _serializedDodgeAction; set => _serializedDodgeAction = value; }

        public enum Swing { Primary, FollowUp, Charged }
        public delegate void SwingHandler(Swing swing, ref float delay, ref float duration);
        public event SwingHandler SwingStarted;
        public event System.Action DodgeStarted;

        [Header("Respawn")]
        [Tooltip("Seconds after death before the player respawns at the scene entry point.")]
        [SerializeField] private float respawnDelay = 3f;
        [Tooltip("Fraction of current Qi lost on death (0–1).")]
        [Range(0f, 1f)] [SerializeField] private float deathQiLossFraction = 0.2f;
        /// <summary>Share of the pool lost on death; healing must always cost less.</summary>
        public float DeathQiLossFraction => deathQiLossFraction;

        public bool IsDead => healthSystem != null && healthSystem.IsDead;
        public bool IsDodging { get; private set; }
        public bool IsAttacking { get; private set; }
        /// <summary>True during the dodge's invulnerability window or the post-hit grace period.</summary>
        public bool IsDodgeInvulnerable => IsDodging && _dodgeElapsed >= dodgeInvulnerableStart && _dodgeElapsed <= dodgeInvulnerableEnd;
        public bool IsInvulnerable => IsDodgeInvulnerable || Time.time < _hitInvulnerableUntil;
        /// <summary>True once the current swing has dealt its damage.</summary>
        public bool AttackImpactApplied => _impactApplied;

        private float _attackTimer;
        private float _dodgeTimer;
        private Rigidbody _rb;
        private Vector3 _dodgeDirection;
        private float _dodgeElapsed;
        private bool _perfectDodgeRewarded;
        private float counterUntil;
        public float CounterRemaining => Mathf.Clamp01((counterUntil - Time.time) / 1.5f);
        public bool CounterReady => Time.time < counterUntil && !IsDead;
        private float _hitInvulnerableUntil = float.NegativeInfinity;
        private bool _building;
        private bool _impactApplied;
        private Coroutine _attackRoutine;
        private PlayerLocomotion _playerMovement;
        private Vector3 BodyVelocity
        {
            get => _playerMovement ? _playerMovement.Velocity : _rb.linearVelocity;
            set
            {
                if (_playerMovement) _playerMovement.Velocity = value;
                else if (!_rb.isKinematic) _rb.linearVelocity = value;
            }
        }
        private Vector3? _respawnPosition;
        private readonly HashSet<IDamageable> _hitThisSwing = new HashSet<IDamageable>();
        private readonly Collider[] _hitBuffer = new Collider[16];

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _playerMovement = GetComponent<PlayerLocomotion>();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene,
            UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (CultivationGame.Core.UniverseLayers.IsLayer(scene)) return;
            // Re-record the respawn anchor for the new scene; the first Update after
            // the scene's Start phase (post SceneEntryPoint teleport) captures it.
            _respawnPosition = null;
            ResetCombatState();
            BreakMomentum();
        }

        private void Start()
        {
            if (healthSystem != null)
            {
                healthSystem.OnHealthChanged += HandleHealthChanged;
                healthSystem.OnDied += HandlePlayerDied;

                // Broadcast initial health state
                PlayerHealthChangedEvent.Publish(healthSystem.CurrentHealth, healthSystem.MaxHealth);
            }
        }

        [Header("Momentum")]
        [Tooltip("Damage bonus added per kill in the current streak (0.08 = +8% each).")]
        [SerializeField] private float momentumPerKill = 0.08f;
        [Tooltip("How many kills the streak can stack before it caps.")]
        [SerializeField] private int maxMomentumStacks = 5;
        [Tooltip("Seconds a streak survives without another kill.")]
        [SerializeField] private float momentumDuration = 6f;

        private readonly MomentumTracker momentum = new();

        private void OnEnable()
        {
            EventBus<BuildModeToggledEvent>.Subscribe(ReceiveBuildModeToggled);
            EventBus<PlayerLandedEvent>.Subscribe(ReceivePlayerLanded);
            EventBus<EnemyDiedEvent>.Subscribe(ReceiveEnemyDied);
            // Attack is driven by UpdateCharge reading the held state, not by `performed`:
            // swinging on press would fire before the player has finished winding up.
            if (dodgeAction != null)
                dodgeAction.action.performed += HandleDodgeInput;
        }

        private void OnDisable()
        {
            ResetCombatState();
            EventBus<BuildModeToggledEvent>.Unsubscribe(ReceiveBuildModeToggled);
            EventBus<PlayerLandedEvent>.Unsubscribe(ReceivePlayerLanded);
            EventBus<EnemyDiedEvent>.Unsubscribe(ReceiveEnemyDied);
            if (dodgeAction != null)
                dodgeAction.action.performed -= HandleDodgeInput;
        }

        private void ReceivePlayerLanded(PlayerLandedEvent value) => HandleLanded(value.Position, value.Strength);

        /// <summary>
        /// Real drops hurt; hops, jumps and Qi Leaps off furniture do not. Damage comes from
        /// the height actually fallen, not the landing speed (fall gravity made every double
        /// jump land at near-terminal speed). Cultivation helps twice: the safe height grows
        /// with the realm, and realm defense softens the rest just as it softens blows.
        /// </summary>
        private void HandleLanded(Vector3 position, float strength)
        {
            if (IsDead || healthSystem == null || _playerMovement == null) return;

            var realm = playerStats != null ? playerStats.currentRealm : null;
            float defense = realm != null ? realm.baseDefense * CultivationBuffs.DefenseMultiplier : 0f;
            float damage = Mathf.Round(FallDamage(_playerMovement.LastFallHeight, realm != null ? realm.realmIndex : 0,
                defense, healthSystem.MaxHealth));
            if (damage < 1f) return;

            healthSystem.TakeDamage(damage);
            PlayerDamagedEvent.Publish(damage, position);
            NotificationEvent.Publish($"Hard landing — {damage:F0} damage", NotificationKind.Warning);
        }

        /// <summary>Health lost to a fall of <paramref name="height"/> metres. Pure, for tests and tuning.</summary>
        public float FallDamage(float height, int realmIndex, float defense, float maxHealth)
        {
            return CombatMath.Fall(height, realmIndex, maxHealth, safeFallHeight, safeFallHeightPerRealm,
                fallDamagePerMetre, maxFallDamageFraction, DefenseReduction(defense));
        }

        private float DefenseReduction(float defense) => CombatMath.Reduction(defense, defenseHalvingPoint);

        private void OnDestroy()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            if (healthSystem != null)
            {
                healthSystem.OnHealthChanged -= HandleHealthChanged;
                healthSystem.OnDied -= HandlePlayerDied;
            }
        }

        private void Update()
        {
            if (_respawnPosition == null && !IsDead)
                _respawnPosition = transform.position;

            if (_attackTimer > 0f) _attackTimer -= Time.deltaTime;
            if (_dodgeTimer > 0f) _dodgeTimer -= Time.deltaTime;

            TickMomentum();
            UpdateCharge();
        }
    }
}
