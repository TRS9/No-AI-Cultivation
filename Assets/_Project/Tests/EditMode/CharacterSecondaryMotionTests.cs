using System.Linq;
using CultivationGame.Systems;
using NUnit.Framework;
using UnityEngine;

namespace CultivationGame.Tests
{
    public class CharacterSecondaryMotionTests
    {
        private GameObject actor;
        private CharacterSecondaryMotion motion;
        private Transform[] joints;

        [SetUp]
        public void CreateChain()
        {
            actor = new GameObject("Secondary motion stability");
            actor.AddComponent<Animator>();
            var parent = new GameObject("Hips").transform;
            parent.SetParent(actor.transform, false);
            parent.localPosition = Vector3.up;
            joints = new Transform[3];
            for (int i = 0; i < joints.Length; i++)
            {
                joints[i] = new GameObject("Spring_CoatFrontL_" + i).transform;
                joints[i].SetParent(parent, false);
                joints[i].localPosition = i == 0 ? Vector3.forward * .14f : Vector3.up * .19f;
                parent = joints[i];
            }
            motion = actor.AddComponent<CharacterSecondaryMotion>();
            motion.Configure();
            motion.ResetSimulation();
        }

        [TearDown] public void Cleanup() { if (actor != null) Object.DestroyImmediate(actor); }

        [Test]
        public void SprintTurnsRemainFiniteAndBoundedWithoutMovingTheActor()
        {
            float greatest = 0;
            for (int frame = 0; frame < 360; frame++)
            {
                actor.transform.position += Vector3.forward * (4.8f / 60);
                actor.transform.rotation = Quaternion.Euler(0, Mathf.Sin(frame * .04f) * 100, 0);
                var position = actor.transform.position;
                var rotation = actor.transform.rotation;
                motion.Simulate(1f / 60);
                Assert.That(actor.transform.position, Is.EqualTo(position));
                Assert.That(Quaternion.Angle(actor.transform.rotation, rotation), Is.LessThan(.001f));
                Assert.That(motion.MaximumDeflection, Is.LessThanOrEqualTo(36.01f));
                greatest = Mathf.Max(greatest, motion.MaximumDeflection);
                Assert.That(joints.All(j => !float.IsNaN(j.rotation.x) && !float.IsInfinity(j.rotation.x)), Is.True);
            }
            Assert.That(greatest, Is.GreaterThan(1), "The cloth must respond to movement, not stay rigid.");
            Assert.That(motion.JointCount, Is.EqualTo(3));
        }

        [Test]
        public void IndependentHairLocksDoNotAllSaturateDuringSteadySprint()
        {
            var tips = new Transform[3];
            for (int chain = 0; chain < 3; chain++)
            {
                Transform parent = actor.transform;
                for (int segment = 0; segment < 5; segment++)
                {
                    var bone = new GameObject($"Spring_Lock{chain:D2}_{segment}").transform;
                    bone.SetParent(parent, false);
                    bone.localPosition = segment == 0 ? new Vector3((chain - 1) * .04f, 1.8f, -.15f) : Vector3.up * (.08f + chain * .015f);
                    parent = bone;
                }
                tips[chain] = parent;
            }
            motion.Configure();motion.ResetSimulation();
            for (int frame = 0; frame < 300; frame++)
            {
                actor.transform.position += Vector3.forward * (4.8f / 60);
                motion.Simulate(1f / 60);
            }
            var angles = tips.Select(t => Quaternion.Angle(Quaternion.identity, t.localRotation)).ToArray();
            Assert.That(angles.All(a => float.IsFinite(a) && a <= 42.01f), Is.True);
            Assert.That(angles.Max() - angles.Min(), Is.GreaterThan(.5f), "Separate hair locks must bend independently.");
            Assert.That(angles.Count(a => a >= 41.8f), Is.LessThan(3), "Sprint velocity must not pin every tip against its angular limit.");
        }

        [Test]
        public void TeleportAndFrameStallResetTheSimulation()
        {
            motion.Simulate(1f / 60);
            int resets = motion.ResetCount;
            actor.transform.position = new Vector3(400, 5, 240);
            motion.Simulate(1f / 60);
            Assert.That(motion.ResetCount, Is.EqualTo(resets + 1));
            Assert.That(joints.All(j => Quaternion.Angle(j.localRotation, Quaternion.identity) < .01f), Is.True);
            motion.Simulate(.5f);
            Assert.That(motion.ResetCount, Is.EqualTo(resets + 2));
        }

        [Test]
        public void DisablingRestoresTheAuthoredPoseAndPauseDoesNotAdvanceIt()
        {
            actor.transform.position += Vector3.forward * .08f;
            motion.Simulate(1f / 60);
            Quaternion[] before = joints.Select(j => j.localRotation).ToArray();
            motion.Simulate(0);
            for (int i = 0; i < joints.Length; i++) Assert.That(Quaternion.Angle(before[i], joints[i].localRotation), Is.LessThan(.01f));
            // Edit mode does not send MonoBehaviour OnDisable without ExecuteAlways.
            typeof(CharacterSecondaryMotion).GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(motion, null);
            Assert.That(joints.All(j => Quaternion.Angle(j.localRotation, Quaternion.identity) < .01f), Is.True);
        }
    }
}
