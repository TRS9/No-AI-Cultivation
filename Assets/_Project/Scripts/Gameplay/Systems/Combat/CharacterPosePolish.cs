using CultivationGame.Core;
using System.Collections.Generic;
using UnityEngine;

namespace CultivationGame.Systems
{
    /// <summary>Small additive locomotion reactions and asymmetrically timed blinks, after the authored animation.</summary>
    [DefaultExecutionOrder(250)]
    [RequireComponent(typeof(Animator))]
    public sealed class CharacterPosePolish : MonoBehaviour
    {
        private Animator animator;
        private Transform chest, neck;
        private Quaternion chestPose, neckPose;
        private bool applied;
        private CultivationGame.Player.PlayerCombatController combat;
        private float breathingPhase, windup, recoil;
        private uint blinkSeed;

        float NextBlink()
        {
            blinkSeed = unchecked(1664525u * blinkSeed + 1013904223u);
            return Time.time + 2.8f + 3f * (blinkSeed & 65535) / 65535f;
        }
        private Vector3 previousPosition, previousVelocity;
        private Quaternion previousRotation;
        private Vector2 lean, leanVelocity;
        private float blinkAt, blinkStart = -100;
        private readonly List<(SkinnedMeshRenderer renderer, int index)> eyes = new List<(SkinnedMeshRenderer, int)>();
        public float BlinkWeight { get; private set; }
        public float LeanDegrees => lean.magnitude;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            combat = GetComponentInParent<CultivationGame.Player.PlayerCombatController>();
            blinkSeed = unchecked((uint)GetInstanceID());
            breathingPhase = (blinkSeed % 100) * .0628f;
            if (animator.isHuman && animator.avatar != null && animator.avatar.isValid)
            {
                chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            }
            foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.sharedMesh == null) continue;
                int index = skin.sharedMesh.GetBlendShapeIndex("Blink");
                if (index < 0)
                    for (int i = 0; i < skin.sharedMesh.blendShapeCount; i++)
                        if (skin.sharedMesh.GetBlendShapeName(i).EndsWith(".Blink")) { index = i; break; }
                if (index >= 0) eyes.Add((skin, index));
            }
            ResetPose();
        }

        private void OnEnable()
        {
            ResetPose();
            if (combat) EventBus<PlayerDamagedEvent>.Subscribe(ReceivePlayerDamaged);
        }
        private void ReceivePlayerDamaged(PlayerDamagedEvent value) => Flinch(value.Damage, value.SourcePosition);

        private void Flinch(float damage, Vector3 source) => recoil = Mathf.Clamp(damage * .65f, 3, 10);
        private void OnDisable() { EventBus<PlayerDamagedEvent>.Unsubscribe(ReceivePlayerDamaged); Restore(); foreach (var eye in eyes) if (eye.renderer != null) eye.renderer.SetBlendShapeWeight(eye.index, 0); }
        private void Update() => Restore();

        private void ResetPose()
        {
            previousPosition = transform.position; previousRotation = transform.rotation;
            previousVelocity = Vector3.zero; lean = leanVelocity = Vector2.zero;
            blinkAt = NextBlink(); blinkStart = -100;
        }

        private void Restore()
        {
            if (!applied) return;
            if (chest != null) chest.localRotation = chestPose;
            if (neck != null) neck.localRotation = neckPose;
            applied = false;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0 || animator == null || !animator.enabled) return;
            recoil = Mathf.MoveTowards(recoil, 0, dt * 50);
            windup = Mathf.MoveTowards(windup, combat ? combat.ChargeProgress : 0, dt * 7);
            Vector3 displacement = transform.position - previousPosition;
            if (displacement.sqrMagnitude > 4 || dt > .2f) { ResetPose(); return; }
            Vector3 velocity = displacement / dt;
            Vector3 acceleration = (velocity - previousVelocity) / dt;
            float turn = Mathf.DeltaAngle(previousRotation.eulerAngles.y, transform.eulerAngles.y) / dt;
            previousPosition = transform.position; previousRotation = transform.rotation; previousVelocity = velocity;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            bool locomotion = state.IsName("Movement") || state.IsName("Locomotion");
            bool upperAction = animator.layerCount > 1 && animator.GetLayerWeight(1) > .05f;
            Vector3 local = Quaternion.Inverse(Quaternion.Euler(0, transform.eulerAngles.y, 0)) * acceleration;
            float travel = velocity.magnitude;
            Vector2 target = locomotion && !upperAction ? new Vector2(Mathf.Lerp(0, 3, Mathf.InverseLerp(1.8f, 4.8f, travel)) + Mathf.Clamp(local.z * .16f, -3, 3), Mathf.Clamp(-turn * travel * .011f, -6, 6)) : Vector2.zero;
            lean = Vector2.SmoothDamp(lean, target, ref leanVelocity, .16f, 30, dt);
            if (chest != null && neck != null)
            {
                chestPose = chest.localRotation; neckPose = neck.localRotation;
                // Convert world-space correction into each bone's local frame; FBX bones
                // have different axes from Unity's world-up character hierarchy.
                float breath = locomotion && !upperAction ? .95f * Mathf.Sin(Time.time * 2.25f + breathingPhase) * Mathf.Clamp01(1 - travel) : 0;
                Quaternion correction = Quaternion.AngleAxis(lean.x + breath - recoil + 6 * windup, transform.right)
                    * Quaternion.AngleAxis(-18 * windup, Vector3.up)
                    * Quaternion.AngleAxis(lean.y, transform.forward);
                chest.rotation = correction * chest.rotation;
                neck.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(correction), .65f) * neck.rotation;
                applied = true;
            }
            if (Time.time >= blinkAt)
            {
                blinkStart = Time.time;
                blinkAt = NextBlink();
            }
            float t = (Time.time - blinkStart) / .17f;
            BlinkWeight = t < 0 || t > 1 ? 0 : 100 * Mathf.Sin(t * Mathf.PI);
            foreach (var eye in eyes) if (eye.renderer != null) eye.renderer.SetBlendShapeWeight(eye.index, BlinkWeight);
        }
    }
}
