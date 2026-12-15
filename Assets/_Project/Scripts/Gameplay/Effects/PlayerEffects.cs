using UnityEngine;
using System.Collections;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Effects
{
    /// <summary>
    /// Player-centred visual feedback: meditation motes, Qi Leap ring, landing and
    /// sprint dust, breakthrough burst, pill and crafting sparkles, hit sparks and
    /// hurt flashes. Attach to the player root.
    /// </summary>
    public class PlayerEffects : MonoBehaviour
    {
        private ParticleSystem _meditation;
        private GroundRune _meditationRune;
        private Rigidbody _rb;
        private CapsuleCollider _capsule;
        private float _lastDust;

        // HDR tints for ground runes (additive, so values above 1 bloom).
        private static readonly Color RuneJade = new Color(0.35f, 1.5f, 0.95f);
        private static readonly Color RuneGold = new Color(1.8f, 1.35f, 0.55f);
        private static readonly Color RuneDust = new Color(0.8f, 0.7f, 0.5f);
        private static readonly Color RuneFail = new Color(1.3f, 0.3f, 0.22f);

        private Vector3 Feet => _capsule != null ? new Vector3(_capsule.bounds.center.x, _capsule.bounds.min.y, _capsule.bounds.center.z)
            : transform.position;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _capsule = GetComponent<CapsuleCollider>();
            // A circle of qi gathers under the cultivator while meditating.
            _meditationRune = GroundRune.Create("MeditationRune", transform, Feet, RuneJade, 2.7f);
        }

        private void LateUpdate()
        {
            if (_meditationRune != null) _meditationRune.SetAnchor(Feet);
        }

        private void Start()
        {
            var stats = GetComponent<CultivationGame.Player.PlayerStats>();
            if (stats != null) HandleMeditation(stats.isMeditating);
        }

        private void OnEnable()
        {
            EventBus<MeditationToggledEvent>.Subscribe(ReceiveMeditationToggled);
            EventBus<QiLeapEvent>.Subscribe(ReceiveQiLeap);
            EventBus<PlayerLandedEvent>.Subscribe(ReceivePlayerLanded);
            EventBus<PlayerFootstepEvent>.Subscribe(ReceivePlayerFootstep);
            EventBus<RealmBreakthroughEvent>.Subscribe(ReceiveRealmBreakthrough);
            EventBus<PlayerAttackHitEvent>.Subscribe(ReceivePlayerAttackHit);
            EventBus<PlayerDamagedEvent>.Subscribe(ReceivePlayerDamaged);
            EventBus<PillConsumedEvent>.Subscribe(ReceivePillConsumed);
            EventBus<CraftingCompletedEvent>.Subscribe(ReceiveCraftingCompleted);
            EventBus<EnemyDamagedEvent>.Subscribe(ReceiveEnemyDamaged);
            EventBus<MachinePlacedEvent>.Subscribe(ReceiveMachinePlaced);
        }

        private void OnDisable()
        {
            EventBus<MeditationToggledEvent>.Unsubscribe(ReceiveMeditationToggled);
            EventBus<QiLeapEvent>.Unsubscribe(ReceiveQiLeap);
            EventBus<PlayerLandedEvent>.Unsubscribe(ReceivePlayerLanded);
            EventBus<PlayerFootstepEvent>.Unsubscribe(ReceivePlayerFootstep);
            EventBus<RealmBreakthroughEvent>.Unsubscribe(ReceiveRealmBreakthrough);
            EventBus<PlayerAttackHitEvent>.Unsubscribe(ReceivePlayerAttackHit);
            EventBus<PlayerDamagedEvent>.Unsubscribe(ReceivePlayerDamaged);
            EventBus<PillConsumedEvent>.Unsubscribe(ReceivePillConsumed);
            EventBus<CraftingCompletedEvent>.Unsubscribe(ReceiveCraftingCompleted);
            EventBus<EnemyDamagedEvent>.Unsubscribe(ReceiveEnemyDamaged);
            EventBus<MachinePlacedEvent>.Unsubscribe(ReceiveMachinePlaced);
            if (_meditationRune != null) _meditationRune.SetHeld(false);
            ParticleEffects.Release(ref _meditation);
            StopAllCoroutines();
        }

        private void ReceiveMeditationToggled(MeditationToggledEvent value) => HandleMeditation(value.IsMeditating);

        private void HandleMeditation(bool on)
        {
            if (on)
            {
                if (!_meditation) _meditation = ParticleEffects.Attach(transform, Vector3.down * .9f, "MeditationMotes");
                _meditation.Play();
            }
            else ParticleEffects.Release(ref _meditation);
            if (_meditationRune != null) _meditationRune.SetHeld(on);
        }

        private void ReceiveQiLeap(QiLeapEvent value) => HandleLeap(value.Position);

        private void HandleLeap(Vector3 pos)
        {
            ParticleEffects.Burst("QiLeapRing", pos + Vector3.down * 0.9f);
            GroundRune.Pulse(pos + Vector3.down * 0.93f, RuneJade, 0.6f, 3.6f, 0.45f, 4f);
        }

        private void ReceivePlayerLanded(PlayerLandedEvent value) => HandleLanded(value.Position, value.Strength);

        private void HandleLanded(Vector3 pos, float strength)
        {
            if (strength < 0.15f) return;
            ParticleEffects.Burst("LandingDust", new Vector3(transform.position.x, transform.position.y - 0.95f, transform.position.z),
                Mathf.RoundToInt(Mathf.Lerp(6f, 26f, strength)));
            // Only a real impact earns a shockwave; everyday hops stay quiet.
            if (strength > 0.6f) GroundRune.Pulse(Feet, RuneDust * strength, 0.8f, 3.2f, 0.4f, 5f);
        }

        private void ReceiveMachinePlaced(MachinePlacedEvent value) => HandleMachinePlaced(value.Machine, value.Position, value.Rotation);

        private void HandleMachinePlaced(MachineData machine, Vector3 position, Quaternion rotation)
        {
            GroundRune.Pulse(position, RuneJade, 1f, 4.5f, 0.6f, 3f);
            ParticleEffects.Burst("Sparkle", position + Vector3.up * 0.5f);
        }
        private void ReceivePlayerFootstep(PlayerFootstepEvent value) => HandleFootstep(value.Position);

        private void HandleFootstep(Vector3 pos)
        {
            if (_rb == null) return;
            float speed = new Vector2(_rb.linearVelocity.x, _rb.linearVelocity.z).magnitude;
            if (speed < 3.5f || Time.time - _lastDust < 0.12f) return;
            _lastDust = Time.time;
            ParticleEffects.Burst("SprintDust", new Vector3(transform.position.x, transform.position.y - 0.95f, transform.position.z), 3);
        }
        private void ReceiveRealmBreakthrough(RealmBreakthroughEvent value) => HandleBreakthrough(value.Success, value.RealmName);

        private void HandleBreakthrough(bool success, string realm)
        {
            if (success)
            {
                StartCoroutine(BreakthroughSequence());
            }
            else
            {
                GroundRune.Pulse(Feet, RuneFail, 1f, 5f, 0.8f, 2f);
            }
        }

        private IEnumerator BreakthroughSequence()
        {
            // Gather during the crouch, then release with the authored arm extension.
            GroundRune.Pulse(Feet, RuneJade * .65f, 2.7f, .7f, .7f, .6f);
            yield return new WaitForSeconds(.7f);
            var health = GetComponent<HealthSystem>();
            if (health != null && health.IsDead) yield break;
            ParticleEffects.Burst("BreakthroughBurst", transform.position, 54);
            GroundRune.Pulse(Feet, RuneGold, 1.1f, 7f, 1.1f, .8f);
            GroundRune.Pulse(Feet, RuneJade * .65f, .7f, 4.2f, .8f, 1f);
        }
        private void ReceivePlayerAttackHit(PlayerAttackHitEvent value) => HandleAttackHit(value.Point, value.Hits);

        private void HandleAttackHit(Vector3 point, int hits) { if (hits > 0) ParticleEffects.Burst("HitSpark", point); }
        private void ReceivePlayerDamaged(PlayerDamagedEvent value) => HandleDamaged(value.Damage, value.SourcePosition);

        private void HandleDamaged(float damage, Vector3 source) =>
            ParticleEffects.Burst("HurtBurst", transform.position + Vector3.up * 0.3f);
        private void ReceivePillConsumed(PillConsumedEvent value) => HandlePill(value.Pill);

        private void HandlePill(PillData pill)
        {
            ParticleEffects.Burst("Sparkle", transform.position + Vector3.up * 0.6f);
            GroundRune.Pulse(Feet, RuneGold * 0.6f, 0.6f, 2.4f, 0.6f, 3f);
        }
        private void ReceiveCraftingCompleted(CraftingCompletedEvent value) => HandleCrafted(value.Recipe);

        private void HandleCrafted(RecipeData recipe) =>
            ParticleEffects.Burst("Sparkle", transform.position + transform.forward * 0.6f + Vector3.up * 0.3f);
        private void ReceiveEnemyDamaged(EnemyDamagedEvent value) =>
            HandleEnemyDamaged(value.Enemy.Resolve<UnityEngine.MonoBehaviour>(), value.Damage);

        private void HandleEnemyDamaged(MonoBehaviour enemy, float damage)
        {
            if (enemy != null) ParticleEffects.Burst("HitSpark", enemy.transform.position + Vector3.up * 0.9f, 10);
        }
    }
}
