using System.Collections;
using System.Collections.Generic;
using CultivationGame.Core;
using CultivationGame.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CultivationGame.Tests
{
    public sealed class CharacterMotorTests
    {
        private readonly List<GameObject> _objects = new();
        private static readonly Vector3 Origin = new Vector3(300, 450, -300);
        private CharacterMotor _motor;
        private Rigidbody _body;
        private CapsuleCollider _capsule;
        private readonly WaitForFixedUpdate _step = new();

        private GameObject Box(Vector3 center, Vector3 size)
        {
            var obj = new GameObject("Motor test surface");
            _objects.Add(obj);
            obj.transform.position = Origin + center;
            obj.AddComponent<BoxCollider>().size = size;
            return obj;
        }

        [SetUp]
        public void SetUp()
        {
            var player = new GameObject("Motor probe");
            _objects.Add(player);
            player.transform.position = Origin + Vector3.up * .9f;
            _capsule = player.AddComponent<CapsuleCollider>();
            _capsule.height = 1.8f;
            _capsule.radius = .3f;
            _body = player.AddComponent<Rigidbody>();
            _motor = player.AddComponent<CharacterMotor>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in _objects) if (obj) Object.DestroyImmediate(obj);
            _objects.Clear();
        }

        [UnityTest]
        public IEnumerator CapsuleTraversesEightyCentimetreDoor()
        {
            Box(new Vector3(-.9f, 1, 2), new Vector3(1, 2, 3));
            Box(new Vector3(.9f, 1, 2), new Vector3(1, 2, 3));
            Physics.SyncTransforms();
            for (int i = 0; i < 50; i++)
            {
                _motor.BeginStep();
                _motor.Velocity = Vector3.forward * 5;
                _motor.Move(.02f, true, .643f);
                yield return _step;
            }
            Assert.That(_body.position.z - Origin.z, Is.GreaterThan(4.9f));
        }

        [UnityTest]
        public IEnumerator ShallowObliqueContactKeepsTangentialTravel()
        {
            Box(new Vector3(1.5f, 1, 4), new Vector3(1, 2, 12));
            Physics.SyncTransforms();
            for (int i = 0; i < 60; i++)
            {
                _motor.BeginStep();
                _motor.Velocity = Quaternion.Euler(0, 30, 0) * Vector3.forward * 5;
                _motor.Move(.02f, true, .643f);
                yield return _step;
            }
            Assert.That(_body.position.x - Origin.x, Is.InRange(.66f, .71f));
            Assert.That(_body.position.z - Origin.z, Is.GreaterThan(5f));
        }

        [UnityTest]
        public IEnumerator PlatformCarriesStandingCharacter()
        {
            var platform = Box(Vector3.down * .5f, new Vector3(4, 1, 4));
            var support = platform.AddComponent<Rigidbody>();
            support.isKinematic = true;
            Physics.SyncTransforms();
            _motor.BeginStep();
            Assert.IsTrue(_motor.ProbeGround(.25f, .643f));
            support.position += Vector3.right * .18f;
            yield return _step;
            _motor.BeginStep();
            Assert.That(_body.position.x - Origin.x, Is.EqualTo(.18f).Within(.002f));
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator AllStationRoofsSupportTheCapsuleWithinThreeCentimetres()
        {
            var guids = UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs/Machines" });
            Assert.That(guids.Length, Is.EqualTo(13));
            foreach (string guid in guids)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var instance = Object.Instantiate(prefab, Origin, Quaternion.identity);
                _objects.Add(instance);
                Physics.SyncTransforms();
                Collider top = null;
                foreach (var shape in instance.GetComponentsInChildren<Collider>())
                    if (!shape.isTrigger && (!top || shape.bounds.max.y > top.bounds.max.y)) top = shape;
                Assert.IsNotNull(top, path);
                var point = top.bounds.center;
                point.y = top.bounds.max.y;
                _body.position = point + Vector3.up * 1.1f;
                _motor.ResetMotion();
                _motor.BeginStep();
                Assert.IsTrue(_motor.ProbeGround(.25f, .643f), path);
                Assert.That(_body.position.y - .9f, Is.EqualTo(point.y).Within(.03f), path);
                instance.SetActive(false);
                yield return _step;
            }
        }
#endif
    }
}
