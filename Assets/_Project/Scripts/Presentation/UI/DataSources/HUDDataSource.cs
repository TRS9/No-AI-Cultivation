using CultivationGame.Gameplay;
using System;
using System.Collections.Generic;
using System.ComponentModel; // <-- DAS ist der neue Standard
using UnityEngine;
using Unity.Properties;
using CultivationGame.Core;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.DataSources
{
    /// <summary>
    /// Represents an active buff displayed on the HUD.
    /// </summary>
    public class ActiveBuff
    {
        private static int _nextId;

        public int Id { get; } = _nextId++;
        public string BuffName;
        public string PillName;
        public float Duration;
        public float StartTime;

        public string Key => $"Buff_{Id}";

        public float RemainingTime => Mathf.Max(0f, Duration - (Time.time - StartTime));
        public string FormattedTime
        {
            get
            {
                float remaining = RemainingTime;
                int minutes = Mathf.FloorToInt(remaining / 60f);
                int seconds = Mathf.FloorToInt(remaining % 60f);
                return $"{minutes}:{seconds:D2}";
            }
        }
    }

    [CreateAssetMenu(menuName = "Cultivation/UI/HUD Data Source")]
    // 1. Interface austauschen
    public class HUDDataSource : ScriptableObject, INotifyPropertyChanged
    {
        // 2. Standard C# Event nutzen
        public event PropertyChangedEventHandler PropertyChanged;

        private float _staminaPercent = 100f;
        private float _qiProgress;
        private string _qiLabel = "Qi\n0/0";
        private bool _breakthroughReady;
        private string _realmName = "";
        private string _subStage = "";
        private bool _interactPromptVisible;
        private string _meditationBonusText = "";
        private bool _meditationBonusVisible;
        private float _healthPercent = 100f;
        private string _healthLabel = "0/0";

        // Active buff tracking
        private readonly List<ActiveBuff> _activeBuffs = new();
        public IReadOnlyList<ActiveBuff> ActiveBuffs => _activeBuffs;

        public event Action<ActiveBuff> OnBuffAdded;
        public event Action<ActiveBuff> OnBuffRemoved;

        [CreateProperty]
        public float StaminaPercent
        {
            get => _staminaPercent;
            private set
            {
                if (Mathf.Approximately(_staminaPercent, value)) return;
                _staminaPercent = value;
                Notify(nameof(StaminaPercent));
            }
        }

        [CreateProperty]
        public float QiProgress
        {
            get => _qiProgress;
            private set
            {
                if (Mathf.Approximately(_qiProgress, value)) return;
                _qiProgress = value;
                Notify(nameof(QiProgress));
            }
        }

        [CreateProperty]
        public string QiLabel
        {
            get => _qiLabel;
            private set
            {
                if (_qiLabel == value) return;
                _qiLabel = value;
                Notify(nameof(QiLabel));
            }
        }

        [CreateProperty]
        public bool BreakthroughReady
        {
            get => _breakthroughReady;
            private set
            {
                if (_breakthroughReady == value) return;
                _breakthroughReady = value;
                Notify(nameof(BreakthroughReady));
            }
        }

        [CreateProperty]
        public string RealmName
        {
            get => _realmName;
            private set
            {
                if (_realmName == value) return;
                _realmName = value;
                Notify(nameof(RealmName));
            }
        }

        [CreateProperty]
        public string SubStage
        {
            get => _subStage;
            private set
            {
                if (_subStage == value) return;
                _subStage = value;
                Notify(nameof(SubStage));
            }
        }

        [CreateProperty]
        public bool InteractPromptVisible
        {
            get => _interactPromptVisible;
            private set
            {
                if (_interactPromptVisible == value) return;
                _interactPromptVisible = value;
                Notify(nameof(InteractPromptVisible));
            }
        }

        [CreateProperty]
        public string MeditationBonusText
        {
            get => _meditationBonusText;
            private set
            {
                if (_meditationBonusText == value) return;
                _meditationBonusText = value;
                Notify(nameof(MeditationBonusText));
            }
        }

        [CreateProperty]
        public bool MeditationBonusVisible
        {
            get => _meditationBonusVisible;
            private set
            {
                if (_meditationBonusVisible == value) return;
                _meditationBonusVisible = value;
                Notify(nameof(MeditationBonusVisible));
            }
        }

        [CreateProperty]
        public float HealthPercent
        {
            get => _healthPercent;
            private set
            {
                if (Mathf.Approximately(_healthPercent, value)) return;
                _healthPercent = value;
                Notify(nameof(HealthPercent));
            }
        }

        [CreateProperty]
        public string HealthLabel
        {
            get => _healthLabel;
            private set
            {
                if (_healthLabel == value) return;
                _healthLabel = value;
                Notify(nameof(HealthLabel));
            }
        }

        // 3. Notify Methode anpassen
        private void Notify(string name)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        public void Subscribe()
        {
            EventBus<CultivationChangedEvent>.Subscribe(ReceiveCultivationChanged);
            EventBus<StaminaChangedEvent>.Subscribe(ReceiveStaminaChanged);
            EventBus<QiChangedEvent>.Subscribe(ReceiveQiChanged);
            EventBus<AfterRealmBreakthroughEvent>.Subscribe(HandleBreakthrough);
            EventBus<RealmChangedEvent>.Subscribe(ReceiveRealmChanged);
            EventBus<MeditationBonusAppliedEvent>.Subscribe(ReceiveMeditationBonusApplied);
            EventBus<InteractPromptChangedEvent>.Subscribe(ReceiveInteractPromptChanged);
            EventBus<PlayerHealthChangedEvent>.Subscribe(ReceivePlayerHealthChanged);
            EventBus<PlayerDiedEvent>.Subscribe(HandlePlayerDied);
            EventBus<BuffStartedEvent>.Subscribe(ReceiveBuffStarted);
            EventBus<BuffExpiredEvent>.Subscribe(ReceiveBuffExpired);
        }

        public void Unsubscribe()
        {
            EventBus<CultivationChangedEvent>.Unsubscribe(ReceiveCultivationChanged);
            EventBus<StaminaChangedEvent>.Unsubscribe(ReceiveStaminaChanged);
            EventBus<QiChangedEvent>.Unsubscribe(ReceiveQiChanged);
            EventBus<AfterRealmBreakthroughEvent>.Unsubscribe(HandleBreakthrough);
            EventBus<RealmChangedEvent>.Unsubscribe(ReceiveRealmChanged);
            EventBus<MeditationBonusAppliedEvent>.Unsubscribe(ReceiveMeditationBonusApplied);
            EventBus<InteractPromptChangedEvent>.Unsubscribe(ReceiveInteractPromptChanged);
            EventBus<PlayerHealthChangedEvent>.Unsubscribe(ReceivePlayerHealthChanged);
            EventBus<PlayerDiedEvent>.Unsubscribe(HandlePlayerDied);
            EventBus<BuffStartedEvent>.Unsubscribe(ReceiveBuffStarted);
            EventBus<BuffExpiredEvent>.Unsubscribe(ReceiveBuffExpired);
        }

        public void ResetState()
        {
            _staminaPercent = 100f;
            _qiProgress = 0f;
            _qiLabel = "Qi\n0/0";
            _breakthroughReady = false;
            _realmName = "";
            _subStage = "";
            _interactPromptVisible = false;
            _meditationBonusVisible = false;
            _healthPercent = 100f;
            _healthLabel = "0/0";
            var removedBuffs = _activeBuffs.ToArray();
            _activeBuffs.Clear();
            foreach (var buff in removedBuffs) OnBuffRemoved?.Invoke(buff);
            foreach (string property in new[] { nameof(StaminaPercent), nameof(QiProgress), nameof(QiLabel),
                nameof(BreakthroughReady), nameof(RealmName), nameof(SubStage), nameof(InteractPromptVisible),
                nameof(MeditationBonusVisible), nameof(HealthPercent), nameof(HealthLabel) }) Notify(property);
        }

        private void ReceiveStaminaChanged(StaminaChangedEvent value) => HandleStamina(value.Current, value.Max);

        private void HandleStamina(float current, float max)
        {
            StaminaPercent = max > 0 ? (current / max) * 100f : 0f;
        }

        private void ReceiveQiChanged(QiChangedEvent value) => HandleQi(value.Current, value.Max);

        private void HandleQi(double currentQi, double maxQi)
        {
            QiProgress = maxQi > 0 ? (float)(currentQi / maxQi) : 0f;
            QiLabel = $"Qi\n{currentQi:F0}/{maxQi:F0}";
            // Qi reserves and permanent cultivation jointly determine readiness.
            RefreshReadiness();
        }

        private void HandleBreakthrough(AfterRealmBreakthroughEvent _)
        {
            RefreshReadiness();
        }

        private void ReceiveCultivationChanged(CultivationChangedEvent value) => HandleCultivation(value.Current, value.Required);

        private void HandleCultivation(double current, double required) => RefreshReadiness();
        private void RefreshReadiness()
        {
            var player = CultivationGame.Player.PlayerPersistence.Current;
            BreakthroughReady = player != null && player.GetComponent<IPlayerVitals>()?.CanBreakthrough == true;
        }

        private void ReceiveRealmChanged(RealmChangedEvent value) => HandleRealmChanged(value.RealmName, value.SubStage);

        private void HandleRealmChanged(string realmName, string subStage)
        {
            RealmName = realmName;
            SubStage = subStage;
        }

        private void ReceiveMeditationBonusApplied(MeditationBonusAppliedEvent value) => HandleMeditationBonus(value.Multiplier);

        private void HandleMeditationBonus(float multiplier)
        {
            MeditationBonusText = $"x{multiplier:F1} Meditation Bonus!";
            MeditationBonusVisible = true;
        }

        public void HideMeditationBonus()
        {
            MeditationBonusVisible = false;
        }

        private void ReceiveInteractPromptChanged(InteractPromptChangedEvent value) => HandleInteractPrompt(value.Visible);

        private void HandleInteractPrompt(bool visible)
        {
            InteractPromptVisible = visible;
        }

        private void ReceivePlayerHealthChanged(PlayerHealthChangedEvent value) => HandleHealth(value.Current, value.Max);

        private void HandleHealth(float current, float max)
        {
            HealthPercent = max > 0f ? (current / max) * 100f : 0f;
            HealthLabel = $"{current:F0}/{max:F0}";
        }

        private void HandlePlayerDied(PlayerDiedEvent _)
        {
            HealthPercent = 0f;
            HealthLabel = "0/0";
        }

        private void ReceiveBuffStarted(BuffStartedEvent value) => HandleBuffStarted(value.BuffName, value.PillName, value.Duration);

        private void HandleBuffStarted(string buffName, string pillName, float duration)
        {
            var buff = new ActiveBuff
            {
                BuffName = buffName,
                PillName = pillName,
                Duration = duration,
                StartTime = Time.time
            };
            _activeBuffs.Add(buff);
            OnBuffAdded?.Invoke(buff);
        }

        private void ReceiveBuffExpired(BuffExpiredEvent value) => HandleBuffExpired(value.BuffName, value.PillName);

        private void HandleBuffExpired(string buffName, string pillName)
        {
            int idx = _activeBuffs.FindIndex(b => b.BuffName == buffName && b.PillName == pillName);
            if (idx < 0) return;

            var removed = _activeBuffs[idx];
            _activeBuffs.RemoveAt(idx);
            OnBuffRemoved?.Invoke(removed);
        }
    }
}
