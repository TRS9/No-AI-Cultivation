using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CultivationGame.Tests
{
    /// <summary>
    /// Guards the wiring between the authored action clips and the player animator: every
    /// gameplay verb the code triggers must reach a state that actually has a motion, and
    /// the swings must carry the contact-frame event that deals their damage.
    /// </summary>
    public class PlayerAnimatorTests
    {
        private const string ControllerPath = "Assets/_Project/Art/Characters/Animations/PlayerAnimator.controller";
        private const string ModelPath = "Assets/_Project/Art/Characters/PrisonAlchemist/PrisonAlchemist.fbx";

        private static AnimatorController Controller => AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);

        private static AnimatorState FindState(string layer, string name)
        {
            var match = Controller.layers.First(l => l.name == layer).stateMachine.states.FirstOrDefault(s => s.state.name == name);
            return match.state;
        }

        [TestCase("Base Layer", "QiLeap")]
        [TestCase("Base Layer", "Breakthrough")]
        [TestCase("Base Layer", "GetUp")]
        [TestCase("Base Layer", "IdleFidget")]
        [TestCase("Base Layer", "Dodge")]
        [TestCase("Upper Body", "Attack2")]
        [TestCase("Upper Body", "HeavyCharge")]
        [TestCase("Upper Body", "HeavyAttack")]
        [TestCase("Upper Body", "Interact")]
        [TestCase("Upper Body", "Mine")]
        [TestCase("Upper Body", "DrinkPill")]
        [TestCase("Upper Body", "Cast")]
        public void ActionState_HasItsClip(string layer, string name)
        {
            var state = FindState(layer, name);
            Assert.That(state, Is.Not.Null, $"{layer}/{name} missing from the player animator");
            Assert.That(state.motion, Is.Not.Null, $"{layer}/{name} has no motion");
            Assert.That(state.motion.name, Is.EqualTo(name));
        }

        [TestCase("Attack2")]
        [TestCase("HeavyAttack")]
        [TestCase("Interact")]
        [TestCase("Mine")]
        [TestCase("DrinkPill")]
        [TestCase("Cast")]
        [TestCase("Breakthrough")]
        [TestCase("Fidget")]
        [TestCase("Charging")]
        [TestCase("Ascending")]
        public void CodeDrivenParameter_Exists(string parameter)
        {
            Assert.That(Controller.parameters.Any(p => p.name == parameter), Is.True, parameter);
        }

        [TestCase("Attack")]
        [TestCase("Attack2")]
        [TestCase("HeavyAttack")]
        public void Swing_HasImpactEvent(string clipName)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>().FirstOrDefault(c => c.name == clipName);
            Assert.That(clip, Is.Not.Null, clipName);
            Assert.That(clip.events.Any(e => e.functionName == "OnAttackImpact"), Is.True,
                $"{clipName} would never deal damage on its contact frame");
        }

        [Test]
        public void HeavyCharge_Loops()
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>().First(c => c.name == "HeavyCharge");
            Assert.That(clip.isLooping, Is.True);
        }

        [Test]
        public void Meditation_WaitsForBreakthroughBurst()
        {
            var toMeditate = Controller.layers[0].stateMachine.anyStateTransitions.First(t => t.destinationState.name == "Meditate");
            Assert.That(toMeditate.conditions.Any(c => c.parameter == "Ascending" && c.mode == AnimatorConditionMode.IfNot), Is.True);
        }
    }
}
