using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using CultivationGame.Data;
using CultivationGame.Systems;
using CultivationGame.Gameplay.Audio;

namespace CultivationGame.Editor
{
    /// <summary>
    /// Synthesises the game's sound effects (WAV files), creates SoundClip assets for them
    /// and wires them into the scene's SoundEventTrigger.
    ///
    /// The first version of this baker made the sounds that hurt: raw white noise for every
    /// whoosh and step (all hiss, centred around 5 kHz), a square wave for "denied", a 1.2 kHz
    /// beep for UI, and layers summed past full scale and hard-clipped — most clips peaked at
    /// -1 dBFS with an RMS near -8 dBFS. This version:
    ///   * filters every noise source (a step is a low thud, a swing is a swept band of air);
    ///   * builds tones from sines, FM bells and plucked strings, all on one D-major-pentatonic
    ///     scale, so overlapping sounds (a pickup during a chime) stay consonant;
    ///   * shapes every onset and tail, so nothing clicks;
    ///   * soft-saturates instead of clipping, then normalises each clip to a loudness target
    ///     by category — frequent sounds (steps, pickups, UI) sit well below rare ones.
    /// </summary>
    public static class AudioBaker
    {
        public const string WavFolder = "Assets/_Project/Audio/SFX";
        public const string ClipFolder = "Assets/_Project/Audio/Clips";
        public const string MusicFolder = "Assets/_Project/Audio/Music";
        private const int Rate = 44100;

        // D major pentatonic, the palette every tonal sound draws from.
        private const float D3 = 146.83f, E3 = 164.81f, Fs3 = 185.00f, A3 = 220.00f, B3 = 246.94f;
        private const float D4 = 293.66f, E4 = 329.63f, Fs4 = 369.99f, A4 = 440.00f, B4 = 493.88f;
        private const float D5 = 587.33f, E5 = 659.26f, Fs5 = 739.99f, A5 = 880.00f, B5 = 987.77f;
        private const float D2 = 73.42f, A2 = 110.00f;

        /// <summary>Peak level (dBFS) and RMS ceiling (dBFS) a clip is normalised to.</summary>
        private readonly struct Level
        {
            public readonly float peakDb, rmsDb;
            public Level(float peakDb, float rmsDb) { this.peakDb = peakDb; this.rmsDb = rmsDb; }
        }

        // Frequent sounds are quietest; rare, meaningful ones get the most room.
        private static readonly Level Frequent = new(-18f, -30f);   // steps, UI ticks
        private static readonly Level Light = new(-14f, -26f);      // pickups, swings, dodges
        private static readonly Level Normal = new(-10f, -22f);     // hits, machines, warnings
        private static readonly Level Feature = new(-7f, -20f);     // breakthrough, objective

