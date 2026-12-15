using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using CultivationGame.Core;
using CultivationGame.Player;

namespace CultivationGame.Tests
{
    public class PlayerMovementTests
    {
        private GameObject root, floor, camera;
        private PlayerMovement movement;
        private Keyboard keyboard;
        private InputActionAsset actions;
        private InputActionReference move, jump, sprint;
        private PhysicsMaterial movementMaterial;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            keyboard = InputSystem.AddDevice<Keyboard>();
            actions = ScriptableObject.CreateInstance<InputActionAsset>();
            var map = actions.AddActionMap("TestPlayer");
            var moving = map.AddAction("Move", InputActionType.Value);
            moving.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w");
            move = InputActionReference.Create(moving);
            jump = InputActionReference.Create(map.AddAction("Jump", InputActionType.Button, "<Keyboard>/space"));
            sprint = InputActionReference.Create(map.AddAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift"));
            actions.devices = new UnityEngine.InputSystem.Utilities.ReadOnlyArray<InputDevice>(new InputDevice[] { keyboard });
            actions.Enable();
            camera = new GameObject("Movement test camera", typeof(Camera)); camera.tag = "MainCamera";
            floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0, -.5f, 0); floor.transform.localScale = new Vector3(60, 1, 60);
            root = new GameObject("Movement test player", typeof(CapsuleCollider), typeof(Rigidbody));
            root.transform.position = new Vector3(0, 1, 0);
            root.GetComponent<CapsuleCollider>().height = 2;
            // Match the scene capsule: motor braking owns ground friction.
            movementMaterial = new PhysicsMaterial("Movement test friction")
            { staticFriction = 0, dynamicFriction = 0, frictionCombine = PhysicsMaterialCombine.Minimum };
            root.GetComponent<CapsuleCollider>().sharedMaterial = movementMaterial;
            var body = root.GetComponent<Rigidbody>(); body.constraints = RigidbodyConstraints.FreezeRotation;
            movement = root.AddComponent<PlayerMovement>(); movement.enabled = false;
            movement.rb = body; movement.move = move; movement.jump = jump; movement.sprint = sprint;
            movement.moveSpeed = 1.8f; movement.sprintSpeed = 4.8f; movement.jumpForce = 6; movement.groundLayer = 1;
            movement.enabled = true;
            yield return new WaitForSeconds(.15f);
            Assert.That(movement.IsGrounded(), Is.True, "Player should start grounded on the test floor.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(root); Object.Destroy(floor); Object.Destroy(camera);
            yield return null;
            actions.Disable(); InputSystem.RemoveDevice(keyboard);
            Object.Destroy(move); Object.Destroy(jump); Object.Destroy(sprint); Object.Destroy(actions);
            Object.Destroy(movementMaterial);
        }

