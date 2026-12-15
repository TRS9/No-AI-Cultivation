using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using CultivationGame.Gameplay.Effects;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Building
{
    /// <summary>Temporary Shader Graph overlay. Original materials/property blocks
    /// remain untouched, and child overlays follow each animated machine part.</summary>
    public sealed class MachineHoverVisual
    {
        public MonoBehaviour Target { get; private set; }
        private Material material;
        private readonly List<(Renderer source, Renderer overlay)> surfaces = new();

        public void SetTarget(MonoBehaviour target)
        {
            if (!target) { Clear(); return; }
            if (Target != target)
            {
                Clear();
                if (!material) material = VisualLibrary.Current.BuildHover;
                if (!material) return;
                Target = target;
                foreach (var source in target.GetComponentsInChildren<Renderer>())
                {
                    if (!source.enabled || source is ParticleSystemRenderer || source is TrailRenderer || source is LineRenderer) continue;
                    Mesh mesh = source is SkinnedMeshRenderer skin ? skin.sharedMesh : source.GetComponent<MeshFilter>()?.sharedMesh;
                    if (!mesh) continue;
                    var go = new GameObject("Build hover surface") { layer = 2, hideFlags = HideFlags.DontSave };
                    go.transform.SetParent(source.transform, false);
                    Renderer overlay;
                    if (source is SkinnedMeshRenderer skinned)
                    {
                        var copy = go.AddComponent<SkinnedMeshRenderer>();
                        copy.sharedMesh = mesh; copy.bones = skinned.bones; copy.rootBone = skinned.rootBone;
                        copy.localBounds = skinned.localBounds; overlay = copy;
                    }
                    else
                    {
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        overlay = go.AddComponent<MeshRenderer>();
                    }
                    overlay.sharedMaterials = Enumerable.Repeat(material, mesh.subMeshCount).ToArray();
                    overlay.shadowCastingMode = ShadowCastingMode.Off; overlay.receiveShadows = false;
                    overlay.lightProbeUsage = LightProbeUsage.Off; overlay.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    surfaces.Add((source, overlay));
                }
            }
            foreach (var surface in surfaces)
                if (surface.overlay) surface.overlay.enabled = surface.source && surface.source.enabled;
        }

        public void Clear()
        {
            foreach (var surface in surfaces)
                if (surface.overlay) { surface.overlay.gameObject.SetActive(false); Object.Destroy(surface.overlay.gameObject); }
            surfaces.Clear(); Target = null;
        }
    }
}
