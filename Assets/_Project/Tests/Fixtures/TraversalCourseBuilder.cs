using UnityEngine;

namespace CultivationGame.Systems
{
    /// <summary>
    /// Builds the gameplay traversal test course from primitives: stair flights of
    /// increasing step height, slopes of increasing angle, ledge drops, a narrow beam
    /// with a gap, obstacles/walls/tunnel for camera collision, and a combined run.
    /// Runtime code so both the editor menu and Play Mode tests share one layout.
    /// Lanes run along +X; each lane sits at a fixed local Z (see Lane* constants).
    /// </summary>
    public static class TraversalCourseBuilder
    {
        public const float LaneWidth = 3f;
        public const float LaneStairsZ = 2f;
        public const float LaneSlopesZ = 10f;
        public const float LaneLedgesZ = 18f;
        public const float LaneBeamZ = 26f;
        public const float LaneObstaclesZ = 34f;
        public const float LaneGauntletZ = 42f;
        public const float Length = 62f;
        public const float Depth = 48f;

        public static readonly float[] StepHeights = { 0.15f, 0.25f, 0.35f, 0.45f };
        public static readonly float[] SlopeAngles = { 10f, 20f, 30f, 40f, 50f };
        public static readonly float[] LedgeHeights = { 3.5f, 3f, 2f, 0.5f };
        public const float StepTread = 0.45f;
        public const int StepsPerFlight = 5;
        public const float SlopeRun = 3f;
        public const float BeamWidth = 0.6f;
        public const float BeamHeight = 1.5f;
        public const float BeamGap = 1.6f;

        public static GameObject Build(Vector3 origin, int layer, Material material = null, Material accent = null, bool labels = true)
        {
            var root = new GameObject("TraversalCourse");
            root.transform.position = origin;
            root.layer = layer;
            var ctx = new Context { root = root.transform, layer = layer, material = material, accent = accent != null ? accent : material, labels = labels };

            BuildStairs(ctx);
            BuildSlopes(ctx);
            BuildLedges(ctx);
            BuildBeam(ctx);
            BuildObstacles(ctx);
            BuildGauntlet(ctx);
            return root;
        }

        // ------------------------------------------------------------------ //
        //  Lanes
        // ------------------------------------------------------------------ //

        /// <summary>World-space start position (on the ground) of a stair set.</summary>
        public static Vector3 StairsStart(Vector3 origin, int set) => origin + new Vector3(1.5f + set * 8f, 0f, LaneStairsZ);
        public static Vector3 SlopeStart(Vector3 origin, int index) => origin + new Vector3(1.5f + index * 11f, 0f, LaneSlopesZ);
        public static Vector3 LedgeTop(Vector3 origin, int index) => origin + new Vector3(9.5f + index * 3f, LedgeHeights[index], LaneLedgesZ);
        public static Vector3 BeamStart(Vector3 origin) => origin + new Vector3(4f, BeamHeight, LaneBeamZ);
        public static Vector3 ObstaclesStart(Vector3 origin) => origin + new Vector3(1f, 0f, LaneObstaclesZ);
        public static Vector3 GauntletStart(Vector3 origin) => origin + new Vector3(1f, 0f, LaneGauntletZ);

