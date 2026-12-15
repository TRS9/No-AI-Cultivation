using UnityEngine;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Factory
{
    /// <summary>
    /// Persistent unique identifier for a placed machine instance.
    /// The base prefab stores an empty ID. Placement assigns a new ID and loading restores it.
    /// </summary>
    public partial class MachineGuid : MonoBehaviour
    {
        [SerializeField] private string guid;

        private static readonly System.Collections.Generic.HashSet<MachineGuid> active = new();
        public static System.Collections.Generic.IReadOnlyCollection<MachineGuid> Active => active;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => active.Clear();
        private void OnEnable() => active.Add(this);
        private void OnDisable() => active.Remove(this);

        public string Guid => guid;

        public static MachineGuid Ensure(GameObject owner)
        {
            if (!owner.TryGetComponent<MachineGuid>(out var identity)) identity = owner.AddComponent<MachineGuid>();
            if (string.IsNullOrEmpty(identity.Guid)) identity.AssignNewGuid();
            return identity;
        }

        public void AssignNewGuid()
        {
            guid = System.Guid.NewGuid().ToString();
        }

        public void SetGuid(string existingGuid)
        {
            guid = existingGuid;
        }
    }
}
