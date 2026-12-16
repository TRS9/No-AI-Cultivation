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

            DodgeStarted?.Invoke();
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
