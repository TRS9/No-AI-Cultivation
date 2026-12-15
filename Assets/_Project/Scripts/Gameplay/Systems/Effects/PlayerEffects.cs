using UnityEngine;
using System.Collections;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Systems
{
    /// <summary>
    /// Player-centred visual feedback: meditation motes, Qi Leap ring, landing and
    /// sprint dust, breakthrough burst, pill and crafting sparkles, hit sparks and
    /// hurt flashes. Attach to the player root.
    /// </summary>
    public class PlayerEffects : MonoBehaviour
    {
        private ParticleSystem _meditation, _leap, _landing, _dust, _breakthrough, _sparkle, _hitSpark, _hurt;
        private GroundRune _meditationRune;
        private Rigidbody _rb;
        private CapsuleCollider _capsule;
        private float _lastDust;

        // HDR tints for ground runes (additive, so values above 1 bloom).
        private static readonly Color RuneJade = new Color(0.35f, 1.5f, 0.95f);
        private static readonly Color RuneGold = new Color(1.8f, 1.35f, 0.55f);
        private static readonly Color RuneDust = new Color(0.8f, 0.7f, 0.5f);
        private static readonly Color RuneFail = new Color(1.3f, 0.3f, 0.22f);

        private Vector3 Feet => _capsule != null ? new Vector3(_capsule.bounds.center.x, _capsule.bounds.min.y, _capsule.bounds.center.z) : transform.position;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _capsule = GetComponent<CapsuleCollider>();
            // A circle of qi gathers under the cultivator while meditating.
            _meditationRune = GroundRune.Create("MeditationRune", transform, Feet, RuneJade, 2.7f);
            var jade = new Color(0.45f, 1f, 0.7f, 0.9f);
            var gold = new Color(1f, 0.85f, 0.45f, 0.9f);
            _meditation = EffectFactory.Create(transform, Vector3.zero, new EffectFactory.Spec
            {
                name = "MeditationMotes", colorA = jade, colorB = new Color(0.7f, 1f, 0.85f, 0.8f), lifetime = 2.4f,
                speedMin = 0.18f, speedMax = 0.38f, sizeMin = 0.025f, sizeMax = 0.065f, gravity = -0.012f, radius = 0.7f,
                coneAngle = 6f, rate = 9f, maxParticles = 36, loop = true, worldSpace = true, upward = true
            });
            _meditation.transform.localPosition = new Vector3(0f, -0.9f, 0f);
            _leap = EffectFactory.Create(transform, new Vector3(0f, -0.9f, 0f), new EffectFactory.Spec
            {
                name = "QiLeapRing", colorA = jade, colorB = Color.white, lifetime = 0.5f, speedMin = 3f, speedMax = 4.5f,
                sizeMin = 0.12f, sizeMax = 0.25f, gravity = 0.4f, radius = 0.25f, burst = 26, maxParticles = 40, worldSpace = true
            });
            _landing = EffectFactory.Create(transform, new Vector3(0f, -0.95f, 0f), new EffectFactory.Spec
            {
                name = "LandingDust", colorA = new Color(0.75f, 0.7f, 0.6f, 0.6f), colorB = new Color(0.9f, 0.85f, 0.75f, 0.4f),
                lifetime = 0.7f, speedMin = 1f, speedMax = 2.5f, sizeMin = 0.2f, sizeMax = 0.45f, gravity = 0.15f, radius = 0.35f,
                burst = 14, maxParticles = 40, worldSpace = true
            });
            _dust = EffectFactory.Create(transform, new Vector3(0f, -0.95f, 0f), new EffectFactory.Spec
            {
                name = "SprintDust", colorA = new Color(0.75f, 0.7f, 0.6f, 0.4f), colorB = new Color(0.9f, 0.85f, 0.75f, 0.25f),
                lifetime = 0.5f, speedMin = 0.3f, speedMax = 0.8f, sizeMin = 0.12f, sizeMax = 0.25f, gravity = 0.05f, radius = 0.2f,
                burst = 3, maxParticles = 30, worldSpace = true
            });
            _breakthrough = EffectFactory.Create(transform, Vector3.zero, new EffectFactory.Spec
            {
                name = "BreakthroughBurst", colorA = gold, colorB = jade, lifetime = 1.6f, speedMin = 2f, speedMax = 7f,
                sizeMin = 0.15f, sizeMax = 0.4f, gravity = -0.1f, radius = 0.5f, burst = 90, maxParticles = 120, worldSpace = true
            });
            _sparkle = EffectFactory.Create(transform, new Vector3(0f, 0.4f, 0.5f), new EffectFactory.Spec
            {
                name = "Sparkle", colorA = gold, colorB = Color.white, lifetime = 0.9f, speedMin = 0.4f, speedMax = 1.4f,
                sizeMin = 0.06f, sizeMax = 0.14f, gravity = -0.2f, radius = 0.3f, burst = 18, maxParticles = 40, worldSpace = true
            });
            _hitSpark = EffectFactory.Create(transform, Vector3.zero, new EffectFactory.Spec
            {
                name = "HitSpark", colorA = new Color(1f, 0.9f, 0.5f), colorB = new Color(1f, 0.55f, 0.2f), lifetime = 0.35f,
                speedMin = 3f, speedMax = 6f, sizeMin = 0.06f, sizeMax = 0.16f, gravity = 0.6f, radius = 0.1f, burst = 16, maxParticles = 40, worldSpace = true
            });
            _hurt = EffectFactory.Create(transform, Vector3.zero, new EffectFactory.Spec
            {
                name = "HurtBurst", colorA = new Color(1f, 0.25f, 0.2f), colorB = new Color(0.8f, 0.1f, 0.1f), lifetime = 0.5f,
                speedMin = 1.5f, speedMax = 3f, sizeMin = 0.1f, sizeMax = 0.22f, gravity = 0.3f, radius = 0.35f, burst = 14, maxParticles = 40, worldSpace = true
            });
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
            if (_meditation != null) _meditation.Stop();
            StopAllCoroutines();
        }

        private void ReceiveMeditationToggled(MeditationToggledEvent value) => HandleMeditation(value.IsMeditating);

        private void HandleMeditation(bool on)
        {
            if (on) _meditation.Play(); else _meditation.Stop();
            if (_meditationRune != null) _meditationRune.SetHeld(on);
        }

        private void ReceiveQiLeap(QiLeapEvent value) => HandleLeap(value.Position);

        private void HandleLeap(Vector3 pos)
        {
            EffectFactory.Burst(_leap, pos + Vector3.down * 0.9f);
            GroundRune.Pulse(pos + Vector3.down * 0.93f, RuneJade, 0.6f, 3.6f, 0.45f, 4f);
        }

        private void ReceivePlayerLanded(PlayerLandedEvent value) => HandleLanded(value.Position, value.Strength);

        private void HandleLanded(Vector3 pos, float strength)
        {
            if (strength < 0.15f) return;
            EffectFactory.Burst(_landing, new Vector3(transform.position.x, transform.position.y - 0.95f, transform.position.z), Mathf.RoundToInt(Mathf.Lerp(6f, 26f, strength)));
            // Only a real impact earns a shockwave; everyday hops stay quiet.
            if (strength > 0.6f) GroundRune.Pulse(Feet, RuneDust * strength, 0.8f, 3.2f, 0.4f, 5f);
        }

        private void ReceiveMachinePlaced(MachinePlacedEvent value) => HandleMachinePlaced(value.Machine, value.Position, value.Rotation);

        private void HandleMachinePlaced(MachineData machine, Vector3 position, Quaternion rotation)
        {
            GroundRune.Pulse(position, RuneJade, 1f, 4.5f, 0.6f, 3f);
            EffectFactory.Burst(_sparkle, position + Vector3.up * 0.5f);
        }
        private void ReceivePlayerFootstep(PlayerFootstepEvent value) => HandleFootstep(value.Position);

        private void HandleFootstep(Vector3 pos)
        {
            if (_rb == null) return;
            float speed = new Vector2(_rb.linearVelocity.x, _rb.linearVelocity.z).magnitude;
            if (speed < 3.5f || Time.time - _lastDust < 0.12f) return;
            _lastDust = Time.time;
            EffectFactory.Burst(_dust, new Vector3(transform.position.x, transform.position.y - 0.95f, transform.position.z), 3);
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
            EffectFactory.Burst(_breakthrough, transform.position, 54);
            GroundRune.Pulse(Feet, RuneGold, 1.1f, 7f, 1.1f, .8f);
            GroundRune.Pulse(Feet, RuneJade * .65f, .7f, 4.2f, .8f, 1f);
        }
        private void ReceivePlayerAttackHit(PlayerAttackHitEvent value) => HandleAttackHit(value.Point, value.Hits);

        private void HandleAttackHit(Vector3 point, int hits) { if (hits > 0) EffectFactory.Burst(_hitSpark, point); }
        private void ReceivePlayerDamaged(PlayerDamagedEvent value) => HandleDamaged(value.Damage, value.SourcePosition);

        private void HandleDamaged(float damage, Vector3 source) => EffectFactory.Burst(_hurt, transform.position + Vector3.up * 0.3f);
        private void ReceivePillConsumed(PillConsumedEvent value) => HandlePill(value.Pill);

        private void HandlePill(PillData pill)
        {
            EffectFactory.Burst(_sparkle, transform.position + Vector3.up * 0.6f);
            GroundRune.Pulse(Feet, RuneGold * 0.6f, 0.6f, 2.4f, 0.6f, 3f);
        }
        private void ReceiveCraftingCompleted(CraftingCompletedEvent value) => HandleCrafted(value.Recipe);

        private void HandleCrafted(RecipeData recipe) => EffectFactory.Burst(_sparkle, transform.position + transform.forward * 0.6f + Vector3.up * 0.3f);
        private void ReceiveEnemyDamaged(EnemyDamagedEvent value) => HandleEnemyDamaged(value.Enemy.Resolve<UnityEngine.MonoBehaviour>(), value.Damage);

        private void HandleEnemyDamaged(MonoBehaviour enemy, float damage)
        {
            if (enemy != null) EffectFactory.Burst(_hitSpark, enemy.transform.position + Vector3.up * 0.9f, 10);
        }
    }
}
