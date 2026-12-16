using UnityEngine;
using UnityEngine.SceneManagement;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Gameplay.Realm;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Audio
{
    public sealed partial class AudioService
    {
        [SerializeField] private Soundscape bank;
        public Soundscape Bank => bank;
        private string currentMix;
        private float fightUntil, nextSample;
        private bool meditating;
        private MinorRealmGenerator zones;
        private readonly AudioSource[] beds = new AudioSource[2];
        private AudioClip habitat;
        private int lead;
        private const int LoopLimit = 8;
        private readonly AudioSource[] motors = new AudioSource[LoopLimit];
        private readonly Transform[] owners = new Transform[LoopLimit];
        private int floorMask;

        private void Start()
        {
            if (CurrentService != this || !bank) return;
            floorMask = LayerMask.GetMask("Default", "Environment", "Terrain", "Machine");
            ApplyVolumes();
            for (int i = 0; i < beds.Length; ++i)
            {
                var voice = beds[i] = gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.loop = true;
                voice.outputAudioMixerGroup = bank.ambience;
                voice.volume = 0;
            }
            EventBus<MeditationToggledEvent>.Subscribe(Meditation);
            EventBus<PlayerAttackEvent>.Subscribe(Fight);
            EventBus<PlayerDamagedEvent>.Subscribe(Injured);
            SceneManager.activeSceneChanged += RefreshScene;
            RefreshScene(default, SceneManager.GetActiveScene());
        }

        private void OnDestroy()
        {
            EventBus<MeditationToggledEvent>.Unsubscribe(Meditation);
            EventBus<PlayerAttackEvent>.Unsubscribe(Fight);
            EventBus<PlayerDamagedEvent>.Unsubscribe(Injured);
            SceneManager.activeSceneChanged -= RefreshScene;
            Services.Unregister(this);
        }

        private void RefreshScene(Scene previous, Scene next)
        {
            fightUntil = 0;
            meditating = false;
            zones = next.name == "MinorRealm" ? Services.Get<MinorRealmGenerator>() : null;
            nextSample = 0;
            for (int i = 0; i < LoopLimit; i++) Release(i);
        }

        private void Fight(PlayerAttackEvent _) => fightUntil = Time.time + 5;
        private void Injured(PlayerDamagedEvent _) => fightUntil = Time.time + 5;
        private void Meditation(MeditationToggledEvent value) => meditating = value.IsMeditating;

        public static string MixFor(GamePhase phase, bool meditation, bool combat) => phase switch
        {
            GamePhase.Dialogue => "Dialogue",
            GamePhase.Title or GamePhase.Loading or GamePhase.InMenu or GamePhase.Paused or GamePhase.Dead => "Menu",
            _ => meditation ? "Meditation" : combat ? "Combat" : "Explore"
        };

        public static float Decibels(float level) =>
            level <= .0001f ? -80 : Mathf.Min(0, 20 * Mathf.Log10(level));

        private void ApplyVolumes()
        {
            if (!bank)
            {
                if (musicSource) musicSource.volume = MusicGain;
                return;
            }
            bank.mixer.SetFloat("MasterVolume", Decibels(masterVolume));
            bank.mixer.SetFloat("MusicVolume", Decibels(musicVolume));
            bank.mixer.SetFloat("SFXVolume", Decibels(sfxVolume));
        }

        private float MusicGain => bank ? 1 : musicVolume * masterVolume;

        private void Update()
        {
            if (!bank || !beds[0]) return;
            var mix = MixFor(GameStateMachine.Phase, meditating, fightUntil > Time.time);
            if (currentMix != mix)
            {
                currentMix = mix;
                var snapshot = bank.mixer.FindSnapshot(mix);
                if (snapshot) snapshot.TransitionTo(.38f);
            }

            if (Time.unscaledTime >= nextSample)
            {
                nextSample = Time.unscaledTime + .45f;
                var player = PlayerPersistence.Current;
                var scene = SceneManager.GetActiveScene();
                var next = scene.name switch
                {
                    "Grotto" => bank.hollow,
                    "Universe" => bank.canopy,
                    "MinorRealm" when zones && player => bank.Habitat(zones.BiomeAt(player.transform.position)),
                    _ => null
                };
                if (next != habitat)
                {
                    habitat = next;
                    if (next)
                    {
                        lead = 1 - lead;
                        beds[lead].clip = next;
                        beds[lead].volume = 0;
                        beds[lead].Play();
                    }
                }
            }

            for (int i = 0; i < beds.Length; i++)
            {
                var source = beds[i];
                float target = i == lead && habitat ? .115f : 0;
                source.volume = Mathf.MoveTowards(source.volume, target, .07f * Time.unscaledDeltaTime);
                if (source.volume == 0 && target == 0 && source.isPlaying) source.Stop();
            }
        }

        private void Release(int i)
        {
            if (motors[i]) motors[i].Stop();
            owners[i] = null;
        }

        public void SetMotor(Transform owner, MachineType machine, bool active)
        {
            if (!bank || !owner) return;
            var player = PlayerPersistence.Current;
            var clip = bank.Motor(machine);
            active = active && clip && player && (owner.position - player.transform.position).sqrMagnitude < 625;
            int candidate = -1;
            float farthest = active ? (owner.position - player.transform.position).sqrMagnitude + 4 : 0;
            for (int i = 0; i < LoopLimit; ++i)
            {
                if (owners[i] == owner)
                {
                    if (!active) Release(i);
                    return;
                }
                if (!active) continue;
                if (!owners[i]) { candidate = i; farthest = float.PositiveInfinity; }
                else
                {
                    float d = (owners[i].position - player.transform.position).sqrMagnitude;
                    if (d > farthest) { candidate = i; farthest = d; }
                }
            }
            if (candidate < 0) return;
            var voice = motors[candidate];
            if (!voice)
            {
                var go = new GameObject("Workshop loop " + candidate);
                go.transform.SetParent(transform, false);
                voice = motors[candidate] = go.AddComponent<AudioSource>();
                voice.outputAudioMixerGroup = bank.machines;
                voice.playOnAwake = false;
                voice.loop = true;
                voice.spatialBlend = 1;
                voice.minDistance = 2;
                voice.maxDistance = 25;
                voice.dopplerLevel = 0;
                voice.rolloffMode = AudioRolloffMode.Logarithmic;
                voice.volume = .145f;
            }
            owners[candidate] = owner;
            voice.transform.position = owner.position + Vector3.up;
            voice.clip = clip;
            voice.pitch = 1f + .026f * (candidate - 3);
            voice.time = clip.length * candidate / LoopLimit;
            voice.Play();
        }

        public void Step(SoundClip fallback, Vector3 pos)
        {
            AudioClip surface = null;
            if (bank && Physics.Raycast(pos + Vector3.up * .32f, Vector3.down, out var hit, 1.65f, floorMask,
                QueryTriggerInteraction.Ignore))
            {
                var material = hit.collider.sharedMaterial;
                surface = bank.Surface(material ? material.name : hit.collider.name);
                if (!surface && hit.collider is TerrainCollider ground && ground.terrainData)
                {
                    var terrain = ground.terrainData;
                    var local = ground.transform.InverseTransformPoint(hit.point);
                    int x = Mathf.Clamp((int)(local.x / terrain.size.x * terrain.alphamapWidth), 0, terrain.alphamapWidth - 1);
                    int y = Mathf.Clamp((int)(local.z / terrain.size.z * terrain.alphamapHeight), 0, terrain.alphamapHeight - 1);
                    var layers = terrain.terrainLayers;
                    if (layers.Length > 0)
                    {
                        var weights = terrain.GetAlphamaps(x, y, 1, 1);
                        int best = 0;
                        for (int i = 1; i < layers.Length; i++)
                            if (weights[0, 0, i] > weights[0, 0, best]) best = i;
                        if (layers[best]) surface = bank.Surface(layers[best].name);
                    }
                }
            }
            PlaySFX(fallback, null, false, surface);
        }
    }
}
