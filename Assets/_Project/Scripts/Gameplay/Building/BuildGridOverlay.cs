using CultivationGame.Core;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using CultivationGame.Gameplay.Effects;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Building
{
    /// <summary>Terrain-following grid and footprint using two reusable meshes.
    /// Geometry updates only when the placement area or footprint changes.</summary>
    [DisallowMultipleComponent]
    public sealed class BuildGridOverlay : MonoBehaviour
    {
        [SerializeField, Range(2, 12)] private int radiusCells = 6;
        [SerializeField, Min(.001f)] private float lineWidth = .025f;
        [SerializeField] private Color lineColor = new(.35f, .95f, .85f, .45f);
        [SerializeField, Min(0f)] private float groundLift = .06f;

        private BuildGrid _grid;
        private GameObject _root;
        private Mesh _gridMesh, _footprintMesh;
        private Material _material;
        private Vector2Int _cell;
        private float _cellSize;
        private bool _gridDirty = true, _visible, _hasFootprint, _valid;
        private Bounds _footprint;
        private readonly List<Vector3> _vertices = new(12000);
        private readonly List<Color> _colors = new(12000);
        private readonly List<Vector2> _uvs = new(12000);
        private readonly List<int> _triangles = new(18000);

        public bool IsVisible => _visible;

        public void Configure(BuildGrid grid)
        {
            if (_grid != grid) _gridDirty = true;
            _grid = grid;
        }

        public void SetVisible(bool visible)
        {
            visible &= _grid != null;
            if (_visible == visible) return;
            _visible = visible;
            if (_visible) { EnsureMeshes(); _gridDirty = true; _hasFootprint = false; }
            if (_root != null) _root.SetActive(_visible);
        }

        public void SetFocus(Vector3 worldPosition)
        {
            if (!_visible || _grid == null) return;
            var cell = _grid.WorldToCell(worldPosition);
            if (!_gridDirty && cell == _cell && Mathf.Approximately(_cellSize, _grid.CellSize)) return;
            _cell = cell;
            _cellSize = Mathf.Max(.1f, _grid.CellSize);
            _gridDirty = false;
            RebuildGrid();
        }

        public void SetFootprint(Bounds footprint, bool valid)
        {
            if (!_visible) return;
            if (_hasFootprint && footprint == _footprint && valid == _valid) return;
            _footprint = footprint; _valid = valid; _hasFootprint = true;
            ClearGeometry();
            Color tint = valid ? new Color(.4f, 1f, .65f, .95f) : new Color(1f, .3f, .22f, .95f);
            var a = new Vector3(footprint.min.x, 0, footprint.min.z);
            var b = new Vector3(footprint.max.x, 0, footprint.min.z);
            var c = new Vector3(footprint.max.x, 0, footprint.max.z);
            var d = new Vector3(footprint.min.x, 0, footprint.max.z);
            AddLine(a, b, .065f, tint, false); AddLine(b, c, .065f, tint, false);
            AddLine(c, d, .065f, tint, false); AddLine(d, a, .065f, tint, false);
            Upload(_footprintMesh);
        }

        private void EnsureMeshes()
        {
            if (_root != null) return;
            // Existing transparent vertex-colour Shader Graph, with travelling dashes
            // disabled. Its preloaded asset also retains the shader in player builds.
            var template = VisualLibrary.Current.FlowLine;
            _material = template != null ? new Material(template) : new Material(Shader.Find("Sprites/Default"));
            _material.name = "Placement grid (static FlowLine)";
            _material.hideFlags = HideFlags.DontSave;
            if (_material.HasProperty(ShaderIds.MinAlpha)) _material.SetFloat(ShaderIds.MinAlpha, 1f);
            if (_material.HasProperty(ShaderIds.DashSpeed)) _material.SetFloat(ShaderIds.DashSpeed, 0f);
            if (_material.HasProperty(ShaderIds.BaseColor)) _material.SetColor(ShaderIds.BaseColor, Color.white);
            _root = new GameObject("PlacementWorldGrid") { hideFlags = HideFlags.DontSave };
            // Vertices are world coordinates; leave this root at world identity.
            _gridMesh = CreateMesh("Terrain grid");
            _footprintMesh = CreateMesh("Machine footprint");
        }

        private Mesh CreateMesh(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return mesh;
        }

        private void RebuildGrid()
        {
            ClearGeometry();
            int radius = Mathf.Clamp(radiusCells, 2, 12);
            float minX = (_cell.x - radius - .5f) * _cellSize;
            float minZ = (_cell.y - radius - .5f) * _cellSize;
            float span = (radius * 2 + 1) * _cellSize;
            for (int i = 0; i <= radius * 2 + 1; i++)
            {
                float x = minX + i * _cellSize, z = minZ + i * _cellSize;
                AddLine(new Vector3(x, 0, minZ), new Vector3(x, 0, minZ + span), lineWidth, lineColor, true);
                AddLine(new Vector3(minX, 0, z), new Vector3(minX + span, 0, z), lineWidth, lineColor, true);
            }
            Upload(_gridMesh);
        }

        private void AddLine(Vector3 from, Vector3 to, float width, Color tint, bool fade)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / Mathf.Min(.5f, Mathf.Max(.1f, _grid.CellSize) * .5f)));
            Vector3 side = Vector3.Cross((to - from).normalized, Vector3.up) * (width * .5f);
            Vector3 previous = from;
            bool previousHit = Ground(ref previous);
            for (int i = 1; i <= steps; i++)
            {
                Vector3 point = Vector3.Lerp(from, to, (float)i / steps);
                bool hit = Ground(ref point);
                // Gaps and cliffs should not acquire floating grid bridges.
                if (previousHit && hit && Mathf.Abs(previous.y - point.y) <= _grid.CellSize)
                {
                    Color ca = tint, cb = tint;
                    if (fade) { ca.a *= Fade(previous); cb.a *= Fade(point); }
                    int index = _vertices.Count;
                    _vertices.Add(previous - side); _vertices.Add(previous + side);
                    _vertices.Add(point + side); _vertices.Add(point - side);
                    _colors.Add(ca); _colors.Add(ca); _colors.Add(cb); _colors.Add(cb);
                    _uvs.Add(Vector2.zero); _uvs.Add(Vector2.right); _uvs.Add(Vector2.one); _uvs.Add(Vector2.up);
                    _triangles.Add(index); _triangles.Add(index + 1); _triangles.Add(index + 2);
                    _triangles.Add(index); _triangles.Add(index + 2); _triangles.Add(index + 3);
                }
                previous = point; previousHit = hit;
            }
        }

        private float Fade(Vector3 point)
        {
            float radius = (Mathf.Clamp(radiusCells, 2, 12) + .5f) * _cellSize;
            float distance = new Vector2(point.x - _cell.x * _cellSize, point.z - _cell.y * _cellSize).magnitude;
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius * .55f, radius, distance));
        }

        private bool Ground(ref Vector3 point)
        {
            if (!_grid.SampleGround(point.x, point.z, out var hit)) return false;
            point.y = hit.point.y + groundLift;
            return true;
        }

        private void ClearGeometry() { _vertices.Clear(); _colors.Clear(); _uvs.Clear(); _triangles.Clear(); }
        private void Upload(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(_vertices); mesh.SetColors(_colors); mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(_triangles, 0); mesh.RecalculateBounds();
        }

        private void OnDisable() => SetVisible(false);
        private void OnDestroy() { Release(_root); Release(_gridMesh); Release(_footprintMesh); Release(_material); }
        private static void Release(Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }
    }
}
