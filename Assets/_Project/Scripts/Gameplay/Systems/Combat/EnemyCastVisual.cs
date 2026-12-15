using CultivationGame.Core;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;

namespace CultivationGame.Systems
{
    /// <summary>Bind the authored outfit after spawn and time attacks to the AI's telegraph.</summary>
    [DefaultExecutionOrder(-200)]
    public sealed class EnemyCastVisual : MonoBehaviour
    {
        [FormerlySerializedAs("guardVisual"), SerializeField] private GameObject _guardVisual;
        [FormerlySerializedAs("casterVisual"), SerializeField] private GameObject _casterVisual;
        [FormerlySerializedAs("wolfVisual"), SerializeField] private GameObject _wolfVisual;
        [FormerlySerializedAs("serpentVisual"), SerializeField] private GameObject _serpentVisual;

        private static readonly int SpeedId = Animator.StringToHash("MoveSpeed");
        private static readonly int Attack = Animator.StringToHash("Attack");
        private static readonly int HurtPose = Animator.StringToHash("Hurt");
        private static readonly int DeathPose = Animator.StringToHash("Death");
        private static readonly int Locomotion = Animator.StringToHash("Locomotion");

        private EnemyAI _ai;
        private Animator _animator;
        private NavMeshAgent _agent;
        private int _state;
        private float _windupStart;
        private float _hurtUntil;
        private bool _dead;
        private Vector3 _previousPosition;

        private void Awake()
        {
            _ai = GetComponent<EnemyAI>();
            _agent = GetComponent<NavMeshAgent>();
        }

        private void OnEnable()
        {
            _previousPosition = transform.position;
            if (!_ai) return;
            _ai.OnTelegraph += Telegraph;
            _ai.OnStrike += Strike;
            _ai.OnHurt += Hurt;
            _ai.OnDeath += Death;
        }

        private void OnDisable()
        {
            if (!_ai) return;
            _ai.OnTelegraph -= Telegraph;
            _ai.OnStrike -= Strike;
            _ai.OnHurt -= Hurt;
            _ai.OnDeath -= Death;
        }

        private GameObject Outfit()
        {
            if (!_ai || !_ai.enemyData) return _guardVisual;
            string id = _ai.enemyData.name;
            if (id == "StoneSerpent" && _serpentVisual) return _serpentVisual;
            if ((id == "AshWolf" || id.StartsWith("SpiritBeast")) && _wolfVisual) return _wolfVisual;
            return _ai.enemyData.archetype == EnemyArchetype.Ranged ? _casterVisual : _guardVisual;
        }

        private void Start()
        {
            var prefab = Outfit();
            if (!prefab) return;
            var body = transform.Find("Body");
            var visual = Instantiate(prefab, body ? body : transform, false);
            visual.name = "AuthoredCharacter";
            _animator = visual.GetComponentInChildren<Animator>();
            if (_animator)
            {
                _animator.applyRootMotion = false;
                _animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
            if (_ai && _ai.enemyData && _ai.enemyData.name == "RealmBoss")
                visual.transform.localScale = Vector3.one * 1.1f;
        }

        private void Change(int next, float fade, bool restart = false)
        {
            if (!_animator || (_state == next && !restart)) return;
            _state = next;
            _animator.speed = 1;
            _animator.CrossFadeInFixedTime(next, fade, 0, 0);
        }

        private void Telegraph(float duration)
        {
            _windupStart = Time.time;
            Change(Attack, .1f, true);
        }

        private void Strike(bool hit)
        {
            if (!_animator || _dead) return;
            _state = Attack;
            _animator.speed = 1;
            _animator.Play(Attack, 0, .42f);
        }

        private void Hurt(float damage)
        {
            if (_dead) return;
            _hurtUntil = Time.time + .28f;
            Change(HurtPose, .05f, true);
        }

        private void Death()
        {
            _dead = true;
            Change(DeathPose, .08f);
        }

        private void Update()
        {
            float speed = Time.deltaTime > 0 ? (transform.position - _previousPosition).magnitude / Time.deltaTime : 0;
            _previousPosition = transform.position;
            if (!_animator || _dead || Time.time < _hurtUntil) return;
            if (_ai && _ai.CurrentAttackPhase == EnemyAI.AttackPhase.Windup)
            {
                float duration = _ai.enemyData ? _ai.enemyData.windupTime : .55f;
                float progress = Mathf.Clamp01((Time.time - _windupStart) / Mathf.Max(.05f, duration));
                _animator.speed = 0;
                _animator.Play(Attack, 0, Mathf.Lerp(.02f, .40f, progress));
                return;
            }

            if (_ai && _ai.CurrentAttackPhase is EnemyAI.AttackPhase.Strike or EnemyAI.AttackPhase.Recover)
            {
                _animator.speed = 1;
                return;
            }

            Change(Locomotion, .12f);
            if (_agent && _agent.enabled && _agent.isOnNavMesh) speed = _agent.velocity.magnitude;
            _animator.SetFloat(SpeedId, speed, .12f, Time.deltaTime);
        }
    }
}
