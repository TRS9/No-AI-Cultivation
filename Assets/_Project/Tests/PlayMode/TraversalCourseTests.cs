using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using CultivationGame.Player;
using CultivationGame.Systems;

namespace CultivationGame.Tests
{
    /// <summary>
    /// Drives the real PlayerLocomotion with keyboard input across the traversal course
    /// (stairs, slopes, ledges, beam). Uses the same primitives the in-scene course uses.
    /// </summary>
    public class TraversalCourseTests
    {
        private static readonly Vector3 Origin = new Vector3(100f, 0f, 100f);
        private GameObject root, floor, camera, course;
        private PlayerLocomotion movement;
        private Keyboard keyboard;
        private InputActionAsset actions;
        private InputActionReference move, jump, sprint;
        private PhysicsMaterial movementMaterial;
        private bool previousRunInBackground;
        private InputSettings.BackgroundBehavior previousBackgroundBehavior;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode previousEditorInputBehavior;
#endif

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // Simulated keyboard events must reach the motor even when the user
            // works in another app or the editor changes its focused panel.
            previousRunInBackground = Application.runInBackground;
            previousBackgroundBehavior = InputSystem.settings.backgroundBehavior;
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            previousEditorInputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            keyboard = InputSystem.AddDevice<Keyboard>();
            actions = ScriptableObject.CreateInstance<InputActionAsset>();
            var map = actions.AddActionMap("TestPlayer");
            var moving = map.AddAction("Move", InputActionType.Value);
            moving.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            move = InputActionReference.Create(moving);
            jump = InputActionReference.Create(map.AddAction("Jump", InputActionType.Button, "<Keyboard>/space"));
            sprint = InputActionReference.Create(map.AddAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift"));
            actions.devices = new UnityEngine.InputSystem.Utilities.ReadOnlyArray<InputDevice>(new InputDevice[] { keyboard });
            actions.Enable();

            camera = new GameObject("Course test camera", typeof(Camera)); camera.tag = "MainCamera";
            floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = Origin + new Vector3(40f, -.5f, 25f); floor.transform.localScale = new Vector3(160, 1, 120);
            course = TraversalCourseBuilder.Build(Origin, 0, null, null, false);

            root = new GameObject("Course test player", typeof(CapsuleCollider), typeof(Rigidbody));
            root.GetComponent<CapsuleCollider>().height = 2;
            movementMaterial = new PhysicsMaterial("Course test friction")
            { staticFriction = 0, dynamicFriction = 0, frictionCombine = PhysicsMaterialCombine.Minimum };
            root.GetComponent<CapsuleCollider>().sharedMaterial = movementMaterial;
            var body = root.GetComponent<Rigidbody>(); body.constraints = RigidbodyConstraints.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            movement = root.AddComponent<PlayerLocomotion>(); movement.enabled = false;
            // The challenge course includes a 45 cm flight. Exercise the configurable
            // step ceiling here while the shipped character uses a 35 cm step.
            movement.stepHeight = .48f;
            movement.rb = body; movement.move = move; movement.jump = jump; movement.sprint = sprint;
            movement.moveSpeed = 1.8f; movement.sprintSpeed = 4.8f; movement.jumpForce = 6; movement.groundLayer = 1;
            Place(Origin + new Vector3(0, 1, -5), Vector3.right);
            movement.enabled = true;
            yield return new WaitForSeconds(.15f);
            Assert.That(movement.IsGrounded(), Is.True, "Player should start grounded.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Object.Destroy(root); Object.Destroy(floor); Object.Destroy(camera); Object.Destroy(course);
            yield return null;
            actions.Disable(); InputSystem.RemoveDevice(keyboard);
            Object.Destroy(move); Object.Destroy(jump); Object.Destroy(sprint); Object.Destroy(actions);
            Object.Destroy(movementMaterial);
            Application.runInBackground = previousRunInBackground;
            InputSystem.settings.backgroundBehavior = previousBackgroundBehavior;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = previousEditorInputBehavior;
#endif
        }

        /// <summary>Teleports the player and points the camera so that W walks along 'facing'.</summary>
        private void Place(Vector3 position, Vector3 facing)
        {
            var rb = root.GetComponent<Rigidbody>();
            root.transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing));
            rb.position = position; rb.rotation = root.transform.rotation; movement.ResetMotion();
            camera.transform.position = position - facing * 4f + Vector3.up * 2f;
            camera.transform.rotation = Quaternion.LookRotation(facing);
            Physics.SyncTransforms();
        }

