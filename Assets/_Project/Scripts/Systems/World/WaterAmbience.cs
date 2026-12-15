using UnityEngine;
using CultivationGame.Core;

namespace CultivationGame.Systems
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class WaterAmbience : MonoBehaviour
    {
        AudioSource source;
        void Awake() => source=GetComponent<AudioSource>();
        void OnEnable() => GameEvents.OnPauseStateChanged+=PauseChanged;
        void OnDisable() => GameEvents.OnPauseStateChanged-=PauseChanged;
        void Update() => source.volume=.24f*GameSettings.MasterVolume*GameSettings.SfxVolume;
        void PauseChanged(bool paused) {if(paused)source.Pause();else source.UnPause();}
    }
}