        [MenuItem("Tools/Cultivation/Slice/Bake Placeholder Audio")]
        public static void Bake()
        {
            Directory.CreateDirectory(WavFolder);
            Directory.CreateDirectory(MusicFolder);
            if (!AssetDatabase.IsValidFolder(ClipFolder)) AssetDatabase.CreateFolder("Assets/_Project/Audio", "Clips");

            var defs = new (string name, float volume, bool is3D, float pitchVar, Level level, Func<float[]> make)[]
            {
                ("footstep",         1f, false, .10f, Frequent, Footstep),
                ("land",             1f, false, .06f, Light,    () => Thud(.22f, 85f, 48f, 380f, .55f)),
                ("hard_land",        1f, false, .05f, Normal,   HardLand),
                ("swing",            1f, false, .08f, Light,    () => Whoosh(.24f, 500f, 1900f, 800f, 1.3f)),
                ("hit",              1f, true,  .07f, Normal,   Hit),
                ("hurt",             1f, false, .05f, Normal,   Hurt),
                ("dodge",            1f, false, .08f, Light,    () => Whoosh(.30f, 300f, 1100f, 450f, 1.0f)),
                ("telegraph",        1f, true,  .04f, Normal,   Telegraph),
                ("death",            1f, true,  .04f, Normal,   Death),
                ("pickup",           1f, false, .03f, Light,    Pickup),
                ("pill",             1f, false, .02f, Normal,   Pill),
                ("meditate",         1f, false, .00f, Normal,   Meditate),
                ("breakthrough",     1f, false, .00f, Feature,  Breakthrough),
                ("qi_leap",          1f, false, .04f, Light,    QiLeap),
                ("objective",        1f, false, .00f, Feature,  Objective),
                ("machine_start",    1f, false, .03f, Light,    MachineStart),
                ("machine_complete", 1f, true,  .03f, Light,    () => Reverb(Bell(.9f, A4, 1.4f, 2.2f, .55f), .25f, .22f)),
                ("machine_stalled",  1f, true,  .02f, Normal,   MachineStalled),
                ("machine_placed",   1f, true,  .06f, Normal,   () => Thud(.30f, 120f, 70f, 650f, .45f)),
                ("denied",           1f, false, .02f, Normal,   Denied),
                ("ui_click",         1f, false, .06f, Frequent, UiClick),
                ("ui_warning",       1f, false, .02f, Light,    UiWarning),
            };

            var clips = new System.Collections.Generic.Dictionary<string, SoundClip>();
            foreach (var def in defs)
            {
                string fileName = string.Concat(Array.ConvertAll(def.name.Split('_'),
                    part => char.ToUpperInvariant(part[0]) + part.Substring(1)));
                string wavPath = $"{WavFolder}/SFX_{fileName}.wav";
                WriteWav(wavPath, Master(def.make(), def.level));
                ImportAs(wavPath, false);
                var audio = AssetDatabase.LoadAssetAtPath<AudioClip>(wavPath);
                string clipPath = $"{ClipFolder}/{def.name}.asset";
                var clip = AssetDatabase.LoadAssetAtPath<SoundClip>(clipPath);
                if (clip == null) { clip = ScriptableObject.CreateInstance<SoundClip>(); AssetDatabase.CreateAsset(clip, clipPath); }
                clip.clip = audio; clip.volume = def.volume; clip.is3D = def.is3D; clip.pitchVariance = def.pitchVar;
                EditorUtility.SetDirty(clip);
                clips[def.name] = clip;
            }

            string themePath = $"{MusicFolder}/SFX_TitleTheme.wav";
            WriteWav(themePath, Master(TitleTheme(), new Level(-9f, -24f)));
            ImportAs(themePath, true);
            AssetDatabase.SaveAssets();

            var trigger = UnityEngine.Object.FindFirstObjectByType<SoundEventTrigger>();
            if (trigger != null)
            {
                var so = new SerializedObject(trigger);
                void Set(string field, string clip) { var p = so.FindProperty(field); if (p != null && clips.TryGetValue(clip, out var c)) p.objectReferenceValue = c; }
                Set("machineStartClip", "machine_start"); Set("machineCompleteClip", "machine_complete"); Set("machineStalledClip", "machine_stalled");
                Set("machinePlacedClip", "machine_placed"); Set("placementDeniedClip", "denied");
                Set("itemPickupClip", "pickup"); Set("pillClip", "pill");
                Set("breakthroughClip", "breakthrough"); Set("meditateClip", "meditate"); Set("qiLeapClip", "qi_leap"); Set("objectiveClip", "objective");
                Set("combatSwingClip", "swing"); Set("combatHitClip", "hit"); Set("playerHurtClip", "hurt"); Set("dodgeClip", "dodge");
                Set("enemyTelegraphClip", "telegraph"); Set("combatDeathClip", "death");
                Set("footstepClip", "footstep"); Set("landClip", "land"); Set("hardLandClip", "hard_land");
                Set("uiClickClip", "ui_click"); Set("uiWarningClip", "ui_warning"); Set("dialogueTypeClip", "ui_click");
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(trigger);
            }
            Debug.Log($"[AudioBaker] Baked {defs.Length} sounds into {WavFolder} and the title theme into {MusicFolder}.");
        }

