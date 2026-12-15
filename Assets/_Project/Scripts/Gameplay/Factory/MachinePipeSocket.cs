using UnityEngine;

namespace CultivationGame.Systems
{
    /// <summary>Directional attachment. Assign exactly one role; local forward points out of its face.</summary>
    public sealed class MachinePipeSocket : MonoBehaviour
    {
        public bool acceptsInput = true;
        public bool providesOutput;
    }
}
