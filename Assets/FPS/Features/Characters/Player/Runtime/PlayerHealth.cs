using Unity.Netcode;
using UnityEngine;
using System.Collections.Generic;

namespace FPS
{
    public class PlayerHealth : NetworkBehaviour, IAttributedDamageable
    {
        public static PlayerHealth LocalInstance { get; private set; }

        [Header("Health Settings")]
        [SerializeField] private float maxHealth = 100f;

        [Header("Tester Shortcuts (Editor and Player Builds)")]
        [SerializeField, Min(1f)] private float testerSpeedMultiplier = 2f;
        private readonly NetworkVariable<bool> testerGodMode = new(false);
        private readonly NetworkVariable<bool> testerSpeedBoost = new(false);
        public bool TesterGodMode => testerGodMode.Value;
        public float TesterMoveSpeedMultiplier => testerSpeedBoost.Value ? testerSpeedMultiplier : 1f;

        internal NetworkVariable<float> networkHealth = new NetworkVariable<float>(
            100f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        internal NetworkVariable<bool> networkIsDead = new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        internal readonly NetworkVariable<SessionPlayerId> networkSessionPlayerId = new(
            default,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        internal readonly NetworkVariable<PlayerLifeState> networkLifeState = new(
            PlayerLifeState.Alive,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        internal readonly NetworkVariable<double> networkLifeStateDeadline = new(
            0.0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        internal readonly NetworkVariable<bool> networkInputReady = new(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        // The hit that downed or killed this player (PlayerLifeHit.Pack). Written before the life state so
        // every peer chooses the same 3P Death clip.
        internal readonly NetworkVariable<byte> networkLifeHit = new(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private bool combatAvailabilityInitialized;
        private bool lastCombatAvailability;
        internal double campaignProtectionUntil;
        internal readonly NetworkVariable<uint> damageRevision = new();

        private PlayerDamageReceiver damage;
        private PlayerRelocation relocation;
        private PlayerSnapshots snapshots;
        private PlayerLife life;
        public PlayerDamageReceiver Damage => damage ??= new PlayerDamageReceiver(this);
        public PlayerRelocation Relocation => relocation ??= new PlayerRelocation(this);
        public PlayerSnapshots Snapshots => snapshots ??= new PlayerSnapshots(this);
        public PlayerLife Life => life ??= new PlayerLife(this);

        public uint DamageRevision => damageRevision.Value;
        public bool CampaignTransferPending => Relocation.campaignTransferPending;
        internal double CampaignNow => GameplayClock.Now(NetworkManager);

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (IsSpawned && IsOwner && CanUseCombat && InputManager.Instance != null)
            {
                if (InputManager.Instance.GetTesterGodModeInputDown()) ToggleTesterModeServerRpc(true);
                if (InputManager.Instance.GetTesterSpeedInputDown()) ToggleTesterModeServerRpc(false);
            }
#endif
            if (!GameplayClock.IsPaused && IsServer && CampaignMissionController.Instance != null && LifeState == PlayerLifeState.Downed && CampaignNow >= LifeStateDeadline)
                Life.Die();
            if (IsServer) Relocation.RetryCampaignTransfer();
        }

        // Tester shortcuts exist only in the Editor and Development builds; release servers ignore the request.
        [ServerRpc(RequireOwnership = true)]
        private void ToggleTesterModeServerRpc(bool godMode)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!CanUseCombat || GameplayClock.IsPaused) return;
            if (godMode)
            {
                testerGodMode.Value = !testerGodMode.Value;
                if (testerGodMode.Value) Heal(maxHealth);
            }
            else testerSpeedBoost.Value = !testerSpeedBoost.Value;
            GameLog.Info(() => $"[Tester] Player {OwnerClientId}: god={TesterGodMode}, movement=x{TesterMoveSpeedMultiplier}");
#endif
        }

        [ClientRpc]
        internal void CampaignTransferClientRpc(Vector3 position, Quaternion rotation, uint serial)
        {
            if (Relocation.AcceptTransfer(serial)) Relocation.ApplyCampaignPose(position, rotation);
            if (IsOwner && serial == Relocation.campaignTransferSerial) AcknowledgeCampaignTransferServerRpc(serial);
        }

        [ServerRpc]
        private void AcknowledgeCampaignTransferServerRpc(uint serial)
        {
            if (!Relocation.campaignTransferPending || serial != Relocation.campaignTransferSerial) return;
            Relocation.campaignTransferPending = false;
            networkInputReady.Value = true;
        }

        public void RelocateCampaign(Vector3 position, Quaternion rotation) => Relocation.RelocateCampaign(position, rotation);
        public void SetCampaignSpectating() => Life.SetCampaignSpectating();
        public void ReviveCampaign(float health) => Life.ReviveCampaign(health);

        public void RestoreCampaignSnapshot(PlayerRuntimeSnapshot snapshot)
        {
            if (!IsServer) return;
            Snapshots.RestoreCampaignSnapshot(snapshot);
            BeginReconnectRestoreClientRpc(snapshot, Relocation.campaignTransferSerial, CreateOwnerRpcParams());
        }

        public float CurrentHealth => networkHealth.Value;
        public float MaxHealth => maxHealth;
        public bool IsDead => networkIsDead.Value;
        public bool IsInputReady => networkInputReady.Value;
        public PlayerLifeState LifeState => networkLifeState.Value;
        public bool CanUseCombat => LifeState == PlayerLifeState.Alive && IsInputReady && !IsDead;
        /// <summary>Downed and waiting for a revive: cannot move or use items, can look and fire the sidearm.</summary>
        public bool IsDownedConscious => LifeState == PlayerLifeState.Downed && IsInputReady && !IsDead;
        /// <summary>Full combat when alive; only weapons marked usable while downed when downed.</summary>
        public bool CanUseWeapon(WeaponData weapon) => CanUseCombat || IsDownedConscious && weapon != null && weapon.usableWhileDowned;
        public PlayerLifeHit LifeHit => PlayerLifeHit.Unpack(networkLifeHit.Value);
        public double LifeStateDeadline => networkLifeStateDeadline.Value;
        public SessionPlayerId StablePlayerId => networkSessionPlayerId.Value;

        public delegate void OnHealthChanged(float current, float max);
        public event OnHealthChanged HealthChangedEvent;

        public delegate void OnPlayerDeath();
        public event OnPlayerDeath PlayerDeathEvent;
        public event System.Action<bool> CombatAvailabilityChanged;
        public event System.Action<PlayerLifeState, PlayerLifeState> LifeStateChanged;
        public event System.Action<float, Vector3, bool, DamageType> DamageFeedbackReceived;
        internal event System.Action<float, DamageType> DamageAudioReceived;
        public event System.Action CombatFeedbackReset;

        public override void OnNetworkSpawn()
        {
            // Late join and reconnect can spawn a controller after enemies are already active.
            if (TryGetComponent(out CharacterController controller))
            {
                foreach (var enemy in EnemyAI.PressureRoster)
                    if (enemy != null && enemy.IsSpawned && enemy.NetworkManager == NetworkManager)
                        enemy.IgnoreAnimatedContacts(controller);
                // Clients already walk through teammates, so a server that blocks them only drags the owner back.
                if (IsServer)
                    foreach (var other in NetworkManager.SpawnManager.SpawnedObjectsList)
                        if (other.IsPlayerObject && other != NetworkObject && other.TryGetComponent(out CharacterController teammate))
                            Physics.IgnoreCollision(controller, teammate);
            }
            if (IsServer)
            {
                testerGodMode.Value = false;
                testerSpeedBoost.Value = false;
                if (Snapshots.hasPreparedSnapshot && Snapshots.preparedAsReconnect)
                    Snapshots.ApplyPreparedSnapshotServer();
                else
                    Snapshots.ApplyDefaultSpawnStateServer();
            }

            // Subscribe to network variable changes for UI updates
            networkHealth.OnValueChanged += OnHealthValueChanged;
            networkIsDead.OnValueChanged += OnDeadValueChanged;
            networkLifeState.OnValueChanged += OnLifeStateChanged;
            networkInputReady.OnValueChanged += OnInputReadyChanged;
            RefreshCombatAvailability(raiseInitialEvent: false);

            if (IsOwner) LocalInstance = this;
            HudSignals.NotifySourcesChanged();

            // Initial UI update
            HealthChangedEvent?.Invoke(networkHealth.Value, maxHealth);

            if (IsServer && Snapshots.preparedAsReconnect)
                BeginReconnectRestoreClientRpc(Snapshots.preparedSnapshot, Relocation.campaignTransferSerial, CreateOwnerRpcParams());
        }

        public override void OnNetworkDespawn()
        {
            if (LocalInstance == this)
            {
                LocalInstance = null;
                UiStateStack.Clear();
                HudSignals.NotifySourcesChanged();
            }
            CombatFeedbackReset?.Invoke();
            networkHealth.OnValueChanged -= OnHealthValueChanged;
            networkIsDead.OnValueChanged -= OnDeadValueChanged;
            networkLifeState.OnValueChanged -= OnLifeStateChanged;
            networkInputReady.OnValueChanged -= OnInputReadyChanged;
            combatAvailabilityInitialized = false;

            if (IsServer)
                NetworkGameManager.Instance?.CaptureDisconnectedPlayer(this);
        }

        private void OnHealthValueChanged(float oldValue, float newValue)
        {
            HealthChangedEvent?.Invoke(newValue, maxHealth);
        }

        private void OnDeadValueChanged(bool oldValue, bool newValue)
        {
            RefreshCombatAvailability();
            if (newValue && !oldValue)
            {
                PlayerDeathEvent?.Invoke();
            }
        }

        private void OnLifeStateChanged(PlayerLifeState oldState, PlayerLifeState newState)
        {
            RefreshCombatAvailability();
            LifeStateChanged?.Invoke(oldState, newState);
            if (!IsServer || newState != PlayerLifeState.Downed || oldState == PlayerLifeState.Downed)
                return;

            Life.ReportDowned();
        }

        private void OnInputReadyChanged(bool oldValue, bool newValue)
        {
            RefreshCombatAvailability();
        }

        private void RefreshCombatAvailability(bool raiseInitialEvent = true)
        {
            bool canUseCombat = CanUseCombat;
            if (!combatAvailabilityInitialized)
            {
                combatAvailabilityInitialized = true;
                lastCombatAvailability = canUseCombat;
                if (raiseInitialEvent)
                    CombatAvailabilityChanged?.Invoke(canUseCombat);
                return;
            }

            if (lastCombatAvailability == canUseCombat)
                return;

            lastCombatAvailability = canUseCombat;
            CombatAvailabilityChanged?.Invoke(canUseCombat);
        }

        public void TakeDamage(float damage) => Damage.Apply(damage, interruptTreatment: true);

        public void TakeDamage(DamageInfo damageInfo)
        {
            if (!PlayerDamageRules.AllowsAttributedDamage(in damageInfo)) return;
            Damage.Apply(damageInfo.amount, true, damageInfo.sourcePosition, damageInfo.hitZone, damageInfo.damageType, damageInfo.commonMelee);
        }

        // Sepsis drains health but must not make the five-second antidote impossible to finish.
        public void TakeInfectionDamage(float damage) =>
            Damage.Apply(damage, interruptTreatment: false, damageType: DamageType.Infection);

        internal double LastDownedSwing = double.NegativeInfinity;

        [ClientRpc]
        internal void DamageFeedbackClientRpc(float amount, Vector3 source, bool hasSource, DamageType damageType,
            bool depletedHealth)
        {
            // Teammates hear nonlethal hits in 3D, while the HUD feedback is owner-only.
            if (!depletedHealth) DamageAudioReceived?.Invoke(amount, damageType);
            if (!IsOwner) return;
            DamageFeedbackReceived?.Invoke(amount, source, hasSource, damageType);
        }

        internal void AnnounceDeath()
        {
            // Notify all clients
            OnPlayerDiedClientRpc();
        }

        [ClientRpc]
        private void OnPlayerDiedClientRpc()
        {
            PlayerDeathEvent?.Invoke();
        }

        public void Heal(float amount)
        {
            if (!IsServer) return;
            if (networkIsDead.Value || !float.IsFinite(amount) || amount <= 0f) return;

            networkHealth.Value = Mathf.Min(networkHealth.Value + amount, maxHealth);
        }

        public void PrepareInitialSpawn(SessionPlayerId playerId) => Snapshots.PrepareInitialSpawn(playerId);
        public void PrepareReconnect(PlayerRuntimeSnapshot snapshot) => Snapshots.PrepareReconnect(snapshot);
        internal PlayerRuntimeSnapshot CreateDefaultCampaignSnapshot(Vector3 position, Quaternion rotation, CampaignChapter chapter) =>
            Snapshots.CreateDefaultCampaignSnapshot(position, rotation, chapter);
        public PlayerRuntimeSnapshot CaptureRuntimeSnapshot() => Snapshots.CaptureRuntimeSnapshot();

        [ClientRpc]
        private void BeginReconnectRestoreClientRpc(PlayerRuntimeSnapshot snapshot, uint serial, ClientRpcParams rpcParams = default)
        {
            if (!IsServer && !Relocation.AcceptTransfer(serial)) return;
            snapshot.ValidateSchema();
            CombatFeedbackReset?.Invoke();
            Relocation.ApplyRespawnPose(snapshot.position, snapshot.rotation);
            Snapshots.ApplyOwnerWeaponState(snapshot);
            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                AcknowledgeReconnectRestoreServerRpc(snapshot.revision, serial);
            }
        }

        [ServerRpc]
        private void AcknowledgeReconnectRestoreServerRpc(uint revision, uint serial, ServerRpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId)
                return;
            if (serial != Relocation.campaignTransferSerial || !Snapshots.preparedAsReconnect || revision != Snapshots.preparedSnapshot.revision)
                return;

            networkInputReady.Value = true;
            Snapshots.preparedAsReconnect = false;
        }

        private ClientRpcParams CreateOwnerRpcParams()
        {
            return new ClientRpcParams
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new[] { OwnerClientId }
                }
            };
        }
    }

    public static class PlayerDamageRules
    {
        public static bool AllowsAttributedDamage(in DamageInfo info) => !info.HasAttacker;
    }

    public enum PlayerLifeState : byte
    {
        Alive,
        Downed,
        Dead,
        Spectating
    }

    /// <summary>Applies damage on the server: health loss, bleedout time while downed, feedback, and the finishing hit.</summary>
    public sealed class PlayerDamageReceiver
    {
        private readonly BleedoutWindow commonBleedout = new();
        private int lifeHitSeed;

        private readonly PlayerHealth player;

        public PlayerDamageReceiver(PlayerHealth player) => this.player = player;

        internal void Apply(float damage, bool interruptTreatment, Vector3? sourcePosition = null,
            HitboxZone zone = HitboxZone.Body, DamageType damageType = DamageType.Unspecified, bool commonMelee = false)
        {
            if (!player.IsServer || GameplayClock.IsPaused) return;
            if (player.TesterGodMode) return;
            if (player.networkIsDead.Value) return;
            var campaign = CampaignMissionController.Instance;
            if (campaign != null && (campaign.BlocksInput || player.CampaignNow < player.campaignProtectionUntil)) return;
            if (!float.IsFinite(damage) || damage <= 0) return;
            if (interruptTreatment) player.damageRevision.Value++;
            if (campaign != null && player.LifeState == PlayerLifeState.Downed)
            {
                float loss = damage * campaign.settings.bleedoutDamageSeconds;
                player.networkLifeStateDeadline.Value -= commonMelee ? commonBleedout.Consume(player.CampaignNow, loss) : loss;
                if (player.CampaignNow >= player.LifeStateDeadline) player.Life.Die();
                return;
            }

            float previousHealth = player.networkHealth.Value;
            player.networkHealth.Value = Mathf.Max(0, previousHealth - damage);
            float actualDamage = previousHealth - player.networkHealth.Value;
            if (actualDamage <= 0f) return;

            DirectorTrace.Receiver?.Invoke($"damage,{player.NetworkManager?.ServerTime.Tick},{player.OwnerClientId},{actualDamage:F2},{player.networkHealth.Value:F2},{damageType},{commonMelee}");
            Vector3 source = sourcePosition ?? Vector3.zero;
            bool hasSource = sourcePosition.HasValue
                && float.IsFinite(source.x) && float.IsFinite(source.y) && float.IsFinite(source.z);
            bool depletedHealth = player.networkHealth.Value <= 0f;
            player.DamageFeedbackClientRpc(actualDamage, hasSource ? source : Vector3.zero, hasSource, damageType, depletedHealth);
            // Sepsis drain is not combat: counting it made an infected player look pressured, which lowered
            // difficulty and credited combat exposure with no enemy around. Health is still recorded.
            float combatDamage = damageType == DamageType.Infection ? 0f : actualDamage;
            if (combatDamage > 0f) NetworkGameManager.Instance?.NotifyDirectorDamage(player, combatDamage);

            NetworkGameManager.Instance?.Telemetry?.RecordDamage(
                player.StablePlayerId,
                player.NetworkManager != null && player.NetworkManager.IsListening ? player.NetworkManager.ServerTime.Tick : 0,
                combatDamage);

            GameLog.Info(() => $"Player took {damage} damage. HP: {player.networkHealth.Value}/{player.MaxHealth}");

            if (depletedHealth)
            {
                // Record the finishing hit before the state change so peers see both together.
                player.networkLifeHit.Value = PlayerLifeHit.From(player.transform.position, player.transform.forward, sourcePosition, zone,
                    damage, damageType, ++lifeHitSeed).Pack();
                if (campaign != null && campaign.ActivePlayerCount > 1)
                {
                    commonBleedout.Reset();
                    player.LastDownedSwing = double.NegativeInfinity;
                    player.Life.EnterDowned(campaign);
                }
                else player.Life.Die();
            }
        }
    }

    public sealed class BleedoutWindow
    {
        private readonly Queue<(double time, float loss)> hits = new(8);
        private float used;
        public void Reset() { hits.Clear(); used = 0; }
        public float Consume(double now, float loss)
        {
            while (hits.Count != 0 && now - hits.Peek().time >= 3) used -= hits.Dequeue().loss;
            float applied = Mathf.Clamp(loss, 0, Mathf.Max(0, 2f - used));
            if (applied > 0) { hits.Enqueue((now, applied)); used += applied; }
            return applied;
        }
    }
}
