using CultivationGame.Core;
using UnityEngine;

namespace CultivationGame.Player
{
    [DisallowMultipleComponent]
    public sealed class Stamina : MonoBehaviour
    {
        private float _delay;
        private float _published = float.MinValue;
        private float _capacity;
        public float Current { get; set; }

        public void Advance(float dt, float limit, float drain, float regeneration, float cooldown)
        {
            if (drain > 0)
            {
                Current -= drain * dt;
                _delay = cooldown;
            }
            else if (_delay > 0) _delay -= dt;
            else Current += regeneration * dt;
            Current = Mathf.Clamp(Current, 0, limit);
            if (Mathf.Approximately(Current, _published) && Mathf.Approximately(limit, _capacity)) return;
            _published = Current;
            _capacity = limit;
            StaminaChangedEvent.Publish(Current, limit);
        }
    }
}
