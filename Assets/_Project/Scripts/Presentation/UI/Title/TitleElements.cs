using CultivationGame.Gameplay;
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Title
{
    internal static class TitleElementExtensions
    {
        public static T WithClass<T>(this T element, string className) where T : VisualElement
        {
            element.AddToClassList(className);
            return element;
        }
    }

    /// <summary>A full-screen quad with a colour at each corner — USS has no gradients.</summary>
    public class GradientScrim : VisualElement
    {
        private readonly Color _topLeft, _topRight, _bottomLeft, _bottomRight;

        public GradientScrim(Color topLeft, Color topRight, Color bottomLeft, Color bottomRight)
        {
            _topLeft = topLeft; _topRight = topRight; _bottomLeft = bottomLeft; _bottomRight = bottomRight;
            pickingMode = PickingMode.Ignore;
            AddToClassList("title-scrim");
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            var r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            var mesh = context.Allocate(4, 6);
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMin, r.yMin, Vertex.nearZ), tint = _topLeft });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMax, r.yMin, Vertex.nearZ), tint = _topRight });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMax, r.yMax, Vertex.nearZ), tint = _bottomRight });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMin, r.yMax, Vertex.nearZ), tint = _bottomLeft });
            mesh.SetNextIndex(0); mesh.SetNextIndex(1); mesh.SetNextIndex(2);
            mesh.SetNextIndex(0); mesh.SetNextIndex(2); mesh.SetNextIndex(3);
        }
    }

    /// <summary>Motes of qi rising slowly through the painting.</summary>
    public class QiMotes : VisualElement
    {
        private struct Mote { public float x, y, speed, size, phase, sway; }
        private readonly Mote[] _motes = new Mote[48];
        private readonly System.Random _rng = new(17);
        private float _time;

        public QiMotes()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("title-motes");
            for (int i = 0; i < _motes.Length; i++) _motes[i] = Spawn(randomHeight: true);
            generateVisualContent += Draw;
            schedule.Execute(Tick).Every(33);
        }

        private float Next() => (float)_rng.NextDouble();

        private Mote Spawn(bool randomHeight) => new Mote
        {
            x = Next(), y = randomHeight ? Next() : 1.05f,
            speed = .008f + Next() * .02f, size = 1.2f + Next() * 2.6f,
            phase = Next() * 6.28f, sway = .004f + Next() * .01f
        };

        private void Tick()
        {
            const float dt = .033f;
            _time += dt;
            for (int i = 0; i < _motes.Length; i++)
            {
                _motes[i].y -= _motes[i].speed * dt;
                if (_motes[i].y < -.05f) _motes[i] = Spawn(randomHeight: false);
            }
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            var r = contentRect;
            if (r.width <= 0) return;
            var painter = context.painter2D;
            foreach (var m in _motes)
            {
                // Fade in from the bottom and out near the top, twinkling gently.
                float life = Mathf.Clamp01((1.05f - m.y) / .25f) * Mathf.Clamp01(m.y / .3f);
                float twinkle = .55f + .45f * Mathf.Sin(_time * 1.3f + m.phase);
                float alpha = .55f * life * twinkle;
                if (alpha <= .01f) continue;
                float x = (m.x + Mathf.Sin(_time * .6f + m.phase) * m.sway) * r.width;
                var centre = new Vector2(x, m.y * r.height);
                painter.fillColor = new Color(1f, .9f, .6f, alpha * .25f);
                painter.BeginPath(); painter.Arc(centre, m.size * 2.6f, 0f, 360f); painter.Fill();
                painter.fillColor = new Color(1f, .95f, .78f, alpha);
                painter.BeginPath(); painter.Arc(centre, m.size, 0f, 360f); painter.Fill();
            }
        }
    }
}
