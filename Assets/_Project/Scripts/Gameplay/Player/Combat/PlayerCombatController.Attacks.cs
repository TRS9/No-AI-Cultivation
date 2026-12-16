using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System.Collections.Generic;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Player
{
    public partial class PlayerCombatController
    {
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
            attacks.Reset();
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
            if (IsDead || IsDodging || (_playerMovement != null && (_playerMovement.IsControlBlocked || !_playerMovement.IsGrounded())))
                return;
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

            float fallbackDelay = attackImpactDelay, duration = attackDuration;
            Swing swing = NextSwing();
            SwingStarted?.Invoke(swing, ref fallbackDelay, ref duration);

            if (_attackRoutine != null) StopCoroutine(_attackRoutine);
            _attackRoutine = StartCoroutine(AttackRoutine(fallbackDelay, duration));
        }

        [Tooltip("A tap this soon after the previous swing follows up with the other hand.")]
        [SerializeField] private float comboWindow = 0.9f;
        private readonly CombatStateMachine attacks = new();

        private Swing NextSwing() => attacks.BeginSwing(Time.time, comboWindow, _chargeScale);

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
            return CombatMath.Strike(baseDamage, CultivationBuffs.DamageMultiplier, _chargeScale, MomentumMultiplier);
        }

        // --- Momentum ---

        /// <summary>
        /// Damage bonus from the current kill streak. Clearing a group cleanly should feel
        /// different from trading blows with it, so kills build power and getting hit spends it.
        /// </summary>
        public float MomentumMultiplier => 1f + momentumPerKill * momentum.Stacks;

        public int MomentumStacks => momentum.Stacks;

        private void ReceiveEnemyDied(EnemyDiedEvent value) => HandleEnemyDied(value.Enemy.Resolve<UnityEngine.MonoBehaviour>());

        private void HandleEnemyDied(MonoBehaviour enemy)
        {
            if (healthSystem == null || healthSystem.IsDead) return;
            momentum.Add(Time.time, maxMomentumStacks, momentumDuration);
            MomentumChangedEvent.Publish(momentum.Stacks, MomentumMultiplier);
        }

        private void BreakMomentum()
        {
            if (momentum.Clear()) MomentumChangedEvent.Publish(0, 1f);
        }

        private void TickMomentum()
        {
            if (momentum.Expired(Time.time)) BreakMomentum();
        }
    }
}
