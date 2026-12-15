using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Gameplay.Audio;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.World
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class WaterAmbience : MonoBehaviour
    {
        AudioSource source;
        void Awake() => source=GetComponent<AudioSource>();
        void OnEnable() => EventBus<PauseStateChangedEvent>.Subscribe(ReceivePauseStateChanged);
        void OnDisable() => EventBus<PauseStateChangedEvent>.Unsubscribe(ReceivePauseStateChanged);
        void Start()
        {
            var audio = Services.Get<AudioService>();
            if (audio && audio.Bank) source.outputAudioMixerGroup = audio.Bank.ambience;
            source.volume = .24f;
        }
        private void ReceivePauseStateChanged(PauseStateChangedEvent value) => PauseChanged(value.IsPaused);

        void PauseChanged(bool paused) {if(paused)source.Pause();else source.UnPause();}
    }
}
