using CultivationGame.Core;
using CultivationGame.Player;
using CultivationGame.Systems;
using UnityEngine;
using UnityEngine.Rendering;
using CultivationGame.Gameplay.Realm;

namespace CultivationGame.Presentation
{
    // Match post processing to the same continuous weights used by generated terrain.
    public sealed class BiomeGrading : MonoBehaviour
    {
        [SerializeField] private MinorRealmGenerator terrain;
        [SerializeField] private Volume[] layers;
        [SerializeField] private BiomeType[] biomes;
        private float nextSample;

        private void LateUpdate()
        {
            if (!terrain || Time.time < nextSample) return;
            var avatar = PlayerPersistence.Current;
            if (!avatar || avatar.gameObject.scene != gameObject.scene &&
                UnityEngine.SceneManagement.SceneManager.GetActiveScene() != gameObject.scene) return;
            nextSample = Time.time + .1f;
            Vector3 position = avatar.transform.position;
            for (int i = 0; i < layers.Length; i++)
            {
                float target = terrain.BiomeWeightAt(biomes[i], new Vector2(position.x, position.z));
                layers[i].weight = Mathf.MoveTowards(layers[i].weight, Mathf.Clamp01(target), .12f);
            }
        }
    }
}
