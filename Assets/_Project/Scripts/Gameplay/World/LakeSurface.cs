using CultivationGame.Core;
using UnityEngine;
using CultivationGame.Player;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.World
{
    /// <summary>Local interaction rings without instantiating materials or a particle every frame.</summary>
    [RequireComponent(typeof(Renderer))]
    public sealed class LakeSurface : MonoBehaviour
    {
        Renderer surface;
        PlayerLocomotion player;
        MaterialPropertyBlock block;
        Vector4 ripple = new Vector4(0, 0, -1000, 0);
        float nextRipple;
        void Awake() { surface = GetComponent<Renderer>(); block = new MaterialPropertyBlock(); }
        void Update()
        {
            if (!player) player = PlayerPersistence.Current ? PlayerPersistence.Current.GetComponent<PlayerLocomotion>() : null;
            if (player && player.WaterImmersion > .05f && Mathf.Abs(player.transform.position.y - transform.position.y) < 3f
                && player.Velocity.sqrMagnitude > .08f && Time.time > nextRipple)
            {
                var p = player.transform.position;
                ripple = new Vector4(p.x, p.z, Time.time, Mathf.Clamp01(player.Velocity.magnitude / 2));
                nextRipple = Time.time + .8f;
            }
            block.SetVector(ShaderIds.Ripple, ripple); surface.SetPropertyBlock(block);
        }
    }
}
