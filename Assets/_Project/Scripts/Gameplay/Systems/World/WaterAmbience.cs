using UnityEngine;
using CultivationGame.Core;

namespace CultivationGame.Systems
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class WaterAmbience : MonoBehaviour
    {
        AudioSource source;
        void Awake() => source=GetComponent<AudioSource>();
        void OnEnable() => EventBus<PauseStateChangedEvent>.Subscribe(ReceivePauseStateChanged);
        void OnDisable() => EventBus<PauseStateChangedEvent>.Unsubscribe(ReceivePauseStateChanged);
        void Update() => source.volume=.24f*GameSettings.MasterVolume*GameSettings.SfxVolume;
        private void ReceivePauseStateChanged(PauseStateChangedEvent value) => PauseChanged(value.IsPaused);

        void PauseChanged(bool paused) {if(paused)source.Pause();else source.UnPause();}
    }
}
