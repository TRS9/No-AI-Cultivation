using UnityEngine;
using UnityEngine.InputSystem;
using CultivationGame.Core;

namespace CultivationGame.Player
{
    public class PlayerMovement : MonoBehaviour
    {
        [Header("Physics & Movement")]
        public Rigidbody rb;
        public float moveSpeed = 1.8f;
        public float sprintSpeed = 4.8f;
        public float acceleration = 22f;
        public float braking = 45f;
        public float airAcceleration = 7f;
        public float fallGravityMultiplier = 2f;
        public float jumpForce = 6f;
        [Tooltip("Releasing Jump while still rising scales the upward velocity by this factor (variable jump height).")]
        [Range(0f, 1f)] public float jumpCutMultiplier = 0.55f;
        public float rotationSpeed = 600f;
        public LayerMask groundLayer;

        /// <summary>
        /// Everything the character can stand on: <see cref="groundLayer"/> plus placed machines,
        /// interactables and default-layer props. A machine's roof or a boulder is a floor too;
        /// probing only the Terrain layer left the player "airborne" on top of them, unable to jump.
        /// Enemies and water are never ground. Casts start inside the player's own capsule, which
        /// physics queries ignore, so including the Default layer cannot hit the player itself.
        /// </summary>
        public int GroundMask => groundLayer.value | ExtraGroundLayers;

        private static int _extraGroundLayers = -1;
        private static int ExtraGroundLayers
        {
            get
            {
                if (_extraGroundLayers >= 0) return _extraGroundLayers;
                int mask = 1 << 0; // Default
                foreach (var name in new[] { "Interactable", "Machine" })
                {
                    int layer = LayerMask.NameToLayer(name);
                    if (layer >= 0) mask |= 1 << layer;
                }
                return _extraGroundLayers = mask;
            }
        }
        public float maxDistanceRay = 1.1f;
        [Tooltip("Radius of the sphere used for ground detection — handles slopes and uneven terrain")]
        public float groundCheckRadius = 0.3f;

        [Header("Steps & Slopes")]
        [Tooltip("Highest ledge the character walks up without jumping (stair steps).")]
        public float stepHeight = 0.48f;
        [Tooltip("Vertical speed at which the body is lifted onto a step (m/s). Walking speed is unaffected.")]
        public float stepClimbSpeed = 4.5f;
        [Tooltip("How far below the feet the character snaps back to ground when walking downhill or down stairs.")]
        public float groundSnapDistance = 0.5f;
        [Tooltip("Cosine of the steepest walkable slope. 0.65 ≈ 49°. Steeper surfaces count as walls.")]
        [Range(0.3f, 0.95f)] public float walkableSlopeCos = 0.65f;

        [Header("Landing")]
        [Tooltip("Downward speed (m/s) at which a landing counts as hard and briefly locks movement.")]
        public float hardLandingSpeed = 9f;
        [Tooltip("Seconds of reduced control after a hard landing.")]
        public float hardLandingLockout = 0.22f;
        [Tooltip("Downward speed at which the landing animation reaches full strength.")]
        public float maxLandingSpeed = 14f;

        [Header("Turning")]
        [Tooltip("Angle (degrees) between facing and input beyond which a standing character plays a turn-in-place step.")]
        public float turnInPlaceAngle = 100f;
        [Tooltip("Angle (degrees) between velocity and input beyond which a moving character plants and pivots.")]
        public float pivotAngle = 130f;
        [Tooltip("Horizontal speed above which a direction reversal triggers a pivot instead of a turn-in-place.")]
        public float pivotMinSpeed = 2.5f;

        [Header("Qi Leap (unlocked by realm)")]
        [Tooltip("Impulse of the mid-air second jump granted once the current realm allows it.")]
        public float qiLeapForce = 6.5f;
        [Tooltip("Qi spent per leap. Makes the second jump a resource decision rather than a free double jump, " +
                 "and gives the Qi pool a use outside cultivation and crafting.")]
        public float qiLeapCost = 4f;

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
        public float maxStamina = 100f;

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
        public float staminaDrainRate = 20f;
        public float staminaRegenRate = 15f;
        public float staminaRegenDelay = 1.0f;
        public float currentStamina;

