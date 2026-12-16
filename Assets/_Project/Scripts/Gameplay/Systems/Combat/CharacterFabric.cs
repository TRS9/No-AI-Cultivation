using System;
using UnityEngine;

namespace CultivationGame.Systems
{
    /// <summary>Native cloth surfaces, with body capsules updated after skeletal animation.</summary>
    [DefaultExecutionOrder(380)]
    [RequireComponent(typeof(Animator))]
    public sealed class CharacterFabric : MonoBehaviour
    {
        [Serializable] public struct BodyCapsule
        {
            public Transform start, end;
            public CapsuleCollider collider;
            public float radius;
        }
        public Cloth[] surfaces = Array.Empty<Cloth>();
        public BodyCapsule[] bodyCapsules = Array.Empty<BodyCapsule>();
        private Vector3 previousPosition;
        private Quaternion previousRotation;
        private bool initialized;
        public int ActiveSurfaceCount { get; private set; }
        public int ResetCount { get; private set; }

        private void OnEnable() { initialized = false; }
        private void OnDisable()
        {
            foreach (var surface in surfaces) if (surface) surface.enabled = false;
            initialized = false;
        }
        private void LateUpdate()
        {
            UpdateBodyCapsules();
            bool reset = !initialized || (transform.position - previousPosition).sqrMagnitude > 4 ||
                         Quaternion.Angle(transform.rotation, previousRotation) > 100 || Time.deltaTime > .2f;
            previousPosition = transform.position;
            previousRotation = transform.rotation;
            initialized = true;
            var camera = Camera.main;
            bool near = !camera || (camera.transform.position - transform.position).sqrMagnitude < 1600;
            int detail = 0;
            var group = GetComponent<LODGroup>();
            if (camera && group)
            {
                float distance = Mathf.Max(.01f, Vector3.Distance(camera.transform.position, group.transform.TransformPoint(group.localReferencePoint)));
                float height = group.size * QualitySettings.lodBias / (2 * distance * Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad));
                var levels = group.GetLODs();
                while (detail < levels.Length - 1 && height < levels[detail].screenRelativeTransitionHeight) detail++;
            }
            ActiveSurfaceCount = 0;
            for (int i = 0; i < surfaces.Length; i++)
            {
                var surface = surfaces[i];
                if (!surface) continue;
                var skin = surface.GetComponent<SkinnedMeshRenderer>();
                bool active = near && i == detail && skin && skin.enabled && skin.gameObject.activeInHierarchy;
                if (surface.enabled != active) { surface.enabled = active; reset = true; }
                if (!active) continue;
                ActiveSurfaceCount++;
                if (reset) surface.ClearTransformMotion();
            }
            if (reset) ResetCount++;
        }
        public void UpdateBodyCapsules()
        {
            foreach (var body in bodyCapsules)
            {
                if (!body.collider || !body.start || !body.end) continue;
                Vector3 segment = body.end.position - body.start.position;
                body.collider.transform.SetPositionAndRotation((body.start.position + body.end.position) * .5f,
                    Quaternion.FromToRotation(Vector3.up, segment.sqrMagnitude > .000001f ? segment.normalized : Vector3.up));
                float scale = Mathf.Max(.001f, Mathf.Abs(body.collider.transform.lossyScale.y));
                body.collider.radius = body.radius / scale;
                body.collider.height = (segment.magnitude + body.radius * 2) / scale;
            }
        }
    }
}
