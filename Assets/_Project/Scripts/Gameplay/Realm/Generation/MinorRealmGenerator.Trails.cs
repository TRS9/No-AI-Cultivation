using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using Unity.AI.Navigation;
using UnityEngine.AI;
using UnityEngine.Rendering;
using CultivationGame.Gameplay.Effects;
using CultivationGame.Gameplay.Interaction;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Realm
{
    public partial class MinorRealmGenerator
    {
        private sealed class TrailsStep : IRealmGenerationStep
        {
            public void Generate(RealmGenerationContext context)
            {
                var g = context.Generator;
                var config = context.Config;
                g.PlaceExitPortal();
                g.CreateTrailLandmarks(config);
                Physics.SyncTransforms();
            }
        }

        // -------------------------------------------------------------------------
        // Exit portal & atmosphere
        // -------------------------------------------------------------------------

        private void PlaceExitPortal()
        {
            var prefab = VisualLibrary.Current.ReturnGate;
            if (!prefab) prefab = exitPortalPrefab;
            if (prefab == null) return;

            Vector2 exit = _trails.Exit;
            float groundY = SampleY(exit.x, exit.y);
            var   pos      = new Vector3(exit.x, groundY, exit.y);
            var   portal   = Instantiate(prefab, pos, Quaternion.identity, transform);

            if (_interactableLayer != -1)
                SetLayerRecursive(portal, _interactableLayer, -1);

            var portalScript = portal.GetComponent<Portal>();
            if (portalScript == null)
                portalScript = portal.AddComponent<Portal>();
            portalScript.SetAsExitPortal();

            if (portal.GetComponent<Collider>() == null)
                portal.AddComponent<BoxCollider>();
        }

        private void CreateTrailLandmarks(MinorRealmConfig config)
        {
            // Distinct, low silhouettes leave sightlines open and mark the four loop clearings.
            var material = VisualLibrary.Current.Waystone;
            if (material == null) return;
            for (int i = 0; i < _trails.Landmarks.Count; i++)
            {
                var p = _trails.Landmarks[i];
                for (int j = 0; j < 3; j++)
                {
                    var stone = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    stone.name = $"Waystone_{i}_{j}";
                    stone.transform.SetParent(transform);
                    Vector2 offset = new Vector2(8f + j * 1.1f, 2f);
                    if (_trails.DistanceAt(p + offset) < 6f) { Destroy(stone); continue; }
                    float y = SampleY(p.x + offset.x, p.y + offset.y);
                    stone.transform.position = new Vector3(p.x + offset.x, y + 1f + j * .45f, p.y + offset.y);
                    stone.transform.localScale = new Vector3(.65f, 2f + j * .9f, .7f);
                    stone.transform.rotation = Quaternion.Euler(0f, 20f + i * 37f, -5f + j * 3f);
                    stone.GetComponent<Renderer>().sharedMaterial = material;
                    if (_terrainLayer >= 0) stone.layer = _terrainLayer;
                }
            }
        }
    }
}