        private static void BuildStairs(Context c)
        {
            var lane = c.Group("Stairs", LaneStairsZ);
            c.Label(lane, new Vector3(0f, 1.5f, 0f), "STAIRS 0.15 / 0.25 / 0.35 / 0.45 m");
            for (int s = 0; s < StepHeights.Length; s++)
            {
                float h = StepHeights[s];
                float x0 = 2f + s * 8f;
                var set = c.Group($"Stairs_{h:0.00}", 0f, lane);
                // Up flight
                for (int i = 0; i < StepsPerFlight; i++)
                    c.Box(set, $"Up_{i}", new Vector3(x0 + i * StepTread + StepTread / 2f, (i + 1) * h / 2f, 0f), new Vector3(StepTread, (i + 1) * h, LaneWidth));
                float landingX = x0 + StepsPerFlight * StepTread;
                float top = StepsPerFlight * h;
                c.Box(set, "Landing", new Vector3(landingX + 0.75f, top / 2f, 0f), new Vector3(1.5f, top, LaneWidth));
                // Down flight (mirrored) so descending stairs get tested as well
                float x1 = landingX + 1.5f;
                for (int i = 0; i < StepsPerFlight; i++)
                {
                    float stepH = (StepsPerFlight - i) * h;
                    c.Box(set, $"Down_{i}", new Vector3(x1 + i * StepTread + StepTread / 2f, stepH / 2f, 0f), new Vector3(StepTread, stepH, LaneWidth));
                }
            }
        }

        private static void BuildSlopes(Context c)
        {
            var lane = c.Group("Slopes", LaneSlopesZ);
            c.Label(lane, new Vector3(0f, 1.5f, 0f), "SLOPES 10 / 20 / 30 / 40 / 50 deg");
            for (int i = 0; i < SlopeAngles.Length; i++)
            {
                float a = SlopeAngles[i];
                float x0 = 2f + i * 11f;
                float rise = Mathf.Tan(a * Mathf.Deg2Rad) * SlopeRun;
                var set = c.Group($"Slope_{a:0}", 0f, lane);
                c.Ramp(set, "Up", new Vector3(x0, 0f, 0f), SlopeRun, rise, LaneWidth, true);
                c.Box(set, "Plateau", new Vector3(x0 + SlopeRun + 1f, rise / 2f, 0f), new Vector3(2f, rise, LaneWidth));
                c.Ramp(set, "Down", new Vector3(x0 + SlopeRun + 2f, rise, 0f), SlopeRun, -rise, LaneWidth, true);
            }
        }

        private static void BuildLedges(Context c)
        {
            var lane = c.Group("Ledges", LaneLedgesZ);
            c.Label(lane, new Vector3(0f, 1.5f, 0f), "LEDGES: ramp up, drops 0.5 / 1.0 / 1.5 / 0.5 m, tower 4.5 m");
            // 25° access ramp up to the first platform
            float top = LedgeHeights[0];
            float run = top / Mathf.Tan(25f * Mathf.Deg2Rad);
            c.Ramp(lane, "AccessRamp", new Vector3(8f - run, 0f, 0f), run, top, LaneWidth, true);
            for (int i = 0; i < LedgeHeights.Length; i++)
            {
                float h = LedgeHeights[i];
                c.Box(lane, $"Ledge_{i}_{h:0.0}", new Vector3(9.5f + i * 3f, h / 2f, 0f), new Vector3(3f, h, LaneWidth));
            }
            // Hard-landing tower: 4.5 m with stairs (0.3 m steps) on the far side
            float tx = 9.5f + LedgeHeights.Length * 3f + 4f;
            c.Box(lane, "Tower", new Vector3(tx, 2.25f, 0f), new Vector3(3f, 4.5f, LaneWidth));
            for (int i = 0; i < 15; i++)
                c.Box(lane, $"TowerStep_{i}", new Vector3(tx + 1.5f + i * 0.4f + 0.2f, (15 - i) * 0.3f / 2f, 0f), new Vector3(0.4f, (15 - i) * 0.3f, LaneWidth));
        }