        private float _currentSpeed;
        private float _regenTimer;
        private float _lastRaisedStamina = float.MinValue;
        private Vector2 _moveDirection;
        private Vector3 _targetMoveVector;
        private Vector3 _smoothedDirection;
        private CapsuleCollider _capsule;
        private PlayerCombatController _combat;
        private PlayerStats _stats;
        private Vector3 _groundNormal = Vector3.up;
        /// <summary>Height of the capsule's feet above the ground the probe found, 0 when resting on it.</summary>
        private float _groundGap = float.PositiveInfinity;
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
        /// <summary>Why the step-up probe did or did not fire. Read by the playtest bot.</summary>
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

        [Header("Animation")]
        public Animator animator;

        [Header("Input References")]
        public InputActionReference move;
        public InputActionReference jump;
        public InputActionReference sprint;

        private bool isControlBlocked;
        private bool _sprintToggled;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int GroundedHash = Animator.StringToHash("IsGrounded");
        private static readonly int JumpHash = Animator.StringToHash("Jump");
        private static readonly int TurnHash = Animator.StringToHash("Turn");
        private static readonly int PivotHash = Animator.StringToHash("Pivot");
        private static readonly int TurnDirectionHash = Animator.StringToHash("TurnDirection");
        private static readonly int LandStrengthHash = Animator.StringToHash("LandStrength");
        private static readonly int QiLeapHash = Animator.StringToHash("QiLeap");

        private void Awake()
        {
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
            UpdateAnimation();
        }

        private void FixedUpdate()
        {
            _steppedThisFrame = false;
            WaterImmersion = 0f;
            float surface = 0f;
            if (_capsule != null && WaterVolume.TryGetSurface(new Vector3(_capsule.bounds.center.x, _capsule.bounds.min.y, _capsule.bounds.center.z), out surface))
                WaterImmersion = Mathf.Clamp01((surface - _capsule.bounds.min.y) / Mathf.Max(.1f, _capsule.bounds.size.y));
            IsSwimming = WaterImmersion > .58f;
            if (IsSwimming)
            {
                Swim(surface);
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
                    HandleLanding(Mathf.Min(_lastVerticalVelocity, rb.linearVelocity.y));
                }
                _fallDistance = 0f;
                _lastGroundedTime = Time.time;
                _jumpConsumed = false;
                _qiLeapConsumed = false;
            }

            bool wantsJump = !isControlBlocked && Time.time <= _jumpBufferedUntil;
            if (wantsJump && !_jumpConsumed && (_isGrounded || Time.time - _lastGroundedTime <= CoyoteTime))
            {
                Launch(jumpForce, JumpHash);
            }
            else if (wantsJump && !_qiLeapConsumed && HasQiLeap && !_isGrounded && CanAffordQiLeap())
            {
                _qiLeapConsumed = true;
                if (qiLeapCost > 0f) AddQiEvent.Publish(-qiLeapCost);
                Launch(qiLeapForce, QiLeapHash);
            }

            _lastVerticalVelocity = _isGrounded ? 0f : rb.linearVelocity.y;
            // Fall height is the distance descended since the apex, integrated from velocity
            // rather than read from positions so a respawn or portal teleport mid-air never
            // counts as a fall. Any upward motion (jump, Qi Leap) restarts the measurement.
            if (!_isGrounded)
            {
                float vy = rb.linearVelocity.y;
                _fallDistance = vy > 0f ? 0f : _fallDistance - vy * Time.fixedDeltaTime;
            }
            _wasGrounded = _isGrounded;
            if (_combat != null && _combat.IsDodging) return;
            ComputeMoveVector();
            DetectTurns();
            HandleStaminaAndSpeed(_isGrounded);
            _currentSpeed *= Mathf.Lerp(1f, .55f, WaterImmersion);
            ProbeSlopeAhead();
            ApplyMovement();
            TryStepUp();
            ApplyRotation();
            if (!_isGrounded && rb.linearVelocity.y < 0)
                rb.AddForce(Physics.gravity * (Mathf.Max(1, fallGravityMultiplier) - 1), ForceMode.Acceleration);
        }

