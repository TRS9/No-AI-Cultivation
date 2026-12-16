using UnityEngine;
using UnityEngine.InputSystem;
using CultivationGame.Core;

namespace CultivationGame.Player
{
    public sealed partial class PlayerLocomotion
    {
        private void Swim(float surface)
        {
            _isGrounded = _wasGrounded = _stepping = false;
            _fallDistance = 0;
            _lastVerticalVelocity = 0;
            _jumpConsumed = _qiLeapConsumed = false;
            _jumpBufferedUntil = float.NegativeInfinity;
            ComputeMoveVector();
            Vector3 velocity = Velocity;
            Vector3 target = isControlBlocked ? Vector3.zero : _targetMoveVector * moveSpeed * .8f;
            velocity.x = Mathf.MoveTowards(velocity.x, target.x, acceleration * .45f * Time.fixedDeltaTime);
            velocity.z = Mathf.MoveTowards(velocity.z, target.z, acceleration * .45f * Time.fixedDeltaTime);
            Velocity = velocity;
            float chest = _capsule.bounds.min.y + _capsule.bounds.size.y * .68f;
            float rise = !isControlBlocked && jump != null && jump.action.IsPressed() ? 3f : 0f;
            Velocity += Vector3.up * (((surface - chest) * 18f - velocity.y * 6f + rise) * Time.fixedDeltaTime);
            if (!isControlBlocked) ApplyRotation();
        }

        private void Launch(float force, bool qiLeap)
        {
            _jumpConsumed = true;
            _isGrounded = false;
            _wasGrounded = false;
            _jumpBufferedUntil = float.NegativeInfinity;
            _lastGroundedTime = float.NegativeInfinity;
            _turnUntil = float.NegativeInfinity;
            Vector3 velocity = Velocity;
            velocity.y = 0;
            Velocity = velocity;
            Velocity += Vector3.up * force;
            if (qiLeap) QiLeapEvent.Publish(transform.position);
            Launched?.Invoke(qiLeap);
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
                Velocity = new Vector3(0f, Velocity.y, 0f);
            }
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
            Vector3 horizontal = new Vector3(Velocity.x, 0, Velocity.z);
            float speed = horizontal.magnitude;
            float sign = Mathf.Sign(Vector3.Cross(facing, _targetMoveVector).y);

            if (speed >= pivotMinSpeed && Vector3.Angle(horizontal, _targetMoveVector) >= pivotAngle)
            {
                _turnUntil = Time.time + 0.3f;
                _turnStanding = false;
                TurnStarted?.Invoke(sign, true);
            }
            else if (speed < 0.6f && angle >= turnInPlaceAngle)
            {
                _turnUntil = Time.time + 0.33f;
                _turnStanding = true; // feet stay planted until the body faces the new direction
                TurnStarted?.Invoke(sign, false);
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
            if (!Physics.SphereCast(footOrigin, probeRadius, _targetMoveVector, out RaycastHit hit, radius + 0.2f, GroundMask,
                QueryTriggerInteraction.Ignore))
                return;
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

            if (isSprinting) _currentSpeed = sprintSpeed;
            else _currentSpeed = isGrounded ? moveSpeed : Mathf.Max(_currentSpeed, moveSpeed);
            _stamina.Advance(Time.fixedDeltaTime, EffectiveMaxStamina,
                isSprinting ? staminaDrainRate : 0f, staminaRegenRate, staminaRegenDelay);
        }

