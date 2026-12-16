using CultivationGame.Core;
using UnityEngine;
using CultivationGame.Gameplay.Effects;

namespace CultivationGame.Systems
{
    /// <summary>
    /// A flat glowing rune laid on the ground, drawn with the QiRune shader. Either a
    /// one-shot pulse that expands and fades (breakthroughs, Qi Leaps, placements) or a
    /// held circle that fades in and out (meditation).
    /// </summary>
    public class GroundRune : MonoBehaviour
    {
        private static Material _template;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int RingSpeedId = Shader.PropertyToID("_RingSpeed");
        private static readonly int PhaseId = Shader.PropertyToID("_Phase");
        private static readonly RaycastHit[] Hits = new RaycastHit[16];
        private const int Grid = 8;
        private Mesh _mesh;
        private Vector3[] _vertices;
        private Transform _owner;
        private float _size, _surfaceAt, _surfaceSize;
        private Vector3 _lastAnchor;
        public float Intensity => _intensity;

        private Renderer _renderer;
        private MaterialPropertyBlock _block;
        private Color _tint;

        private bool _isPulse;
        private float _age, _duration, _startSize, _endSize;

        private float _intensity, _target;
        private const float FadeSpeed = 2.5f;

        /// <summary>Preloaded so the graph shader survives build stripping.</summary>
        public static Material Template
        {
            get
            {
                if (_template == null) _template = VisualLibrary.Current.QiRune;
                return _template;
            }
        }

        private static GameObject CreateSurface() =>
            new GameObject("Rune", typeof(MeshFilter), typeof(MeshRenderer), typeof(GroundRune));

        public static GroundRune Create(string name, Transform parent, Vector3 worldPosition, Color tint, float size)
        {
            if (Template == null) return null;
            var rune = PoolService.Rent<GroundRune>(CreateSurface, worldPosition, parent);
            var go = rune.gameObject;
            go.name = name;
            go.layer = LayerMask.NameToLayer("Ignore Raycast");
            rune._isPulse = false;
            rune._age = rune._intensity = rune._target = rune._surfaceAt = 0f;
            rune._renderer = go.GetComponent<Renderer>();
            rune._renderer.sharedMaterial = Template;
            rune._renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rune._renderer.receiveShadows = false;
            rune._block ??= new MaterialPropertyBlock();
            rune._block.Clear();
            rune._tint = tint;
            rune._owner = parent != null ? parent.root : null;
            rune._size = size;
            rune._block.SetFloat(RingSpeedId, .25f);
            if (!rune._mesh) rune.BuildMesh();
            rune.Conform();
            rune.Apply(0f);
            return rune;
        }

        /// <summary>Expanding ring that fades out and destroys itself.</summary>
        public static void Pulse(Vector3 groundPosition, Color tint, float startSize, float endSize, float duration, float ringSpeed = 2.5f)
        {
            var rune = Create("RunePulse", null, groundPosition, tint, startSize);
            if (rune == null) return;
            rune._isPulse = true;
            rune._duration = Mathf.Max(0.05f, duration);
            rune._startSize = startSize;
            rune._endSize = endSize;
            rune._block.SetFloat(RingSpeedId, ringSpeed);
            rune.Apply(1f);
        }

        /// <summary>Fades a held rune in or out.</summary>
        public void SetHeld(bool on)
        {
            _target = on ? 1f : 0f;
            if (on)
            {
                if (!gameObject.activeSelf) _age = 0;
                gameObject.SetActive(true);
                Conform();
            }
        }

        public void SetAnchor(Vector3 position) => transform.SetPositionAndRotation(position, Quaternion.identity);

        private void LateUpdate()
        {
            _age += Time.deltaTime;
            if (_isPulse)
            {
                float t = Mathf.Clamp01(_age / _duration);
                float eased = 1f - (1f - t) * (1f - t);
                _size = Mathf.Lerp(_startSize, _endSize, eased);
                Apply((1f - t) * (1f - t));
                if (Time.time >= _surfaceAt) Conform();
                // Sample terrain at a modest rate, but expand smoothly every frame.
                float scale = _size / Mathf.Max(.001f, _surfaceSize);
                transform.localScale = new Vector3(scale, 1, scale);
                if (t >= 1f) PoolService.Return(gameObject);
                return;
            }

            _intensity = Mathf.MoveTowards(_intensity, _target, Time.deltaTime * FadeSpeed);
            if ((transform.position - _lastAnchor).sqrMagnitude > .0025f && Time.time >= _surfaceAt) Conform();
            Apply(_intensity);
            if (_intensity <= 0f && _target <= 0f) gameObject.SetActive(false);
        }

        // The block is owned here and never read back from the renderer, so values set
        // once (ring speed) persist alongside the per-frame intensity.
        private void Apply(float intensity)
        {
            _block.SetColor(BaseColorId, _tint);
            _block.SetFloat(IntensityId, intensity);
            _block.SetFloat(PhaseId, _age);
            _renderer.SetPropertyBlock(_block);
        }

        private void BuildMesh()
        {
            _vertices = new Vector3[(Grid + 1) * (Grid + 1)];
            var uv = new Vector2[_vertices.Length];
            var triangles = new int[Grid * Grid * 6];
            for (int z = 0; z <= Grid; z++) for (int x = 0; x <= Grid; x++)
                uv[z * (Grid + 1) + x] = new Vector2((float)x / Grid, (float)z / Grid);
            int k = 0;
            for (int z = 0; z < Grid; z++) for (int x = 0; x < Grid; x++)
            {
                int a = z * (Grid + 1) + x, b = a + Grid + 1;
                triangles[k++] = a; triangles[k++] = b; triangles[k++] = a + 1;
                triangles[k++] = a + 1; triangles[k++] = b; triangles[k++] = b + 1;
            }
            _mesh = new Mesh { name = "Conforming Qi sigil" };
            _mesh.MarkDynamic(); _mesh.vertices = _vertices; _mesh.uv = uv; _mesh.triangles = triangles;
            GetComponent<MeshFilter>().sharedMesh = _mesh;
        }

        private void Conform()
        {
            transform.localScale = Vector3.one;
            var center = transform.position;
            // Nearby projection hugs slopes without dragging an airborne leap ring
            // down to the valley floor. A held rune ignores its player's colliders.
            for (int z = 0; z <= Grid; z++) for (int x = 0; x <= Grid; x++)
            {
                var p = center + new Vector3(((float)x / Grid - .5f) * _size, 0, ((float)z / Grid - .5f) * _size);
                int count = Physics.RaycastNonAlloc(p + Vector3.up * .65f, Vector3.down, Hits, 1.3f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float nearest = float.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    var hit = Hits[i];
                    if ((_owner != null && hit.transform.IsChildOf(_owner)) || hit.rigidbody != null || hit.normal.y < .45f) continue;
                    if (hit.distance >= nearest) continue;
                    nearest = hit.distance; p.y = hit.point.y;
                }
                p.y += .035f;
                _vertices[z * (Grid + 1) + x] = transform.InverseTransformPoint(p);
            }
            _mesh.vertices = _vertices; _mesh.RecalculateBounds(); _mesh.RecalculateNormals();
            _lastAnchor = center; _surfaceSize = _size; _surfaceAt = Time.time + .08f;
        }

        private void OnDestroy() { if (_mesh != null) Destroy(_mesh); }
    }
}
