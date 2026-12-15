using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System.Collections.Generic;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Player
{
    public class PlayerCombatController : MonoBehaviour, IDamageable
    {
        [Header("References")]
        public PlayerStats playerStats;
        public HealthSystem healthSystem;

        [Header("Attack")]
        [Tooltip("Radius of the attack hit detection sphere")]
        public float attackRadius = 1.6f;
        [Tooltip("Offset in front of the player for the attack sphere center")]
        public float attackForwardOffset = 1.1f;
        [Tooltip("Seconds between attacks")]
        public float attackCooldown = 0.5f;
        [Tooltip("Seconds after the swing starts until the damage lands. Overridden by the clip's OnAttackImpact event when present.")]
        public float attackImpactDelay = 0.18f;
        [Tooltip("Seconds the attack occupies the character (no dodge/second attack).")]
        public float attackDuration = 0.36f;
        [Tooltip("Targets more than this many degrees off the facing direction are not hit.")]
        public float attackArc = 110f;
        public LayerMask enemyLayer;

        private static readonly int DodgeId = Animator.StringToHash("Dodge");

        [Header("Dodge Roll")]
        [Tooltip("Distance covered during a dodge roll")]
        public float dodgeDistance = 2.8f;
        [Tooltip("Duration of the dodge roll in seconds")]
        public float dodgeDuration = 0.33f;
        [Tooltip("Cooldown between dodge rolls in seconds")]
        public float dodgeCooldown = 0.6f;
        [Tooltip("Stamina cost per dodge roll")]
        public float dodgeStaminaCost = 20f;
        [Tooltip("Invulnerability starts this many seconds into the dodge.")]
        public float dodgeInvulnerableStart = 0.04f;
        [Tooltip("Invulnerability ends this many seconds into the dodge.")]
        public float dodgeInvulnerableEnd = 0.26f;

        [Header("Hit Reaction")]
        [Header("Heavy Attack")]
        [Tooltip("Hold shorter than this and it is an ordinary swing.")]
        public float tapThreshold = 0.18f;
        [Tooltip("Hold time for a full-power strike.")]
        public float maxChargeTime = 0.9f;
        [Tooltip("Damage multiplier at full charge.")]
        public float maxChargeDamage = 2.2f;
        [Tooltip("Extra swing radius at full charge, so a heavy blow also sweeps wider.")]
        public float maxChargeRadiusBonus = 0.6f;
        [Tooltip("Stamina a full-power strike costs. Partial charges cost proportionally less.")]
        public float heavyStaminaCost = 25f;

        /// <summary>0-1 wind-up progress, for HUD or animation to read.</summary>
        public float ChargeProgress { get; private set; }
        public float ChargeStaminaCost => heavyStaminaCost * ChargeProgress;

        private float _chargeStart = -1f;
        private float _chargeScale = 1f;
        private float _chargeRadiusBonus;
        private bool _lowHealthWarned;

        [Header("Falling")]
        [Tooltip("Metres a Mortal can drop without harm. Covers a jump plus Qi Leap off a chest or machine.")]
        public float safeFallHeight = 6f;
        [Tooltip("Extra harmless metres per realm index: a tempered body shrugs off higher drops.")]
        public float safeFallHeightPerRealm = 1f;
        [Tooltip("Share of max health lost per metre fallen beyond the safe height, before defense.")]
        public float fallDamagePerMetre = 0.04f;
        [Tooltip("A single fall never takes more than this share of max health.")]
        [Range(0f, 1f)] public float maxFallDamageFraction = 0.6f;

        [Header("Finesse")]
        [Tooltip("Bonus damage multiplier for striking an enemy from behind.")]
        public float backstabMultiplier = 1.6f;
        [Tooltip("Degrees of arc behind a target that counts as its back.")]
        public float backstabArc = 110f;
        [Tooltip("Stamina returned when a dodge's invulnerability actually negates a hit.")]
        public float perfectDodgeRefund = 15f;
        [Tooltip("Fraction of health below which a warning is raised.")]
        [Range(0f, 1f)] public float lowHealthFraction = 0.25f;

        [Header("Hit Reaction")]
        [Tooltip("Defense value that halves incoming damage. Higher = defense matters less per point.")]
        public float defenseHalvingPoint = 80f;
        [Tooltip("Horizontal knockback speed applied when the player is hit.")]
        public float hitKnockback = 3f;
        [Tooltip("Seconds after being hit during which further hits are ignored.")]
        public float hitInvulnerability = 0.35f;

        [Header("Input References")]
        public InputActionReference attackAction;
        public InputActionReference dodgeAction;

        [Header("Animation")]
        public Animator animator;

        [Header("Respawn")]
        [Tooltip("Seconds after death before the player respawns at the scene entry point.")]
        public float respawnDelay = 3f;
        [Tooltip("Fraction of current Qi lost on death (0–1).")]
        [Range(0f, 1f)] public float deathQiLossFraction = 0.2f;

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
        public float momentumPerKill = 0.08f;
        [Tooltip("How many kills the streak can stack before it caps.")]
        public int maxMomentumStacks = 5;
        [Tooltip("Seconds a streak survives without another kill.")]
        public float momentumDuration = 6f;

        private int _momentumStacks;
        private float _momentumExpires;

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
            float excess = height - (safeFallHeight + safeFallHeightPerRealm * Mathf.Max(0, realmIndex));
            if (excess <= 0f || maxHealth <= 0f) return 0f;
            float fraction = Mathf.Min(excess * fallDamagePerMetre, maxFallDamageFraction);
            return maxHealth * fraction * (1f - DefenseReduction(defense));
        }

        /// <summary>D/(D+K): softens damage without ever reaching immunity.</summary>
        private float DefenseReduction(float defense)
        {
            defense = Mathf.Max(0f, defense);
            return defense / (defense + Mathf.Max(1f, defenseHalvingPoint));
        }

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

        /// <summary>
        /// Hold the attack button to wind up a heavier blow; tap it for the ordinary swing.
        /// Read from IsPressed rather than the action's started/canceled pair so it does not
        /// depend on which interaction the Input Action asset happens to be configured with.
        /// </summary>
        private void UpdateCharge()
        {
            if (attackAction == null || !attackAction.action.enabled || Time.timeScale <= 0f || UiPointerGuard.IsBlocked)
            { CancelCharge(); return; }
            bool canSwing = !_building && !IsDead && !IsDodging && !IsAttacking && _attackTimer <= 0f
                            && (_playerMovement == null || !_playerMovement.IsControlBlocked);
            if (!canSwing) { CancelCharge(); return; }
            bool pressed = attackAction.action.IsPressed();

            if (pressed)
            {
                if (canSwing && _chargeStart < 0f) _chargeStart = Time.time;
                if (_chargeStart >= 0f) ChargeProgress = ChargeFraction(Time.time - _chargeStart);
                return;
            }

            if (_chargeStart < 0f)
            {
                // A quick click can start and finish in the same input update.
                if (attackAction.action.WasPressedThisFrame() && attackAction.action.WasReleasedThisFrame())
                    ReleaseSwing(0);
                return;
            }

            float held = Time.time - _chargeStart;
            _chargeStart = -1f;
            ChargeProgress = 0f;
            if (!canSwing) return;

            ReleaseSwing(held);
        }

        private float ChargeFraction(float held) => Mathf.Clamp01((held - tapThreshold) / Mathf.Max(.05f, maxChargeTime - tapThreshold));
        private void CancelCharge() { _chargeStart = -1f; ChargeProgress = 0f; }

        private void ResetCombatState()
        {
            counterUntil = 0;
            _lastSwingTime = float.NegativeInfinity;
            _attackTimer = _dodgeTimer = 0;
            _hitInvulnerableUntil = float.NegativeInfinity;
            CancelCharge();
            if (_attackRoutine != null) StopCoroutine(_attackRoutine);
            _attackRoutine = null;
            IsAttacking = false; IsDodging = false;
            _impactApplied = true;
            _chargeScale = 1f; _chargeRadiusBonus = 0;
        }

        /// <summary>Turns how long the button was held into a swing, heavy or ordinary.</summary>
        private void ReleaseSwing(float held)
        {
            float t = ChargeFraction(held);

            // A heavy blow is paid for in stamina; without it the charge simply lapses
            // into a normal swing rather than refusing the input.
            if (t > 0f && _playerMovement != null)
            {
                float cost = heavyStaminaCost * t;
                if (_playerMovement.currentStamina < cost) t = 0f;
                else
                {
                    _playerMovement.currentStamina -= cost;
                    StaminaChangedEvent.Publish(_playerMovement.currentStamina, _playerMovement.EffectiveMaxStamina);
                }
            }

            _chargeScale = 1f + (maxChargeDamage - 1f) * t;
            _chargeRadiusBonus = maxChargeRadiusBonus * t;
            if (t >= 0.999f)
                NotificationEvent.Publish("Full-power strike", NotificationKind.Success);

            PerformAttack();
        }

        private void FixedUpdate()
        {
            if (IsDodging) UpdateDodge();
        }

        // --- Input Handlers ---

        private void HandleDodgeInput(InputAction.CallbackContext context)
        {
            if (_building) return;
            if (IsDead || IsDodging || (_playerMovement != null && (_playerMovement.IsControlBlocked || !_playerMovement.IsGrounded()))) return;
            if (_dodgeTimer > 0f) return;

            // Check stamina
            if (_playerMovement != null && _playerMovement.currentStamina < dodgeStaminaCost)
            {
                NotificationEvent.Publish("Not enough stamina to dodge", NotificationKind.Warning);
                return;
            }

            PerformDodge();
        }

        // --- Attack ---

        /// <summary>
        /// Starts a swing. Damage is not applied here: it lands on the clip's contact
        /// frame (OnAttackImpact animation event) or, without one, after attackImpactDelay.
        /// </summary>
        public void PerformAttack()
        {
            if (IsDead || IsAttacking || IsDodging) return;
            IsAttacking = true;
            _impactApplied = false;
            _attackTimer = attackCooldown;
            _hitThisSwing.Clear();

            PlayerAttackEvent.Publish();

            string swing = animator != null ? NextSwingTrigger() : "Attack";
            if (animator != null) animator.SetTrigger(swing);

            float fallbackDelay = attackImpactDelay, duration = attackDuration;
            if (animator != null && animator.runtimeAnimatorController != null)
                foreach (var clip in animator.runtimeAnimatorController.animationClips)
                {
                    if (clip.name != swing) continue;
                    foreach (var contact in clip.events)
                        if (contact.functionName == "OnAttackImpact")
                        {
                            // Give the authored event time to arrive through the
                            // entry blend. The old fallback routinely hit before it.
                            fallbackDelay = Mathf.Max(fallbackDelay, contact.time + .12f);
                            duration = Mathf.Max(duration, clip.length * .82f + .045f);
                            break;
                        }
                    break;
                }

            if (_attackRoutine != null) StopCoroutine(_attackRoutine);
            _attackRoutine = StartCoroutine(AttackRoutine(fallbackDelay, duration));
        }

        [Tooltip("A tap this soon after the previous swing follows up with the other hand.")]
        public float comboWindow = 0.9f;
        private float _lastSwingTime = float.NegativeInfinity;
        private bool _followUpNext;

        /// <summary>
        /// Which clip sells this swing: the charged release, or alternating punch / palm strike
        /// while taps keep coming. Falls back to plain "Attack" on controllers without the clips.
        /// </summary>
        private string NextSwingTrigger()
        {
            bool chained = Time.time - _lastSwingTime <= comboWindow;
            _lastSwingTime = Time.time;
            if (_chargeScale > 1.001f && PlayerAnimationDriver.HasParameter(animator, "HeavyAttack"))
            {
                _followUpNext = false;
                return "HeavyAttack";
            }
            bool followUp = chained && _followUpNext && PlayerAnimationDriver.HasParameter(animator, "Attack2");
            _followUpNext = !followUp;
            return followUp ? "Attack2" : "Attack";
        }

        private IEnumerator AttackRoutine(float fallbackDelay, float duration)
        {
            float elapsed = 0f;
            while (elapsed < fallbackDelay && !_impactApplied)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            // Fallback when the clip has no impact event (or the animator is missing).
            if (!_impactApplied) ApplyAttackHit();

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            IsAttacking = false;
            _attackRoutine = null;
        }

        /// <summary>Deals the swing's damage to everything in the arc. Idempotent per swing.</summary>
        public void ApplyAttackHit()
        {
            if (_impactApplied || IsDead || !IsAttacking) return;
            _impactApplied = true;

            bool counter = CounterReady;
            float damage = CalculatePlayerDamage() * (counter ? 1.5f : 1f);
            Vector3 attackCenter = transform.position + transform.forward * attackForwardOffset;
            int count = Physics.OverlapSphereNonAlloc(attackCenter, attackRadius + _chargeRadiusBonus,
                _hitBuffer, enemyLayer, QueryTriggerInteraction.Ignore);

            int hits = 0;
            Vector3 hitPoint = attackCenter;
            for (int i = 0; i < count; i++)
            {
                Collider hit = _hitBuffer[i];
                if (hit == null) continue;
                // Parent lookup supports enemies whose colliders sit on child objects;
                // the set prevents multi-collider enemies from taking the hit twice.
                IDamageable target = hit.GetComponentInParent<IDamageable>();
                if (target == null || ReferenceEquals(target, this) || target.IsDead) continue;
                Vector3 toTarget = hit.bounds.center - transform.position; toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, toTarget) > attackArc * 0.5f) continue;
                if (!_hitThisSwing.Add(target)) continue;

                // Striking from behind rewards circling a telegraphing enemy instead of
                // trading blows head-on.
                float dealt = damage;
                if (target is MonoBehaviour targetBehaviour)
                {
                    Vector3 toAttacker = transform.position - targetBehaviour.transform.position;
                    toAttacker.y = 0f;
                    if (toAttacker.sqrMagnitude > .01f &&
                        Vector3.Angle(-targetBehaviour.transform.forward, toAttacker) < backstabArc * .5f)
                        dealt *= backstabMultiplier;
                }

                target.TakeDamage(dealt, gameObject);
                hits++;
                hitPoint = hit.ClosestPoint(attackCenter);
            }

            if (counter && hits > 0)
            {
                counterUntil = 0;
                NotificationEvent.Publish("Counterstrike   /   +50% damage", NotificationKind.Success);
            }
            PlayerAttackHitEvent.Publish(hitPoint, hits);

            // Spend the charge. A direct PerformAttack() call — from a test or the
            // playtest bot — then always lands as an ordinary swing.
            _chargeScale = 1f;
            _chargeRadiusBonus = 0f;
        }

        private float CalculatePlayerDamage()
        {
            float baseDamage = 5f;
            if (playerStats != null && playerStats.currentRealm != null)
            {
                baseDamage = playerStats.currentRealm.baseDamage;
            }

            // _chargeScale is 1 for a tap, so a plain swing is unchanged.
            return baseDamage * CultivationBuffs.DamageMultiplier * _chargeScale * MomentumMultiplier;
        }

        // --- Momentum ---

        /// <summary>
        /// Damage bonus from the current kill streak. Clearing a group cleanly should feel
        /// different from trading blows with it, so kills build power and getting hit spends it.
        /// </summary>
        public float MomentumMultiplier => 1f + momentumPerKill * _momentumStacks;

        public int MomentumStacks => _momentumStacks;

        private void ReceiveEnemyDied(EnemyDiedEvent value) => HandleEnemyDied(value.Enemy.Resolve<UnityEngine.MonoBehaviour>());

        private void HandleEnemyDied(MonoBehaviour enemy)
        {
            if (healthSystem == null || healthSystem.IsDead) return;
            _momentumStacks = Mathf.Min(_momentumStacks + 1, maxMomentumStacks);
            _momentumExpires = Time.time + momentumDuration;
            MomentumChangedEvent.Publish(_momentumStacks, MomentumMultiplier);
        }

        /// <summary>A clean streak is the point; one hit taken ends it.</summary>
        private void BreakMomentum()
        {
            if (_momentumStacks == 0) return;
            _momentumStacks = 0;
            _momentumExpires = 0f;
            MomentumChangedEvent.Publish(0, 1f);
        }

        /// <summary>Lets a streak lapse when no kill lands inside the window.</summary>
        private void TickMomentum()
        {
            if (_momentumStacks == 0 || Time.time < _momentumExpires) return;
            _momentumStacks = 0;
            MomentumChangedEvent.Publish(0, 1f);
        }

        // --- Dodge Roll ---

        private void PerformDodge()
        {
            CancelCharge();
            _perfectDodgeRewarded = false;
            IsDodging = true;
            _dodgeTimer = dodgeCooldown;
            _dodgeElapsed = 0f;

            // Cancel an unfinished swing; damage already resolved cannot be applied again.
            if (_attackRoutine != null) { StopCoroutine(_attackRoutine); _attackRoutine = null; IsAttacking = false; }

            // Drain stamina
            if (_playerMovement != null)
            {
                _playerMovement.currentStamina -= dodgeStaminaCost;
                StaminaChangedEvent.Publish(_playerMovement.currentStamina, _playerMovement.EffectiveMaxStamina);
            }

            // Dodge in movement direction, or forward if standing still
            Vector3 horizontalVelocity = _rb != null
                ? new Vector3(BodyVelocity.x, 0, BodyVelocity.z)
                : Vector3.zero;

            _dodgeDirection = horizontalVelocity.sqrMagnitude > 0.1f ? horizontalVelocity.normalized : transform.forward;
            _dodgeDirection.y = 0f;
            _dodgeDirection.Normalize();

            PlayerDodgeEvent.Publish();

            if (animator != null)
                animator.SetTrigger(DodgeId);
        }

        private void UpdateDodge()
        {
            _dodgeElapsed += Time.fixedDeltaTime;
            if (_dodgeElapsed >= dodgeDuration)
            {
                IsDodging = false;
                if (_rb != null) BodyVelocity = new Vector3(BodyVelocity.x * 0.3f, BodyVelocity.y, BodyVelocity.z * 0.3f);
                return;
            }

            // Ease-out: fast start, gentle finish so the roll settles instead of stopping dead.
            float t = _dodgeElapsed / dodgeDuration;
            float speed = (dodgeDistance / dodgeDuration) * (1.5f - t);
            if (_rb != null)
            {
                BodyVelocity = new Vector3(
                    _dodgeDirection.x * speed,
                    BodyVelocity.y,
                    _dodgeDirection.z * speed
                );
            }
        }

        // --- IDamageable Implementation ---

        public void TakeDamage(float damage, GameObject attacker)
        {
            if (IsDead || damage <= 0f || float.IsNaN(damage) || float.IsInfinity(damage)) return;

            if (IsInvulnerable) // I-frames during dodge + post-hit grace
            {
                // Only a dodge that actually negated a blow earns the refund; the
                // post-hit grace period is not skill and pays nothing.
                if (IsDodgeInvulnerable && !_perfectDodgeRewarded && _playerMovement != null)
                {
                    _perfectDodgeRewarded = true;
                    _playerMovement.currentStamina = Mathf.Min(
                        _playerMovement.currentStamina + Mathf.Max(0, perfectDodgeRefund),
                        _playerMovement.EffectiveMaxStamina);
                    StaminaChangedEvent.Publish(_playerMovement.currentStamina, _playerMovement.EffectiveMaxStamina);
                    counterUntil = Time.time + 1.5f;
                    NotificationEvent.Publish("Perfect dodge   /   Counter now!", NotificationKind.Success);
                }
                return;
            }

            counterUntil = 0;
            BreakMomentum();
            CancelCharge();

            float defense = 0f;
            if (playerStats != null && playerStats.currentRealm != null)
            {
                defense = playerStats.currentRealm.baseDefense;
            }

            // Proportional reduction, not subtraction. Realm defense climbs past 56 while
            // enemy damage stays in the 10-30 band, so "damage - defense" pinned every hit
            // to the 1-damage floor from roughly Foundation Establishment onward — the
            // player became immortal exactly as the content was meant to get harder.
            // D/(D+K) softens hits without ever reaching immunity.
            float reduction = DefenseReduction(defense * CultivationBuffs.DefenseMultiplier);
            float finalDamage = Mathf.Max(damage * (1f - reduction), 1f);

            _hitInvulnerableUntil = Time.time + hitInvulnerability;

            Vector3 source = attacker != null ? attacker.transform.position : transform.position - transform.forward;
            if (_rb != null && hitKnockback > 0f)
            {
                Vector3 away = transform.position - source; away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = -transform.forward;
                away.Normalize();
                BodyVelocity = new Vector3(away.x * hitKnockback, Mathf.Max(BodyVelocity.y, 1.2f), away.z * hitKnockback);
            }

            if (healthSystem != null)
            {
                healthSystem.TakeDamage(finalDamage);
            }
            PlayerDamagedEvent.Publish(finalDamage, source);
        }

        // --- Event Handlers ---

        private void ReceiveBuildModeToggled(BuildModeToggledEvent value) => BuildModeChanged(value.IsBuildMode);

        private void BuildModeChanged(bool building) { _building = building; if (building) CancelCharge(); }

        private void HandleHealthChanged(float current, float max)
        {
            PlayerHealthChangedEvent.Publish(current, max);

            // Edge-triggered: a warning that re-fired on every point of chip damage
            // would be noise, and one that never re-armed would only ever fire once.
            bool low = max > 0f && current > 0f && current / max <= lowHealthFraction;
            if (low && !_lowHealthWarned)
            {
                _lowHealthWarned = true;
                NotificationEvent.Publish("Badly wounded — meditate (G) to mend", NotificationKind.Warning);
            }
            else if (!low && current / Mathf.Max(1f, max) > lowHealthFraction + 0.1f)
            {
                _lowHealthWarned = false;   // hysteresis, so hovering at the line stays quiet
            }
        }

        private void HandlePlayerDied()
        {
            ResetCombatState();
            BreakMomentum();
            PlayerDiedEvent.Publish();
            StartCoroutine(RespawnCoroutine());
        }

        private IEnumerator RespawnCoroutine()
        {
            // Stop the body where it fell.
            if (_rb != null)
            {
                BodyVelocity = Vector3.zero;
                if (!_rb.isKinematic) _rb.angularVelocity = Vector3.zero;
            }

            yield return new WaitForSeconds(respawnDelay);

            // Death penalty: lose part of the accumulated Qi.
            if (playerStats != null && deathQiLossFraction > 0f)
                AddQiEvent.Publish(-playerStats.currentQi * deathQiLossFraction);

            // Return to the spot where the player entered the scene.
            Vector3 spawn = _respawnPosition ?? transform.position;
            transform.SetPositionAndRotation(spawn, transform.rotation);
            if (_rb != null)
            {
                _rb.position = spawn;
                BodyVelocity = Vector3.zero;
                if (!_rb.isKinematic) _rb.angularVelocity = Vector3.zero;
            }

            healthSystem.Revive();
            PlayerRespawnedEvent.Publish();
        }
    }
}
