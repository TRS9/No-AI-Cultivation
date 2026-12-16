using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Gameplay.Effects;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Combat
{
    /// <summary>
    /// A bolt of Qi thrown by a ranged enemy. Built at runtime from a primitive and the
    /// shared additive material, so a caster archetype needs no authored projectile art.
    ///
    /// Travel is swept rather than sampled: a fast bolt stepped per frame would tunnel
    /// straight through a body between two positions.
    /// </summary>
    public class EnemyProjectile : MonoBehaviour
    {
        private const float Radius = 0.22f;

        private Vector3 _direction;
        private float _speed;
        private float _damage;
        private float _expireAt;
        private GameObject _owner;
        private int _mask;
        private Material _ownedMaterial;

        public static void Launch(Vector3 origin, Vector3 target, float speed, float damage,
            float lifetime, GameObject owner, Color color)
        {
            var dir = target - origin;
            // Preserve elevation: flattening the aim made casters miss on slopes and stairs.
            if (dir.sqrMagnitude < 0.001f) return;
            dir.Normalize();

            var bolt = PoolService.Rent<EnemyProjectile>(CreateBolt, origin);
            bolt.name = "QiBolt";
            bolt._direction = dir;
            bolt._speed = Mathf.Max(1f, speed);
            bolt._damage = Mathf.Max(0f, damage);
            bolt._expireAt = Time.time + Mathf.Max(0.2f, lifetime);
            bolt._owner = owner;

            int terrain = LayerMask.NameToLayer("Terrain");
            bolt._mask = ~((1 << 2) | (1 << CultivationGame.Core.PhysicsLayers.Projectile) | (1 << CultivationGame.Core.PhysicsLayers
                .Pickup));
            if (terrain >= 0) bolt._mask |= 1 << terrain;   // terrain should stop a bolt

            bolt.Paint(color);
        }

        private static GameObject CreateBolt()
        {
            var go = new GameObject("QiBolt", typeof(MeshFilter), typeof(MeshRenderer), typeof(EnemyProjectile));
            go.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            go.transform.localScale = Vector3.one * (Radius * 2f);
            go.layer = PhysicsLayers.Projectile;
            return go;
        }

        private void Retire()
        {
            _owner = null;
            PoolService.Return(gameObject);
        }

        private void Paint(Color color)
        {
            var renderer = GetComponent<Renderer>();
            if (renderer == null) return;
            // The QiBolt graph (hot core, flickering halo) lives in the visual library so it is not
            // stripped from builds; plain Unlit is the fallback.
            var template = VisualLibrary.Current.QiBolt;
            if (template != null)
            {
                if (!_ownedMaterial) _ownedMaterial = new Material(template);
                _ownedMaterial.SetColor(ShaderIds.BaseColor, color * 1.8f); // authored colours are LDR; push into bloom
            }
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) return;
                if (!_ownedMaterial) _ownedMaterial = new Material(shader);
                _ownedMaterial.SetColor(ShaderIds.BaseColor, color);
            }
            renderer.sharedMaterial = _ownedMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // A short fading streak makes the bolt's path readable, so it can be dodged.
            if (!TryGetComponent<TrailRenderer>(out var trail)) trail = gameObject.AddComponent<TrailRenderer>();
            trail.Clear();
            trail.sharedMaterial = ParticleEffects.AdditiveMaterial;
            trail.time = 0.22f;
            trail.startWidth = Radius * 2.2f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.05f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = fade;
        }

        private void OnDestroy()
        {
            if (_ownedMaterial != null) Destroy(_ownedMaterial);
        }

        private void Update()
        {
            if (Time.time >= _expireAt) { Retire(); return; }

            float step = _speed * Time.deltaTime;
            if (Physics.SphereCast(transform.position, Radius, _direction, out RaycastHit hit, step,
                    _mask, QueryTriggerInteraction.Ignore))
            {
                if (!Resolve(hit)) return;   // consumed on impact
            }
            transform.position += _direction * step;
        }

        /// <summary>Returns false when the bolt was consumed and must not keep travelling.</summary>
        private bool Resolve(RaycastHit hit)
        {
            // Never clip the caster on the frame it fires.
            if (_owner != null && hit.collider.transform.IsChildOf(_owner.transform)) return true;

            var damageable = hit.collider.GetComponentInParent<IDamageable>();
            if (damageable != null && !damageable.IsDead)
            {
                // Enemies must not shoot each other; only the player takes a bolt.
                if (hit.collider.GetComponentInParent<EnemyAI>() != null) return true;
                damageable.TakeDamage(_damage, _owner);
            }

            Retire();
            return false;
        }
    }
}
