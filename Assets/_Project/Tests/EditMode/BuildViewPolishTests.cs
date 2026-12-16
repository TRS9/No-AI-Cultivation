using CultivationGame.Core;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using CultivationGame.Gameplay.Building;
using CultivationGame.Gameplay.Factory;

namespace CultivationGame.Tests
{
    public class BuildViewPolishTests
    {
        readonly List<Object> created = new();
        T Keep<T>(T value) where T : Object { created.Add(value); return value; }
        void Set(object o, string name, object value) => o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(o, value);
        [TearDown] public void Cleanup()
        {
            for (int i = created.Count - 1; i >= 0; i--) if (created[i] != null) { if (created[i] is GameObject go && go.TryGetComponent<BuildGridOverlay>(out var grid)) typeof(BuildGridOverlay).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(grid, null); Object.DestroyImmediate(created[i]); }
            created.Clear();
        }

        [Test]
        public void FirstPersonKeepsEyesInsideCapsuleClampsPitchAndRestoresRendering()
        {
            var player = Keep(new GameObject("Player"));
            var capsule = player.AddComponent<CapsuleCollider>();
            capsule.center = Vector3.up; capsule.height = 2;
            var body = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));
            body.transform.SetParent(player.transform, false);
            var renderer = body.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.TwoSided;
            var camera = Keep(new GameObject("Eye camera")).AddComponent<Camera>();
            camera.nearClipPlane = .3f;
            var view = new FirstPersonView(camera);
            view.Bind(player.transform);
            try
            {
                view.Activate(true);
                view.Look(new Vector2(35, 1000));
                player.transform.position = new Vector3(9, 4, 3);
                view.ApplyPose();
                Assert.That(camera.transform.position.y, Is.EqualTo(5.84f).Within(.001));
                Assert.That(Mathf.DeltaAngle(0, camera.transform.eulerAngles.x), Is.EqualTo(-80).Within(.001));
                Assert.That(renderer.shadowCastingMode, Is.EqualTo(ShadowCastingMode.ShadowsOnly));
                Assert.That(capsule.enabled, Is.True);
            }
            finally { view.Deactivate(); }
            Assert.That(renderer.shadowCastingMode, Is.EqualTo(ShadowCastingMode.TwoSided));
            Assert.That(camera.nearClipPlane, Is.EqualTo(.3f));
        }

        [Test]
        public void RebindingFirstPersonRestoresOldBodyAndTracksNewPlayer()
        {
            var oldPlayer = Keep(GameObject.CreatePrimitive(PrimitiveType.Capsule));
            var newPlayer = Keep(GameObject.CreatePrimitive(PrimitiveType.Capsule));
            newPlayer.transform.position = Vector3.right * 12;
            var camera = Keep(new GameObject("Camera")).AddComponent<Camera>();
            var view = new FirstPersonView(camera);
            view.Bind(oldPlayer.transform);
            try
            {
                view.Activate(true);
                view.Bind(newPlayer.transform);
                view.ApplyPose();
                Assert.That(oldPlayer.GetComponent<Renderer>().shadowCastingMode, Is.EqualTo(ShadowCastingMode.On));
                Assert.That(newPlayer.GetComponent<Renderer>().shadowCastingMode, Is.EqualTo(ShadowCastingMode.ShadowsOnly));
                Assert.That(camera.transform.position.x, Is.EqualTo(12));
            }
            finally { view.Deactivate(); }
        }

        [Test]
        public void PipeInteractionRaisesInspectorEvent()
        {
            var pipe = Keep(new GameObject("Pipe")).AddComponent<SpiritPipe>();
            MonoBehaviour interacted = null;
            void ReceiveMachineInteracted(MachineInteractedEvent value) => Capture(value.Machine.Resolve<UnityEngine.MonoBehaviour>());

            void Capture(MonoBehaviour value) => interacted = value;
            EventBus<MachineInteractedEvent>.Subscribe(ReceiveMachineInteracted);
            try { pipe.Interact(null); Assert.That(interacted, Is.SameAs(pipe)); }
            finally { EventBus<MachineInteractedEvent>.Unsubscribe(ReceiveMachineInteracted); }
        }

        [Test]
        public void GridFollowsRaisedGroundAndUsesTwoMeshesWithFadedEdges()
        {
            var ground = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));
            ground.transform.position = new Vector3(4000, -.5f, 4000);
            ground.transform.localScale = new Vector3(40, 1, 40);
            var rise = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));
            rise.transform.position = new Vector3(4001, .4f, 4000);
            rise.transform.localScale = new Vector3(2, .8f, 4);
            var rig = Keep(new GameObject("Grid"));
            var grid = rig.AddComponent<BuildGrid>();
            Set(grid, "terrainLayer", (LayerMask)1);
            var overlay = rig.AddComponent<BuildGridOverlay>();
            overlay.Configure(grid);
            Physics.SyncTransforms();
            overlay.SetVisible(true);
            overlay.SetFocus(new Vector3(4000, 0, 4000));
            var footprint = grid.GetFootprint(new Vector3(4001, 0, 4001), new Vector2Int(2, 2), 0);
            overlay.SetFootprint(footprint, false);
            var root = (GameObject)typeof(BuildGridOverlay).GetField("_root", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(overlay);
            Assert.That(root.GetComponentsInChildren<MeshRenderer>().Length, Is.EqualTo(2));
            Assert.That(root.GetComponentsInChildren<LineRenderer>().Length, Is.Zero);
            var mesh = root.transform.Find("Terrain grid").GetComponent<MeshFilter>().sharedMesh;
            Assert.That(mesh.vertices.Max(v => v.y), Is.GreaterThan(.8f));
            Assert.That(mesh.colors.Min(c => c.a), Is.LessThan(.01f));
            Assert.That(mesh.colors.Max(c => c.a), Is.GreaterThan(.4f));
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            Assert.That(Vector3.Cross(vertices[triangles[1]] - vertices[triangles[0]], vertices[triangles[2]] - vertices[triangles[0]]).y, Is.GreaterThan(0));
            overlay.SetVisible(false);
            Assert.That(root.activeSelf, Is.False);
        }

        [Test]
        public void GridDoesNotDrawFloatingLinesWhereGroundIsMissing()
        {
            var rig = Keep(new GameObject("Grid"));
            var grid = rig.AddComponent<BuildGrid>();
            Set(grid, "terrainLayer", (LayerMask)0);
            var overlay = rig.AddComponent<BuildGridOverlay>();
            overlay.Configure(grid); overlay.SetVisible(true); overlay.SetFocus(Vector3.zero);
            var root = (GameObject)typeof(BuildGridOverlay).GetField("_root", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(overlay);
            Assert.That(root.transform.Find("Terrain grid").GetComponent<MeshFilter>().sharedMesh.vertexCount, Is.Zero);
        }
    }
}