        private void Swim(float surface)
        {
            _isGrounded = _wasGrounded = _stepping = false;
            _fallDistance = 0;
            _lastVerticalVelocity = 0;
            _jumpConsumed = _qiLeapConsumed = false;
            _jumpBufferedUntil = float.NegativeInfinity;
            ComputeMoveVector();
            Vector3 velocity = rb.linearVelocity;
            Vector3 target = isControlBlocked ? Vector3.zero : _targetMoveVector * moveSpeed * .8f;
            velocity.x = Mathf.MoveTowards(velocity.x, target.x, acceleration * .45f * Time.fixedDeltaTime);
            velocity.z = Mathf.MoveTowards(velocity.z, target.z, acceleration * .45f * Time.fixedDeltaTime);
            rb.linearVelocity = velocity;
            float chest = _capsule.bounds.min.y + _capsule.bounds.size.y * .68f;
            float rise = !isControlBlocked && jump != null && jump.action.IsPressed() ? 3f : 0f;
            rb.AddForce(-Physics.gravity + Vector3.up * ((surface - chest) * 18f - velocity.y * 6f + rise), ForceMode.Acceleration);
            if (!isControlBlocked) ApplyRotation();
        }

        private void Launch(float force, int trigger)
        {
            _jumpConsumed = true;
            _isGrounded = false;
            _wasGrounded = false;
            _jumpBufferedUntil = float.NegativeInfinity;
            _lastGroundedTime = float.NegativeInfinity;
            _turnUntil = float.NegativeInfinity;
            Vector3 velocity = rb.linearVelocity;
            velocity.y = 0;
            rb.linearVelocity = velocity;
            rb.AddForce(Vector3.up * force, ForceMode.Impulse);
            if (trigger == QiLeapHash) QiLeapEvent.Publish(transform.position);
            if (animator != null)
            {
                animator.ResetTrigger(TurnHash);
                animator.ResetTrigger(PivotHash);
                animator.SetTrigger(trigger == QiLeapHash && !HasParameter(animator, QiLeapHash) ? JumpHash : trigger);
            }
        }

        private static bool HasParameter(Animator anim, int hash)
        {
            foreach (var p in anim.parameters) if (p.nameHash == hash) return true;
            return false;
        }

        private void HandleLanding(float verticalVelocity)
        {
            float fallSpeed = Mathf.Max(0f, -verticalVelocity);
            float strength = Mathf.Clamp01(Mathf.InverseLerp(hardLandingSpeed * 0.45f, maxLandingSpeed, fallSpeed));
            _lastLandingStrength = strength;
            _lastLandingTime = Time.time;
            if (fallSpeed >= hardLandingSpeed)
            {
                _lockoutUntil = Time.time + hardLandingLockout * Mathf.Lerp(0.6f, 1.4f, strength);
                rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            }
            if (animator != null) animator.SetFloat(LandStrengthHash, strength);
        }

        private void ReadInput()
        {
            _moveDirection = move != null ? Vector2.ClampMagnitude(move.action.ReadValue<Vector2>(), 1) : Vector2.zero;
        }

        // Runs in FixedUpdate so direction is computed once per physics tick,
        // preventing camera-feedback oscillation that occurs at variable Update rate.
        private void ComputeMoveVector()
        {
            if (_moveDirection.sqrMagnitude > 0.01f)
            {
                if (_camera == null) _camera = Camera.main;
                if (_camera == null) return;

                Vector3 forward = _camera.transform.forward;
                Vector3 right   = _camera.transform.right;

                forward.y = 0;
                right.y   = 0;
                forward.Normalize();
                right.Normalize();

                Vector3 desired = (forward * _moveDirection.y + right * _moveDirection.x).normalized;

                // Slerp to absorb camera-follow micro-oscillations that cause rotation jitter
                _smoothedDirection = (_smoothedDirection.sqrMagnitude > 0.01f)
                    ? Vector3.Slerp(_smoothedDirection, desired, 15f * Time.fixedDeltaTime)
                    : desired;
                _targetMoveVector = _smoothedDirection;
            }
            else
            {
                _targetMoveVector = Vector3.zero;
                _smoothedDirection = Vector3.zero;
            }
        }