        private void ApplyMovement()
        {
            Vector3 velocity = Velocity;
            Vector3 horizontal = new Vector3(velocity.x, 0, velocity.z);
            float speedScale = _currentSpeed * _moveDirection.magnitude * CultivationBuffs.SpeedMultiplier * RealmSpeedFactor;
            Vector3 desired = _targetMoveVector * speedScale;
            float rate = _isGrounded ? (_moveDirection.sqrMagnitude > .01f ? acceleration : braking) : airAcceleration;
            // A pivot plants the feet: brake hard, then accelerate into the new direction.
            if (_isGrounded && IsTurning && Vector3.Dot(horizontal, desired) < 0f) { desired = Vector3.zero; rate = braking * 1.5f; }
            // Turn-in-place: no travel until the body faces where the input points.
            if (_turnStanding)
            {
                Vector3 facing = transform.forward; facing.y = 0f;
                if (!IsTurning || _targetMoveVector.sqrMagnitude < 0.01f || Vector3.Angle(facing, _targetMoveVector) < 35f)
                    _turnStanding = false;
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
                // Pin idle motion after braking. Let external impulses settle first.
                bool noInput = _moveDirection.sqrMagnitude <= .01f && !_stepping;
                if (noInput && new Vector2(next.x, next.z).sqrMagnitude < .3f * .3f && next.y < .5f)
                {
                    Velocity = Vector3.zero;
                    return;
                }
                // The ground probe handles snapping. A downward bias would accumulate on a kinematic body.
                // Follow the supporting plane over a crest. A jump has already left this branch.
                next.y = -(next.x * _groundNormal.x + next.z * _groundNormal.z) / Mathf.Max(.01f, _groundNormal.y);
                Velocity = next;
                return;
            }
            horizontal = Vector3.MoveTowards(horizontal, desired, rate * Time.fixedDeltaTime);
            if (isControlBlocked) horizontal = Vector3.zero;
            Velocity = new Vector3(horizontal.x, velocity.y, horizontal.z);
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
            Vector3 horizontal = new Vector3(Velocity.x, 0, Velocity.z);
            if (horizontal.sqrMagnitude < 0.04f) { Step("not moving"); return; }
            Vector3 dir = horizontal.normalized;
            Bounds b = _capsule.bounds;
            float radius = Mathf.Min(b.extents.x, b.extents.z);
            const float probeRadius = 0.12f;
            float castDist = radius + 0.25f;
            Vector3 footOrigin = new Vector3(b.center.x, b.min.y + probeRadius + 0.03f, b.center.z);

            // 1. Is something blocking the feet? Only act once the capsule is actually
            //    against the obstacle (the probe is thinner than the capsule).
            if (!Physics.SphereCast(footOrigin, probeRadius, dir, out RaycastHit low, castDist, GroundMask, QueryTriggerInteraction.Ignore))
            {
                Step("no obstacle");
                return;
            }
            if (low.distance > radius - probeRadius + 0.08f)
            {
                Step($"obstacle {low.collider.name} at {low.distance:F2} not yet in contact");
                return;
            }
            // A walkable slope in front is not a step — the ground normal handles it.
            if (Vector3.Dot(low.normal, Vector3.up) >= walkableSlopeCos) { Step($"slope ahead {low.collider.name}"); return; }

            // 2. Is the space above the step clear? Only as far as the body needs to get onto
            //    the tread edge: probing the full cast distance found the NEXT riser of a steep
            //    flight (0.4 m treads) and refused the climb, wedging a sprinting player.
            Vector3 stepOrigin = footOrigin + Vector3.up * stepHeight;
            float clearance = low.distance + probeRadius * 2f + 0.05f;
            if (Physics.SphereCast(new Ray(stepOrigin, dir), probeRadius, clearance, GroundMask, QueryTriggerInteraction.Ignore))
            {
                Step($"wall above step ({low.collider.name})");
                return;
            }

            // 3. Find the step's top surface just past its edge.
            Vector3 topOrigin = stepOrigin + dir * (low.distance + probeRadius + 0.08f);
            if (!Physics.Raycast(topOrigin, Vector3.down, out RaycastHit top, stepHeight + probeRadius + 0.02f, GroundMask,
                QueryTriggerInteraction.Ignore))
            {
                Step("no top surface");
                return;
            }
            if (Vector3.Dot(top.normal, Vector3.up) < walkableSlopeCos) { Step("top not walkable"); return; }
            float rise = top.point.y - b.min.y;
            if (rise < 0.03f || rise > stepHeight + .002f)
            {
                Step($"rise {rise:F2} outside range (min.y {b.min.y:F2}, top {top.point.y:F2})");
                return;
            }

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
                if (!_motor.CanLift(lift))
                {
                    _stepping = false;
                    Step("overhead clearance");
                    return;
                }
                rb.position += Vector3.up * lift;
                _steppedThisFrame = true;
            }
            Vector3 v = Velocity; v.y = Mathf.Max(0f, v.y);
            Velocity = v;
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
            Vector3 v = Velocity;
            if (v.y > 1f) { v.y *= jumpCutMultiplier; Velocity = v; }
        }

        public bool IsGrounded() => _isGrounded;

        private bool ProbeGround()
        {
            if (_capsule == null || (Velocity.y > .1f && (!_isGrounded || _jumpConsumed))) return false;
            bool canSnap = _wasGrounded && !_jumpConsumed;
            bool hit = _motor.ProbeGround(canSnap ? groundSnapDistance : .032f, walkableSlopeCos);
            _groundNormal = _motor.GroundNormal;
            return hit;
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
                Velocity = new Vector3(0, Velocity.y, 0);
            }
        }
    }
}
