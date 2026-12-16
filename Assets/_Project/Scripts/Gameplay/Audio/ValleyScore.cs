using CultivationGame.Core;
using CultivationGame.Data;
using UnityEngine;
using UnityEngine.SceneManagement;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Audio
{
    /// <summary>A sparse plucked-string score. Pitches are ratios to a single D sample.</summary>
    public sealed class ValleyScore : MonoBehaviour
    {
        static readonly int[] Day = { 0,7,12,14,16,14,7,4, 9,12,7,4,2,4,2,0 };
        static readonly int[] Evening = { 9,4,0,2,4,7,4,2, 0,-3,0,4,2,0,-3,-5 };
        static readonly int[] Mine = { -5,0,2,7,4,2,0,7, 9,7,4,2,0,-5,2,0 };
        static readonly float[] Beats = { 1.5f,.5f,1,.5f,1.5f,1,1,3 };
        readonly AudioSource[] voices = new AudioSource[6];
        AudioClip stringNote;
        int voice, step;
        float nextNote, cueTime;
        int cue;
        bool paused, meditating;

        void Start()
        {
            const int rate = 24000;
            var samples = new float[rate * 4];
            for (int i = 0; i < samples.Length; ++i)
            {
                double time = (double)i / rate;
                double phase = time * 2 * System.Math.PI * 293.665;
                double tone = .45 * System.Math.Sin(phase) + .25 * System.Math.Sin(phase * 1.002)
                    + System.Math.Exp(-2*time) * (.22 * System.Math.Sin(phase * 2.003) + .08 * System.Math.Sin(phase * 3.008));
                samples[i] = (float)(tone * (1 - System.Math.Exp(-180*time)) * System.Math.Exp(-1.6*time) * (1-time/4));
            }
            stringNote = AudioClip.Create("Valley zither", samples.Length, 1, rate, false);
            stringNote.SetData(samples, 0);
            for (int i = 0; i < voices.Length; ++i)
            {
                var source = voices[i] = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.clip = stringNote;
                var audio = Services.Get<AudioService>();
                if (audio && audio.Bank) source.outputAudioMixerGroup = audio.Bank.score;
                source.panStereo = i % 2 == 0 ? -.16f : .16f;
            }
            nextNote = Time.time + 4;
        }

        void OnEnable()
        {
            EventBus<PauseStateChangedEvent>.Subscribe(ReceivePauseStateChanged);
            EventBus<MeditationToggledEvent>.Subscribe(ReceiveMeditationToggled);
            EventBus<WorldTriggerReachedEvent>.Subscribe(ReceiveWorldTriggerReached);
        }

        void OnDisable()
        {
            EventBus<PauseStateChangedEvent>.Unsubscribe(ReceivePauseStateChanged);
            EventBus<MeditationToggledEvent>.Unsubscribe(ReceiveMeditationToggled);
            EventBus<WorldTriggerReachedEvent>.Unsubscribe(ReceiveWorldTriggerReached);
        }

        void OnDestroy() { if (stringNote) Destroy(stringNote); }
        private void ReceiveMeditationToggled(MeditationToggledEvent value) => Meditate(value.IsMeditating);

        void Meditate(bool active) => meditating = active;
        private void ReceivePauseStateChanged(PauseStateChangedEvent value) => Pause(value.IsPaused);

        void Pause(bool value)
        {
            paused = value;
            foreach (var source in voices)
                if (source) { if (value) source.Pause(); else source.UnPause(); }
        }

        private void ReceiveWorldTriggerReached(WorldTriggerReachedEvent value) => Discover(value.TriggerId);

        void Discover(string id)
        {
            if (ValleyJourney.IndexOf(id) < 0) return;
            cue = 3;
            cueTime = Time.time;
            nextNote = cueTime + 5;
        }

        void Pluck(int semitones, float gain)
        {
            var source = voices[voice++ % voices.Length];
            source.pitch = Mathf.Pow(2, semitones / 12f);
            var audio = Services.Get<AudioService>();
            source.volume = audio && audio.Bank ? gain : gain * GameSettings.MasterVolume * GameSettings.MusicVolume;
            source.Play();
        }

        void Update()
        {
            if (paused || Time.timeScale <= 0) return;
            if (cue > 0 && Time.time >= cueTime)
            {
                Pluck(cue == 3 ? 7 : cue == 2 ? 12 : 16, .15f);
                cueTime = Time.time + .21f;
                cue--;
            }
            if (Time.time < nextNote) return;
            float day = ValleyJourney.State.daylight / ValleyJourney.CycleSeconds;
            bool night = day > .35f && day < .85f;
            var melody = SceneManager.GetActiveScene().name == "Grotto" ? Mine : night ? Evening : Day;
            int index = step % melody.Length;
            if (index % 4 == 0) Pluck(index < 8 ? -12 : -5, .075f);
            Pluck(melody[index], index % 4 == 0 ? .11f : .084f);
            nextNote = Time.time + Beats[index % Beats.Length] * (meditating ? 1.36f : night ? 1.05f : .84f);
            if (++step % melody.Length == 0) nextNote += meditating ? 6 : 24;
        }
    }
}
