using System;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public enum InfectionStage
    {
        None = 0,         // 0%: Khỏe mạnh
        Incubation = 1,   // 1% - 30%: Ủ bệnh (Pulse nhẹ, HUD icon)
        Symptomatic = 2,  // 31% - 70%: Phát triệu chứng (-5% Speed, +10% Sway, -10% Reload)
        Critical = 3,     // 71% - 99%: Nguy kịch (Ho phát Noise 15m, -10% Speed, +20% Sway)
        Sepsis = 4        // 100%: Noise 30m, -5 HP/5s, khóa sprint; không có forced-death deadline
    }

    public class PlayerInfectionController : NetworkBehaviour
    {
        public const float MaxInfection = 100f;
        public const float IncubationThreshold = 1f;
        public const float SymptomaticThreshold = 31f;
        public const float CriticalThreshold = 71f;
        public const float SepsisThreshold = 100f;

        [Header("Infection Settings")]
        [SerializeField] private float passiveProgressionPerSecond = 0.1f; // Tăng 0,1 điểm nhiễm mỗi giây khi đã nhiễm và chưa vào Sepsis

        [Header("Critical Stage Settings")]
        [SerializeField] private float coughInterval = 9f;
        [SerializeField] private float coughNoiseRadius = 15f;

        [Header("Sepsis Stage Settings")]
        [SerializeField] private float sepsisNoiseInterval = 3f;
        [SerializeField] private float sepsisNoiseRadius = 30f;
        [SerializeField] private float sepsisDrainInterval = 5f;
        [SerializeField] private float sepsisDamagePerTick = 5f;

        [Header("Audio & SFX")]
        [SerializeField] private AudioClip criticalCoughSound;
        [SerializeField] private AudioClip sepsisCoughSound;

        private readonly NetworkVariable<float> networkInfection = new(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<InfectionStage> networkStage = new(
            InfectionStage.None,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private float lastCoughTime;
        private float lastSepsisNoiseTime;
        private float lastSepsisDrainTime;

        private float localInfection;
        private InfectionStage localStage = InfectionStage.None;

        // Offline/edit-mode instances do not have a NetworkBehaviour binding. Keep their
        // state in memory instead of writing a NetworkVariable before NGO has spawned them.
        private bool HasBoundNetworkState => IsSpawned
            && NetworkManager.Singleton != null
            && NetworkManager.Singleton.IsListening;

        private bool CanMutateAuthoritativeState => !HasBoundNetworkState || IsServer;

        [SerializeField] private PlayerHealth cachedHealth;
        [SerializeField] private PlayerMovement cachedMovement;

        public event Action<float, float, InfectionStage> OnInfectionChanged;

        // Static event for global AI awareness (zombies listen to this)
        public static event Action<Vector3, float, PlayerInfectionController> GlobalInfectionNoiseServer;

        public float CurrentInfection => HasBoundNetworkState ? networkInfection.Value : localInfection;
        public InfectionStage CurrentStage => HasBoundNetworkState ? networkStage.Value : localStage;
        public bool IsInfected => CurrentInfection > 0.01f;
        public bool IsSepsis => CurrentStage == InfectionStage.Sepsis;
        private SurvivalInventory inventory;
        private SurvivalInventory Inventory => inventory != null ? inventory : inventory = GetComponent<SurvivalInventory>();

        // Gameplay Modifiers
        public float MovementSpeedMultiplier
        {
            get
            {
                switch (CurrentStage)
                {
                    case InfectionStage.Symptomatic: return 0.95f;
                    case InfectionStage.Critical: return 0.90f;
                    case InfectionStage.Sepsis: return 0.75f;
                    default: return 1.0f;
                }
            }
        }

        public float WeaponSwayMultiplier
        {
            get
            {
                switch (CurrentStage)
                {
                    case InfectionStage.Symptomatic: return 1.10f;
                    case InfectionStage.Critical: return 1.20f;
                    case InfectionStage.Sepsis: return 1.50f;
                    default: return 1.0f;
                }
            }
        }

        public float ReloadSpeedMultiplier
        {
            get
            {
                switch (CurrentStage)
                {
                    case InfectionStage.Symptomatic: return 1.10f;
                    case InfectionStage.Critical: return 1.20f;
                    case InfectionStage.Sepsis: return 1.40f;
                    default: return 1.0f;
                }
            }
        }

        public bool CanSprint => CurrentStage != InfectionStage.Sepsis;

        private void Awake()
        {
            if (cachedHealth == null || cachedMovement == null)
            {
                GameLog.Error($"[Infection] {name} is missing authored PlayerHealth/PlayerMovement references.");
                enabled = false;
                return;
            }
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            networkInfection.OnValueChanged += HandleInfectionValueChanged;
        }

        public override void OnNetworkDespawn()
        {
            networkInfection.OnValueChanged -= HandleInfectionValueChanged;
            base.OnNetworkDespawn();
        }

        private void Update()
        {
            if (GameplayClock.IsPaused) return;
            bool canRunServer = (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                ? IsServer
                : true; // Offline / TestMode support

            if (canRunServer) ServerUpdate();
        }

        private void ServerUpdate()
        {
            if (passiveProgressionPerSecond > 0f && IsInfected && !IsSepsis)
            {
                AddInfectionServer(passiveProgressionPerSecond * Time.deltaTime);
            }

            InfectionStage stage = CurrentStage;

            if (stage == InfectionStage.Critical)
            {
                UpdateCriticalServer();
            }
            else if (stage == InfectionStage.Sepsis)
            {
                UpdateSepsisServer();
            }

        }

        private void UpdateCriticalServer()
        {
            // 1. Periodic Cough Noise Event
            if (Time.time - lastCoughTime >= coughInterval)
            {
                lastCoughTime = Time.time;
                EmitNoiseServer(InfectionStage.Critical, coughNoiseRadius);
            }
        }

        private void UpdateSepsisServer()
        {
            // 1. Periodic Horde Magnet Noise Pulse (Radius 30m every 3s)
            if (Time.time - lastSepsisNoiseTime >= sepsisNoiseInterval)
            {
                lastSepsisNoiseTime = Time.time;
                EmitNoiseServer(InfectionStage.Sepsis, sepsisNoiseRadius);
            }

            // 2. Health Drain (5 HP every 5s)
            if (Time.time - lastSepsisDrainTime >= sepsisDrainInterval)
            {
                lastSepsisDrainTime = Time.time;
                if (!cachedHealth.IsDead) cachedHealth.TakeInfectionDamage(sepsisDamagePerTick);
            }

        }

        private void EmitNoiseServer(InfectionStage stage, float radius)
        {
            Vector3 pos = transform.position;
            GlobalInfectionNoiseServer?.Invoke(pos, radius, this);

            // Trigger sound on clients if available
            if (IsSpawned && IsServer)
            {
                PlayCoughClientRpc(stage, pos, radius);
            }
        }

        [ClientRpc]
        private void PlayCoughClientRpc(InfectionStage stage, Vector3 position, float radius)
        {
            GameAudio.PlayClip(ResolveCoughClip(stage), AudioBus.Player, position, maxDistance: radius);
        }

        internal AudioClip ResolveCoughClip(InfectionStage stage) => stage switch
        {
            InfectionStage.Critical => criticalCoughSound,
            InfectionStage.Sepsis => sepsisCoughSound,
            _ => null
        };

        public void AddInfectionServer(float amount)
        {
            if (!CanMutateAuthoritativeState || !float.IsFinite(amount) || amount <= 0f) return;
            float newInfection = Mathf.Clamp(CurrentInfection + amount, 0f, MaxInfection);
            SetInfectionServer(newInfection);
        }

        public void TreatInfectionServer(float amount)
        {
            if (!CanMutateAuthoritativeState || !float.IsFinite(amount) || amount <= 0f) return;
            float newInfection = Mathf.Clamp(CurrentInfection - amount, 0f, MaxInfection);
            SetInfectionServer(newInfection);
        }

        public void SetInfectionServer(float amount)
        {
            if (!CanMutateAuthoritativeState || !float.IsFinite(amount)) return;

            float clamped = Mathf.Clamp(amount, 0f, MaxInfection);
            InfectionStage newStage = CalculateStage(clamped);

            float prevInfection = CurrentInfection;
            InfectionStage prevStage = CurrentStage;

            if (prevStage != newStage && newStage == InfectionStage.Sepsis)
                lastSepsisDrainTime = lastSepsisNoiseTime = Time.time;

            localInfection = clamped;
            localStage = newStage;

            if (HasBoundNetworkState)
            {
                networkInfection.Value = clamped;
                networkStage.Value = newStage;
            }
            else if (!Mathf.Approximately(prevInfection, clamped))
                OnInfectionChanged?.Invoke(prevInfection, clamped, newStage);
        }

        public static InfectionStage CalculateStage(float infectionAmount)
        {
            if (infectionAmount >= SepsisThreshold)
                return InfectionStage.Sepsis;
            if (infectionAmount >= CriticalThreshold)
                return InfectionStage.Critical;
            if (infectionAmount >= SymptomaticThreshold)
                return InfectionStage.Symptomatic;
            if (infectionAmount >= IncubationThreshold)
                return InfectionStage.Incubation;

            return InfectionStage.None;
        }

        public void CancelActiveTreatmentServer() => GetComponent<SurvivalInventory>()?.CancelUseServer();
        private void HandleInfectionValueChanged(float oldVal, float newVal)
        {
            OnInfectionChanged?.Invoke(oldVal, newVal, CalculateStage(newVal));
        }
    }
}
