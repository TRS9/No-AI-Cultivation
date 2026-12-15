using UnityEngine;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Effects
{
    /// <summary>Preloaded once for Boot and direct scene entry. Asset references keep shader variants in builds.</summary>
    public sealed class VisualLibrary : ScriptableObject
    {
        private static VisualLibrary _current;
        private void OnEnable() => _current = this;
        private void OnDisable()
        {
            if (_current == this) _current = null;
        }

        public static VisualLibrary Current
        {
            get
            {
#if UNITY_EDITOR
                if (!_current)
                    _current = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualLibrary>("Assets/_Project/Settings/VisualLibrary.asset");
#endif
                if (!_current) throw new System.InvalidOperationException("VisualLibrary is missing from preloaded assets.");
                return _current;
            }
        }

        public CultivationGame.Data.VfxLibrary effects;
        [SerializeField] private Material _flowLine;
        public Material FlowLine => _flowLine;
        [SerializeField] private Material _qiBolt;
        public Material QiBolt => _qiBolt;
        [SerializeField] private Material _qiRune;
        public Material QiRune => _qiRune;
        [SerializeField] private Material _additiveParticles;
        public Material AdditiveParticles => _additiveParticles;
        [SerializeField] private Material _buildHover;
        public Material BuildHover => _buildHover;
        [SerializeField] private Material _bronze;
        public Material Bronze => _bronze;
        [SerializeField] private Material _iron;
        public Material Iron => _iron;
        [SerializeField] private Material _qiFlow;
        public Material QiFlow => _qiFlow;
        [SerializeField] private Material _meadow;
        public Material Meadow => _meadow;
        [SerializeField] private GameObject _returnGate;
        public GameObject ReturnGate => _returnGate;
        [SerializeField] private Material _waystone;
        public Material Waystone => _waystone;
    }
}
