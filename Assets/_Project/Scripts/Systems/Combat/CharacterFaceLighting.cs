using UnityEngine;

namespace CultivationGame.Systems
{
    /// <summary>Updates the anime face light frame after animation and secondary motion.</summary>
    [DefaultExecutionOrder(400)]
    [RequireComponent(typeof(Animator))]
    public sealed class CharacterFaceLighting : MonoBehaviour
    {
        private Transform head;
        private SkinnedMeshRenderer[] skins;
        private Vector3 localForward, localRight;
        private MaterialPropertyBlock properties;
        private static readonly int Forward = Shader.PropertyToID("_FaceForward");
        private static readonly int Right = Shader.PropertyToID("_FaceRight");

        private void Awake()
        {
            properties = new MaterialPropertyBlock();
            var animator = GetComponent<Animator>();
            if (!animator.isHuman || animator.avatar == null || !animator.avatar.isValid) return;
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (head == null || skins.Length == 0) return;
            // The calibrated Blender model faces local -Y; its imported renderer
            // uses that same axis even though the Avatar has Unity bone axes.
            var forward = -skins[0].transform.up;
            forward.y = 0;
            if (forward.sqrMagnitude < .01f) forward = transform.forward;
            forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            localForward = Quaternion.Inverse(head.rotation) * forward;
            localRight = Quaternion.Inverse(head.rotation) * right;
            Refresh();
        }

        private void LateUpdate() => Refresh();

        public void Refresh()
        {
            if (head == null || skins == null) return;
            var forward = head.rotation * localForward;
            var right = head.rotation * localRight;
            foreach (var skin in skins)
            {
                if (skin == null) continue;
                // Keep combat tint, mining glow and other renderer overrides.
                skin.GetPropertyBlock(properties);
                properties.SetVector(Forward, forward);
                properties.SetVector(Right, right);
                skin.SetPropertyBlock(properties);
            }
        }
    }
}
