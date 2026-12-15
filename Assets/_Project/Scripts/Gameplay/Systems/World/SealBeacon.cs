using CultivationGame.Data;
using UnityEngine;

namespace CultivationGame.Systems
{
    /// <summary>Two counter-rotating calligraphic diamonds and a stream of rising light.</summary>
    public sealed class SealBeacon : MonoBehaviour
    {
        readonly LineRenderer[] rings = new LineRenderer[2];
        int index;
        Transform glyph;
        ParticleSystem stream;

        void Start()
        {
            index = ValleyJourney.IndexOf(GetComponent<WorldTrigger>().TriggerId);
            glyph = new GameObject("Survey seal").transform;
            glyph.SetParent(transform, false);
            for (int i = 0; i < rings.Length; i++)
            {
                var line = rings[i] = new GameObject("Seal stroke").AddComponent<LineRenderer>();
                line.transform.SetParent(glyph, false);
                line.sharedMaterial = EffectFactory.AdditiveMaterial;
                line.useWorldSpace = false;
                line.loop = true;
                line.widthMultiplier = .105f;
                line.positionCount = 4;
                line.numCornerVertices = 3;
                float r = i == 0 ? .7f : .41f;
                line.SetPositions(new[] { Vector3.up*r, Vector3.right*r*.68f, Vector3.down*r, Vector3.left*r*.68f });
            }
            stream = EffectFactory.Create(glyph, Vector3.down, new EffectFactory.Spec
            {
                name = "Seal dust", colorA = new Color(.2f,1,.82f), colorB = new Color(1,.75f,.28f),
                loop = true, upward = true, rate = 8, maxParticles = 24, lifetime = 2,
                speedMin = .6f, speedMax = 1.25f, sizeMin = .05f, sizeMax = .14f, radius = .6f, coneAngle = 6
            });
        }

        void LateUpdate()
        {
            var camera = Camera.main;
            if (!camera || index < 0) return;
            bool pinned = ValleyJourney.State.tracked == ValleyJourney.Sites[index].Id;
            bool visible = pinned || (!ValleyJourney.Found(index) &&
                (camera.transform.position - transform.position).sqrMagnitude < 95 * 95);
            if (visible != glyph.gameObject.activeSelf) glyph.gameObject.SetActive(visible);
            if (!visible) return;
            if (!stream.isPlaying) stream.Play();
            float t = Time.time;
            glyph.position = transform.position + Vector3.up * (1.3f + .15f * Mathf.Sin(t*2));
            glyph.rotation = camera.transform.rotation;
            for (int i = 0; i < rings.Length; i++)
            {
                rings[i].transform.localRotation = Quaternion.Euler(0,0,i == 0 ? 8 * Mathf.Sin(t) : t*37);
                rings[i].startColor = rings[i].endColor = pinned ? new Color(2,1.5f,.5f) : new Color(.35f,1.7f,1.25f);
            }
        }
    }
}