        private static void ImportAs(string path, bool music)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is not AudioImporter importer) return;
            var settings = importer.defaultSampleSettings;
            settings.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = music ? .7f : 1f;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = !music;
            importer.loadInBackground = music;
            importer.SaveAndReimport();
        }

        // ------------------------------------------------------------------ //
        //  Sound designs
        // ------------------------------------------------------------------ //

        /// <summary>A soft footfall: low-passed scuff over a small body thump.</summary>
        private static float[] Footstep()
        {
            var rng = new System.Random(11);
            var scuff = Filter(Noise(.11f, rng), FilterType.LowPass, 900f, .7f);
            Shape(scuff, .004f, .045f);
            var body = Tone(.11f, t => 95f - 35f * t / .11f, Wave.Sine);
            Shape(body, .002f, .03f);
            return Mix((scuff, .8f), (body, .6f));
        }

        /// <summary>A landing: a falling sine for weight plus a muffled bed of dirt.</summary>
        private static float[] Thud(float duration, float fromHz, float toHz, float dirtCutoff, float dirtLevel)
        {
            var rng = new System.Random(23);
            var body = Tone(duration, t => Mathf.Lerp(fromHz, toHz, Mathf.Sqrt(t / duration)), Wave.Sine);
            Shape(body, .003f, duration * .35f);
            var dirt = Filter(Noise(duration, rng), FilterType.LowPass, dirtCutoff, .8f);
            Shape(dirt, .002f, duration * .22f);
            return Mix((body, 1f), (dirt, dirtLevel));
        }

        private static float[] HardLand()
        {
            var rng = new System.Random(29);
            var thud = Thud(.42f, 75f, 40f, 420f, .6f);
            var gravel = Filter(Noise(.42f, rng), FilterType.BandPass, 900f, .9f);
            Shape(gravel, .004f, .08f);
            return Mix((thud, 1f), (gravel, .35f));
        }

        /// <summary>Air pushed aside: a band of noise whose centre sweeps up and back down.</summary>
        private static float[] Whoosh(float duration, float lowHz, float peakHz, float endHz, float q)
        {
            var rng = new System.Random(31);
            var noise = Noise(duration, rng);
            var output = new float[noise.Length];
            var bp = new Biquad();
            for (int i = 0; i < noise.Length; i++)
            {
                float t = i / (float)noise.Length;
                float hz = t < .45f ? Mathf.Lerp(lowHz, peakHz, Smooth(t / .45f)) : Mathf.Lerp(peakHz, endHz, Smooth((t - .45f) / .55f));
                if (i % 32 == 0) bp.Set(FilterType.BandPass, hz, q);
                // A rounded swell, not an abrupt burst: sin^2 over the duration.
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(t, .8f)), 2f);
                output[i] = bp.Process(noise[i]) * env;
            }
            return output;
        }

        /// <summary>A strike that lands: short punch, a dull knock, a little crack on top.</summary>
        private static float[] Hit()
        {
            var rng = new System.Random(37);
            var punch = Tone(.2f, t => 150f * Mathf.Exp(-t * 14f) + 55f, Wave.Sine);
            Shape(punch, .001f, .07f);
            var knock = Filter(Noise(.2f, rng), FilterType.BandPass, 700f, 1.4f);
            Shape(knock, .001f, .035f);
            var crack = Filter(Noise(.2f, rng), FilterType.BandPass, 2600f, 1.2f);
            Shape(crack, .0005f, .012f);
            return Mix((punch, 1f), (knock, .55f), (crack, .18f));
        }

        /// <summary>Being struck: a heavy body blow and a short low groan, never a siren.</summary>
        private static float[] Hurt()
        {
            var rng = new System.Random(41);
            var blow = Thud(.32f, 110f, 55f, 500f, .5f);
            var groan = Tone(.32f, t => Mathf.Lerp(A2 * 1.5f, A2, t / .32f), Wave.Triangle);
            groan = Filter(groan, FilterType.LowPass, 600f, .7f);
            Shape(groan, .015f, .12f);
            var breath = Filter(Noise(.32f, rng), FilterType.BandPass, 1200f, .8f);
            Shape(breath, .01f, .06f);
            return Mix((blow, 1f), (groan, .45f), (breath, .12f));
        }

        /// <summary>An enemy gathering itself: a low growl swelling under a rising filtered band.</summary>
        private static float[] Telegraph()
        {
            const float d = .5f;
            var growl = Tone(d, t => A2 + 12f * Mathf.Sin(t * 30f), Wave.Triangle);
            growl = Filter(growl, FilterType.LowPass, 420f, .8f);
            var rise = Whoosh(d, 250f, 1300f, 1300f, 2.2f);
            var output = Mix((growl, .8f), (rise, .7f));
            for (int i = 0; i < output.Length; i++)
            {
                float t = i / (float)output.Length;
                output[i] *= Smooth(Mathf.Clamp01(t / .7f)) * Mathf.Clamp01((1f - t) / .12f);
            }
            return output;
        }

        /// <summary>A body dissolving: a falling breath of air and a low tone that settles.</summary>
        private static float[] Death()
        {
            var fall = Whoosh(.9f, 1400f, 900f, 180f, 1f);
            var tone = Tone(.9f, t => Mathf.Lerp(A3, D3, Smooth(t / .9f)), Wave.Sine);
            Shape(tone, .02f, .35f);
            return Reverb(Mix((fall, .8f), (tone, .5f)), .35f, .3f);
        }

        /// <summary>A small, bright, quick bell. Plays on every pickup, so it stays short and soft.</summary>
        private static float[] Pickup()
            => Reverb(Mix((Bell(.35f, A5, 1.0f, 1.4f, .25f), 1f), (Bell(.35f, D5, .6f, 1.4f, .3f), .35f)), .18f, .15f);

        /// <summary>A pill dissolving: two rising bell notes with a glint on top.</summary>
        private static float[] Pill()
        {
            var first = Bell(.9f, D5, 1.4f, 2f, .5f);
            var second = Delay(Bell(.9f, A5, 1.1f, 2f, .5f), .11f, .9f);
            var glint = Delay(Bell(.9f, D5 * 4f, .5f, 3f, .2f), .2f, .9f);
            return Reverb(Mix((first, .7f), (second, .8f), (glint, .15f)), .4f, .3f);
        }

        /// <summary>A singing bowl: inharmonic partials with a slow beat, a long, calm decay.</summary>
        private static float[] Meditate()
        {
            const float d = 3.2f;
            int n = (int)(d * Rate);
            var output = new float[n];
            float[] ratios = { 1f, 2.71f, 5.18f, 8.4f };
            float[] levels = { 1f, .45f, .18f, .06f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float v = 0f;
                for (int p = 0; p < ratios.Length; p++)
                {
                    float f = A3 * ratios[p];
                    // Two slightly detuned copies beat against each other, as a real bowl does.
                    v += levels[p] * (Mathf.Sin(2 * Mathf.PI * f * t) + Mathf.Sin(2 * Mathf.PI * (f + .9f + p * .4f) * t)) * .5f
                         * Mathf.Exp(-t * (.9f + p * .8f));
                }
                output[i] = v * Mathf.Clamp01(t / .03f);
            }
            return Reverb(output, .55f, .35f);
        }

        /// <summary>Ascending pentatonic run of plucked strings over a gong, opening into reverb.</summary>
        private static float[] Breakthrough()
        {
            const float d = 3.2f;
            var notes = new[] { D4, E4, Fs4, A4, B4, D5, E5, A5 };
            var layers = new System.Collections.Generic.List<(float[], float)>();
            for (int k = 0; k < notes.Length; k++)
                layers.Add((Delay(Pluck(d, notes[k], .996f, 17 + k), .085f * k, 1f), .55f));
            var gong = Tone(d, t => D2 * (1f + .004f * Mathf.Sin(t * 5f)), Wave.Sine);
            for (int i = 0; i < gong.Length; i++) gong[i] *= Mathf.Exp(-i / (float)Rate * 1.1f) * Mathf.Clamp01(i / (Rate * .02f));
            layers.Add((gong, .9f));
            layers.Add((Delay(Bell(d, D5 * 2f, .8f, 1.2f, .7f), .7f, d), .25f));
            return Reverb(Mix(layers.ToArray()), .6f, .4f);
        }

        /// <summary>A leap on Qi: a lift of air and a soft rising bell.</summary>
        private static float[] QiLeap()
        {
            var air = Whoosh(.45f, 350f, 2200f, 1800f, 1.4f);
            var bell = Delay(Bell(.45f, E5, .9f, 1.6f, .35f), .06f, .45f);
            return Reverb(Mix((air, .8f), (bell, .45f)), .25f, .22f);
        }

        /// <summary>Objective complete: a gentle three-note bell arpeggio resolving upward.</summary>
        private static float[] Objective()
        {
            const float d = 1.5f;
            var a = Bell(d, D5, 1.2f, 2f, .7f);
            var b = Delay(Bell(d, Fs5, 1.2f, 2f, .7f), .14f, d);
            var c = Delay(Bell(d, A5, 1.2f, 2f, .9f), .28f, d);
            return Reverb(Mix((a, .6f), (b, .6f), (c, .75f)), .45f, .3f);
        }

        /// <summary>A machine waking: a low hum swelling in with a soft mechanical knock.</summary>
        private static float[] MachineStart()
        {
            var rng = new System.Random(53);
            const float d = .6f;
            var hum = Mix((Tone(d, _ => A2, Wave.Sine), 1f), (Tone(d, _ => A2 * 2f, Wave.Sine), .35f), (Tone(d, _ => A2 * 3f, Wave.Sine), .12f));
            for (int i = 0; i < hum.Length; i++)
            {
                float t = i / (float)hum.Length;
                hum[i] *= Smooth(Mathf.Clamp01(t / .45f)) * Mathf.Clamp01((1f - t) / .25f);
            }
            var knock = Filter(Noise(d, rng), FilterType.BandPass, 500f, 1.5f);
            Shape(knock, .001f, .03f);
            return Mix((hum, .8f), (knock, .5f));
        }

        /// <summary>A machine starved of Qi: two muted falling notes, not a buzzer.</summary>
        private static float[] MachineStalled()
        {
            var first = Bell(.7f, A3, .5f, 1.4f, .3f);
            var second = Delay(Bell(.7f, E3, .5f, 1.4f, .35f), .16f, .7f);
            return Filter(Mix((first, .8f), (second, .9f)), FilterType.LowPass, 1800f, .7f);
        }

        /// <summary>Placement refused: two short, soft, low wooden knocks.</summary>
        private static float[] Denied()
        {
            var a = Mallet(.3f, E3);
            var b = Delay(Mallet(.3f, D3), .11f, .3f);
            return Mix((a, .9f), (b, .9f));
        }

        /// <summary>A wooden tick: short and low enough to sit under everything else.</summary>
        private static float[] UiClick()
        {
            var rng = new System.Random(59);
            var tick = Filter(Noise(.05f, rng), FilterType.BandPass, 1800f, 2.5f);
            Shape(tick, .0005f, .008f);
            var tone = Tone(.05f, _ => 620f, Wave.Sine);
            Shape(tone, .0008f, .012f);
            return Mix((tick, .7f), (tone, .5f));
        }

        /// <summary>A soft marimba fall — informative, not alarming.</summary>
        private static float[] UiWarning()
        {
            var a = Mallet(.4f, A4);
            var b = Delay(Mallet(.4f, Fs4), .12f, .4f);
            return Reverb(Mix((a, .8f), (b, .8f)), .15f, .15f);
        }

        /// <summary>
        /// Title theme: a slow, looping pentatonic piece for plucked string over a soft drone,
        /// 32 seconds, written to loop without a seam (the reverb tail is folded back to the start).
        /// </summary>
        private static float[] TitleTheme()
        {
            const float bar = 4f;              // 60 bpm, 4 beats a bar
            const int bars = 8;
            const float length = bar * bars;
            int n = (int)(length * Rate);
            var output = new float[n];

            // Drone: D and A, slowly breathing.
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float breathe = .75f + .25f * Mathf.Sin(2 * Mathf.PI * t / length * 2f);
                output[i] += .16f * breathe * (Mathf.Sin(2 * Mathf.PI * D2 * t) + .6f * Mathf.Sin(2 * Mathf.PI * A2 * t + .3f)
                                               + .2f * Mathf.Sin(2 * Mathf.PI * D3 * t + 1.1f));
            }

            // Melody: beat positions and pentatonic notes, phrased in two halves.
            var melody = new (float beat, float hz, float level)[]
            {
                (0, A4, .8f), (1.5f, B4, .6f), (2, D5, .9f), (4, E5, .7f), (5, D5, .6f), (6, B4, .7f),
                (8, A4, .8f), (10, Fs4, .7f), (11, A4, .6f), (12, E4, .9f),
                (16, D5, .8f), (17.5f, E5, .6f), (18, Fs5, .9f), (20, E5, .7f), (21, D5, .6f), (22, B4, .7f),
                (24, A4, .8f), (25.5f, B4, .6f), (26, A4, .6f), (27, Fs4, .7f), (28, D4, .95f),
            };
            foreach (var (beat, hz, level) in melody)
                AddAt(output, Pluck(3.5f, hz, .997f, (int)(hz * 7f)), beat, level * .55f, true);

            // A low pluck on each bar keeps the pulse.
            for (int b = 0; b < bars; b++)
                AddAt(output, Pluck(3f, b % 2 == 0 ? D3 : A2 * 1.5f, .996f, 300 + b), b * bar, .35f, true);

            // Wet, with the tail wrapped round so the loop point is inaudible.
            var wet = Reverb(output, .7f, .45f);
            for (int i = n; i < wet.Length; i++) wet[i - n] += wet[i];
            Array.Resize(ref wet, n);
            return wet;
        }

        private static void AddAt(float[] target, float[] source, float beat, float level, bool wrap)
        {
            int start = (int)(beat * Rate);
            for (int i = 0; i < source.Length; i++)
            {
                int k = start + i;
                if (k >= target.Length) { if (!wrap) break; k -= target.Length; }
                target[k] += source[i] * level;
            }
        }

        // ------------------------------------------------------------------ //
        //  Instruments
        // ------------------------------------------------------------------ //

        private enum Wave { Sine, Triangle }

        private static float[] Tone(float duration, Func<float, float> hz, Wave wave)
        {
            int n = (int)(duration * Rate);
            var output = new float[n];
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                phase += hz(i / (float)Rate) / Rate;
                float p = (float)(phase - Math.Floor(phase));
                output[i] = wave == Wave.Sine ? Mathf.Sin(2 * Mathf.PI * p) : 1f - 4f * Mathf.Abs(p - .5f);
            }
            return output;
        }

        /// <summary>
        /// Two-operator FM bell: a sine carrier whose modulation index decays, so the strike
        /// is bright and the ring settles into a pure tone — the opposite of a beep.
        /// </summary>
        private static float[] Bell(float duration, float hz, float index, float ratio, float decay)
        {
            int n = (int)(duration * Rate);
            var output = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float idx = index * Mathf.Exp(-t / (decay * .35f));
                float mod = Mathf.Sin(2 * Mathf.PI * hz * ratio * t) * idx;
                float env = Mathf.Clamp01(t / .002f) * Mathf.Exp(-t / decay);
                output[i] = Mathf.Sin(2 * Mathf.PI * hz * t + mod) * env;
            }
            return output;
        }

        /// <summary>A soft mallet on wood: sine plus a quiet octave, very short decay, no attack click.</summary>
        private static float[] Mallet(float duration, float hz)
        {
            int n = (int)(duration * Rate);
            var output = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Clamp01(t / .003f) * Mathf.Exp(-t / .07f);
                output[i] = (Mathf.Sin(2 * Mathf.PI * hz * t) + .25f * Mathf.Sin(2 * Mathf.PI * hz * 4f * t) * Mathf.Exp(-t / .015f)) * env;
            }
            return output;
        }

        /// <summary>Karplus–Strong plucked string — a guzheng-like voice for runs and the theme.</summary>
        private static float[] Pluck(float duration, float hz, float damping, int seed)
        {
            int n = (int)(duration * Rate);
            int period = Mathf.Max(2, Mathf.RoundToInt(Rate / hz));
            var rng = new System.Random(seed);
            var line = new float[period];
            // Soften the excitation: a low-passed burst plucks like a fingertip, not a pick.
            float prev = 0f;
            for (int i = 0; i < period; i++) { float x = (float)(rng.NextDouble() * 2 - 1); prev = prev * .5f + x * .5f; line[i] = prev; }
            var output = new float[n];
            int idx = 0;
            for (int i = 0; i < n; i++)
            {
                int next = (idx + 1) % period;
                float v = line[idx];
                line[idx] = damping * .5f * (line[idx] + line[next]);
                output[i] = v * Mathf.Clamp01(i / (Rate * .002f));
                idx = next;
            }
            return output;
        }

        // ------------------------------------------------------------------ //
        //  DSP
        // ------------------------------------------------------------------ //

        private static float[] Noise(float duration, System.Random rng)
        {
            var output = new float[(int)(duration * Rate)];
            for (int i = 0; i < output.Length; i++) output[i] = (float)(rng.NextDouble() * 2 - 1);
            return output;
        }

        /// <summary>Attack ramp and exponential decay, in place, with a short fade at the very end.</summary>
        private static void Shape(float[] samples, float attack, float decay)
        {
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)Rate;
                float a = attack > 0f ? Smooth(Mathf.Clamp01(t / attack)) : 1f;
                float r = Mathf.Exp(-Mathf.Max(0f, t - attack) / Mathf.Max(.001f, decay));
                samples[i] *= a * r;
            }
        }

        private static float Smooth(float x) => x * x * (3f - 2f * x);

        private static float[] Mix(params (float[] samples, float gain)[] layers)
        {
            int n = 0;
            foreach (var (s, _) in layers) n = Mathf.Max(n, s.Length);
            var output = new float[n];
            foreach (var (s, g) in layers)
                for (int i = 0; i < s.Length; i++) output[i] += s[i] * g;
            return output;
        }

        private static float[] Delay(float[] source, float seconds, float totalDuration)
        {
            int offset = (int)(seconds * Rate);
            var output = new float[Mathf.Max((int)(totalDuration * Rate), source.Length + offset)];
            for (int i = 0; i < source.Length; i++) output[i + offset] = source[i];
            return output;
        }

        private enum FilterType { LowPass, HighPass, BandPass }

        /// <summary>RBJ biquad. Every noise source goes through one of these.</summary>
        private sealed class Biquad
        {
            private float b0, b1, b2, a1, a2, x1, x2, y1, y2;

            public void Set(FilterType type, float hz, float q)
            {
                float w = 2 * Mathf.PI * Mathf.Clamp(hz, 20f, Rate * .45f) / Rate;
                float cos = Mathf.Cos(w), alpha = Mathf.Sin(w) / (2f * Mathf.Max(.1f, q));
                float a0;
                switch (type)
                {
                    case FilterType.LowPass:
                        b0 = (1 - cos) / 2; b1 = 1 - cos; b2 = (1 - cos) / 2; break;
                    case FilterType.HighPass:
                        b0 = (1 + cos) / 2; b1 = -(1 + cos); b2 = (1 + cos) / 2; break;
                    default:
                        b0 = alpha; b1 = 0; b2 = -alpha; break;
                }
                a0 = 1 + alpha; a1 = -2 * cos; a2 = 1 - alpha;
                b0 /= a0; b1 /= a0; b2 /= a0; a1 /= a0; a2 /= a0;
            }

            public float Process(float x)
            {
                float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }
        }

        private static float[] Filter(float[] source, FilterType type, float hz, float q)
        {
            var f = new Biquad(); f.Set(type, hz, q);
            var output = new float[source.Length];
            for (int i = 0; i < source.Length; i++) output[i] = f.Process(source[i]);
            return output;
        }

        /// <summary>
        /// Small Schroeder reverb (four combs into two allpasses). Dry sound plus a soft room
        /// is most of the difference between "synth beep" and "a sound in a place".
        /// Extends the clip by the tail length.
        /// </summary>
        private static float[] Reverb(float[] dry, float tailSeconds, float wet)
        {
            int tail = (int)(tailSeconds * Rate * 2.5f);
            var output = new float[dry.Length + tail];
            Array.Copy(dry, output, dry.Length);
            int[] combDelays = { 1116, 1188, 1277, 1356 };
            int[] allDelays = { 556, 441 };
            float feedback = Mathf.Lerp(.7f, .86f, Mathf.Clamp01(tailSeconds / .8f));
            var wetBus = new float[output.Length];
            foreach (int d in combDelays)
            {
                var buffer = new float[d]; int k = 0; float damp = 0f;
                for (int i = 0; i < output.Length; i++)
                {
                    float x = i < dry.Length ? dry[i] : 0f;
                    float y = buffer[k];
                    damp = y * .6f + damp * .4f;              // high frequencies die first
                    buffer[k] = x + damp * feedback;
                    k = (k + 1) % d;
                    wetBus[i] += y * .25f;
                }
            }
            foreach (int d in allDelays)
            {
                var buffer = new float[d]; int k = 0;
                for (int i = 0; i < wetBus.Length; i++)
                {
                    float b = buffer[k];
                    float y = -wetBus[i] + b;
                    buffer[k] = wetBus[i] + b * .5f;
                    k = (k + 1) % d;
                    wetBus[i] = y;
                }
            }
            for (int i = 0; i < output.Length; i++) output[i] += wetBus[i] * wet;
            // Fade the tail out completely, so no clip ends on a cut.
            int fade = Mathf.Min(output.Length, (int)(.04f * Rate));
            for (int i = 0; i < fade; i++) output[output.Length - 1 - i] *= i / (float)fade;
            return output;
        }

        /// <summary>
        /// Final stage: remove DC, round off peaks with tanh instead of clipping, then scale to
        /// the category's peak target — and lower it further if the RMS would still be too hot.
        /// </summary>
        private static float[] Master(float[] samples, Level level)
        {
            if (samples.Length == 0) return samples;
            var hp = new Biquad(); hp.Set(FilterType.HighPass, 30f, .7f);
            float peak = 0f;
            for (int i = 0; i < samples.Length; i++) { samples[i] = hp.Process(samples[i]); peak = Mathf.Max(peak, Mathf.Abs(samples[i])); }
            if (peak <= 0f) return samples;
            for (int i = 0; i < samples.Length; i++) samples[i] = (float)Math.Tanh(samples[i] / peak * 1.2f);

            peak = 0f; double sum = 0;
            foreach (var s in samples) { peak = Mathf.Max(peak, Mathf.Abs(s)); sum += s * s; }
            float rms = (float)Math.Sqrt(sum / samples.Length);
            float gain = Mathf.Pow(10f, level.peakDb / 20f) / peak;
            float rmsCeiling = Mathf.Pow(10f, level.rmsDb / 20f);
            if (rms * gain > rmsCeiling) gain = rmsCeiling / rms;
            for (int i = 0; i < samples.Length; i++) samples[i] *= gain;

            // Guarantee a silent first and last sample: no click on start or stop.
            int edge = Mathf.Min(samples.Length / 2, 64);
            for (int i = 0; i < edge; i++) { float f = i / (float)edge; samples[i] *= f; samples[samples.Length - 1 - i] *= f; }
            return samples;
        }

        private static void WriteWav(string path, float[] samples)
        {
            using var stream = new FileStream(path, FileMode.Create);
            using var writer = new BinaryWriter(stream);
            int dataBytes = samples.Length * 2;
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + dataBytes);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVE")); writer.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16); writer.Write((short)1); writer.Write((short)1); writer.Write(Rate); writer.Write(Rate * 2); writer.Write((short)2); writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data")); writer.Write(dataBytes);
            foreach (var s in samples) writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(s, -1f, 1f) * 32767f));
        }
    }
}
