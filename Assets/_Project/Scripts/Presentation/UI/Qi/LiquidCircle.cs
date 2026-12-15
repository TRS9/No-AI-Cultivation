using UnityEngine;
using UnityEngine.UIElements;

namespace CultivationGame.UI
{
    /// <summary>
    /// The Qi orb: a glass vessel of liquid Qi drawn with the vector painter. Two layered waves
    /// roll across the surface, bubbles rise through the liquid, a glass highlight sits on the
    /// upper left, and a gold ring around the rim fills clockwise with the same fraction. The
    /// level eases toward <see cref="progress"/> instead of jumping, and a full orb shimmers.
    /// </summary>
    [UxmlElement]
    public partial class LiquidCircle : VisualElement
    {
        private const int Samples = 48;
        private const int Bubbles = 6;

        private float _progress = 0.5f;
        private float _shown = -1f;
        private float _time;
        private float _lastTick;
        private IVisualElementScheduledItem _tick;

        // Data-binding ready
        [UxmlAttribute]
        public float progress
        {
            get => _progress;
            set => _progress = Mathf.Clamp01(value);
        }

        public LiquidCircle()
        {
            AddToClassList("liquid-circle");
            generateVisualContent += Draw;
            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                _lastTick = Time.realtimeSinceStartup;
                _tick ??= schedule.Execute(Tick).Every(33);
                _tick.Resume();
            });
            RegisterCallback<DetachFromPanelEvent>(_ => _tick?.Pause());
        }

        private void Tick()
        {
            float now = Time.realtimeSinceStartup;
            float dt = Mathf.Clamp(now - _lastTick, 0f, 0.1f);
            _lastTick = now;
            _time += dt;
            if (_shown < 0f) _shown = _progress;
            _shown = Mathf.Lerp(_shown, _progress, 1f - Mathf.Exp(-dt * 4f));
            MarkDirtyRepaint();
        }

        private float Wave(float x, float level, float amplitude, float phase)
            => level + amplitude * Mathf.Sin(x * 0.11f + _time * 2.1f + phase)
                     + amplitude * 0.45f * Mathf.Sin(x * 0.27f - _time * 1.6f + phase * 1.7f);

        private void Draw(MeshGenerationContext context)
        {
            var rect = contentRect;
            float size = Mathf.Min(rect.width, rect.height);
            if (size < 12f) return;
            if (_shown < 0f) _shown = _progress;

            var p = context.painter2D;
            var c = rect.center;
            float outer = size * 0.5f - 1.5f;
            const float ring = 4f;
            float vessel = outer - ring - 2.5f;
            bool full = _shown > 0.995f;
            float shimmer = full ? 0.5f + 0.5f * Mathf.Sin(_time * 3f) : 0f;

            // Back plate and a faint inner glow where the liquid will sit.
            p.fillColor = new Color(0.02f, 0.06f, 0.04f, 0.94f);
            Circle(p, c, outer);
            p.Fill();

            if (_shown > 0.002f)
            {
                float level = c.y + vessel - 2f * vessel * _shown;
                // Waves flatten as the orb nears empty or full so they never spill past the rim.
                float amplitude = vessel * 0.07f * Mathf.Clamp(Mathf.Sin(Mathf.PI * _shown) * 1.6f, 0.25f, 1f);
                LiquidBody(p, c, vessel, level, amplitude, 2.4f, new Color(0.10f, 0.36f, 0.20f, 0.95f));
                LiquidBody(p, c, vessel, level + amplitude * 0.6f, amplitude, 0f, new Color(0.19f, 0.58f, 0.27f, 1f));

                // Bright surface line.
                p.strokeColor = new Color(0.62f, 1f, 0.66f, 0.85f);
                p.lineWidth = 1.5f;
                p.lineCap = LineCap.Round;
                p.BeginPath();
                bool drawing = false;
                for (int i = 0; i <= Samples; i++)
                {
                    float x = c.x - vessel + 2f * vessel * i / Samples;
                    float half = Mathf.Sqrt(Mathf.Max(0f, vessel * vessel - (x - c.x) * (x - c.x)));
                    float y = Wave(x, level + amplitude * 0.6f, amplitude, 0f);
                    bool inside = y > c.y - half + 0.5f && y < c.y + half - 0.5f;
                    if (!inside) { drawing = false; continue; }
                    if (!drawing) { p.MoveTo(new Vector2(x, y)); drawing = true; }
                    else p.LineTo(new Vector2(x, y));
                }
                p.Stroke();

                // Rising bubbles.
                for (int i = 0; i < Bubbles; i++)
                {
                    float speed = 0.18f + 0.07f * (i % 3);
                    float phase = Mathf.Repeat(_time * speed + i * 0.37f, 1f);
                    float bx = c.x + vessel * 0.62f * Mathf.Sin(i * 12.9898f) + 2f * Mathf.Sin(_time * 2f + i);
                    float bottom = c.y + vessel - 3f;
                    float by = Mathf.Lerp(bottom, level + 3f, phase);
                    if (by <= level + 2f) continue;
                    float dx = bx - c.x, dy = by - c.y;
                    if (dx * dx + dy * dy > (vessel - 3f) * (vessel - 3f)) continue;
                    p.fillColor = new Color(0.75f, 1f, 0.8f, 0.45f * (1f - phase));
                    Circle(p, new Vector2(bx, by), 1.1f + (i % 3) * 0.5f);
                    p.Fill();
                }
            }

            // Glass: inner rim shadow and a curved highlight upper-left.
            p.strokeColor = new Color(0f, 0f, 0f, 0.55f);
            p.lineWidth = 1.5f;
            Circle(p, c, vessel);
            p.Stroke();
            p.strokeColor = new Color(1f, 1f, 1f, 0.22f);
            p.lineWidth = 2.5f;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.Arc(c, vessel - 4f, Angle.Degrees(195f), Angle.Degrees(250f));
            p.Stroke();
            p.fillColor = new Color(1f, 1f, 1f, 0.28f);
            Circle(p, c + new Vector2(-vessel * 0.42f, -vessel * 0.55f), 1.8f);
            p.Fill();

            // Ring: a dim track, then the gold fill arc from twelve o'clock.
            float ringRadius = outer - ring * 0.5f;
            p.strokeColor = new Color(0.55f, 0.43f, 0.16f, 0.35f);
            p.lineWidth = ring;
            Circle(p, c, ringRadius);
            p.Stroke();
            if (_shown > 0.002f)
            {
                p.strokeColor = Color.Lerp(new Color(0.83f, 0.66f, 0.29f), new Color(1f, 0.88f, 0.55f), shimmer);
                p.lineWidth = ring;
                p.lineCap = LineCap.Round;
                p.BeginPath();
                p.Arc(c, ringRadius, Angle.Degrees(-90f), Angle.Degrees(-90f + 360f * Mathf.Min(_shown, 0.9999f)));
                p.Stroke();
            }
            if (full)
            {
                p.strokeColor = new Color(1f, 0.88f, 0.55f, 0.25f * shimmer);
                p.lineWidth = 2f;
                Circle(p, c, outer + 0.5f);
                p.Stroke();
            }
        }

        /// <summary>The liquid below a wavy surface, clipped to the vessel circle.</summary>
        private void LiquidBody(Painter2D p, Vector2 c, float vessel, float level, float amplitude, float phase, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            for (int i = 0; i <= Samples; i++)
            {
                float x = c.x - vessel + 2f * vessel * i / Samples;
                float half = Mathf.Sqrt(Mathf.Max(0f, vessel * vessel - (x - c.x) * (x - c.x)));
                float y = Mathf.Clamp(Wave(x, level, amplitude, phase), c.y - half, c.y + half);
                if (i == 0) p.MoveTo(new Vector2(x, y));
                else p.LineTo(new Vector2(x, y));
            }
            for (int i = Samples; i >= 0; i--)
            {
                float x = c.x - vessel + 2f * vessel * i / Samples;
                float half = Mathf.Sqrt(Mathf.Max(0f, vessel * vessel - (x - c.x) * (x - c.x)));
                p.LineTo(new Vector2(x, c.y + half));
            }
            p.ClosePath();
            p.Fill();
        }

        private static void Circle(Painter2D p, Vector2 center, float radius)
        {
            p.BeginPath();
            p.Arc(center, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
        }
    }
}
