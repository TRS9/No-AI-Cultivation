using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Player
{
    /// <summary>
    /// Drives animator parameters from movement/health state and receives the
    /// animation events authored on the imported clips (attack impact, footsteps,
    /// landing). Lives on the visual child that owns the Animator.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class PlayerAnimator : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int GroundedHash = Animator.StringToHash("IsGrounded");
        private static readonly int JumpHash = Animator.StringToHash("Jump");
        private static readonly int TurnHash = Animator.StringToHash("Turn");
        private static readonly int PivotHash = Animator.StringToHash("Pivot");
        private static readonly int TurnDirectionHash = Animator.StringToHash("TurnDirection");
        private static readonly int LandStrengthHash = Animator.StringToHash("LandStrength");
        private static readonly int QiLeapHash = Animator.StringToHash("QiLeap");

        private static readonly int DodgeId = Animator.StringToHash("Dodge");
        private static readonly int Primary = Animator.StringToHash("Attack");
        private static readonly int FollowUp = Animator.StringToHash("Attack2");
        private static readonly int Charged = Animator.StringToHash("HeavyAttack");
        private readonly Dictionary<int, (float delay, float duration)> impacts = new();
        private Animator animator;
        private PlayerLocomotion movement;
        private PlayerStats stats;
        private HealthSystem health;
        private PlayerCombatController combat;
        private PlayerInteractor interactor;
        private CapsuleCollider capsule;
        private float previousHealth;
        private float lastLandingHandled = float.NegativeInfinity;
        private static readonly int DeadHash = Animator.StringToHash("Dead");
        private static readonly int CraftingHash = Animator.StringToHash("Crafting");
        private static readonly int MeditatingHash = Animator.StringToHash("Meditating");
        private static readonly int LeftFootIKHash = Animator.StringToHash("LeftFootIK");
        private static readonly int RightFootIKHash = Animator.StringToHash("RightFootIK");
        private static readonly int VerticalSpeed = Animator.StringToHash("VerticalSpeed");
        private static readonly int LocomotionRate = Animator.StringToHash("LocomotionRate");
        private static readonly int LandRate = Animator.StringToHash("LandRate");
        private static readonly int Charging = Animator.StringToHash("Charging");
        private static readonly int Ascending = Animator.StringToHash("Ascending");
        private static readonly int Fidget = Animator.StringToHash("Fidget");
        private static readonly int FidgetVariant = Animator.StringToHash("FidgetVariant");
        private static readonly int HurtTrigger = Animator.StringToHash("Hurt");
        private static readonly int BreakthroughTrigger = Animator.StringToHash("Breakthrough");
        private static readonly int InteractTrigger = Animator.StringToHash("Interact");
        private static readonly int MineTrigger = Animator.StringToHash("Mine");
        private static readonly int DrinkPillTrigger = Animator.StringToHash("DrinkPill");
        private static readonly int CastTrigger = Animator.StringToHash("Cast");

        /// <summary>Action triggers that must not linger: one set during meditation would otherwise fire minutes later.</summary>
        private static readonly int[] ExpiringTriggers = { HurtTrigger, InteractTrigger, MineTrigger, DrinkPillTrigger, CastTrigger, Fidget };
        private const float TriggerLifetime = .3f;
        private const float BreakthroughHold = 1.4f;

        private readonly HashSet<int> parameters = new HashSet<int>();
        private readonly Dictionary<int, float> triggerExpiry = new Dictionary<int, float>();
        private float ascendingUntil = float.NegativeInfinity;
        private float idleTime;
        private float _nextStep;
        private float nextFidget;
        private Vector3 visualRestPosition;
        private float hoverHeight;
        private float hoverVelocity;
        private float meditationStarted;
        // The current humanoid retarget leaves the lowest boot vertex 0.396 m above
        // the capsule floor in Meditate. Blend this out independently of realm hover.
        [SerializeField, Range(0, .6f)] private float seatedRootOffset = .395f;
        private sealed class FootContact
        {
            public bool planted;
            public Vector3 localPoint;
            public Transform surface;
            public bool releasedForStride;
        }
        private readonly FootContact leftContact = new FootContact();
        private readonly FootContact rightContact = new FootContact();
        public bool LeftFootPlanted => leftContact.planted;
        public bool RightFootPlanted => rightContact.planted;
        // Realm indices enumerate sub-stages: Qi Refinement I-IX occupy 1-9.
        private const int FoundationEstablishmentIndex = 10;
        public float MeditationHoverHeight { get; private set; }

        private void Awake()
        {
            animator = GetComponent<Animator>();
            visualRestPosition = transform.localPosition;
            movement = GetComponentInParent<PlayerLocomotion>();
            stats = GetComponentInParent<PlayerStats>();
            health = GetComponentInParent<HealthSystem>();
            combat = GetComponentInParent<PlayerCombatController>();
            interactor = GetComponentInParent<PlayerInteractor>();
            capsule = GetComponentInParent<CapsuleCollider>();
            foreach (var parameter in animator.parameters) parameters.Add(parameter.nameHash);
            if (animator.runtimeAnimatorController)
            {
                foreach (var clip in animator.runtimeAnimatorController.animationClips)
                {
                    int hash = Animator.StringToHash(clip.name);
                    if (hash != Primary && hash != FollowUp && hash != Charged) continue;
                    foreach (var marker in clip.events)
                        if (marker.functionName == nameof(OnAttackImpact))
                        {
                            impacts[hash] = (marker.time + .12f, clip.length * .82f + .045f);
                            break;
                        }
                }
            }
            nextFidget = Random.Range(9f, 15f);
        }

        private void OnEnable()
        {
            if (movement)
            {
                movement.Launched += Launch;
                movement.TurnStarted += Turn;
            }
            if (combat)
            {
                combat.SwingStarted += Swing;
                combat.DodgeStarted += Dodge;
            }
            EventBus<MeditationToggledEvent>.Subscribe(ReceiveMeditationToggled);
            EventBus<PlayerDiedEvent>.Subscribe(Die);
            EventBus<PlayerRespawnedEvent>.Subscribe(Revive);
            EventBus<RealmBreakthroughEvent>.Subscribe(ReceiveRealmBreakthrough);
            EventBus<CraftingStartedEvent>.Subscribe(ReceiveCraftingStarted);
            EventBus<CraftingCompletedEvent>.Subscribe(ReceiveCraftingCompleted);
            EventBus<CraftingFailedEvent>.Subscribe(ReceiveCraftingFailed);
            EventBus<PillConsumedEvent>.Subscribe(ReceivePillConsumed);
            EventBus<MachinePlacedEvent>.Subscribe(ReceiveMachinePlaced);
            if (interactor != null) interactor.Interacted += Interacted;
            if (health != null)
            {
                previousHealth = health.CurrentHealth;
                health.OnHealthChanged += HealthChanged;
            }
        }

        private void OnDisable()
        {
            ResetHover();
            if (movement)
            {
                movement.Launched -= Launch;
                movement.TurnStarted -= Turn;
            }
            if (combat)
            {
                combat.SwingStarted -= Swing;
                combat.DodgeStarted -= Dodge;
            }
            EventBus<MeditationToggledEvent>.Unsubscribe(ReceiveMeditationToggled);
            EventBus<PlayerDiedEvent>.Unsubscribe(Die);
            EventBus<PlayerRespawnedEvent>.Unsubscribe(Revive);
            EventBus<RealmBreakthroughEvent>.Unsubscribe(ReceiveRealmBreakthrough);
            EventBus<CraftingStartedEvent>.Unsubscribe(ReceiveCraftingStarted);
            EventBus<CraftingCompletedEvent>.Unsubscribe(ReceiveCraftingCompleted);
            EventBus<CraftingFailedEvent>.Unsubscribe(ReceiveCraftingFailed);
            EventBus<PillConsumedEvent>.Unsubscribe(ReceivePillConsumed);
            EventBus<MachinePlacedEvent>.Unsubscribe(ReceiveMachinePlaced);
            if (interactor != null) interactor.Interacted -= Interacted;
            if (health != null) health.OnHealthChanged -= HealthChanged;
        }

        private void Start()
        {
            Meditate(stats != null && stats.isMeditating);
            if (animator.layerCount > 1) animator.SetLayerWeight(1, 0);
        }

        private void Update()
        {
            if (movement == null || movement.rb == null) return;
            animator.SetFloat(VerticalSpeed, movement.Velocity.y);
            float speed = new Vector2(movement.Velocity.x, movement.Velocity.z).magnitude;
            if (movement.IsControlBlocked) animator.SetFloat(SpeedHash, 0);
            else animator.SetFloat(SpeedHash, speed, .085f, Time.deltaTime);
            animator.SetBool(GroundedHash, movement.IsGrounded() || movement.State == LocomotionState.Swimming);
            // Walk, jog, run and sprint are already retimed in AC_Player. Only
            // extrapolate beyond its final threshold when a movement buff is active.
            animator.SetFloat(LocomotionRate, Mathf.Max(1f, speed / 6.5f));

            // Soft landings play the Land clip briskly; hard ones linger in the crouch.
            if (movement.LastLandingTime > lastLandingHandled)
            {
                lastLandingHandled = movement.LastLandingTime;
                animator.SetFloat(LandStrengthHash, movement.LastLandingStrength);
                animator.SetFloat(LandRate, Mathf.Lerp(1.35f, 0.7f, movement.LastLandingStrength));
                PlayerLandedEvent.Publish(transform.position, movement.LastLandingStrength);
            }

            // The wind-up pose shows only once a press has become a hold (ChargeProgress stays 0 for a tap).
            if (parameters.Contains(Charging))
                animator.SetBool(Charging, combat != null && combat.ChargeProgress > 0f && !combat.IsAttacking && !combat.IsDead);
            if (parameters.Contains(Ascending))
                animator.SetBool(Ascending, Time.time < ascendingUntil);

            if (animator.layerCount > 1)
            {
                // A null-motion override state retains its last pose. Fade the action
                // layer out completely while locomotion or full-body actions own it.
                var current = animator.GetCurrentAnimatorStateInfo(1);
                var next = animator.GetNextAnimatorStateInfo(1);
                bool action = animator.IsInTransition(1) ? !next.IsName("Empty") : !current.IsName("Empty");
                bool fullBody = OwnsFullBody(animator.GetCurrentAnimatorStateInfo(0)) ||
                    (animator.IsInTransition(0) && OwnsFullBody(animator.GetNextAnimatorStateInfo(0)));
                float target = action && !fullBody && !animator.GetBool(DeadHash) && !animator.GetBool(MeditatingHash) ? 1 : 0;
                animator.SetLayerWeight(1, fullBody ? 0 : Mathf.MoveTowards(animator.GetLayerWeight(1), target, Time.deltaTime * 12));
            }

            UpdateFidget(speed);
            ExpireTriggers();
        }

        private static bool OwnsFullBody(AnimatorStateInfo state) => state.IsName("Dodge") || state.IsName("QiLeap") ||
            state.IsName("Breakthrough") || state.IsName("GetUp") || state.IsName("Death") || state.IsName("Meditate");

        private void LateUpdate()
        {
            // Move only the visual child. Physics, interaction reach and the camera
            // anchor remain attached to the grounded player root.
            if (movement == null || transform == movement.transform) return;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            float poseWeight = state.IsName("Meditate") ? 1 : 0;
            if (animator.IsInTransition(0))
            {
                float blend = Mathf.Clamp01(animator.GetAnimatorTransitionInfo(0).normalizedTime);
                poseWeight = Mathf.Lerp(poseWeight, animator.GetNextAnimatorStateInfo(0).IsName("Meditate") ? 1 : 0, blend);
            }
            int realm = stats != null && stats.currentRealm != null ? stats.currentRealm.realmIndex : 0;
            bool levitating = stats != null && stats.isMeditating && realm >= FoundationEstablishmentIndex &&
                              !animator.GetBool(DeadHash) && Time.time >= ascendingUntil;
            float target = levitating ? Mathf.Min(.65f, .35f + (realm - FoundationEstablishmentIndex) * .015f) : 0;
            hoverHeight = Mathf.SmoothDamp(hoverHeight, target, ref hoverVelocity, .55f);
            float breath = Mathf.Sin((Time.time - meditationStarted) * Mathf.PI * .5f) * .025f;
            MeditationHoverHeight = Mathf.Max(0, hoverHeight + breath * Mathf.Clamp01(hoverHeight / .35f)) * poseWeight;
            transform.localPosition = visualRestPosition + Vector3.up *
                (MeditationHoverHeight - seatedRootOffset * poseWeight);
        }

        private void ResetHover()
        {
            hoverHeight = hoverVelocity = MeditationHoverHeight = 0;
            transform.localPosition = visualRestPosition;
        }

        /// <summary>Standing still long enough plays a look-around, on a randomised timer so it never feels scripted.</summary>
        private void UpdateFidget(float speed)
        {
            if (!parameters.Contains(Fidget)) return;
            bool idle = speed < .05f && movement.IsGrounded() && !movement.IsControlBlocked
                        && !animator.IsInTransition(0) && animator.GetCurrentAnimatorStateInfo(0).IsName("Movement")
                        && (animator.layerCount < 2 || animator.GetLayerWeight(1) <= 0f)
                        && !animator.GetBool(MeditatingHash) && !animator.GetBool(CraftingHash) && !animator.GetBool(DeadHash);
            if (!idle) { idleTime = 0f; return; }
            idleTime += Time.deltaTime;
            if (idleTime < nextFidget) return;
            idleTime = 0f;
            nextFidget = Random.Range(10f, 18f);
            if (parameters.Contains(FidgetVariant)) animator.SetFloat(FidgetVariant, Random.Range(0, 3));
            Trigger(Fidget);
        }

        private void ExpireTriggers()
        {
            if (triggerExpiry.Count == 0) return;
            foreach (int hash in ExpiringTriggers)
            {
                if (triggerExpiry.TryGetValue(hash, out float expiry) && Time.time > expiry)
                {
                    animator.ResetTrigger(hash);
                    triggerExpiry.Remove(hash);
                }
            }
        }

        private void Trigger(int hash)
        {
            if (!parameters.Contains(hash) || animator.GetBool(DeadHash)) return;
            animator.SetTrigger(hash);
            triggerExpiry[hash] = Time.time + TriggerLifetime;
        }

        private void Launch(bool leap)
        {
            animator.ResetTrigger(TurnHash);
            animator.ResetTrigger(PivotHash);
            animator.SetTrigger(leap && parameters.Contains(QiLeapHash) ? QiLeapHash : JumpHash);
        }

        private void Turn(float direction, bool pivot)
        {
            animator.SetFloat(TurnDirectionHash, direction);
            animator.SetTrigger(pivot ? PivotHash : TurnHash);
        }

        private void Dodge() => animator.SetTrigger(DodgeId);

        private void Swing(PlayerCombatController.Swing swing, ref float delay, ref float duration)
        {
            int hash = swing switch
            {
                PlayerCombatController.Swing.Charged when parameters.Contains(Charged) => Charged,
                PlayerCombatController.Swing.FollowUp when parameters.Contains(FollowUp) => FollowUp,
                _ => Primary
            };
            animator.SetTrigger(hash);
            if (!impacts.TryGetValue(hash, out var timing)) return;
            delay = Mathf.Max(delay, timing.delay);
            duration = Mathf.Max(duration, timing.duration);
        }

        private void ReceiveMeditationToggled(MeditationToggledEvent value) => Meditate(value.IsMeditating);

        private void Meditate(bool value)
        {
            if (value && !animator.GetBool(MeditatingHash)) meditationStarted = Time.time;
            animator.SetBool(MeditatingHash, value);
        }
        private void ReceiveCraftingStarted(CraftingStartedEvent value) => StartCraft(value.Recipe);

        private void StartCraft(RecipeData recipe) => animator.SetBool(CraftingHash, true);
        private void ReceiveCraftingCompleted(CraftingCompletedEvent value) => EndCraft(value.Recipe);

        private void ReceiveCraftingFailed(CraftingFailedEvent value) => EndCraft(value.Recipe);

        private void EndCraft(RecipeData recipe) => animator.SetBool(CraftingHash, false);
        private void ReceivePillConsumed(PillConsumedEvent value) => DrinkPill(value.Pill);

        private void DrinkPill(PillData pill) => Trigger(DrinkPillTrigger);
        private void ReceiveMachinePlaced(MachinePlacedEvent value) => MachinePlaced(value.Machine, value.Position, value.Rotation);

        private void MachinePlaced(MachineData machine, Vector3 position, Quaternion rotation) => Trigger(CastTrigger);
        private void Die(PlayerDiedEvent _) { ResetHover(); animator.SetBool(DeadHash, true); animator.SetBool(CraftingHash, false); }

        private void Revive(PlayerRespawnedEvent _)
        {
            ResetHover();
            animator.SetBool(DeadHash, false);
            foreach (int hash in ExpiringTriggers) animator.ResetTrigger(hash);
            triggerExpiry.Clear();
            idleTime = 0f;
        }

        private void ReceiveRealmBreakthrough(RealmBreakthroughEvent value) => Breakthrough(value.Success, value.RealmName);

        private void Breakthrough(bool success, string realmName)
        {
            if (!success) { Trigger(HurtTrigger); return; }
            if (!parameters.Contains(BreakthroughTrigger)) return;
            // Holds off the meditation pose until the burst has played out.
            ascendingUntil = Time.time + BreakthroughHold;
            if (parameters.Contains(Ascending)) animator.SetBool(Ascending, true);
            animator.SetTrigger(BreakthroughTrigger);
        }

        private void Interacted(IInteractable target)
        {
            var gesture = target is IInteractGesture custom ? custom.Gesture : InteractGesture.Reach;
            if (gesture == InteractGesture.None || animator.GetBool(MeditatingHash)) return;
            Trigger(gesture == InteractGesture.Mine ? MineTrigger : InteractTrigger);
        }

        private void HealthChanged(float value, float max)
        {
            if (value < previousHealth && value > 0) Trigger(HurtTrigger);
            previousHealth = value;
        }

        // ------------------------------------------------------------------ //
        //  Animation events (authored on the imported FBX clips)
        // ------------------------------------------------------------------ //

        /// <summary>Attack clip contact frame — the swing deals its damage now.</summary>
        public void OnAttackImpact()
        {
            if (combat != null) combat.ApplyAttackHit();
        }

        public void OnFootstep()
        {
            if (movement != null && movement.IsGrounded())
                PlayerFootstepEvent.Publish(transform.position);
        }

        private void OnAnimatorIK(int layer)
        {
            if (layer != 0 || movement == null || capsule == null || !movement.IsGrounded() ||
                movement.IsControlBlocked || !animator.GetCurrentAnimatorStateInfo(0).IsName("Movement"))
            {
                leftContact.planted = rightContact.planted = false;
                leftContact.releasedForStride = rightContact.releasedForStride = false;
                return;
            }
            AdjustFoot(AvatarIKGoal.LeftFoot, HumanBodyBones.LeftFoot, animator.leftFeetBottomHeight, leftContact);
            AdjustFoot(AvatarIKGoal.RightFoot, HumanBodyBones.RightFoot, animator.rightFeetBottomHeight, rightContact);
        }

        private void AdjustFoot(AvatarIKGoal goal, HumanBodyBones bone, float soleHeight, FootContact contact)
        {
            Transform foot = animator.GetBoneTransform(bone);
            if (foot == null) return;
            int curve = goal == AvatarIKGoal.LeftFoot ? LeftFootIKHash : RightFootIKHash;
            float lift = foot.position.y - capsule.bounds.min.y - soleHeight;
            float weight = parameters.Contains(curve) ? Mathf.Clamp01(animator.GetFloat(curve)) :
                1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.015f, .085f, lift));
            if (!Physics.Raycast(foot.position + Vector3.up * .3f, Vector3.down, out var hit,
                .65f, movement.GroundMask, QueryTriggerInteraction.Ignore))
            { contact.planted = false; return; }
            if (weight < .25f) { contact.planted = false; contact.releasedForStride = false; }
            if (!contact.surface) contact.planted = false;
            if (contact.planted && Vector3.Distance(contact.surface.TransformPoint(contact.localPoint), foot.position) > .38f)
            { contact.planted = false; contact.releasedForStride = true; }
            if (!contact.planted && !contact.releasedForStride && weight > .85f)
            {
                contact.surface = hit.collider.transform;
                contact.localPoint = contact.surface.InverseTransformPoint(hit.point);
                contact.planted = true;
                var velocity = movement.Velocity;
                if (Time.time >= _nextStep && velocity.x * velocity.x + velocity.z * velocity.z > .16f)
                {
                    _nextStep = Time.time + .14f;
                    PlayerFootstepEvent.Publish(hit.point);
                }
            }
            // A planted sole holds its position on the contacted surface until
            // the authored foot lifts. Local coordinates also follow platforms.
            Vector3 point = contact.planted ? contact.surface.TransformPoint(contact.localPoint) : hit.point;
            // Never pull a foot below the capsule's floor (stair edges) or above the knee.
            float targetY = Mathf.Clamp(point.y + soleHeight, capsule.bounds.min.y - .05f, capsule.bounds.min.y + .45f);
            animator.SetIKPositionWeight(goal, weight);
            animator.SetIKRotationWeight(goal, weight * .65f);
            animator.SetIKPosition(goal, new Vector3(point.x, targetY, point.z));
            animator.SetIKRotation(goal, Quaternion.FromToRotation(Vector3.up, hit.normal) * animator.GetIKRotation(goal));
        }
    }
}