        private static void BuildBeam(Context c)
        {
            var lane = c.Group("Beam", LaneBeamZ);
            c.Label(lane, new Vector3(0f, 1.5f, 0f), "NARROW BEAM 0.6 m with 1.6 m gap");
            // Four 0.375 m steps up to the start platform
            for (int i = 0; i < 4; i++)
                c.Box(lane, $"Step_{i}", new Vector3(0.5f + i * 0.5f + 0.25f, (i + 1) * 0.375f / 2f, 0f), new Vector3(0.5f, (i + 1) * 0.375f, LaneWidth));
            c.Box(lane, "StartPlatform", new Vector3(3.5f, BeamHeight / 2f, 0f), new Vector3(2f, BeamHeight, LaneWidth));
            c.Box(lane, "Beam_A", new Vector3(8.5f, BeamHeight - 0.15f, 0f), new Vector3(8f, 0.3f, BeamWidth));
            c.Box(lane, "Beam_B", new Vector3(12.5f + BeamGap + 3f, BeamHeight - 0.15f, 0f), new Vector3(6f, 0.3f, BeamWidth));
            c.Box(lane, "EndPlatform", new Vector3(12.5f + BeamGap + 7f, BeamHeight / 2f, 0f), new Vector3(2f, BeamHeight, LaneWidth));
            // Pillars flanking the beam: camera has to slide around them
            for (int i = 0; i < 6; i++)
            {
                float x = 5f + i * 3f;
                c.Cylinder(lane, $"PillarL_{i}", new Vector3(x, 2f, 1.6f), 0.35f, 4f, true);
                c.Cylinder(lane, $"PillarR_{i}", new Vector3(x + 1.5f, 2f, -1.6f), 0.35f, 4f, true);
            }
        }

        private static void BuildObstacles(Context c)
        {
            var lane = c.Group("Obstacles", LaneObstaclesZ);
            c.Label(lane, new Vector3(0f, 1.5f, 0f), "OBSTACLES: walls 0.5 / 1.0 / 1.6 m, tunnel, boulders");
            c.Box(lane, "Wall_0.5", new Vector3(3f, 0.25f, 0f), new Vector3(0.4f, 0.5f, LaneWidth), true);
            c.Box(lane, "Wall_1.0", new Vector3(7f, 0.5f, 0f), new Vector3(0.4f, 1f, LaneWidth), true);
            c.Box(lane, "Wall_1.6", new Vector3(11f, 0.8f, 0f), new Vector3(0.4f, 1.6f, LaneWidth), true);
            // Tunnel: 2.2 m clearance, 4 m long, camera must come in close
            c.Box(lane, "TunnelL", new Vector3(17f, 1.5f, 1.3f), new Vector3(4f, 3f, 0.4f));
            c.Box(lane, "TunnelR", new Vector3(17f, 1.5f, -1.3f), new Vector3(4f, 3f, 0.4f));
            c.Box(lane, "TunnelRoof", new Vector3(17f, 2.4f, 0f), new Vector3(4f, 0.4f, 3f));
            // Boulders and a pillar slalom
            float[] radii = { 0.5f, 0.8f, 1.1f, 0.65f };
            for (int i = 0; i < radii.Length; i++)
                c.Sphere(lane, $"Boulder_{i}", new Vector3(22f + i * 2.4f, radii[i] * 0.6f, (i % 2 == 0 ? 0.9f : -0.9f)), radii[i]);
            for (int i = 0; i < 5; i++)
                c.Cylinder(lane, $"Slalom_{i}", new Vector3(33f + i * 2f, 1.75f, (i % 2 == 0 ? 0.8f : -0.8f)), 0.3f, 3.5f, true);
        }

