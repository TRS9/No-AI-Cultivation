using System.Collections;
using System.Linq;
using UnityEngine;
using CultivationGame.Core;

namespace CultivationGame.Systems
{
    /// <summary>
    /// Combat feedback shared by rigged characters and articulated creatures.
    /// Retains procedural movement for visuals without a humanoid Animator.
    /// </summary>
    public class EnemyVisual : MonoBehaviour
    {
        [SerializeField] private Transform body;
        [SerializeField] private Transform weapon;
        [SerializeField] private Color telegraphColor = new Color(1f, 0.25f, 0.15f);
        [SerializeField] private Color hurtColor = new Color(1f, 1f, 1f);

        private EnemyAI _ai;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _block;
        private Color[][] _baseColors, _baseEmission;
        private Vector3 _bodyBasePos;
        private Quaternion _bodyBaseRot;
        private Vector3 _weaponBaseEuler;
        private float _telegraph;      // 0..1 progress of the wind-up
        private float _telegraphDuration;
        private float _lunge;          // 0..1 strike lunge
        private float _hurtFlash;
        private bool _dead;
        private Animator _authoredAnimator;
        private ParticleSystem _strikeBurst, _deathBurst;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        // Read by the EnemySurface shader: 0 solid, 1 fully burned away. Ignored by other shaders.
        private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
        private const float MaterializeSeconds = 0.9f;
        private float _materialize = 1f;

        private void Awake()
        {
            _ai = GetComponent<EnemyAI>();
            if (body == null) body = transform.childCount > 0 ? transform.GetChild(0) : transform;
            _renderers = body.GetComponentsInChildren<Renderer>();
            _block = new MaterialPropertyBlock();
            CacheMaterialColors();
            _bodyBasePos = body.localPosition;
            _bodyBaseRot = body.localRotation;
            if (weapon != null) _weaponBaseEuler = weapon.localEulerAngles;

            _strikeBurst = EffectFactory.Create(transform, new Vector3(0f, 1f, 0.8f), new EffectFactory.Spec
            {
                name = "StrikeBurst", colorA = telegraphColor, colorB = new Color(1f, 0.7f, 0.4f), lifetime = 0.35f,
                speedMin = 2f, speedMax = 4f, sizeMin = 0.08f, sizeMax = 0.2f, gravity = 0.2f, radius = 0.2f, burst = 14, maxParticles = 30, worldSpace = true
            });
            _deathBurst = EffectFactory.Create(transform, new Vector3(0f, 0.8f, 0f), new EffectFactory.Spec
            {
                name = "DeathBurst", colorA = new Color(0.5f, 0.3f, 0.6f), colorB = new Color(0.9f, 0.85f, 1f), lifetime = 1.4f,
                speedMin = 0.8f, speedMax = 2.5f, sizeMin = 0.1f, sizeMax = 0.3f, gravity = -0.15f, radius = 0.6f, burst = 40, maxParticles = 60, worldSpace = true
            });
        }

        private void OnEnable()
        {
            if (_ai == null) return;
            _ai.OnTelegraph += HandleTelegraph;
            _ai.OnStrike += HandleStrike;
            _ai.OnHurt += HandleHurt;
            _ai.OnDeath += HandleDeath;
        }

        private void Start()
        {
            // Authored variants are installed after the spawner assigns enemy data.
            _authoredAnimator = body.GetComponentInChildren<Animator>();
            _renderers = body.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
            CacheMaterialColors();
            // Enemies condense out of spirit motes rather than popping into existence.
            _materialize = 1f;
            EffectFactory.Burst(_deathBurst, transform.position + Vector3.up * 0.8f, 18);
        }

        private void CacheMaterialColors()
        {
            _baseColors = _renderers.Select(r => r.sharedMaterials.Select(m => m && m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white).ToArray()).ToArray();
            _baseEmission = _renderers.Select(r => r.sharedMaterials.Select(m => m && m.HasProperty(EmissionId) ? m.GetColor(EmissionId) : Color.black).ToArray()).ToArray();
        }

        private void OnDisable()
        {
            if (_ai == null) return;
            _ai.OnTelegraph -= HandleTelegraph;
            _ai.OnStrike -= HandleStrike;
            _ai.OnHurt -= HandleHurt;
            _ai.OnDeath -= HandleDeath;
        }

        private void HandleTelegraph(float seconds) { _telegraphDuration = Mathf.Max(0.05f, seconds); _telegraph = 0.001f; }
        private void HandleStrike(bool hit)
        {
            _telegraph = 0f;
            _lunge = 1f;
            EffectFactory.Burst(_strikeBurst, transform.position + transform.forward * 0.9f + Vector3.up);
        }
        private void HandleHurt(float dmg) { _hurtFlash = 1f; }
        private void HandleDeath()
        {
            _dead = true;
            EffectFactory.Burst(_deathBurst, transform.position + Vector3.up * 0.8f);
            StartCoroutine(DeathRoutine());
        }

