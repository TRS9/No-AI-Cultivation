using System;
using UnityEngine;

namespace CultivationGame.Core
{
    [CreateAssetMenu(menuName = "Cultivation/Pool configuration")]
    public sealed class PoolConfig : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            [SerializeField] private GameObject _prefab;
            [SerializeField, Range(0, 1024)] private int _count;
            public GameObject Prefab => _prefab;
            public int Count => _count;
        }

        [SerializeField] private Entry[] _entries = Array.Empty<Entry>();
        public System.Collections.Generic.IReadOnlyList<Entry> Entries => _entries;
    }
}