        private static void BuildGauntlet(Context c)
        {
            var lane = c.Group("Gauntlet", LaneGauntletZ);
            c.Label(lane, new Vector3(0f, 1.5f, 0f), "GAUNTLET: 30 deg up, 0.3 m stairs down, beam, 1 m drop");
            float rise = Mathf.Tan(30f * Mathf.Deg2Rad) * 4f;
            c.Ramp(lane, "Up30", new Vector3(2f, 0f, 0f), 4f, rise, LaneWidth, true);
            c.Box(lane, "Top", new Vector3(7f, rise / 2f, 0f), new Vector3(2f, rise, LaneWidth));
            int steps = Mathf.CeilToInt((rise - 1.5f) / 0.3f);
            for (int i = 0; i < steps; i++)
            {
                float h = rise - (i + 1) * 0.3f;
                c.Box(lane, $"Down_{i}", new Vector3(8f + i * 0.4f + 0.2f, h / 2f, 0f), new Vector3(0.4f, h, LaneWidth));
            }
            float bx = 8f + steps * 0.4f;
            float bh = rise - steps * 0.3f;
            c.Box(lane, "BeamPlatform", new Vector3(bx + 1f, bh / 2f, 0f), new Vector3(2f, bh, LaneWidth));
            c.Box(lane, "Beam", new Vector3(bx + 2f + 3f, bh - 0.15f, 0f), new Vector3(6f, 0.3f, BeamWidth));
            c.Box(lane, "DropPlatform", new Vector3(bx + 9f, bh / 2f, 0f), new Vector3(2f, bh, LaneWidth));
            // 1 m lower landing, then ground
            c.Box(lane, "Lower", new Vector3(bx + 11.5f, (bh - 1f) / 2f, 0f), new Vector3(3f, bh - 1f, LaneWidth));
        }

        // ------------------------------------------------------------------ //
        //  Primitive helpers
        // ------------------------------------------------------------------ //

        private class Context
        {
            public Transform root;
            public int layer;
            public Material material;
            public Material accent;
            public bool labels;

            public Transform Group(string name, float z, Transform parent = null)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent != null ? parent : root, false);
                go.transform.localPosition = new Vector3(0f, 0f, z);
                go.layer = layer;
                return go.transform;
            }

            public GameObject Box(Transform parent, string name, Vector3 localCenter, Vector3 size, bool useAccent = false)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Finish(go, parent, name, localCenter, size, useAccent);
                return go;
            }

            public GameObject Cylinder(Transform parent, string name, Vector3 localCenter, float radius, float height, bool useAccent = false)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Finish(go, parent, name, localCenter, new Vector3(radius * 2f, height / 2f, radius * 2f), useAccent);
                return go;
            }

            public GameObject Sphere(Transform parent, string name, Vector3 localCenter, float radius)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Finish(go, parent, name, localCenter, Vector3.one * radius * 2f, true);
                return go;
            }

            /// <summary>A ramp whose top surface starts at (start.x, start.y) and rises 'rise' over 'run' metres along +X.</summary>
            public GameObject Ramp(Transform parent, string name, Vector3 start, float run, float rise, float width, bool useAccent)
            {
                const float thickness = 0.4f;
                float length = Mathf.Sqrt(run * run + rise * rise);
                float angle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = name;
                go.transform.SetParent(parent, false);
                Vector3 mid = start + new Vector3(run / 2f, rise / 2f, 0f);
                // Push the slab down along its own normal so the top face is the walking surface.
                Vector3 normal = Quaternion.Euler(0f, 0f, angle) * Vector3.up;
                go.transform.localPosition = mid - normal * (thickness / 2f);
                go.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                go.transform.localScale = new Vector3(length, thickness, width);
                Style(go, useAccent);
                return go;
            }

            private void Finish(GameObject go, Transform parent, string name, Vector3 localCenter, Vector3 scale, bool useAccent)
            {
                go.name = name;
                go.transform.SetParent(parent, false);
                go.transform.localPosition = localCenter;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = scale;
                Style(go, useAccent);
            }

            private void Style(GameObject go, bool useAccent)
            {
                go.layer = layer;
                go.isStatic = true;
                var mat = useAccent ? accent : material;
                if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            }

            public void Label(Transform parent, Vector3 localPos, string text)
            {
                if (!labels) return;
                var go = new GameObject("Label");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = localPos + new Vector3(-1.5f, 1f, 0f);
                go.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                var tm = go.AddComponent<TextMesh>();
                tm.text = text;
                tm.characterSize = 0.075f;
                tm.fontSize = 48;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.color = new Color(1f, 0.92f, 0.7f);
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (font != null) { tm.font = font; go.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
            }
        }
    }
}