        private void Update()
        {
            if (_dead) return;
            float bob = 0f, lean = 0f, yaw = 0f;
            bool moving = _ai != null && (_ai.CurrentState == EnemyState.Chase || _ai.CurrentState == EnemyState.Patrol || _ai.CurrentState == EnemyState.Return);
            if (moving) bob = Mathf.Abs(Mathf.Sin(Time.time * 9f)) * 0.06f;

            if (_telegraph > 0f)
            {
                _telegraph = Mathf.Min(1f, _telegraph + Time.deltaTime / _telegraphDuration);
                // Rear back and raise the weapon — the tell.
                lean = -18f * Mathf.SmoothStep(0f, 1f, _telegraph);
                yaw = 25f * _telegraph;
            }
            if (_lunge > 0f)
            {
                _lunge = Mathf.Max(0f, _lunge - Time.deltaTime * 4.5f);
                lean = 28f * Mathf.Sin(_lunge * Mathf.PI);
            }
            if (_hurtFlash > 0f) _hurtFlash = Mathf.Max(0f, _hurtFlash - Time.deltaTime * 6f);

            Vector3 offset = new Vector3(0f, bob, _lunge > 0f ? 0.45f * Mathf.Sin(_lunge * Mathf.PI) : 0f);
            if (_hurtFlash > 0f) offset.z -= 0.15f * _hurtFlash;
            if (_authoredAnimator == null)
            {
                body.localPosition = _bodyBasePos + offset;
                body.localRotation = _bodyBaseRot * Quaternion.Euler(lean, 0f, 0f);
            }
            if (weapon != null && _authoredAnimator == null)
                weapon.localRotation = Quaternion.Euler(_weaponBaseEuler + new Vector3(-90f * _telegraph + 60f * (_lunge > 0f ? Mathf.Sin(_lunge * Mathf.PI) : 0f), yaw, 0f));

            // Tint: red pulse grows through the wind-up, white flash when hurt.
            float pulse = _telegraph > 0f ? (0.35f + 0.65f * _telegraph) * (0.7f + 0.3f * Mathf.Sin(Time.time * 30f * _telegraph)) : 0f;
            if (_materialize > 0f) _materialize = Mathf.Max(0f, _materialize - Time.deltaTime / MaterializeSeconds);
            float dissolve = Mathf.SmoothStep(0f, 1f, _materialize);
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null) continue;
                for (int slot = 0; slot < _baseColors[i].Length; slot++)
                {
                Color c = Color.Lerp(_baseColors[i][slot], telegraphColor, pulse);
                c = Color.Lerp(c, hurtColor, _hurtFlash * 0.85f);
                Color emission = _baseEmission[i][slot] + telegraphColor * (pulse * 1.5f) + hurtColor * (_hurtFlash * 0.8f);
                _renderers[i].GetPropertyBlock(_block, slot);
                _block.SetColor(BaseColorId, c);
                _block.SetColor(EmissionId, emission);
                _block.SetFloat(DissolveId, dissolve);
                _renderers[i].SetPropertyBlock(_block, slot);
                }
            }
        }

        private IEnumerator DeathRoutine()
        {
            float t = 0f;
            Vector3 start = body.localPosition;
            Quaternion rot = body.localRotation;
            while (t < 2.2f)
            {
                t += Time.deltaTime;
                float fall = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.6f));
                float sink = Mathf.Clamp01((t - 0.9f) / 1.3f);
                // The body burns away from glowing edges; the old deep sink is kept only as
                // a slight settle, since the dissolve now does the disappearing.
                float dissolve = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.35f) / 1.5f));
                if (_authoredAnimator == null) body.localRotation = rot * Quaternion.Euler(-85f * fall, 0f, 0f);
                body.localPosition = start + Vector3.down * (0.2f * fall + 0.35f * sink);
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_renderers[i] == null) continue;
                    for (int slot = 0; slot < _baseColors[i].Length; slot++)
                    {
                    _renderers[i].GetPropertyBlock(_block, slot);
                    _block.SetColor(BaseColorId, Color.Lerp(_baseColors[i][slot], new Color(0.25f, 0.2f, 0.3f), sink * 0.5f));
                    _block.SetColor(EmissionId, Color.black);
                    _block.SetFloat(DissolveId, dissolve);
                    _renderers[i].SetPropertyBlock(_block, slot);
                    }
                }
                yield return null;
            }
        }
    }
}