        [UnityTest]
        public IEnumerator DeepWater_FloatsMovesAndRespectsMeditationBlocking()
        {
            var lake=new GameObject("Movement test water");lake.transform.position=Vector3.up*3;
            var water=lake.AddComponent<WaterVolume>();water.size=new Vector2(20,20);water.depth=5;
            try
            {
                movement.rb.position=new Vector3(0,2.6f,0);movement.rb.linearVelocity=Vector3.zero;Physics.SyncTransforms();
                yield return new WaitForSeconds(2);
                Assert.That(movement.IsSwimming,Is.True);
                Assert.That(movement.rb.position.y,Is.EqualTo(2.64f).Within(.15f));
                Assert.That(Mathf.Abs(movement.rb.linearVelocity.y),Is.LessThan(.15f));
                float before=movement.rb.position.z;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));yield return new WaitForSeconds(1.2f);
                Assert.That(movement.rb.position.z-before,Is.GreaterThan(1));
                MeditationToggledEvent.Publish(true);yield return new WaitForSeconds(.5f);
                Assert.That(new Vector2(movement.rb.linearVelocity.x,movement.rb.linearVelocity.z).magnitude,Is.LessThan(.05f));
                Assert.That(movement.IsSwimming,Is.True,"Blocking input must retain buoyancy.");
            }
            finally{MeditationToggledEvent.Publish(false);Object.Destroy(lake);}
        }

        [UnityTest]
        public IEnumerator ShallowWater_WadesOnTheFloorWithoutTreatingWaterAsGround()
        {
            var lake=new GameObject("Shallow test water");lake.transform.position=Vector3.up*.5f;
            var water=lake.AddComponent<WaterVolume>();water.size=new Vector2(20,20);water.depth=5;
            try
            {
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));yield return new WaitForSeconds(1);
                Assert.That(movement.IsSwimming,Is.False);
                Assert.That(movement.IsGrounded(),Is.True);
                Assert.That(movement.WaterImmersion,Is.InRange(.2f,.3f));
                Assert.That(movement.rb.linearVelocity.z,Is.InRange(1.4f,1.7f));
                water.enabled=false;yield return new WaitForSeconds(.4f);
                Assert.That(movement.WaterImmersion,Is.Zero);
                Assert.That(movement.rb.linearVelocity.z,Is.EqualTo(movement.moveSpeed).Within(.05f));
            }
            finally{Object.Destroy(lake);}
        }

        [UnityTest]
        public IEnumerator FloatingBody_SettlesAndFallsWhenWaterIsRemoved()
        {
            var lake=new GameObject("Buoyancy test water");lake.transform.position=Vector3.up*3;
            var water=lake.AddComponent<WaterVolume>();water.size=new Vector2(20,20);water.depth=5;
            var log=GameObject.CreatePrimitive(PrimitiveType.Cube);log.transform.position=new Vector3(5,3,0);
            var body=log.AddComponent<Rigidbody>();body.constraints=RigidbodyConstraints.FreezeRotation;log.AddComponent<WaterBuoyancy>();
            try
            {
                yield return new WaitForSeconds(3);
                Assert.That(body.position.y,Is.InRange(2.9f,3.2f));
                Assert.That(Mathf.Abs(body.linearVelocity.y),Is.LessThan(.1f));
                water.enabled=false;yield return new WaitForSeconds(.5f);
                Assert.That(body.position.y,Is.LessThan(2.5f));
            }
            finally{Object.Destroy(lake);Object.Destroy(log);}
        }

        [UnityTest]
        public IEnumerator RangedBolt_ReachesAnElevatedTargetAndStopsAtCover()
        {
            var target = new GameObject("Elevated projectile target", typeof(BoxCollider), typeof(CombatDamageProbe));
            target.transform.position = new Vector3(0, 4, 5);
            var cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cover.transform.position = new Vector3(0, 2.5f, 3);
            cover.transform.localScale = new Vector3(3, 5, .5f);
            cover.SetActive(false);
            var probe = target.GetComponent<CombatDamageProbe>();
            void Fire() => CultivationGame.Systems.EnemyProjectile.Launch(new Vector3(0, 1, 1), target.transform.position,
                20, 7, 1, root, Color.cyan);
            try
            {
                Physics.SyncTransforms();
                Fire();
                yield return new WaitForSeconds(.4f);
                Assert.That(probe.Hits, Is.EqualTo(1), "The bolt must aim at the target's height on uneven terrain.");
                Assert.That(probe.LastDamage, Is.EqualTo(7));
                cover.SetActive(true);
                Physics.SyncTransforms();
                Fire();
                yield return new WaitForSeconds(.4f);
                Assert.That(probe.Hits, Is.EqualTo(1), "Solid cover must stop the second bolt.");
            }
            finally
            {
                Object.Destroy(target); Object.Destroy(cover);
                foreach (var bolt in Object.FindObjectsByType<CultivationGame.Systems.EnemyProjectile>(FindObjectsSortMode.None)) Object.Destroy(bolt.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator HeavyAttack_BlockedInputCancelsChargeAndAReleasedChargePaysOnce()
        {
            var combat = AddCombat(out var attack, out var dodge);
            movement.staminaRegenRate = 0;
            movement.currentStamina = 50;
            int attacks = 0;
            System.Action<PlayerAttackEvent> swung = _ => attacks++;
            EventBus<PlayerAttackEvent>.Subscribe(swung);
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F));
                yield return new WaitForSeconds(.45f);
                Assert.That(combat.ChargeProgress, Is.GreaterThan(.1f));
                attack.action.Disable(); // Inventory/pause disable the player action map.
                yield return null; yield return null;
                Assert.That(combat.ChargeProgress, Is.Zero);
                Assert.That(combat.IsAttacking, Is.False);
                Assert.That(attacks, Is.Zero, "Disabling input must cancel, not release, a held attack.");
                Assert.That(movement.currentStamina, Is.EqualTo(50));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                attack.action.Enable();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F));
                yield return new WaitForSeconds(1f);
                Assert.That(combat.ChargeProgress, Is.EqualTo(1));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null; yield return null;
                Assert.That(attacks, Is.EqualTo(1));
                Assert.That(movement.currentStamina, Is.EqualTo(25).Within(.001));
                yield return new WaitForSeconds(.45f);
                Assert.That(attacks, Is.EqualTo(1));
            }
            finally { EventBus<PlayerAttackEvent>.Unsubscribe(swung); Object.Destroy(attack); Object.Destroy(dodge); }
        }

        [UnityTest]
        public IEnumerator PerfectDodge_OnlyRefundsOnceAndOnlyInsideItsInvulnerabilityWindow()
        {
            var combat = AddCombat(out var attack, out var dodge);
            movement.staminaRegenRate = 0;
            movement.currentStamina = 60;
            combat.hitKnockback = 0;
            combat.dodgeDuration = .6f;
            combat.dodgeInvulnerableStart = .2f;
            combat.dodgeInvulnerableEnd = .45f;
            try
            {
                combat.TakeDamage(10, null); // Post-hit grace overlaps the beginning of the roll.
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.C));
                yield return new WaitForSeconds(.04f);
                Assert.That(combat.IsDodging, Is.True);
                Assert.That(combat.IsDodgeInvulnerable, Is.False);
                combat.TakeDamage(10, null);
                Assert.That(movement.currentStamina, Is.EqualTo(40), "Post-hit grace must not earn a perfect-dodge reward.");
                yield return new WaitForSeconds(.22f);
                Assert.That(combat.IsDodgeInvulnerable, Is.True);
                combat.TakeDamage(10, null);
                Assert.That(movement.currentStamina, Is.EqualTo(55));
                combat.TakeDamage(10, null);
                combat.TakeDamage(10, null);
                Assert.That(movement.currentStamina, Is.EqualTo(55), "Several attacks inside one roll must not multiply its refund.");
                Assert.That(combat.healthSystem.CurrentHealth, Is.EqualTo(90));
            }
            finally { Object.Destroy(attack); Object.Destroy(dodge); }
        }

        [UnityTest]
        public IEnumerator Backstab_RequiresPositionBehindTargetAndImpactCannotRepeat()
        {
            var combat = AddCombat(out var attack, out var dodge);
            combat.enemyLayer = 1 << 17;
            combat.attackArc = 180;
            var target = new GameObject("Combat damage probe", typeof(BoxCollider), typeof(CombatDamageProbe));
            target.layer = 17;
            target.GetComponent<BoxCollider>().size = Vector3.one * .3f;
            target.transform.position = root.transform.position + new Vector3(1.1f, 0, .4f);
            var probe = target.GetComponent<CombatDamageProbe>();
            try
            {
                Physics.SyncTransforms();
                combat.PerformAttack(); combat.ApplyAttackHit();
                float ordinary = probe.LastDamage;
                Assert.That(ordinary, Is.GreaterThan(0));
                combat.ApplyAttackHit();
                Assert.That(probe.Hits, Is.EqualTo(1));
                yield return new WaitForSeconds(.45f);
                target.transform.position = root.transform.position + Vector3.forward;
                Physics.SyncTransforms();
                combat.PerformAttack(); combat.ApplyAttackHit();
                Assert.That(probe.LastDamage, Is.EqualTo(ordinary * combat.backstabMultiplier).Within(.001),
                    "Facing the same way beside a target is not a backstab; standing behind it is.");
                Assert.That(probe.Hits, Is.EqualTo(2));
                combat.enabled = false;
                combat.ApplyAttackHit();
                Assert.That(probe.Hits, Is.EqualTo(2), "A late animation event must not revive a canceled swing.");
            }
            finally { Object.Destroy(target); Object.Destroy(attack); Object.Destroy(dodge); }
        }

        private PlayerCombatController AddCombat(out InputActionReference attack, out InputActionReference dodge)
        {
            actions.Disable();
            var map = actions.FindActionMap("TestPlayer");
            attack = InputActionReference.Create(map.AddAction("Attack", InputActionType.Button, "<Keyboard>/f"));
            dodge = InputActionReference.Create(map.AddAction("Dodge", InputActionType.Button, "<Keyboard>/c"));
            var health = root.AddComponent<HealthSystem>();
            var combat = root.AddComponent<PlayerCombatController>();
            combat.enabled = false;
            combat.healthSystem = health; combat.attackAction = attack; combat.dodgeAction = dodge;
            combat.enabled = true;
            actions.Enable();
            return combat;
        }

        [UnityTest]
        public IEnumerator QiLeap_PersistsAboveFirstStage_AndAllowsOnlyOneAirJump()
        {
            var realm = ScriptableObject.CreateInstance<CultivationGame.Data.RealmDefinition>();
            var stats = root.AddComponent<PlayerStats>(); stats.currentRealm = realm;
            realm.realmIndex = 2; realm.grantsQiLeap = false;
            // The leap costs Qi, so a cultivator who can actually afford it is the
            // case this test is about. Starvation is covered separately below.
            realm.qiCapacity = 100; stats.currentQi = 50;
            try
            {
                Assert.That(movement.HasQiLeap, Is.True, "Stage II must retain the stage I unlock.");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                yield return new WaitForSeconds(.2f);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return new WaitForSeconds(.3f);
                float before = movement.rb.linearVelocity.y;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
                Assert.That(movement.rb.linearVelocity.y, Is.GreaterThan(5), "The second press must launch upward.");
                Assert.That(movement.rb.linearVelocity.y, Is.GreaterThan(before + 2));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return new WaitForSeconds(.1f);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
                Assert.That(movement.rb.linearVelocity.y, Is.LessThan(4), "A third press must not grant another leap.");
                realm.realmIndex = 0;
                Assert.That(movement.HasQiLeap, Is.False, "New Game's Mortal realm must not inherit the unlock.");
            }
            finally { Object.Destroy(realm); }
        }

        [UnityTest]
        public IEnumerator QiLeap_WithoutQi_DoesNotFireAndLeavesTheFallIntact()
        {
            var realm = ScriptableObject.CreateInstance<CultivationGame.Data.RealmDefinition>();
            var stats = root.AddComponent<PlayerStats>(); stats.currentRealm = realm;
            realm.realmIndex = 2; realm.grantsQiLeap = false;
            realm.qiCapacity = 100; realm.baseQiRate = 0; stats.currentQi = 0;
            try
            {
                Assert.That(movement.HasQiLeap, Is.True, "The unlock is a realm property, not a Qi check.");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                yield return new WaitForSeconds(.2f);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return new WaitForSeconds(.3f);
                float before = movement.rb.linearVelocity.y;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
                Assert.That(movement.rb.linearVelocity.y, Is.LessThan(before + 2),
                    "An unaffordable leap must not launch the player.");
            }
            finally { Object.Destroy(realm); }
        }

        [UnityTest]
        public IEnumerator Jump_HasBoundedHeight_AndSettlesWithoutHorizontalDrift()
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            float peak = 1, elapsed = 0;
            while (elapsed < 1.5f)
            {
                yield return new WaitForFixedUpdate(); elapsed += Time.fixedDeltaTime;
                peak = Mathf.Max(peak, root.transform.position.y);
            }
            Assert.That(peak - 1, Is.InRange(1.45f, 1.95f));
            Assert.That(movement.IsGrounded(), Is.True, "Holding Jump must not repeatedly launch the player.");
            Assert.That(root.transform.position.y, Is.EqualTo(1).Within(.06f));
            Assert.That(new Vector2(root.transform.position.x, root.transform.position.z).magnitude, Is.LessThan(.02f));
        }

        [UnityTest]
        public IEnumerator SprintRelease_BrakesWithinPointThreeFiveMetres()
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftShift));
            yield return new WaitForSeconds(.5f);
            Assert.That(new Vector2(movement.rb.linearVelocity.x, movement.rb.linearVelocity.z).magnitude, Is.GreaterThan(4.5f),
                $"position={root.transform.position}, velocity={movement.rb.linearVelocity}, ground={movement.IsGrounded()}, move={move.action.ReadValue<Vector2>()}, sprint={sprint.action.IsPressed()}, stamina={movement.currentStamina}, camera={Camera.main.transform.eulerAngles}, blocked={movement.IsControlBlocked}");
            Vector3 releasedAt = root.transform.position;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(.2f);
            Assert.That(new Vector2(movement.rb.linearVelocity.x, movement.rb.linearVelocity.z).magnitude, Is.LessThan(.05f));
            Assert.That(Vector3.Distance(root.transform.position, releasedAt), Is.LessThan(.35f));
        }

        [UnityTest]
        public IEnumerator UphillSprint_StaysGrounded()
        {
            floor.transform.rotation = Quaternion.Euler(-12, 0, 0);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.2f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftShift));
            int grounded = 0;
            float initialHeight = root.transform.position.y;
            for (int i = 0; i < 50; i++)
            {
                yield return new WaitForFixedUpdate();
                if (movement.IsGrounded()) grounded++;
            }
            Assert.That(root.transform.position.y - initialHeight, Is.GreaterThan(.4f));
            Assert.That(grounded, Is.GreaterThanOrEqualTo(45), "Slope travel must not repeatedly switch to Fall.");
        }

        [UnityTest]
        public IEnumerator MeditationAndDeath_BlockMovementAndJump_UntilBothAreCleared()
        {
            MeditationToggledEvent.Publish(true);
            PlayerDiedEvent.Publish();
            MeditationToggledEvent.Publish(false);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space));
            yield return new WaitForSeconds(.3f);
            Assert.That(movement.IsControlBlocked, Is.True);
            Assert.That(root.transform.position.y, Is.EqualTo(1).Within(.05f));
            Assert.That(root.transform.position.z, Is.EqualTo(0).Within(.03f));
            PlayerRespawnedEvent.Publish();
            Assert.That(movement.IsControlBlocked, Is.False);
        }

        [UnityTest]
        public IEnumerator HardLanding_PlantsFeetDespiteHeldForwardInput()
        {
            movement.rb.position = new Vector3(0, 8, 0);
            movement.rb.linearVelocity = new Vector3(0, -10, 4.8f);
            Physics.SyncTransforms();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftShift));
            float timeout = Time.time + 3;
            while (!movement.IsLandingLocked && Time.time < timeout) yield return new WaitForFixedUpdate();
            Assert.That(movement.IsLandingLocked, Is.True);
            Vector3 contact = movement.rb.position;
            while (movement.IsLandingLocked) yield return new WaitForFixedUpdate();
            Assert.That(Mathf.Abs(movement.rb.position.z - contact.z), Is.LessThan(.04f), "Recovery pose must not glide across the floor.");
            yield return new WaitForSeconds(.4f);
            Assert.That(movement.rb.position.z - contact.z, Is.GreaterThan(.2f), "Movement should resume after recovery.");
        }
    }

    public class CombatDamageProbe : MonoBehaviour, IDamageable
    {
        public bool IsDead => false;
        public int Hits { get; private set; }
        public float LastDamage { get; private set; }
        public void TakeDamage(float damage, GameObject attacker) { LastDamage = damage; Hits++; }
    }
}
