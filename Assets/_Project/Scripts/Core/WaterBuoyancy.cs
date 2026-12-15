using UnityEngine;

namespace CultivationGame.Core
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class WaterBuoyancy : MonoBehaviour
    {
        public float floatDepth = .3f;
        public float strength = 25f;
        public float waterDrag = 3f;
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
