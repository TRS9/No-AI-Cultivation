using UnityEngine;
using UnityEngine.UIElements;

namespace CultivationGame.UI
{
    /// <summary>
    /// A painted HUD vital bar. Still a <see cref="ProgressBar"/> — bindings, queries and
    /// code that set <c>value</c> keep working — but its default children are hidden and the
    /// bar is drawn with the vector painter: a recessed well, a glossy fill with a highlight
    /// and shade band, segment ticks, a sheen that sweeps across now and then, and a pale
    /// trail that lingers where a loss came from before draining after it. Health also flashes
    /// on a hit and its frame pulses red when low.
    /// </summary>
    [UxmlElement]
    public partial class VitalBar : ProgressBar
    {
        public enum VitalKind { Health, Stamina }

        [UxmlAttribute] public VitalKind kind { get; set; } = VitalKind.Health;
        [UxmlAttribute] public int segments { get; set; } = 10;

        private const float TrailHold = 0.35f;
        private const float TrailDrainPerSecond = 0.7f;
        private const float LowHealth = 0.25f;

        private float _shown = -1f;
        private float _trail;
        private float _hold;
        private float _flash;
        private float _time;
        private float _lastTick;
        private IVisualElementScheduledItem _tick;

        public VitalBar()
        {
            AddToClassList("vital-bar");
            generateVisualContent += Draw;
            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                _lastTick = Time.realtimeSinceStartup;
                _tick ??= schedule.Execute(Tick).Every(33);
                _tick.Resume();
            });
            RegisterCallback<DetachFromPanelEvent>(_ => _tick?.Pause());
        }

        private float Target => Mathf.Clamp01((value - lowValue) / Mathf.Max(0.0001f, highValue - lowValue));

        private void Tick()
        {
            float now = Time.realtimeSinceStartup;
            float dt = Mathf.Clamp(now - _lastTick, 0f, 0.1f);
            _lastTick = now;
            _time += dt;

            float target = Target;
            if (_shown < 0f) _shown = _trail = target;
            if (target < _shown - 0.0005f)
            {
                // A loss lands at once; the trail keeps the old value visible for a moment.
                _trail = Mathf.Max(_trail, _shown);
                if (kind == VitalKind.Health && _shown - target > 0.01f) _flash = 1f;
                _shown = target;
                _hold = TrailHold;
            }
            else if (target > _shown)
            {
                _shown = Mathf.MoveTowards(_shown, target, dt * 1.6f);   // gains fill in smoothly
                _trail = Mathf.Max(_trail, _shown);
            }

            if (_hold > 0f) _hold -= dt;
            else _trail = Mathf.MoveTowards(_trail, _shown, dt * TrailDrainPerSecond);
            _flash = Mathf.MoveTowards(_flash, 0f, dt * 3f);
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            var rect = contentRect;
            if (rect.width < 6f || rect.height < 4f) return;
            if (_shown < 0f) _shown = _trail = Target;

            bool health = kind == VitalKind.Health;
            Color fill = health ? new Color(0.72f, 0.19f, 0.18f) : new Color(0.29f, 0.60f, 0.23f);
            Color light = health ? new Color(1f, 0.52f, 0.44f) : new Color(0.70f, 0.93f, 0.52f);
            Color shade = health ? new Color(0.30f, 0.04f, 0.05f) : new Color(0.08f, 0.25f, 0.08f);
            Color well = health ? new Color(0.13f, 0.04f, 0.04f, 0.9f) : new Color(0.04f, 0.10f, 0.05f, 0.9f);
            Color trail = health ? new Color(1f, 0.86f, 0.66f, 0.9f) : new Color(0.86f, 1f, 0.72f, 0.55f);
            Color frame = new Color(0.72f, 0.57f, 0.22f, 0.75f);

            bool low = health && _shown <= LowHealth && _shown > 0f;
            float pulse = low ? 0.5f + 0.5f * Mathf.Sin(_time * 6f) : 0f;
            if (low)
            {
                fill = Color.Lerp(fill, light, 0.25f * pulse);
                frame = Color.Lerp(frame, new Color(1f, 0.3f, 0.25f, 1f), pulse);
            }

            var p = context.painter2D;
            float radius = rect.height * 0.5f;
            const float inset = 2f;
            var inner = new Rect(rect.x + inset, rect.y + inset, rect.width - inset * 2f, rect.height - inset * 2f);

            // Well.
            p.fillColor = well;
            RoundedRect(p, rect, radius);
            p.Fill();

            // Trail, then the live fill over it.
            if (_trail > _shown + 0.001f)
            {
                p.fillColor = trail;
                RoundedRect(p, Portion(inner, _trail), inner.height * 0.5f);
                p.Fill();
            }

            var filled = Portion(inner, _shown);
            if (filled.width > 0.5f)
            {
                p.fillColor = fill;
                RoundedRect(p, filled, inner.height * 0.5f);
                p.Fill();

                // Gloss: a lighter band across the top, a darker one along the bottom.
                var gloss = new Rect(filled.x + 1f, filled.y + 1f, Mathf.Max(0f, filled.width - 2f), filled.height * 0.38f);
                if (gloss.width > 1f)
                {
                    p.fillColor = new Color(light.r, light.g, light.b, 0.55f);
                    RoundedRect(p, gloss, gloss.height * 0.5f);
                    p.Fill();
                }
                var band = new Rect(filled.x + 1f, filled.yMax - filled.height * 0.3f, Mathf.Max(0f, filled.width - 2f),
                    filled.height * 0.3f - 1f);
                if (band.width > 1f && band.height > 0.5f)
                {
                    p.fillColor = new Color(shade.r, shade.g, shade.b, 0.35f);
                    RoundedRect(p, band, band.height * 0.5f);
                    p.Fill();
                }

                // Sheen: a slanted glint crosses the fill for 1.2 s out of every 4.
                float cycle = _time % 4f;
                if (cycle < 1.2f)
                {
                    float t = cycle / 1.2f;
                    float x = filled.x - 12f + (filled.width + 24f) * t;
                    float alpha = 0.28f * Mathf.Sin(Mathf.PI * t);
                    float left = Mathf.Max(filled.x, x), right = Mathf.Min(filled.xMax, x + 10f);
                    if (right > left + 1f)
                    {
                        p.fillColor = new Color(1f, 1f, 1f, alpha);
                        p.BeginPath();
                        p.MoveTo(new Vector2(left + 3f, filled.y));
                        p.LineTo(new Vector2(Mathf.Min(right + 3f, filled.xMax), filled.y));
                        p.LineTo(new Vector2(Mathf.Max(right - 3f, left), filled.yMax));
                        p.LineTo(new Vector2(Mathf.Max(left - 3f, filled.x), filled.yMax));
                        p.ClosePath();
                        p.Fill();
                    }
                }
            }

            // Segment ticks read as "chunks" of the resource.
            if (segments > 1)
            {
                p.strokeColor = new Color(0f, 0f, 0f, 0.28f);
                p.lineWidth = 1f;
                for (int i = 1; i < segments; i++)
                {
                    float x = Mathf.Round(inner.x + inner.width * i / segments) + 0.5f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(x, inner.y + 2f));
                    p.LineTo(new Vector2(x, inner.yMax - 2f));
                    p.Stroke();
                }
            }

            // Hit flash.
            if (_flash > 0.01f)
            {
                p.fillColor = new Color(1f, 0.95f, 0.85f, 0.45f * _flash);
                RoundedRect(p, rect, radius);
                p.Fill();
            }

            // Frame.
            p.strokeColor = frame;
            p.lineWidth = low ? 1.5f + pulse : 1f;
            RoundedRect(p, new Rect(rect.x + 0.5f, rect.y + 0.5f, rect.width - 1f, rect.height - 1f), radius);
            p.Stroke();
        }

        private static Rect Portion(Rect inner, float fraction)
            => new Rect(inner.x, inner.y, inner.width * Mathf.Clamp01(fraction), inner.height);

        internal static void RoundedRect(Painter2D p, Rect r, float radius)
        {
            radius = Mathf.Min(radius, r.width * 0.5f, r.height * 0.5f);
            p.BeginPath();
            if (radius < 0.5f)
            {
                p.MoveTo(new Vector2(r.xMin, r.yMin));
                p.LineTo(new Vector2(r.xMax, r.yMin));
                p.LineTo(new Vector2(r.xMax, r.yMax));
                p.LineTo(new Vector2(r.xMin, r.yMax));
                p.ClosePath();
                return;
            }
            p.MoveTo(new Vector2(r.xMin + radius, r.yMin));
            p.LineTo(new Vector2(r.xMax - radius, r.yMin));
            p.ArcTo(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMin + radius), radius);
            p.LineTo(new Vector2(r.xMax, r.yMax - radius));
            p.ArcTo(new Vector2(r.xMax, r.yMax), new Vector2(r.xMax - radius, r.yMax), radius);
            p.LineTo(new Vector2(r.xMin + radius, r.yMax));
            p.ArcTo(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMax - radius), radius);
            p.LineTo(new Vector2(r.xMin, r.yMin + radius));
            p.ArcTo(new Vector2(r.xMin, r.yMin), new Vector2(r.xMin + radius, r.yMin), radius);
            p.ClosePath();
        }
    }
}
