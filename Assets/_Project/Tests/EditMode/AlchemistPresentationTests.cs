using System.Linq;
using System.Reflection;
using CultivationGame.Systems;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEditor.Animations;
using UnityEngine.Playables;
using UnityEngine.Animations;

namespace CultivationGame.Tests
{
    public class AlchemistPresentationTests
    {
        private const string Prefab = "Assets/_Project/Art/Characters/PrisonAlchemist/PrisonAlchemistVisual.prefab";

        [Test]
        public void PlayableMeshesHaveMetreScaleNormalizedWeightsAndSeparateEyeMaterials()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            var skins = root.GetComponentsInChildren<SkinnedMeshRenderer>().Where(s => s.GetComponent<Cloth>() == null).ToArray();
            Assert.That(skins.Length, Is.EqualTo(3));
            foreach (var skin in skins)
            {
                var mesh = skin.sharedMesh;
                float height = Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.y, mesh.bounds.size.z);
                Assert.That(height, Is.InRange(1.7f, 2.3f), "Exported unit changes must not collapse a mesh on the calibrated game skeleton.");
                Assert.That(mesh.uv.Length, Is.EqualTo(mesh.vertexCount));
                Assert.That(mesh.uv2.Length, Is.EqualTo(mesh.vertexCount));
                Assert.That(mesh.uv3.Length, Is.EqualTo(mesh.vertexCount));
                Assert.That(mesh.colors.All(c => c.r > .99f && c.g > .99f && c.b > .99f), Is.True, "An inherited colour layer must not replace the face mask.");
                Assert.That(mesh.colors.Any(c => c.a > .99f) && mesh.colors.Any(c => c.a < .01f), Is.True);
                Assert.That(mesh.boneWeights.All(w => Mathf.Abs(w.weight0 + w.weight1 + w.weight2 + w.weight3 - 1) < .002f), Is.True);
                Assert.That(skin.bones.All(b => b != null), Is.True);
                var skeleton = skin.bones;
                Assert.That(mesh.boneWeights.Count(w => skeleton[w.boneIndex0].name == "Root"), Is.Zero,
                    "Unbound hair tips stretch back to the character origin as the head moves.");
                Assert.That(mesh.GetBlendShapeIndex("Blink"), Is.GreaterThanOrEqualTo(0));
                Assert.That(mesh.subMeshCount, Is.EqualTo(3));
                Assert.That(skin.sharedMaterials[1].renderQueue, Is.GreaterThanOrEqualTo(3000));
                Assert.That(mesh.GetIndexCount(2), Is.GreaterThan(0));
            }
        }

        [Test]
        public void FabricUsesPinnedSingleSurfacesAndAnimatedBodyCollidersInEveryLod()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            var cloth = root.GetComponentsInChildren<Cloth>();
            Assert.That(cloth.Length, Is.EqualTo(3));
            Assert.That(root.GetComponent<CharacterFabric>(), Is.Not.Null);
            foreach (var surface in cloth)
            {
                var mesh = surface.GetComponent<SkinnedMeshRenderer>().sharedMesh;
                Assert.That(surface.coefficients.Length, Is.LessThanOrEqualTo(mesh.vertexCount));
                Assert.That(surface.coefficients.Count(c => c.maxDistance == 0), Is.GreaterThan(10));
                Assert.That(surface.coefficients.Count(c => c.maxDistance > .01f), Is.GreaterThan(10));
                Assert.That(surface.capsuleColliders.Length, Is.EqualTo(5));
                Assert.That(surface.capsuleColliders.All(c => c != null), Is.True);
                Assert.That(mesh.uv4.All(u => u.x > .5f), Is.True, "A face or accessory must never be part of the fabric simulation.");
                Assert.That(surface.clothSolverFrequency, Is.GreaterThanOrEqualTo(120));
                var bones = surface.GetComponent<SkinnedMeshRenderer>().bones;
                var bindings = mesh.boneWeights.Select(w => bones[w.boneIndex0].name).Distinct().ToList();
                foreach (string panel in new[] { "FrontL", "FrontR", "BackL", "BackR" })
                {
                    // The far mesh simplifies the middle row. Root and hem must still articulate.
                    Assert.That(bindings, Does.Contain($"Spring_Coat{panel}_0"), surface.name);
                    Assert.That(bindings, Does.Contain($"Spring_Coat{panel}_2"), surface.name);
                }
            }
            var lods = root.GetComponentInChildren<LODGroup>().GetLODs();
            Assert.That(lods.Length, Is.EqualTo(3));
            Assert.That(lods.All(l => l.renderers.Length == 2), Is.True);
        }

        [Test]
        public void IdleVariationsAndFingerMusclesRemainUsableAfterRetargeting()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/_Project/Art/Characters/Animations/AC_Player.controller");
            var tree = controller.layers[0].stateMachine.states.First(s => s.state.name == "IdleFidget").state.motion as BlendTree;
            Assert.That(tree, Is.Not.Null);
            Assert.That(tree.children.Select(c => c.motion.name), Is.EquivalentTo(new[]{"IdleFidget","IdleLook","IdleStretch"}));
            foreach (string name in new[]{"Idle","Walk","Run"})
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"Assets/_Project/Art/Characters/Animations/A_{name}.anim");
                var bindings = AnimationUtility.GetCurveBindings(clip).Where(b => b.type == typeof(Animator) && b.propertyName.Contains("Hand.") && b.propertyName.EndsWith(".Spread")).ToArray();
                Assert.That(bindings.Length, Is.GreaterThanOrEqualTo(8));
                foreach (var binding in bindings) Assert.That(AnimationUtility.GetEditorCurve(clip,binding).keys.All(k => k.value >= -1 && k.value <= 1), Is.True, name + ": " + binding.propertyName);
            }
        }

        [TestCase("Walk")]
        [TestCase("Run")]
        [TestCase("Sprint")]
        public void FrontHemsKeepDrapingAcrossTheStride(string name)
        {
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            var graph = PlayableGraph.Create();
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            try
            {
                var animator = root.GetComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"Assets/_Project/Art/Characters/Animations/A_{name}.anim");
                var output = AnimationPlayableOutput.Create(graph, "Drape", animator);
                output.SetSourcePlayable(AnimationClipPlayable.Create(graph, clip));
                var motion = root.GetComponent<CharacterSecondaryMotion>();
                motion.Configure();
                var hems = root.GetComponentsInChildren<Transform>().Where(t =>
                    t.name.StartsWith("Spring_CoatFront") && t.name.EndsWith("_2")).ToArray();
                Assert.That(hems.Length, Is.EqualTo(2));
                graph.Play();
                for (int i = 0; i < 75; i++)
                {
                    root.transform.position += Vector3.forward * (name == "Sprint" ? 6.5f : name == "Run" ? 4.8f : 1.6f) / 30;
                    graph.Evaluate(1f / 30);
                    motion.Simulate(1f / 30);
                    if (i < 5) continue;
                    foreach (var hem in hems)
                        Assert.Less(Vector3.Angle(hem.up, Vector3.down), 24, hem.name + " frame " + i);
                }
            }
            finally { graph.Destroy(); Object.DestroyImmediate(root); }
        }

        [TestCase("Walk")]
        [TestCase("Run")]
        [TestCase("Sprint")]
        public void LocomotionActuallyAnimatesTheTorso(string name)
        {
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            var graph = PlayableGraph.Create();graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            try
            {
                var animator=root.GetComponent<Animator>();animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>($"Assets/_Project/Art/Characters/Animations/A_{name}.anim");
                var playable=AnimationClipPlayable.Create(graph,clip);var output=AnimationPlayableOutput.Create(graph,"Torso review",animator);output.SetSourcePlayable(playable);graph.Play();
                var chest=animator.GetBoneTransform(HumanBodyBones.Chest);playable.SetTime(clip.length*.15);graph.Evaluate(0);var before=chest.localRotation;
                playable.SetTime(clip.length*.65);graph.Evaluate(0);
                Assert.That(Quaternion.Angle(before,chest.localRotation), Is.GreaterThan(3), "The actual imported humanoid pose must move its upper body.");
            }
            finally {graph.Destroy();Object.DestroyImmediate(root);}
        }

        [Test]
        public void TurningTheHeadUpdatesFaceLightWithoutErasingCombatOverrides()
        {
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            try
            {
                var animator = root.GetComponent<Animator>();
                var face = root.GetComponent<CharacterFaceLighting>();
                typeof(CharacterFaceLighting).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(face, null);
                var skin = root.GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.name.EndsWith("_Body"));
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", Color.red);
                block.SetColor("_EmissionColor", Color.cyan);
                skin.SetPropertyBlock(block);
                face.Refresh();
                skin.GetPropertyBlock(block);
                Vector3 before = block.GetVector("_FaceForward");
                animator.GetBoneTransform(HumanBodyBones.Head).rotation = Quaternion.AngleAxis(90, Vector3.up) * animator.GetBoneTransform(HumanBodyBones.Head).rotation;
                face.Refresh();
                skin.GetPropertyBlock(block);
                Assert.That(Vector3.Angle(before, block.GetVector("_FaceForward")), Is.GreaterThan(80));
                Assert.That(block.GetColor("_BaseColor"), Is.EqualTo(Color.red));
                Assert.That(block.GetColor("_EmissionColor"), Is.EqualTo(Color.cyan));
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
