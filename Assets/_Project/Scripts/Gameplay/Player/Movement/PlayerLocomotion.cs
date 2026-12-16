using UnityEngine;
using UnityEngine.InputSystem;
using CultivationGame.Core;

namespace CultivationGame.Player
{
    public enum LocomotionState { Grounded, Airborne, Landing, QiLeap, Meditating, Dodging, Swimming, Dead }

    [RequireComponent(typeof(CharacterMotor), typeof(Stamina))]
    public sealed partial class PlayerLocomotion : MonoBehaviour
    {
        private CharacterMotor _motor;
        private Stamina _stamina;
        public LocomotionState State { get; private set; }
        public Vector3 Velocity
        {
            get => _motor ? _motor.Velocity : Vector3.zero;
            set { if (_motor) _motor.Velocity = value; }
        }

        public void ResetMotion()
        {
            if (_motor) _motor.ResetMotion();
            _stepping = _wasGrounded = _isGrounded = false;
            _sprintToggled = _turnStanding = false;
            _jumpConsumed = _qiLeapConsumed = false;
            _fallDistance = _lastVerticalVelocity = 0;
            _jumpBufferedUntil = _lastGroundedTime = _turnUntil = _lockoutUntil = float.NegativeInfinity;
        }

        [Header("Physics & Movement")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("rb")]
        private Rigidbody _serializedRb;
        public Rigidbody rb { get => _serializedRb; set => _serializedRb = value; }
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("moveSpeed")]
        private float _serializedMoveSpeed = 1.8f;
        public float moveSpeed { get => _serializedMoveSpeed; set => _serializedMoveSpeed = value; }
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("sprintSpeed")]
        private float _serializedSprintSpeed = 4.8f;
        public float sprintSpeed { get => _serializedSprintSpeed; set => _serializedSprintSpeed = value; }
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("acceleration")]
        private float _serializedAcceleration = 22f;
        public float acceleration { get => _serializedAcceleration; set => _serializedAcceleration = value; }
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("braking")]
        private float _serializedBraking = 45f;
        public float braking { get => _serializedBraking; set => _serializedBraking = value; }
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("airAcceleration")]
        private float _serializedAirAcceleration = 7f;
        public float airAcceleration { get => _serializedAirAcceleration; set => _serializedAirAcceleration = value; }
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("fallGravityMultiplier")]
        private float _serializedFallGravityMultiplier = 2f;
        public float fallGravityMultiplier { get => _serializedFallGravityMultiplier; set => _serializedFallGravityMultiplier = value; }
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("jumpForce")]
        private float _serializedJumpForce = 6f;
        public float jumpForce { get => _serializedJumpForce; set => _serializedJumpForce = value; }
        [Tooltip("Releasing Jump while still rising scales the upward velocity by this factor (variable jump height).")]
        [Range(0f, 1f)] [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("jumpCutMultiplier")]
        private float _serializedJumpCutMultiplier = 0.55f;
        public float jumpCutMultiplier { get => _serializedJumpCutMultiplier; set => _serializedJumpCutMultiplier = value; }
        [SerializeField] private float rotationSpeed = 600f;
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("groundLayer")]
        private LayerMask _serializedGroundLayer;
        public LayerMask groundLayer { get => _serializedGroundLayer; set => _serializedGroundLayer = value; }

        public int GroundMask => PhysicsLayers.WalkableMask;

        [SerializeField] private float maxDistanceRay = 1.1f;
        [Tooltip("Radius of the sphere used for ground detection — handles slopes and uneven terrain")]
        [SerializeField] private float groundCheckRadius = 0.3f;

        [Header("Steps & Slopes")]
        [Tooltip("Highest ledge the character walks up without jumping (stair steps).")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("stepHeight")]
        private float _serializedStepHeight = .35f;
        public float stepHeight { get => _serializedStepHeight; set => _serializedStepHeight = value; }
        [Tooltip("Vertical speed at which the body is lifted onto a step (m/s). Walking speed is unaffected.")]
        [SerializeField] private float stepClimbSpeed = 4.5f;
        [Tooltip("How far below the feet the character snaps back to ground when walking downhill or down stairs.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("groundSnapDistance")]
        private float _serializedGroundSnapDistance = .25f;
        public float groundSnapDistance { get => _serializedGroundSnapDistance; set => _serializedGroundSnapDistance = value; }
        [Tooltip("Cosine of the steepest walkable slope. 0.65 ≈ 49°. Steeper surfaces count as walls.")]
        [Range(0.3f, 0.95f)] [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("walkableSlopeCos")]
        private float _serializedWalkableSlopeCos = .643f;
        public float walkableSlopeCos { get => _serializedWalkableSlopeCos; set => _serializedWalkableSlopeCos = value; }

        [Header("Landing")]
        [Tooltip("Downward speed (m/s) at which a landing counts as hard and briefly locks movement.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("hardLandingSpeed")]
        private float _serializedHardLandingSpeed = 9f;
        public float hardLandingSpeed { get => _serializedHardLandingSpeed; set => _serializedHardLandingSpeed = value; }
        [Tooltip("Seconds of reduced control after a hard landing.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("hardLandingLockout")]
        private float _serializedHardLandingLockout = 0.22f;
        public float hardLandingLockout { get => _serializedHardLandingLockout; set => _serializedHardLandingLockout = value; }
        [Tooltip("Downward speed at which the landing animation reaches full strength.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("maxLandingSpeed")]
        private float _serializedMaxLandingSpeed = 14f;
        public float maxLandingSpeed { get => _serializedMaxLandingSpeed; set => _serializedMaxLandingSpeed = value; }

        [Header("Turning")]
        [Tooltip("Angle (degrees) between facing and input beyond which a standing character plays a turn-in-place step.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("turnInPlaceAngle")]
        private float _serializedTurnInPlaceAngle = 100f;
        public float turnInPlaceAngle { get => _serializedTurnInPlaceAngle; set => _serializedTurnInPlaceAngle = value; }
        [Tooltip("Angle (degrees) between velocity and input beyond which a moving character plants and pivots.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("pivotAngle")]
        private float _serializedPivotAngle = 130f;
        public float pivotAngle { get => _serializedPivotAngle; set => _serializedPivotAngle = value; }
        [Tooltip("Horizontal speed above which a direction reversal triggers a pivot instead of a turn-in-place.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("pivotMinSpeed")]
        private float _serializedPivotMinSpeed = 2.5f;
        public float pivotMinSpeed { get => _serializedPivotMinSpeed; set => _serializedPivotMinSpeed = value; }

        [Header("Qi Leap (unlocked by realm)")]
        [Tooltip("Impulse of the mid-air second jump granted once the current realm allows it.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("qiLeapForce")]
        private float _serializedQiLeapForce = 6.5f;
        public float qiLeapForce { get => _serializedQiLeapForce; set => _serializedQiLeapForce = value; }
        [Tooltip("Qi spent per leap. Makes the second jump a resource decision rather than a free double jump, " +
                 "and gives the Qi pool a use outside cultivation and crafting.")]
        [SerializeField] private float qiLeapCost = 4f;

        /// <summary>A leap you cannot pay for simply does not fire, leaving the fall intact.</summary>
        private bool CanAffordQiLeap()
        {
            if (qiLeapCost <= 0f) return true;
            var stats = _stats != null ? _stats : (_stats = GetComponent<PlayerStats>());
            if (stats == null) return true;
            if (stats.currentQi >= qiLeapCost) return true;
            NotificationEvent.Publish("Not enough Qi to leap", NotificationKind.Warning);
            return false;
        }

        [Header("Stamina System")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("maxStamina")]
        private float _serializedMaxStamina = 100f;
        public float maxStamina { get => _serializedMaxStamina; set => _serializedMaxStamina = value; }

        /// <summary>
        /// The pool actually in play: the body's base plus whatever the current realm adds.
        /// Every other player stat scales with cultivation; stamina used to be the one that
        /// stayed flat from Mortal to Celestial God.
        /// </summary>
        public float EffectiveMaxStamina
        {
            get
            {
                var stats = _stats != null ? _stats : (_stats = GetComponent<PlayerStats>());
                var realm = stats != null ? stats.currentRealm : null;
                return realm != null ? maxStamina + Mathf.Max(0f, realm.staminaBonus) : maxStamina;
            }
        }
        [SerializeField] private float staminaDrainRate = 20f;
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("staminaRegenRate")]
        private float _serializedStaminaRegenRate = 15f;
        public float staminaRegenRate { get => _serializedStaminaRegenRate; set => _serializedStaminaRegenRate = value; }
        [SerializeField] private float staminaRegenDelay = 1.0f;
        [UnityEngine.Serialization.FormerlySerializedAs("currentStamina")]
        [SerializeField] private float _initialStamina;

        public float currentStamina
        {
            get => _stamina ? _stamina.Current : _initialStamina;
            set
            {
                if (_stamina) _stamina.Current = value;
                else _initialStamina = value;
            }
        }

        private float _currentSpeed;
        private Vector2 _moveDirection;
        private Vector3 _targetMoveVector;
        private Vector3 _smoothedDirection;
        private CapsuleCollider _capsule;
        private PlayerCombatController _combat;
        private PlayerStats _stats;

        private float RealmPerks(System.Func<CultivationGame.Data.RealmDefinition, float> perk)
        {
            var stats = _stats != null ? _stats : (_stats = GetComponent<PlayerStats>());
            return stats != null && stats.currentRealm != null ? Mathf.Max(0f, perk(stats.currentRealm)) : 0f;
        }

        /// <summary>Sub-stage movement perk: walking and sprinting alike.</summary>
        private float RealmSpeedFactor => 1f + RealmPerks(r => r.perkMoveSpeed);
        private Vector3 _groundNormal = Vector3.up;
        private float _jumpBufferedUntil = float.NegativeInfinity;
        private bool _jumpConsumed;
        private bool _qiLeapConsumed;
        private bool _dead;
        private bool _meditating;
        private bool _wasGrounded;
        private float _lockoutUntil = float.NegativeInfinity;
        private float _turnUntil = float.NegativeInfinity;
        private float _lastVerticalVelocity;
        private float _lastLandingStrength;
        private float _lastLandingTime = float.NegativeInfinity;
        private float _fallDistance;
        private float _lastFallHeight;
        private bool _steppedThisFrame;
        private bool _turnStanding;
        // A step is climbed over several physics ticks: the body is lifted at
        // stepClimbSpeed while the input keeps pushing, and counts as grounded meanwhile.
        private bool _stepping;
        private float _stepTargetY;   // tread height the capsule bottom must reach
        private float _stepStartTime;
        private const float StepTimeout = 0.6f;
        /// <summary>Diagnostic: why the last step-up probe did or did not lift the body.</summary>
        public string StepDebug { get; private set; } = "";

        /// <summary>
        /// Conditional, so in a player build both the call and the interpolated string
        /// it would have built vanish — this runs on the physics path every tick the
        /// player is near a ledge, and only editor tooling ever reads the result.
        /// </summary>
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        private void Step(string reason) => StepDebug = reason;
        public bool IsControlBlocked => isControlBlocked;
        public bool IsSwimming { get; private set; }
        public float WaterImmersion { get; private set; }
        /// <summary>Feet planted while the body turns toward a new input direction.</summary>
        public bool IsTurnStanding => _turnStanding;
        public Vector3 TargetMoveVector => _targetMoveVector;

        /// <summary>0..1 strength of the most recent landing (0 = soft step, 1 = hard fall).</summary>
        public float LastLandingStrength => _lastLandingStrength;
        public float LastLandingTime => _lastLandingTime;
        /// <summary>Metres from the highest point of the last airborne stretch down to where it landed.</summary>
        public float LastFallHeight => _lastFallHeight;
        /// <summary>True while a turn-in-place or pivot step is playing.</summary>
        public bool IsTurning => Time.time < _turnUntil;
        /// <summary>True while reduced control after a hard landing is active.</summary>
        public bool IsLandingLocked => Time.time < _lockoutUntil;
        /// <summary>True when the current realm grants the Qi Leap (double jump).</summary>
        public bool HasQiLeap => (_stats != null ? _stats : (_stats = GetComponent<PlayerStats>())) != null && _stats.HasQiLeap;
        /// <summary>True for the physics frame in which the character was lifted onto a step.</summary>
        public bool SteppedUpThisFrame => _steppedThisFrame;

        // Cached per-physics-frame ground state — used by Update and input callbacks
        // so IsGrounded() isn't re-evaluated on different threads/timings.
        private bool _isGrounded;

        // Coyote time: allow jumping within this window after walking off a ledge
        private float _lastGroundedTime = float.NegativeInfinity;
        private const float CoyoteTime = 0.15f;

        private Camera _camera;

        // Retained for scene authoring tools and the serialized rig reference.
        [HideInInspector] [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("animator")]
        private Animator _serializedAnimator;
        public Animator animator { get => _serializedAnimator; set => _serializedAnimator = value; }

        [Header("Input References")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("move")]
        private InputActionReference _serializedMove;
        public InputActionReference move { get => _serializedMove; set => _serializedMove = value; }
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("jump")]
        private InputActionReference _serializedJump;
        public InputActionReference jump { get => _serializedJump; set => _serializedJump = value; }
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("sprint")]
        private InputActionReference _serializedSprint;
        public InputActionReference sprint { get => _serializedSprint; set => _serializedSprint = value; }

        private bool isControlBlocked;
        private bool _sprintToggled;

        public event System.Action<bool> Launched;
        public event System.Action<float, bool> TurnStarted;

        private void Awake()
        {
            if (!rb) rb = GetComponent<Rigidbody>();
            if (!TryGetComponent(out _motor)) _motor = gameObject.AddComponent<CharacterMotor>();
            if (!TryGetComponent(out _stamina)) _stamina = gameObject.AddComponent<Stamina>();
            gameObject.layer = PhysicsLayers.Player;
            _capsule = GetComponent<CapsuleCollider>();
            _combat = GetComponent<PlayerCombatController>();
            _stats = GetComponent<PlayerStats>();
        }

        private void Start()
        {
            if (_capsule == null) _capsule = GetComponent<CapsuleCollider>();
            if (_combat == null) _combat = GetComponent<PlayerCombatController>();
            currentStamina = EffectiveMaxStamina;
            StaminaChangedEvent.Publish(currentStamina, EffectiveMaxStamina);
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            _camera = Camera.main;
        }

        private void OnEnable()
        {
            if (jump != null)
            {
                jump.action.performed += HandleJump;
                jump.action.canceled += HandleJumpReleased;
            }
            EventBus<MeditationToggledEvent>.Subscribe(ReceiveMeditationToggled);
            EventBus<PlayerDiedEvent>.Subscribe(HandlePlayerDied);
            EventBus<PlayerRespawnedEvent>.Subscribe(HandlePlayerRespawned);
        }

        private void OnDisable()
        {
            if (jump != null)
            {
                jump.action.performed -= HandleJump;
                jump.action.canceled -= HandleJumpReleased;
            }
            EventBus<MeditationToggledEvent>.Unsubscribe(ReceiveMeditationToggled);
            EventBus<PlayerDiedEvent>.Unsubscribe(HandlePlayerDied);
            EventBus<PlayerRespawnedEvent>.Unsubscribe(HandlePlayerRespawned);
        }

        private void Update()
        {
            if (GameSettings.SprintToggle)
            {
                if (sprint != null && sprint.action.WasPressedThisFrame()) _sprintToggled = !_sprintToggled;
            }
            else _sprintToggled = false;
            if (!isControlBlocked) ReadInput();
        }

        private void FixedUpdate()
        {
            if (!_capsule || !_capsule.enabled) return;
            _motor.BeginStep();
            _steppedThisFrame = false;
            WaterImmersion = 0f;
            float surface = 0f;
            if (_capsule != null && WaterVolume.TryGetSurface(new Vector3(_capsule.bounds.center.x, _capsule.bounds.min.y,
                _capsule.bounds.center.z), out surface))
                WaterImmersion = Mathf.Clamp01((surface - _capsule.bounds.min.y) / Mathf.Max(.1f, _capsule.bounds.size.y));
            IsSwimming = WaterImmersion > .58f;
            if (IsSwimming)
            {
                State = _dead ? LocomotionState.Dead : _meditating ? LocomotionState.Meditating : LocomotionState.Swimming;
                Swim(surface);
                _motor.Move(Time.fixedDeltaTime, false, walkableSlopeCos);
                return;
            }
            // Mid-step the body hangs over the lower tread: keep it grounded (no Fall
            // state, no snap-down) until the tread is under it or the step is abandoned.
            if (_stepping && (_jumpConsumed || Time.time - _stepStartTime > StepTimeout)) _stepping = false;
            _isGrounded = _stepping || ProbeGround();
            if (_isGrounded)
            {
                // Collision resolution can already have zeroed this tick's velocity.
                // Retain the preceding airborne sample to measure the actual impact.
                if (!_wasGrounded)
                {
                    _lastFallHeight = _fallDistance;
                    HandleLanding(Mathf.Min(_lastVerticalVelocity, Velocity.y));
                    if (Velocity.y < 0) Velocity = new Vector3(Velocity.x, 0, Velocity.z);
                }
                _fallDistance = 0f;
                _lastGroundedTime = Time.time;
                _jumpConsumed = false;
                _qiLeapConsumed = false;
            }

            bool wantsJump = !isControlBlocked && Time.time <= _jumpBufferedUntil;
            if (wantsJump && !_jumpConsumed && (_isGrounded || Time.time - _lastGroundedTime <= CoyoteTime))
            {
                // Height grows with the square of launch speed, so the perk scales the force by its root.
                Launch(jumpForce * Mathf.Sqrt(1f + RealmPerks(r => r.perkJumpHeight)), false);
            }
            else if (wantsJump && !_qiLeapConsumed && HasQiLeap && !_isGrounded && CanAffordQiLeap())
            {
                _qiLeapConsumed = true;
                if (qiLeapCost > 0f) AddQiEvent.Publish(-qiLeapCost);
                Launch(qiLeapForce, true);
            }

            _lastVerticalVelocity = _isGrounded ? 0f : Velocity.y;
            // Fall height is the distance descended since the apex, integrated from velocity
            // rather than read from positions so a respawn or portal teleport mid-air never
            // counts as a fall. Any upward motion (jump, Qi Leap) restarts the measurement.
            if (!_isGrounded)
            {
                float vy = Velocity.y;
                _fallDistance = vy > 0f ? 0f : _fallDistance - vy * Time.fixedDeltaTime;
            }
            _wasGrounded = _isGrounded;
            State = _dead ? LocomotionState.Dead :
                _meditating ? LocomotionState.Meditating :
                _combat && _combat.IsDodging ? LocomotionState.Dodging :
                !_isGrounded ? (_qiLeapConsumed ? LocomotionState.QiLeap : LocomotionState.Airborne) :
                IsLandingLocked ? LocomotionState.Landing : LocomotionState.Grounded;
            if (State == LocomotionState.Dodging)
            {
                if (!_isGrounded) Velocity += Physics.gravity * Time.fixedDeltaTime;
                _motor.Move(Time.fixedDeltaTime, _isGrounded, walkableSlopeCos);
                return;
            }
            ComputeMoveVector();
            DetectTurns();
            HandleStaminaAndSpeed(_isGrounded);
            _currentSpeed *= Mathf.Lerp(1f, .55f, WaterImmersion);
            ProbeSlopeAhead();
            ApplyMovement();
            TryStepUp();
            ApplyRotation();
            if (!_isGrounded)
            {
                float gravityScale = Velocity.y < 0 ? Mathf.Max(1, fallGravityMultiplier) : 1;
                Velocity += Physics.gravity * (Time.fixedDeltaTime * gravityScale);
            }
            _motor.Move(Time.fixedDeltaTime, _isGrounded, walkableSlopeCos);
        }
    }
}
