using UnityEngine;

namespace CultivationGame.Core
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class WaterBuoyancy : MonoBehaviour
    {
        [UnityEngine.Serialization.FormerlySerializedAs("floatDepth")]
        [SerializeField] private float _floatDepth = .3f;
        public float floatDepth { get => _floatDepth; set => _floatDepth = value; }
        [UnityEngine.Serialization.FormerlySerializedAs("strength")]
        [SerializeField] private float _strength = 25f;
        public float strength { get => _strength; set => _strength = value; }
        [UnityEngine.Serialization.FormerlySerializedAs("waterDrag")]
        [SerializeField] private float _waterDrag = 3f;
        public float waterDrag { get => _waterDrag; set => _waterDrag = value; }
        Rigidbody body;
        void Awake() => body = GetComponent<Rigidbody>();
        void FixedUpdate()
        {
            var p = body.worldCenterOfMass;
            if (!WaterVolume.TryGetSurface(p - Vector3.up * floatDepth, out float height)) return;
            float submerged = Mathf.Clamp01((height - p.y + floatDepth) / Mathf.Max(.01f, floatDepth * 2));
            body.AddForce(Vector3.up * strength * submerged - body.linearVelocity * (waterDrag * submerged), ForceMode.Acceleration);
            body.AddTorque(-body.angularVelocity * waterDrag * submerged, ForceMode.Acceleration);
        }
    }
}
