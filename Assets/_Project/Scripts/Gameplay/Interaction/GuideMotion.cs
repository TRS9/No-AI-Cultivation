using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Player;

namespace CultivationGame.Systems
{
    /// <summary>Layer eye contact, a greeting bow and a speaking gesture over Shen’s idle clip.</summary>
    [DefaultExecutionOrder(320)]
    public sealed class GuideMotion : MonoBehaviour
    {
        Transform head, chest, arm;
        Quaternion headPose, chestPose, armPose;
        float attention, speech, entered, yaw;
        bool talking, applied;

        void Awake()
        {
            var rig = GetComponentInChildren<Animator>();
            if (!rig || !rig.isHuman || !rig.avatar || !rig.avatar.isValid) return;
            head = rig.GetBoneTransform(HumanBodyBones.Head);
            chest = rig.GetBoneTransform(HumanBodyBones.Chest);
            arm = rig.GetBoneTransform(HumanBodyBones.RightUpperArm);
        }

        void OnEnable() => EventBus<DialogueStateChangedEvent>.Subscribe(ReceiveDialogueStateChanged);
        void OnDisable()
        {
            EventBus<DialogueStateChangedEvent>.Unsubscribe(ReceiveDialogueStateChanged);
            talking = false;
            Restore();
        }
        private void ReceiveDialogueStateChanged(DialogueStateChangedEvent value) => Speak(value.IsActive);

        void Speak(bool active)
        {
            talking = active;
            if (active) entered = Time.time;
        }

        void Update() => Restore();
        void Restore()
        {
            if (!applied) return;
            if (head) head.localRotation = headPose;
            if (chest) chest.localRotation = chestPose;
            if (arm) arm.localRotation = armPose;
            applied = false;
        }

        void LateUpdate()
        {
            var player = PlayerPersistence.Current;
            if (!head || !chest || !arm || !player || Time.deltaTime <= 0) return;
            Vector3 offset = player.transform.position - transform.position;
            offset.y = 0;
            float angle = Vector3.SignedAngle(transform.forward, offset, Vector3.up);
            bool nearby = offset.sqrMagnitude < 30 && Mathf.Abs(angle) < 112;
            float dt = Time.deltaTime;
            attention = Mathf.MoveTowards(attention, nearby ? 1 : 0, dt * 3);
            speech = Mathf.MoveTowards(speech, talking && offset.sqrMagnitude < 30 ? 1 : 0, dt * 4);
            if (attention + speech <= 0) return;
            yaw = Mathf.MoveTowards(yaw, Mathf.Clamp(angle,-56,56), dt * 95);
            headPose = head.localRotation;
            chestPose = chest.localRotation;
            armPose = arm.localRotation;
            float elapsed = Time.time - entered;
            float bow = Mathf.Sin(Mathf.PI * Mathf.Clamp01(elapsed / 1.05f)) * speech;
            chest.rotation = Quaternion.AngleAxis(9 * bow, transform.right)
                * Quaternion.AngleAxis(yaw * attention * .32f, Vector3.up) * chest.rotation;
            head.rotation = Quaternion.AngleAxis(6 * bow + speech * 2 * Mathf.Sin(elapsed * 4.7f), transform.right)
                * Quaternion.AngleAxis(yaw * attention * .68f, Vector3.up) * head.rotation;
            arm.rotation = Quaternion.AngleAxis(-speech * (17 + 7 * Mathf.Sin(elapsed * 2.5f)), transform.right) * arm.rotation;
            applied = true;
        }
    }
}
