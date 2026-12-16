using CultivationGame.Core;
using UnityEngine;

namespace CultivationGame.Player
{
    /// <summary>Kinematic upright capsule. All distances are in metres, all queries ignore triggers.</summary>
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class CharacterMotor : MonoBehaviour
    {
        public const float Skin = .02f;
        private const int Iterations = 4;
        private Rigidbody _body;
        private CapsuleCollider _capsule;
        private Transform _support;
        private Vector3 _localAnchor;
        private Vector3 _lastAnchor;
        private readonly Collider[] _overlaps = new Collider[16];
        private float _radius;
        private float _half;
        private Vector3 _offset;
        private const int Solid = PhysicsLayers.WalkableMask | (1 << PhysicsLayers.Enemy);
        public Vector3 Velocity { get; set; }
        public Vector3 GroundNormal { get; private set; } = Vector3.up;
        public float GroundGap { get; private set; }
        public bool OnPlatform => _support != null;

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _capsule = GetComponent<CapsuleCollider>();
            gameObject.layer = PhysicsLayers.Player;
            _body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            _body.useGravity = false;
            _body.isKinematic = true;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        public void ResetMotion()
        {
            Velocity = Vector3.zero;
            // A portal or an older checkpoint may give the floor point instead
            // of the capsule origin. Only lift embedded feet, never snap a jump down.
            if (_capsule && _body && _capsule.enabled)
            {
                float feet = (_capsule.height * .5f - _capsule.center.y) * Mathf.Abs(transform.lossyScale.y);
                if (Physics.Raycast(_body.position + Vector3.up * .25f, Vector3.down, out var surface,
                        feet + .25f, 1 << PhysicsLayers.Terrain, QueryTriggerInteraction.Ignore)
                    && surface.normal.y >= .643f && surface.point.y > _body.position.y - feet + .001f)
                    _body.position = surface.point + Vector3.up * (feet + .002f);
            }
            _support = null;
            GroundNormal = Vector3.up;
        }

        public void BeginStep()
        {
            var scale = transform.lossyScale;
            _radius = _capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            _half = Mathf.Max(_radius, _capsule.height * Mathf.Abs(scale.y) * .5f);
            _offset = _body.rotation * Vector3.Scale(_capsule.center, scale);

            if (_support)
            {
                var delta = _support.TransformPoint(_localAnchor) - _lastAnchor;
                if (delta.sqrMagnitude < 4f) _body.position += delta;
                _support = null;
            }
            // Recover from a teleport or a platform moving into the capsule.
            Vector3 position = _body.position;
            Endpoints(position, out var low, out var high);
            int count = Physics.OverlapCapsuleNonAlloc(low, high, _radius, _overlaps, Solid, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var other = _overlaps[i];
                if (other.attachedRigidbody == _body) continue;
                if (Physics.ComputePenetration(_capsule, position, _body.rotation,
                    other, other.transform.position, other.transform.rotation, out var axis, out float distance))
                    position += axis * (distance + .001f);
            }
            if (position != _body.position) _body.position = position;
        }

        private void Endpoints(Vector3 position, out Vector3 low, out Vector3 high)
        {
            Vector3 axis = Vector3.up * (_half - _radius);
            low = position + _offset - axis;
            high = position + _offset + axis;
        }

        public bool ProbeGround(float snap, float minNormalY)
        {
            GroundNormal = Vector3.up;
            GroundGap = float.PositiveInfinity;
            Endpoints(_body.position, out var low, out _);
            const float lift = .07f;
            float radius = _radius - Skin;
            if (!Physics.SphereCast(low + Vector3.up * lift, radius, Vector3.down, out var hit,
                    lift + Skin * 1.6f + snap, PhysicsLayers.WalkableMask, QueryTriggerInteraction.Ignore)
                || hit.normal.y < minNormalY) return false;

            GroundNormal = hit.normal;
            GroundGap = Mathf.Max(0, hit.distance - lift - Skin / hit.normal.y);
            if (GroundGap > snap + .003f) return false;
            if (GroundGap > .002f)
            {
                _body.position += Vector3.down * GroundGap;
                GroundGap = 0;
            }
            if (hit.rigidbody && hit.rigidbody.isKinematic)
            {
                _support = hit.rigidbody.transform;
                _lastAnchor = _body.position;
                _localAnchor = _support.InverseTransformPoint(_lastAnchor);
            }
            return true;
        }

        public bool CanLift(float amount)
        {
            Endpoints(_body.position, out _, out var high);
            return !Physics.SphereCast(high, _radius - Skin, Vector3.up, out _, amount + Skin,
                Solid, QueryTriggerInteraction.Ignore);
        }

        public void Move(float dt, bool grounded, float minNormalY)
        {
            if ((_body.constraints & RigidbodyConstraints.FreezePosition) == RigidbodyConstraints.FreezePosition) return;
            Vector3 position = _body.position;
            Vector3 delta = Velocity * dt;
            if (delta.y > .001f && !grounded) _support = null;
            for (int i = 0; i < Iterations && delta.sqrMagnitude > .00000001f; i++)
            {
                Endpoints(position, out var low, out var high);
                float distance = delta.magnitude;
                Vector3 direction = delta / distance;
                if (!Physics.CapsuleCast(low, high, _radius - Skin, direction, out var hit,
                        distance + Skin, Solid, QueryTriggerInteraction.Ignore))
                {
                    position += delta;
                    break;
                }
                float advance = Mathf.Clamp(hit.distance - Skin, 0, distance);
                position += direction * advance;
                Vector3 remaining = delta - direction * advance;
                Vector3 normal = hit.normal;
                bool floor = normal.y >= minNormalY;
                if (normal.y > 0 && !floor)
                    normal = new Vector3(normal.x, 0, normal.z).normalized;
                if (Vector3.Dot(remaining, normal) >= -.000001f) break;
                delta = Vector3.ProjectOnPlane(remaining, normal);
                if (floor && !grounded && Velocity.y < 0)
                {
                    // Preserve impact velocity for the landing and fall damage tick.
                    delta = Vector3.zero;
                }
                else if (!floor && Vector3.Dot(Velocity, normal) < 0)
                    Velocity = Vector3.ProjectOnPlane(Velocity, normal);
            }
            _body.MovePosition(position);
        }
    }
}
