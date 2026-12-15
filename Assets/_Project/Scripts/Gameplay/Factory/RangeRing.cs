using UnityEngine;
using CultivationGame.Gameplay.Effects;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Factory
{
    /// <summary>
    /// Runtime line helpers for world-space feedback: ground rings (conduit power
    /// range) and link lines (conduit → Qi source). Built from LineRenderers with a
    /// shared vertex-colour material so no art assets are needed.
    /// </summary>
    public static class RangeRing
    {
        private static Material _lineMaterial;

        public static Material LineMaterial
        {
            get
            {
                if (_lineMaterial != null) return _lineMaterial;
                // Dashes travel along conduit rings and links so the network reads as live.
                // Tinting still comes from LineRenderer vertex colours.
                var template = VisualLibrary.Current.FlowLine;
                if (template != null)
                {
                    _lineMaterial = new Material(template) { name = "RangeRingLine" };
                    return _lineMaterial;
                }
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Unlit/Color");
                _lineMaterial = new Material(shader) { name = "RangeRingLine" };
                return _lineMaterial;
            }
        }

        private static LineRenderer Create(Transform parent, string name, Color color, float width, int layer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = layer;
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = LineMaterial;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.useWorldSpace = true;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.textureMode = LineTextureMode.Stretch;
            lr.alignment = LineAlignment.View;
            lr.numCornerVertices = 2;
            SetColor(lr, color);
            return lr;
        }

        /// <summary>A flat circle on the ground around <paramref name="parent"/>.</summary>
        public static LineRenderer CreateCircle(Transform parent, string name, float radius, Color color, float width = 0.09f,
            int segments = 56, float yOffset = 0.08f)
        {
            var lr = Create(parent, name, color, width, parent.gameObject.layer);
            lr.loop = true;
            lr.positionCount = segments;
            LayoutCircle(lr, parent.position, radius, yOffset);
            return lr;
        }

        // LayerMask.GetMask does a string lookup. It used to be called once per ring
        // segment — 56 lookups per ring, every time a ring was laid out.
        private static int _terrainMask = -1;
        private static int TerrainMask
        {
            get
            {
                if (_terrainMask == -1) _terrainMask = LayerMask.GetMask("Terrain");
                return _terrainMask;
            }
        }

        public static void LayoutCircle(LineRenderer lr, Vector3 center, float radius, float yOffset = 0.08f)
        {
            if (lr == null) return;
            int n = lr.positionCount;
            int mask = TerrainMask;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n * Mathf.PI * 2f;
                var p = new Vector3(center.x + Mathf.Cos(t) * radius, center.y + yOffset, center.z + Mathf.Sin(t) * radius);
                // Follow the ground where there is a terrain layer under the ring point.
                if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var hit, 6f, mask, QueryTriggerInteraction.Ignore))
                    p.y = hit.point.y + yOffset;
                lr.SetPosition(i, p);
            }
        }

        /// <summary>A two-point line (conduit link, preview guide).</summary>
        public static LineRenderer CreateLine(Transform parent, string name, Color color, float width = 0.06f)
        {
            var lr = Create(parent, name, color, width, parent.gameObject.layer);
            lr.positionCount = 2;
            return lr;
        }

        public static void SetColor(LineRenderer lr, Color color)
        {
            if (lr == null) return;
            lr.startColor = color;
            lr.endColor = color;
        }
    }
}