        private IEnumerator Hold(Key[] keys, float seconds, System.Action perFrame = null, System.Func<bool> stopWhen = null)
        {
            // Allow one input update for the preceding release before another press.
            // Otherwise a toggle binding can miss its rising edge across teleports.
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
                perFrame?.Invoke();
                if (stopWhen != null && stopWhen()) break;
            }
        }

        private string Where() => $"pos={root.transform.position} vel={movement.Velocity} grounded={movement.IsGrounded()} step='{movement.StepDebug}'";

        [UnityTest]
        public IEnumerator Stairs_EveryStepHeight_IsClimbedAndDescendedWithoutJumping()
        {
            for (int set = 0; set < TraversalCourseBuilder.StepHeights.Length; set++)
            {
                float h = TraversalCourseBuilder.StepHeights[set];
                Vector3 start = TraversalCourseBuilder.StairsStart(Origin, set);
                Place(start + new Vector3(-0.5f, 1f, 0f), Vector3.right);
                yield return new WaitForSeconds(.1f);
                float peak = 0f, maxUpVelocity = 0f; int groundedFrames = 0, frames = 0;
                yield return Hold(new[] { Key.W }, 5.5f, () =>
                {
                    peak = Mathf.Max(peak, root.transform.position.y - 1f);
                    maxUpVelocity = Mathf.Max(maxUpVelocity, movement.Velocity.y);
                    frames++; if (movement.IsGrounded()) groundedFrames++;
                });
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                float top = TraversalCourseBuilder.StepsPerFlight * h;
                Assert.That(peak, Is.GreaterThanOrEqualTo(top - .08f), $"Step height {h}: did not reach the landing (peak {peak:F2} of {top:F2}). {Where()}");
                Assert.That(root.transform.position.x - start.x, Is.GreaterThan(6.5f), $"Step height {h}: did not walk across the flight.");
                Assert.That(maxUpVelocity, Is.LessThan(3f), $"Step height {h}: stepping launched the body upward.");
                Assert.That((float)groundedFrames / frames, Is.GreaterThan(.85f), $"Step height {h}: too many airborne frames on stairs.");
            }
        }

        [UnityTest]
        public IEnumerator Stairs_EveryClimbableStepHeight_IsClimbedWhileSprinting()
        {
            movement.stepHeight = 0.42f; // sprint challenge includes the 35 cm flight
            for (int set = 0; set < TraversalCourseBuilder.StepHeights.Length; set++)
            {
                float h = TraversalCourseBuilder.StepHeights[set];
                if (h > movement.stepHeight) continue;
                Vector3 start = TraversalCourseBuilder.StairsStart(Origin, set);
                Place(start + new Vector3(-1.5f, 1f, 0f), Vector3.right);
                movement.currentStamina = movement.maxStamina;
                yield return new WaitForSeconds(.1f);
                float peak = 0f;
                var trace = new System.Collections.Generic.List<string>();
                int frames = 0;
                yield return Hold(new[] { Key.W, Key.LeftShift }, 3f, () =>
                {
                    peak = Mathf.Max(peak, root.transform.position.y - 1f);
                    if (++frames % 5 == 0) trace.Add($"f{frames}: x={root.transform.position.x - start.x:F2} y={root.transform.position.y - 1f:F2} vx={movement.Velocity.x:F2} g={movement.IsGrounded()} {movement.StepDebug}");
                });
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                float top = TraversalCourseBuilder.StepsPerFlight * h;
                Assert.That(peak, Is.GreaterThanOrEqualTo(top - .08f),
                    $"Step height {h}: sprinting got stuck on the stairs (peak {peak:F2} of {top:F2}). {Where()}\n" + string.Join("\n", trace.GetRange(0, Mathf.Min(24, trace.Count))));
            }

            // Steeper flights in the course: the tower's back stairs (0.3 m rise, 0.4 m tread)
            // and the four steps up to the beam (0.375 m rise, 0.5 m tread).
            var flights = new (string name, Vector3 start, Vector3 facing, float top, float seconds)[]
            {
                ("tower stairs", Origin + new Vector3(35f, 1f, TraversalCourseBuilder.LaneLedgesZ), Vector3.left, 4.5f, 4f),
                ("beam steps", Origin + new Vector3(-1f, 1f, TraversalCourseBuilder.LaneBeamZ), Vector3.right, TraversalCourseBuilder.BeamHeight, 1.3f),
            };
            foreach (var flight in flights)
            {
                Place(flight.start, flight.facing);
                movement.currentStamina = movement.maxStamina;
                yield return new WaitForSeconds(.1f);
                float peak = 0f;
                var trace = new System.Collections.Generic.List<string>();
                int frames = 0;
                yield return Hold(new[] { Key.W, Key.LeftShift }, flight.seconds, () =>
                {
                    peak = Mathf.Max(peak, root.transform.position.y - 1f);
                    if (++frames % 5 == 0) trace.Add($"f{frames}: x={root.transform.position.x - Origin.x:F2} y={root.transform.position.y - 1f:F2} vx={movement.Velocity.x:F2} g={movement.IsGrounded()} {movement.StepDebug}");
                });
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                Assert.That(peak, Is.GreaterThanOrEqualTo(flight.top - .1f),
                    $"{flight.name}: sprinting got stuck (peak {peak:F2} of {flight.top:F2}). {Where()}\n" + string.Join("\n", trace.GetRange(0, Mathf.Min(30, trace.Count))));
            }
        }

        [UnityTest]
        public IEnumerator StandingStill_OnStairsAndSlope_DoesNotSlide()
        {
            var spots = new System.Collections.Generic.List<(string name, Vector3 start, float stopAbove)>();
            foreach (int set in new[] { 1, 2 })
            {
                float h = TraversalCourseBuilder.StepHeights[set];
                spots.Add(($"stairs {h}", TraversalCourseBuilder.StairsStart(Origin, set) + new Vector3(-0.5f, 1f, 0f), 2.5f * h));
            }
            spots.Add(("30° slope", TraversalCourseBuilder.SlopeStart(Origin, 2) + new Vector3(-0.3f, 1f, 0f), 0.8f));

            foreach (var spot in spots)
            {
                Place(spot.start, Vector3.right);
                yield return new WaitForSeconds(.1f);
                yield return Hold(new[] { Key.W }, 4f, null, () => root.transform.position.y - 1f >= spot.stopAbove);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return new WaitForSeconds(.4f); // let the release decelerate and any half-climbed step settle
                Vector3 rest = root.transform.position;
                yield return new WaitForSeconds(3f);
                Vector3 now = root.transform.position;
                float horizontal = new Vector2(now.x - rest.x, now.z - rest.z).magnitude;
                Assert.That(rest.y - 1f, Is.GreaterThan(spot.stopAbove * .5f), $"{spot.name}: did not stop partway up. {Where()}");
                Assert.That(horizontal, Is.LessThan(.05f), $"{spot.name}: slid {horizontal:F2} m while standing still. {Where()}");
                Assert.That(rest.y - now.y, Is.LessThan(.05f), $"{spot.name}: sank {rest.y - now.y:F2} m while standing still. {Where()}");
            }
        }

        [UnityTest]
        public IEnumerator Jump_WorksWhileStandingOnAPlacedMachine()
        {
            // Placed machines live on the Interactable layer, not the ground layer.
            var machine = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                machine.layer = LayerMask.NameToLayer("Interactable");
                machine.transform.position = Origin + new Vector3(30f, .75f, -12f);
                machine.transform.localScale = new Vector3(3f, 1.5f, 3f);
                Place(Origin + new Vector3(30f, 2.6f, -12f), Vector3.right);
                yield return new WaitForSeconds(.4f);
                Assert.That(root.transform.position.y, Is.GreaterThan(2.3f), "The player should be standing on the machine.");
                Assert.That(movement.IsGrounded(), Is.True, $"Standing on a machine must count as grounded. {Where()}");
                float before = root.transform.position.y, peak = before;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                yield return Hold(new[] { Key.Space }, .5f, () => peak = Mathf.Max(peak, root.transform.position.y));
                Assert.That(peak - before, Is.GreaterThan(.8f), $"Jumping from on top of a machine did nothing. {Where()}");
            }
            finally { Object.Destroy(machine); }
        }

        [UnityTest]
        public IEnumerator Slopes_UpTo40Degrees_AreClimbed_And50DegreesIsNot()
        {
            for (int i = 0; i < TraversalCourseBuilder.SlopeAngles.Length; i++)
            {
                float angle = TraversalCourseBuilder.SlopeAngles[i];
                float rise = Mathf.Tan(angle * Mathf.Deg2Rad) * TraversalCourseBuilder.SlopeRun;
                Vector3 start = TraversalCourseBuilder.SlopeStart(Origin, i);
                Place(start + new Vector3(-0.3f, 1f, 0f), Vector3.right);
                movement.currentStamina = movement.maxStamina; // each ramp is a fresh sprint
                yield return new WaitForSeconds(.1f);
                float peak = 0f; int groundedFrames = 0, frames = 0;
                var trace = new System.Collections.Generic.List<string>();
                yield return Hold(new[] { Key.W, Key.LeftShift }, 4f, () =>
                {
                    peak = Mathf.Max(peak, root.transform.position.y - 1f);
                    frames++; if (movement.IsGrounded()) groundedFrames++;
                    if (frames % 10 == 0) trace.Add($"f{frames}: p=({root.transform.position.x - Origin.x:F2},{root.transform.position.y - 1f:F2}) v=({movement.Velocity.x:F2},{movement.Velocity.y:F2}) g={movement.IsGrounded()} st={movement.currentStamina:F0} {movement.StepDebug}");
                });
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                if (angle <= 40f)
                {
                    Assert.That(peak, Is.GreaterThanOrEqualTo(rise - .1f), $"{angle}°: did not reach the plateau (peak {peak:F2} of {rise:F2}). {Where()}\n" + string.Join("\n", trace.GetRange(Mathf.Max(0, trace.Count - 14), Mathf.Min(14, trace.Count))));
                    if (angle <= 30f)
                        Assert.That((float)groundedFrames / frames, Is.GreaterThan(.9f), $"{angle}°: left the ground while sprinting over the ramp.\n" + string.Join("\n",trace));
                }
                else
                {
                    Assert.That(peak, Is.LessThan(rise * .5f), $"{angle}°: a wall-steep slope was climbed (peak {peak:F2}).");
                }
            }
        }

        [UnityTest]
        public IEnumerator Downhill30_StaysGroundedWithoutFallFlicker()
        {
            float rise = Mathf.Tan(30f * Mathf.Deg2Rad) * TraversalCourseBuilder.SlopeRun;
            Vector3 start = TraversalCourseBuilder.SlopeStart(Origin, 2);
            // Plateau centre is 4 m past the ramp start; walk +X down the far ramp.
            Place(start + new Vector3(TraversalCourseBuilder.SlopeRun + 1f, rise + 1.05f, 0f), Vector3.right);
            yield return new WaitForSeconds(.2f);
            int groundedFrames = 0, frames = 0;
            var trace = new System.Collections.Generic.List<string>();
            yield return Hold(new[] { Key.W, Key.LeftShift }, 2.2f, () =>
            {
                frames++; if (movement.IsGrounded()) groundedFrames++;
                if (frames % 5 == 0) trace.Add($"f{frames}: p=({root.transform.position.x - Origin.x:F2},{root.transform.position.y - 1f:F2}) v=({movement.Velocity.x:F2},{movement.Velocity.y:F2}) g={movement.IsGrounded()} {movement.StepDebug}");
            }, () => root.transform.position.y < 1.15f); // stop at the bottom, before the next ramp
            Assert.That(root.transform.position.y, Is.LessThan(1.2f), "Did not walk down the ramp.\n" + string.Join("\n", trace));
            Assert.That((float)groundedFrames / frames, Is.GreaterThan(.92f), "Descending a 30° ramp should keep ground contact (snap), not bounce into Fall.");
        }

        [UnityTest]
        public IEnumerator Ledges_DropsLandSafely_And_TowerDropIsHardLanding()
        {
            Place(TraversalCourseBuilder.LedgeTop(Origin, 0) + new Vector3(-1f, 1f, 0f), Vector3.right);
            yield return new WaitForSeconds(.2f);
            float hardest = 0f;
            yield return Hold(new[] { Key.W }, 9f, () => hardest = Mathf.Max(hardest, movement.LastLandingStrength));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Assert.That(root.transform.position.y, Is.EqualTo(1f).Within(.15f), "Should have walked down every ledge to the ground.");
            Assert.That(hardest, Is.LessThan(.6f), "1.5 m drops must not count as hard landings.");

            // 4.5 m tower: walk off the back edge → hard landing with a control lockout.
            float towerX = 9.5f + TraversalCourseBuilder.LedgeHeights.Length * 3f + 4f;
            Place(Origin + new Vector3(towerX, 4.5f + 1f, TraversalCourseBuilder.LaneLedgesZ), Vector3.left);
            yield return new WaitForSeconds(.2f);
            bool locked = false; float strength = 0f;
            yield return Hold(new[] { Key.W }, 3f, () => { locked |= movement.IsLandingLocked; strength = Mathf.Max(strength, movement.LastLandingStrength); });
            Assert.That(root.transform.position.y, Is.LessThan(1.6f), "Should have dropped off the tower.");
            Assert.That(strength, Is.GreaterThan(.6f), "A 4.5 m fall must register as a hard landing.");
            Assert.That(locked, Is.True, "Hard landing must apply a short control lockout.");
        }

        [UnityTest]
        public IEnumerator Beam_NarrowPathWithGap_IsCrossedWithOneJump()
        {
            Vector3 start = TraversalCourseBuilder.BeamStart(Origin);
            Place(start + new Vector3(0f, 1.02f, 0f), Vector3.right);
            yield return new WaitForSeconds(.2f);
            float gapStart = Origin.x + 12.5f;
            bool jumped = false; float lowest = 10f; float lowestX = 0f;
            yield return Hold(new[] { Key.W }, 12f, () =>
            {
                if (root.transform.position.y < lowest) { lowest = root.transform.position.y; lowestX = root.transform.position.x - Origin.x; }
                // Jump at the very edge and hold Space past the apex (a release cuts the jump short).
                if (!jumped && root.transform.position.x > gapStart - .12f)
                {
                    jumped = true;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space));
                }
                else if (jumped && root.transform.position.x > gapStart + 1.3f)
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            }, () => root.transform.position.x > Origin.x + 20.5f);
            Assert.That(lowest, Is.GreaterThan(TraversalCourseBuilder.BeamHeight + .5f), $"Fell off the beam at x={lowestX:F2} (jumped={jumped}). {Where()}");
            Assert.That(root.transform.position.x, Is.GreaterThan(Origin.x + 20f), "Did not reach the far platform.");
        }

        [UnityTest]
        public IEnumerator TurnInPlace_ReversesFacingQuicklyWithoutDrift()
        {
            Vector3 start = Origin + new Vector3(30f, 1f, -6f);
            Place(start, Vector3.right);
            yield return new WaitForSeconds(.2f);
            bool turned = false;
            yield return Hold(new[] { Key.S }, .5f, () => turned |= movement.IsTurning);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Assert.That(turned, Is.True, "A 180° input while standing should trigger the turn-in-place step.");
            Assert.That(Vector3.Dot(root.transform.forward, Vector3.left), Is.GreaterThan(.95f), "Facing did not reverse.");
            Assert.That(Vector3.Distance(new Vector3(root.transform.position.x, 0, root.transform.position.z), new Vector3(start.x, 0, start.z)),
                Is.LessThan(.6f), "Turning in place drifted too far.");
        }

        [UnityTest]
        public IEnumerator Walls_HalfMetreWallBlocksWalking_AndIsJumpedOver()
        {
            Vector3 start = TraversalCourseBuilder.ObstaclesStart(Origin);
            Place(start + new Vector3(0f, 1f, 0f), Vector3.right);
            yield return new WaitForSeconds(.2f);
            yield return Hold(new[] { Key.W }, 2.5f);
            Assert.That(root.transform.position.x, Is.LessThan(Origin.x + 2.9f), "A 0.5 m wall must not be stepped over.");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space));
            yield return new WaitForFixedUpdate();
            yield return Hold(new[] { Key.W }, 2f);
            Assert.That(root.transform.position.x, Is.GreaterThan(Origin.x + 3.3f), "Jumping should clear the 0.5 m wall.");
        }
    }
}
