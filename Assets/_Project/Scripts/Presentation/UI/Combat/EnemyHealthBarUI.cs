using UnityEngine;
using CultivationGame.Core;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Combat
{
    /// <summary>
    /// A small world-space health bar that floats above an enemy and billboards to the
    /// camera. Appears when the enemy takes damage and fades out again after a few
    /// seconds of quiet, so an untouched patrol adds no clutter to the screen.
    ///
    /// Builds its own geometry when <see cref="fillBar"/>/<see cref="container"/> are not
    /// assigned. No enemy prefab in the project carries a bar, so requiring authored
    /// children is what kept this component unused — the same self-bootstrapping pattern
    /// SpiritSenseVision uses.
    /// </summary>
    public class EnemyHealthBarUI : MonoBehaviour
    {
        [Header("References (optional — built at runtime when empty)")]
        [SerializeField] private Transform fillBar;
        [SerializeField] private Transform container;

        [Header("Settings")]
        [Tooltip("Offset above the enemy to display the health bar")]
        [UnityEngine.Serialization.FormerlySerializedAs("offset")]
        [SerializeField] private Vector3 _offset = new Vector3(0f, 2.2f, 0f);
        public Vector3 offset { get => _offset; set => _offset = value; }
        [Tooltip("Hide after this many seconds of no damage")]
        [UnityEngine.Serialization.FormerlySerializedAs("hideDelay")]
        [SerializeField] private float _hideDelay = 3f;
        public float hideDelay { get => _hideDelay; set => _hideDelay = value; }
        [Tooltip("World-space width and height of the generated bar.")]
        [UnityEngine.Serialization.FormerlySerializedAs("size")]
        [SerializeField] private Vector2 _size = new Vector2(1.1f, 0.12f);
        public Vector2 size { get => _size; set => _size = value; }

        private HealthSystem _healthSystem;
        private Camera _camera;
        private float _hideTimer;
        private bool _isVisible;
        private Renderer _fillRenderer;

        // Matches --health / --well in the UI design system, so the enemy bar reads as
        // part of the same interface as the player's own.
        private static readonly Color HealthColor = new Color(0.70f, 0.23f, 0.22f);
        private static readonly Color WellColor = new Color(0.04f, 0.07f, 0.04f, 0.85f);

        private void Awake()
        {
            _healthSystem = GetComponentInParent<HealthSystem>();

            if (container == null || fillBar == null) BuildBar();
            if (container != null) container.gameObject.SetActive(false);
        }

        /// <summary>
        /// Creates the background and fill quads. The fill is parented to a pivot placed
        /// at its left edge so scaling x shrinks it toward the left rather than the centre.
        /// </summary>
        private void BuildBar()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (shader == null) return;

            var root = new GameObject("HealthBar").transform;
            root.SetParent(transform, false);
            root.localPosition = offset;
            container = root;

            var background = GameObject.CreatePrimitive(PrimitiveType.Quad);
            background.name = "Background";
            StripCollider(background);
            background.transform.SetParent(root, false);
            background.transform.localScale = new Vector3(size.x, size.y, 1f);
            ApplyColor(background, shader, WellColor);

            // Pivot at the left edge: the fill quad is offset half its width inside it.
            var pivot = new GameObject("FillPivot").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(-size.x * 0.5f, 0f, -0.01f);
            fillBar = pivot;

            var fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fill.name = "Fill";
            StripCollider(fill);
            fill.transform.SetParent(pivot, false);
            fill.transform.localPosition = new Vector3(size.x * 0.5f, 0f, 0f);
            fill.transform.localScale = new Vector3(size.x, size.y * 0.8f, 1f);
            _fillRenderer = ApplyColor(fill, shader, HealthColor);
        }

        private static void StripCollider(GameObject go)
        {
            var collider = go.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
        }

        private static Renderer ApplyColor(GameObject go, Shader shader, Color color)
        {
            var renderer = go.GetComponent<Renderer>();
            if (renderer == null) return null;
            var material = new Material(shader);
            // URP Unlit uses _BaseColor; the built-in fallback uses _Color.
            if (material.HasProperty(ShaderIds.BaseColor)) material.SetColor(ShaderIds.BaseColor, color);
            if (material.HasProperty(ShaderIds.Color)) material.SetColor(ShaderIds.Color, color);
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private void OnEnable()
        {
            if (_healthSystem != null)
            {
                _healthSystem.OnHealthChanged += HandleHealthChanged;
                _healthSystem.OnDied += HandleDied;
            }
        }

        private void OnDisable()
        {
            if (_healthSystem != null)
            {
                _healthSystem.OnHealthChanged -= HandleHealthChanged;
                _healthSystem.OnDied -= HandleDied;
            }
        }

        private void LateUpdate()
        {
            if (!_isVisible || container == null) return;

            // Camera.main is re-resolved lazily: the player (and its camera) is replaced
            // on New Game and scene reloads, so a cached reference goes stale.
            if (_camera == null) _camera = Camera.main;
            if (_camera != null) container.rotation = _camera.transform.rotation;

            if (_hideTimer > 0f)
            {
                _hideTimer -= Time.deltaTime;
                if (_hideTimer <= 0f) SetVisible(false);
            }
        }

        private void HandleHealthChanged(float current, float max)
        {
            if (max <= 0f) return;

            float normalized = Mathf.Clamp01(current / max);
            if (fillBar != null)
                fillBar.localScale = new Vector3(normalized, 1f, 1f);

            // Low enemies shade toward the warning colour, so a nearly dead target is
            // readable at a glance without reading the bar's exact length.
            if (_fillRenderer != null && _fillRenderer.sharedMaterial != null)
            {
                Color tint = Color.Lerp(new Color(1f, 0.77f, 0.35f), HealthColor, normalized);
                if (_fillRenderer.sharedMaterial.HasProperty(ShaderIds.BaseColor))
                    _fillRenderer.sharedMaterial.SetColor(ShaderIds.BaseColor, tint);
                if (_fillRenderer.sharedMaterial.HasProperty(ShaderIds.Color))
                    _fillRenderer.sharedMaterial.SetColor(ShaderIds.Color, tint);
            }

            SetVisible(true);
            _hideTimer = hideDelay;
        }

        private void HandleDied()
        {
            if (fillBar != null)
                fillBar.localScale = new Vector3(0f, 1f, 1f);
            _hideTimer = 0.5f;
        }

        private void SetVisible(bool visible)
        {
            _isVisible = visible;
            if (container != null)
                container.gameObject.SetActive(visible);
        }
    }
}
