using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Data;
using CultivationGame.Core;

namespace CultivationGame.Systems
{
    public sealed partial class AudioService : MonoBehaviour
    {
        private static AudioService CurrentService => Services.Get<AudioService>();

        public static AudioService Instance => CurrentService;

        [SerializeField] [Tooltip("AudioSource used for background music; auto-created if not assigned.")] private AudioSource musicSource;

        [Range(0f, 1f)] [SerializeField] [Tooltip("Global volume multiplier applied to all sounds.")] private float masterVolume = 1f;
        [Range(0f, 1f)] [SerializeField] [Tooltip("Volume multiplier applied to all sound effects.")] private float sfxVolume = 1f;
        [Range(0f, 1f)] [SerializeField] [Tooltip("Volume multiplier applied to background music.")] private float musicVolume = 1f;

        private const int MaxPooledSources = 16;

        // Repeats of one clip inside this window are dropped, and no clip may hold more
        // than MaxVoicesPerClip sources at once. "Take all" from a chest raised a pickup per
        // stack in the same frame, and identical waveforms started together add up in phase:
        // eight chimes were eight times as loud, which is where "hurts the ear" came from.
        private const float RepeatWindow = .05f;
        private const int MaxVoicesPerClip = 3;
        private readonly Dictionary<AudioClip, float> _lastPlayed = new();

        // Pooled one-shot sources — reused instead of creating/destroying a
        // GameObject per sound effect.
        private readonly List<AudioSource> _sfxPool = new();

        public float MasterVolume => masterVolume;
        public float SFXVolume => sfxVolume;
        public float MusicVolume => musicVolume;

        private void Awake()
        {
            if (CurrentService != null && CurrentService != this)
            {
                Destroy(gameObject);
                return;
            }
            Services.Register(this);
            SceneLoader.Keep(gameObject, true);

            GameSettings.Load();
            masterVolume = GameSettings.MasterVolume;
            sfxVolume = GameSettings.SfxVolume;
            musicVolume = GameSettings.MusicVolume;

            if (musicSource == null)
            {
                musicSource = gameObject.AddComponent<AudioSource>();
                musicSource.loop = true;
                musicSource.playOnAwake = false;
            }
            if (bank) musicSource.outputAudioMixerGroup = bank.score;
        }

        /// <summary>
        /// Plays a sound effect. Pass a position for 3D clips; omit it for UI/2D sounds.
        /// </summary>
        public void PlaySFX(SoundClip clip, Vector3? position = null, bool ui = false, AudioClip alternate = null)
        {
            if (!clip) return;
            var sound = alternate ? alternate : clip.clip;
            if (!sound) return;
            if (_lastPlayed.TryGetValue(sound, out float last) && Time.unscaledTime - last < RepeatWindow) return;
            if (VoicesPlaying(sound) >= MaxVoicesPerClip) return;
            _lastPlayed[sound] = Time.unscaledTime;

            float vol = clip.volume * (bank ? 1f : sfxVolume * masterVolume);
            float pitch = 1f + Random.Range(-clip.pitchVariance, clip.pitchVariance);

            var source = GetPooledSource();
            if (source == null) return; // pool exhausted — drop the sound

            bool spatial = clip.is3D && position.HasValue;
            source.transform.position = spatial ? position.Value : transform.position;
            source.spatialBlend = spatial ? 1f : 0f;
            // Audible from across a workshop, gone by the next one; no Doppler warble.
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 3f;
            source.maxDistance = 45f;
            source.dopplerLevel = 0f;
            if (bank) source.outputAudioMixerGroup = ui ? bank.ui : bank.world;
            source.clip = sound;
            source.volume = vol;
            source.pitch = pitch;
            source.Play();
        }

        public void PlayMusic(AudioClip music, bool loop = true)
        {
            if (musicSource == null) return;
            musicSource.clip = music;
            musicSource.loop = loop;
            musicSource.volume = MusicGain;
            musicSource.Play();
        }

        public void SetMasterVolume(float vol)
        {
            masterVolume = Mathf.Clamp01(vol);
            GameSettings.MasterVolume = masterVolume;
            ApplyVolumes();
        }

        public void SetSFXVolume(float vol)
        {
            sfxVolume = Mathf.Clamp01(vol);
            GameSettings.SfxVolume = sfxVolume;
            ApplyVolumes();
        }

        public void SetMusicVolume(float vol)
        {
            musicVolume = Mathf.Clamp01(vol);
            GameSettings.MusicVolume = musicVolume;
            ApplyVolumes();
        }

        private int VoicesPlaying(AudioClip clip)
        {
            int count = 0;
            foreach (var source in _sfxPool)
                if (source != null && source.isPlaying && source.clip == clip) count++;
            return count;
        }

        /// <summary>Music that fades in and out rather than cutting — used by the title screen.</summary>
        public void FadeMusicTo(AudioClip music, float seconds = 1.5f)
        {
            if (musicSource == null) return;
            StopAllCoroutines();
            StartCoroutine(FadeRoutine(music, Mathf.Max(.01f, seconds)));
        }

        private System.Collections.IEnumerator FadeRoutine(AudioClip next, float seconds)
        {
            float start = musicSource.volume;
            for (float t = 0; t < seconds && musicSource.isPlaying; t += Time.unscaledDeltaTime)
            {
                musicSource.volume = Mathf.Lerp(start, 0f, t / seconds);
                yield return null;
            }
            musicSource.Stop();
            if (next == null) yield break;
            musicSource.clip = next;
            musicSource.loop = true;
            musicSource.volume = 0f;
            musicSource.Play();
            float target = MusicGain;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                musicSource.volume = Mathf.Lerp(0f, MusicGain, t / seconds);
                yield return null;
            }
            musicSource.volume = target;
        }

        private AudioSource GetPooledSource()
        {
            foreach (var source in _sfxPool)
                if (source != null && !source.isPlaying)
                    return source;

            if (_sfxPool.Count >= MaxPooledSources)
                return null;

            var go = new GameObject($"SFX_{_sfxPool.Count}");
            go.transform.SetParent(transform, false);
            var newSource = go.AddComponent<AudioSource>();
            newSource.playOnAwake = false;
            _sfxPool.Add(newSource);
            return newSource;
        }
    }
}
