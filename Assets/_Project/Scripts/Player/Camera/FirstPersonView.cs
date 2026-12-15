using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CultivationGame.Player
{
    /// <summary>Stable capsule-relative eye camera, independent of animated head motion.</summary>
    public sealed class FirstPersonView
    {
        private readonly Camera _camera;
        private readonly List<(Renderer renderer, ShadowCastingMode shadows)> _hidden = new();
        private Transform _player;
        private CapsuleCollider _capsule;
        private float _yaw, _pitch, _nearClip;
        public bool Active { get; private set; }
        public Quaternion Rotation => Quaternion.Euler(_pitch, _yaw, 0f);
        public Vector3 EyePosition
        {
            get
            {
                if (_player == null) return _camera.transform.position;
                if (_capsule == null) return _player.position + Vector3.up * 1.65f;
                // Read the interpolated player transform, not fixed-step collider bounds.
                Vector3 local = _capsule.center + Vector3.up * (_capsule.height * .5f - .16f);
                return _player.TransformPoint(local);
            }
        }

        public FirstPersonView(Camera camera) => _camera = camera;

        public void Bind(Transform player)
        {
            bool active = Active;
            Deactivate();
            _player = player;
            _capsule = player != null ? player.GetComponent<CapsuleCollider>() : null;
            if (active) Activate(false);
        }

        public void Activate(bool readCameraRotation)
        {
            if (Active || _player == null || _camera == null) return;
            if (readCameraRotation)
                RememberLook(_camera.transform.rotation);
            _nearClip = _camera.nearClipPlane;
            _camera.nearClipPlane = .035f;
            _hidden.Clear();
            foreach (var renderer in _player.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is not MeshRenderer && renderer is not SkinnedMeshRenderer) continue;
                _hidden.Add((renderer, renderer.shadowCastingMode));
                renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
            Active = true;
            ApplyPose();
        }

        public void Look(Vector2 degrees)
        {
            _yaw = Mathf.Repeat(_yaw + degrees.x, 360f);
            _pitch = Mathf.Clamp(_pitch - degrees.y, -80f, 80f);
        }

        public void RememberLook(Quaternion rotation)
        {
            _yaw = rotation.eulerAngles.y;
            _pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, rotation.eulerAngles.x), -80f, 80f);
        }

        public void ApplyPose()
        {
            if (Active && _player != null)
                _camera.transform.SetPositionAndRotation(EyePosition, Rotation);
        }

        public void Deactivate()
        {
            if (!Active) return;
            foreach (var entry in _hidden)
                if (entry.renderer != null) entry.renderer.shadowCastingMode = entry.shadows;
            _hidden.Clear();
            if (_camera != null) _camera.nearClipPlane = _nearClip;
            Active = false;
        }
    }
}
