using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public enum DifficultyLevel
    {
        Easy,
        Medium,
        Hard,
        Pandemonium
    }

    public class DifficultyManager : NetworkBehaviour
    {
        public static DifficultyManager Instance { get; private set; }

        [Header("One profile per tier; the first match wins")]
        [SerializeField] private StaticDifficultyProfileAsset[] profileOverrides;

        public NetworkVariable<DifficultyLevel> CurrentDifficulty = new NetworkVariable<DifficultyLevel>(
            DifficultyLevel.Medium, 
            NetworkVariableReadPermission.Everyone, 
            NetworkVariableWritePermission.Server
        );

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            HudSignals.NotifySourcesChanged();
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (Instance == this)
            { Instance = null; HudSignals.NotifySourcesChanged(); }
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer && NetworkGameManager.Instance != null)
            {
                CurrentDifficulty.Value = NetworkGameManager.Instance.SelectedDifficulty;
            }

            CurrentDifficulty.OnValueChanged += HandleDifficultyChanged;
            
            // Client and Server need to apply local states like RubberBanding System based on the synced difficulty
            ApplyDifficulty(CurrentDifficulty.Value);
        }

        public override void OnNetworkDespawn()
        {
            CurrentDifficulty.OnValueChanged -= HandleDifficultyChanged;
        }

        private void HandleDifficultyChanged(DifficultyLevel previous, DifficultyLevel current)
        {
            ApplyDifficulty(current);
        }

        private void ApplyDifficulty(DifficultyLevel level)
        {
            DifficultyStats stats = GetStats(level);
            
            if (RubberBandingSystem.HasInstance)
            {
                RubberBandingSystem.Instance.isEnabled = stats.enableRubberBanding;
            }
            
            GameLog.Info(() => $"[DifficultyManager] Difficulty set to {level}. HP: x{stats.hpMultiplier}, Damage: x{stats.damageMultiplier}, Speed: x{stats.speedMultiplier}, RubberBanding: {stats.enableRubberBanding}");
        }

        public DifficultyStats GetCurrentStats()
        {
            return GetStats(CurrentDifficulty.Value);
        }

        public DifficultyStats GetStats(DifficultyLevel level)
        {
            foreach (var profile in profileOverrides ?? System.Array.Empty<StaticDifficultyProfileAsset>())
                if (profile != null && profile.Difficulty == level) return profile.Stats;
            GameLog.Error($"[DifficultyManager] No difficulty profile for {level}.");
            return DifficultyStats.Medium;
        }
    }
}
