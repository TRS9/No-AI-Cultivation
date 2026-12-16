using UnityEngine;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Factory
{
    /// <summary>Directional attachment. Assign exactly one role; local forward points out of its face.</summary>
    public sealed class MachinePipeSocket : MonoBehaviour
    {
        [UnityEngine.Serialization.FormerlySerializedAs("acceptsInput")]
        [SerializeField] private bool _acceptsInput = true;
        public bool acceptsInput { get => _acceptsInput; set => _acceptsInput = value; }
        [UnityEngine.Serialization.FormerlySerializedAs("providesOutput")]
        [SerializeField] private bool _providesOutput;
        public bool providesOutput { get => _providesOutput; set => _providesOutput = value; }
    }
}