        /// <summary>
        /// Turn-in-place: standing still and asked to face far away → short stepping clip
        /// while the root rotates. Pivot: running and reversing → plant-and-turn clip with
        /// strong braking. Both are cosmetic; movement itself keeps its responsiveness.
        /// </summary>
        private void DetectTurns()
        {
            if (CameraSystem.IsFirstPersonActive) return;
            if (!_isGrounded || _targetMoveVector.sqrMagnitude < 0.01f || IsTurning) return;
            Vector3 facing = transform.forward; facing.y = 0;
            float angle = Vector3.Angle(facing, _targetMoveVector);
            Vector3 horizontal = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z);
            float speed = horizontal.magnitude;
            float sign = Mathf.Sign(Vector3.Cross(facing, _targetMoveVector).y);

            if (speed >= pivotMinSpeed && Vector3.Angle(horizontal, _targetMoveVector) >= pivotAngle)
            {
                _turnUntil = Time.time + 0.3f;
                _turnStanding = false;
                if (animator != null) { animator.SetFloat(TurnDirectionHash, sign); animator.SetTrigger(PivotHash); }
            }
            else if (speed < 0.6f && angle >= turnInPlaceAngle)
            {
                _turnUntil = Time.time + 0.33f;
                _turnStanding = true; // feet stay planted until the body faces the new direction
                if (animator != null) { animator.SetFloat(TurnDirectionHash, sign); animator.SetTrigger(TurnHash); }
            }
        }

        /// <summary>
        /// Looks one step ahead at foot height. A walkable slope in front becomes the
        /// projection normal so the velocity already points up the ramp before the
        /// capsule's bottom is on it — otherwise a 30°+ ramp stops a capsule dead.
        /// </summary>
        private void ProbeSlopeAhead()
        {
            if (!_isGrounded || _jumpConsumed || _capsule == null || _targetMoveVector.sqrMagnitude < 0.01f) return;
            Bounds b = _capsule.bounds;
            float radius = Mathf.Min(b.extents.x, b.extents.z);
            const float probeRadius = 0.12f;
            Vector3 footOrigin = new Vector3(b.center.x, b.min.y + probeRadius + 0.03f, b.center.z);
            if (!Physics.SphereCast(footOrigin, probeRadius, _targetMoveVector, out RaycastHit hit, radius + 0.2f, GroundMask, QueryTriggerInteraction.Ignore)) return;
            float up = Vector3.Dot(hit.normal, Vector3.up);
            if (up < walkableSlopeCos || up > Vector3.Dot(_groundNormal, Vector3.up) - 0.01f) return;
            _groundNormal = hit.normal;
        }

        private void ApplyRotation()
        {
            if (CameraSystem.IsFirstPersonActive)
            {
                if (_camera == null) _camera = Camera.main;
                if (_camera != null)
                    rb.MoveRotation(Quaternion.Euler(0f, _camera.transform.eulerAngles.y, 0f));
                return;
            }
            if (_targetMoveVector.sqrMagnitude > 0.01f)
            {
                Quaternion target = Quaternion.LookRotation(_targetMoveVector);
                rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, target, rotationSpeed * Time.fixedDeltaTime));
            }
        }

        private void HandleStaminaAndSpeed(bool isGrounded)
        {
            bool isMoving    = _moveDirection.sqrMagnitude > 0.01f;
            bool sprintRequested = sprint != null && (GameSettings.SprintToggle ? _sprintToggled : sprint.action.IsPressed());
            bool isSprinting = sprintRequested && currentStamina > 0 && isMoving && isGrounded && !IsLandingLocked;

            if (isSprinting)
            {
                _currentSpeed = sprintSpeed;
                currentStamina -= staminaDrainRate * Time.fixedDeltaTime;
                _regenTimer    = staminaRegenDelay;
            }
            else
            {
                if (isGrounded) _currentSpeed = moveSpeed;
                else _currentSpeed = Mathf.Max(_currentSpeed, moveSpeed);

                if (_regenTimer > 0)
                    _regenTimer -= Time.fixedDeltaTime;
                else
                    currentStamina += staminaRegenRate * Time.fixedDeltaTime;
            }

            currentStamina = Mathf.Clamp(currentStamina, 0f, EffectiveMaxStamina);

            // Only notify the UI when the value actually moved — this runs every
            // physics tick and used to rebuild the stamina bar 50×/s while idle.
            if (!Mathf.Approximately(currentStamina, _lastRaisedStamina))
            {
                _lastRaisedStamina = currentStamina;
                StaminaChangedEvent.Publish(currentStamina, EffectiveMaxStamina);
            }
        }

        private void ApplyMovement()
        {
            Vector3 velocity = rb.linearVelocity;
            Vector3 horizontal = new Vector3(velocity.x, 0, velocity.z);
            float speedScale = _currentSpeed * _moveDirection.magnitude * CultivationBuffs.SpeedMultiplier;
            Vector3 desired = _targetMoveVector * speedScale;
            float rate = _isGrounded ? (_moveDirection.sqrMagnitude > .01f ? acceleration : braking) : airAcceleration;
            // A pivot plants the feet: brake hard, then accelerate into the new direction.
            if (_isGrounded && IsTurning && Vector3.Dot(horizontal, desired) < 0f) { desired = Vector3.zero; rate = braking * 1.5f; }
            // Turn-in-place: no travel until the body faces where the input points.
            if (_turnStanding)
            {
                Vector3 facing = transform.forward; facing.y = 0f;
                if (!IsTurning || _targetMoveVector.sqrMagnitude < 0.01f || Vector3.Angle(facing, _targetMoveVector) < 35f) _turnStanding = false;
                else { desired = Vector3.zero; rate = braking; }
            }
            // Keep planted feet still through impact recovery; resume input when it ends.
            if (IsLandingLocked) { desired = Vector3.zero; rate = braking; }
            if (_isGrounded && !_jumpConsumed)
            {
                // Accelerate along the ground plane, not in world XZ: projecting the XZ
                // speed onto a slope afterwards throws away cos²(slope) of it every frame
                // and a 40° ramp becomes unclimbable.
                Vector3 desiredOnGround = Vector3.ProjectOnPlane(desired, _groundNormal);
                if (desiredOnGround.sqrMagnitude > 1e-4f) desiredOnGround = desiredOnGround.normalized * desired.magnitude;
                Vector3 next = Vector3.MoveTowards(velocity, desiredOnGround, rate * Time.fixedDeltaTime);
                if (isControlBlocked) next = Vector3.zero;
                // Standing still: hold position. The capsule is frictionless, so on a stair edge
                // or a slope gravity alone slid it downhill like ice. Only once braking has
                // brought it nearly to rest, so knockback and momentum still play out.
                bool noInput = _moveDirection.sqrMagnitude <= .01f && !_stepping;
                if (noInput && new Vector2(next.x, next.z).sqrMagnitude < .3f * .3f && next.y < .5f)
                {
                    // Settle onto the surface before pinning to it. The ground probe accepts
                    // a gap of up to ~13 cm (it has to, for slopes), so cancelling gravity
                    // without this froze the player standing that far above the floor.
                    // Level ground only: the probe measures straight down, so on a slope that
                    // figure overshoots and pressing the capsule into the surface makes physics
                    // squeeze it back out sideways — the very slide this hold exists to stop.
                    if (_groundNormal.y > .995f && _groundGap > .002f && _groundGap < 1f)
                        rb.position += Vector3.down * _groundGap;
                    rb.linearVelocity = Vector3.zero;
                    rb.AddForce(-Physics.gravity, ForceMode.Acceleration);
                    return;
                }
                // Keep contact on flat ground/downhill; never fight an uphill tangent.
                next.y -= Mathf.Lerp(.5f, .05f, Mathf.Clamp01(desiredOnGround.y / .3f));
                rb.linearVelocity = next;
                return;
            }
            horizontal = Vector3.MoveTowards(horizontal, desired, rate * Time.fixedDeltaTime);
            if (isControlBlocked) horizontal = Vector3.zero;
            rb.linearVelocity = new Vector3(horizontal.x, velocity.y, horizontal.z);
        }

        /// <summary>
        /// Stair stepping. A capsule slides over tiny bumps on its own but stops dead at
        /// a 0.3 m step. When the feet are blocked at ankle height, there is clear space at
        /// step height and walkable ground on top of the obstacle, a climb begins: the body
        /// is lifted a little every physics tick (stepClimbSpeed) while the input keeps
        /// pushing, and the normal horizontal velocity carries it onto the tread. Nothing is
        /// teleported forward, so stairs are walked at walking speed with no stutter.
        /// </summary>
        private void TryStepUp()
        {
            if (_stepping) { ContinueStep(); return; }
            if (!_isGrounded || _jumpConsumed || _capsule == null) { Step("not grounded"); return; }
            Vector3 horizontal = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z);
            if (horizontal.sqrMagnitude < 0.04f) { Step("not moving"); return; }
            Vector3 dir = horizontal.normalized;
            Bounds b = _capsule.bounds;
            float radius = Mathf.Min(b.extents.x, b.extents.z);
            const float probeRadius = 0.12f;
            float castDist = radius + 0.25f;
            Vector3 footOrigin = new Vector3(b.center.x, b.min.y + probeRadius + 0.03f, b.center.z);

            // 1. Is something blocking the feet? Only act once the capsule is actually
            //    against the obstacle (the probe is thinner than the capsule).
            if (!Physics.SphereCast(footOrigin, probeRadius, dir, out RaycastHit low, castDist, GroundMask, QueryTriggerInteraction.Ignore)) { Step("no obstacle"); return; }
            if (low.distance > radius - probeRadius + 0.08f) { Step($"obstacle {low.collider.name} at {low.distance:F2} not yet in contact"); return; }
            // A walkable slope in front is not a step — the ground normal handles it.
            if (Vector3.Dot(low.normal, Vector3.up) >= walkableSlopeCos) { Step($"slope ahead {low.collider.name}"); return; }

            // 2. Is the space above the step clear? Only as far as the body needs to get onto
            //    the tread edge: probing the full cast distance found the NEXT riser of a steep
            //    flight (0.4 m treads) and refused the climb, wedging a sprinting player.
            Vector3 stepOrigin = footOrigin + Vector3.up * stepHeight;
            float clearance = low.distance + probeRadius * 2f + 0.05f;
            if (Physics.SphereCast(new Ray(stepOrigin, dir), probeRadius, clearance, GroundMask, QueryTriggerInteraction.Ignore)) { Step($"wall above step ({low.collider.name})"); return; }

            // 3. Find the step's top surface just past its edge.
            Vector3 topOrigin = stepOrigin + dir * (low.distance + probeRadius + 0.08f);
            if (!Physics.Raycast(topOrigin, Vector3.down, out RaycastHit top, stepHeight + probeRadius + 0.02f, GroundMask, QueryTriggerInteraction.Ignore)) { Step("no top surface"); return; }
            if (Vector3.Dot(top.normal, Vector3.up) < walkableSlopeCos) { Step("top not walkable"); return; }
            float rise = top.point.y - b.min.y;
            if (rise < 0.03f || rise > stepHeight) { Step($"rise {rise:F2} outside range (min.y {b.min.y:F2}, top {top.point.y:F2})"); return; }

            // 4. Begin the climb.
            _stepping = true;
            _stepTargetY = top.point.y + 0.02f;
            _stepStartTime = Time.time;
            Step($"step {rise:F2} begun at x {rb.position.x:F2}");
            ContinueStep();
        }

        /// <summary>One tick of a climb: lift toward the tread, hold height, finish once the tread is underfoot.</summary>
        private void ContinueStep()
        {
            bool inputGone = _targetMoveVector.sqrMagnitude < 0.01f && _moveDirection.sqrMagnitude < 0.01f;
            if (inputGone || isControlBlocked) { _stepping = false; Step("step abandoned (no input)"); return; }

            Bounds b = _capsule.bounds;
            float bottom = b.min.y;
            float remaining = _stepTargetY - bottom;
            float lift = 0f;
            if (remaining > 0.005f)
            {
                lift = Mathf.Min(remaining, stepClimbSpeed * Time.fixedDeltaTime);
                rb.position += Vector3.up * lift;
                _steppedThisFrame = true;
            }
            Vector3 v = rb.linearVelocity; v.y = Mathf.Max(0f, v.y);
            rb.linearVelocity = v;
            _groundNormal = Vector3.up;

            // Finished once walkable ground at (about) the tread height is under the body.
            float radius = Mathf.Min(b.extents.x, b.extents.z) * 0.9f;
            Vector3 origin = new Vector3(b.center.x, bottom + lift + radius + 0.05f, b.center.z);
            if (remaining <= 0.06f &&
                Physics.SphereCast(origin, radius, Vector3.down, out RaycastHit hit, 0.14f, GroundMask, QueryTriggerInteraction.Ignore) &&
                Vector3.Dot(hit.normal, Vector3.up) >= walkableSlopeCos && hit.point.y >= _stepTargetY - 0.08f)
            {
                _stepping = false;
                _groundNormal = hit.normal;
                Step($"step done at x {rb.position.x:F2}");
            }
            else Step($"stepping: {remaining:F2} m to go");
        }

        private void HandleJump(InputAction.CallbackContext context)
        {
            if (isControlBlocked || (_combat != null && _combat.IsDodging)) return;
            _jumpBufferedUntil = Time.time + .12f;
        }

        private void HandleJumpReleased(InputAction.CallbackContext context)
        {
            // Variable jump height: a tap gives a hop, a hold gives the full arc.
            if (_isGrounded || !_jumpConsumed) return;
            Vector3 v = rb.linearVelocity;
            if (v.y > 1f) { v.y *= jumpCutMultiplier; rb.linearVelocity = v; }
        }

        private void UpdateAnimation()
        {
            if (animator == null) return;

            Vector3 horizontalVelocity = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z);
            animator.SetFloat(SpeedHash, horizontalVelocity.magnitude, .085f, Time.fixedDeltaTime);
            animator.SetBool(GroundedHash, _isGrounded || IsSwimming); // Water uses locomotion without ground IK or fall poses.
        }

        public bool IsGrounded() => _isGrounded;

        private bool ProbeGround()
        {
            // Uphill travel has positive vertical velocity too. Only suppress
            // the probe during a rising jump, not while following a slope.
            if (_capsule == null || (rb.linearVelocity.y > .1f && (!_isGrounded || _jumpConsumed))) return false;
            Bounds bounds = _capsule.bounds;
            float radius = Mathf.Min(bounds.extents.x, bounds.extents.z) * .9f;
            Vector3 origin = new Vector3(bounds.center.x, bounds.min.y + radius + .05f, bounds.center.z);
            // Wide enough that a 0.5 m capsule resting on a 45° slope still counts as grounded
            // (the probe sphere is smaller than the capsule, so the vertical gap grows with slope).
            const float contactDistance = .18f;
            // Going downhill or down stairs, the capsule momentarily leaves the ground.
            // Snap it back down instead of flickering into the Fall state.
            bool canSnap = _wasGrounded && !_jumpConsumed && rb.linearVelocity.y <= 0.5f;
            float probeDistance = canSnap ? contactDistance + groundSnapDistance : contactDistance;
            if (Physics.SphereCast(origin, radius, Vector3.down, out RaycastHit hit, probeDistance,
                GroundMask, QueryTriggerInteraction.Ignore) && Vector3.Dot(hit.normal, Vector3.up) >= walkableSlopeCos)
            {
                if (hit.distance > contactDistance)
                {
                    rb.position += Vector3.down * (hit.distance - .05f);
                    Vector3 v = rb.linearVelocity; v.y = Mathf.Min(v.y, 0f); rb.linearVelocity = v;
                    _groundGap = 0f;
                }
                else _groundGap = Mathf.Max(0f, hit.distance - .05f);
                _groundNormal = hit.normal;
                return true;
            }
            _groundNormal = Vector3.up;
            _groundGap = float.PositiveInfinity;
            return false;
        }

        private void ReceiveMeditationToggled(MeditationToggledEvent value) => HandleMeditationBlock(value.IsMeditating);

        private void HandleMeditationBlock(bool meditating)
        {
            _meditating = meditating;
            if (meditating) _sprintToggled = false;
            SetControlBlocked(_dead || _meditating);
        }

        private void HandlePlayerDied(PlayerDiedEvent _)
        {
            _dead = true;
            SetControlBlocked(true);
        }

        private void HandlePlayerRespawned(PlayerRespawnedEvent _)
        {
            _dead = false;
            SetControlBlocked(_meditating);
        }

        private void SetControlBlocked(bool blocked)
        {
            isControlBlocked = blocked;
            if (blocked)
            {
                _jumpBufferedUntil = float.NegativeInfinity;
                _moveDirection    = Vector2.zero;
                _targetMoveVector = Vector3.zero;
                rb.linearVelocity = new Vector3(0, rb.linearVelocity.y, 0);

                // Update is skipped while blocked — freeze the locomotion animation
                // explicitly so the character doesn't keep walking in place.
                if (animator != null)
                    animator.SetFloat(SpeedHash, 0f);
            }
        }
    }
}
