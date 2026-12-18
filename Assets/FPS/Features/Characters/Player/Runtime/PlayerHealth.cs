using Unity.Netcode;
using Unity.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS
{
    public class PlayerHealth : NetworkBehaviour, IAttributedDamageable
    {
        public static event System.Action<PlayerHealth, ulong> PlayerDiedServer;
        public static PlayerHealth LocalInstance { get; private set; }
        public static event System.Action<PlayerHealth> PlayerSpawnedServer;
        public static event System.Action<PlayerHealth> PlayerDespawnedServer;

        [Header("Health Settings")]
        [SerializeField] private float maxHealth = 100f;

        [Header("Tester Shortcuts (Editor and Player Builds)")]
        [SerializeField, Min(1f)] private float testerSpeedMultiplier = 2f;
        private readonly NetworkVariable<bool> testerGodMode = new(false);
        private readonly NetworkVariable<bool> testerSpeedBoost = new(false);
        public bool TesterGodMode => testerGodMode.Value;
        public float TesterMoveSpeedMultiplier => testerSpeedBoost.Value ? testerSpeedMultiplier : 1f;

        private NetworkVariable<float> networkHealth = new NetworkVariable<float>(
            100f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        private NetworkVariable<bool> networkIsDead = new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        private readonly NetworkVariable<SessionPlayerId> networkSessionPlayerId = new(
            default,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<PlayerLifeState> networkLifeState = new(
            PlayerLifeState.Alive,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<double> networkLifeStateDeadline = new(
            0.0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<bool> networkInputReady = new(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        // The hit that downed or killed this player (PlayerLifeHit.Pack). Written before the life state so
        // every peer chooses the same 3P Death clip.
        private readonly NetworkVariable<byte> networkLifeHit = new(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);
        private int lifeHitSeed;

        private bool hasPreparedSnapshot;
        private bool preparedAsReconnect;
        private PlayerRuntimeSnapshot preparedSnapshot;
        private bool combatAvailabilityInitialized;
        private bool lastCombatAvailability;
        private double campaignProtectionUntil;
        private readonly NetworkVariable<uint> damageRevision = new();
        public uint DamageRevision => damageRevision.Value;
        private uint campaignTransferSerial;
        private bool campaignTransferPending;
        private Vector3 campaignTransferPosition;
        private Quaternion campaignTransferRotation;
        private double nextCampaignTransferRetry;
        public bool CampaignTransferPending => campaignTransferPending;
        private double CampaignNow => GameplayClock.Now(NetworkManager);
        private double TransferNow => NetworkManager != null && NetworkManager.IsListening
            ? NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble;

        private void Update()
        {
            if (IsSpawned && IsOwner && CanUseCombat && InputManager.Instance != null)
            {
                if (InputManager.Instance.GetTesterGodModeInputDown()) ToggleTesterModeServerRpc(true);
                if (InputManager.Instance.GetTesterSpeedInputDown()) ToggleTesterModeServerRpc(false);
            }
            if (!GameplayClock.IsPaused && IsServer && CampaignMissionController.Instance != null && LifeState == PlayerLifeState.Downed && CampaignNow >= LifeStateDeadline)
                Die();
            if (IsServer && campaignTransferPending && TransferNow >= nextCampaignTransferRetry)
                SendCampaignTransfer();
        }

        // Tester shortcuts are intentionally available in builds, per the tester workflow.
        [ServerRpc(RequireOwnership = true)]
        private void ToggleTesterModeServerRpc(bool godMode)
        {
            if (!CanUseCombat || GameplayClock.IsPaused) return;
            if (godMode)
            {
                testerGodMode.Value = !testerGodMode.Value;
                if (testerGodMode.Value) Heal(maxHealth);
            }
            else testerSpeedBoost.Value = !testerSpeedBoost.Value;
            GameLog.Info(() => $"[Tester] Player {OwnerClientId}: god={TesterGodMode}, movement=x{TesterMoveSpeedMultiplier}");
        }

        private void BeginTransfer()
        {
            campaignTransferSerial++;
            GetComponent<PlayerMovement>()?.SetTransferSerial(campaignTransferSerial);
        }

        private bool AcceptTransfer(uint serial)
        {
            if (IsServer || !NetworkSequence.IsNewer(serial, campaignTransferSerial)) return false;
            campaignTransferSerial = serial;
            GetComponent<PlayerMovement>()?.SetTransferSerial(serial);
            return true;
        }

        public void RelocateCampaign(Vector3 position, Quaternion rotation)
        {
            if (!IsServer) return;
            BeginTransfer();
            campaignTransferPending = true;
            campaignTransferPosition = position;
            campaignTransferRotation = rotation;
            networkInputReady.Value = false;
            ApplyCampaignPose(position, rotation);
            SendCampaignTransfer();
        }
        private void ApplyCampaignPose(Vector3 position, Quaternion rotation)
        {
            if (IsOwner && TryGetComponent<MouseMovement>(out var look))
            {
                CampaignHUD.Instance?.CaptureCabin(look.BodyCam);
                look.SetCampaignYaw(rotation.eulerAngles.y);
            }
            ApplyRespawnPose(position, rotation);
        }
        private void SendCampaignTransfer()
        {
            nextCampaignTransferRetry = TransferNow + 1;
            CampaignTransferClientRpc(campaignTransferPosition, campaignTransferRotation, campaignTransferSerial);
        }
        [ClientRpc]
        private void CampaignTransferClientRpc(Vector3 position, Quaternion rotation, uint serial)
        {
            if (AcceptTransfer(serial)) ApplyCampaignPose(position, rotation);
            if (IsOwner && serial == campaignTransferSerial) AcknowledgeCampaignTransferServerRpc(serial);
        }
        [ServerRpc]
        private void AcknowledgeCampaignTransferServerRpc(uint serial)
        {
            if (!campaignTransferPending || serial != campaignTransferSerial) return;
            campaignTransferPending = false;
            networkInputReady.Value = true;
        }
        public void SetCampaignSpectating()
        {
            if (!IsServer) return;
            networkLifeState.Value = PlayerLifeState.Spectating;
            networkIsDead.Value = true;
            networkLifeStateDeadline.Value = 0;
        }
        public void ReviveCampaign(float health)
        {
            if (!IsServer) return;
            networkIsDead.Value = false;
            networkLifeState.Value = PlayerLifeState.Alive;
            networkLifeStateDeadline.Value = 0;
            networkHealth.Value = Mathf.Clamp(health, 1, maxHealth);
            campaignProtectionUntil = CampaignNow + (CampaignMissionController.Instance?.settings.reviveProtectionSeconds ?? 2);
        }
        public void RestoreCampaignSnapshot(PlayerRuntimeSnapshot snapshot)
        {
            if (!IsServer) return;
            snapshot.ValidateSchema();
            campaignTransferPending = false;
            preparedSnapshot = snapshot;
            preparedAsReconnect = true;
            ApplyPreparedSnapshotServer();
            BeginReconnectRestoreClientRpc(snapshot, campaignTransferSerial, CreateOwnerRpcParams());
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
                foreach (var enemy in EnemyAI.PressureRoster)
                    if (enemy != null && enemy.IsSpawned && enemy.NetworkManager == NetworkManager)
                        enemy.IgnoreAnimatedContacts(controller);
            if (IsServer)
            {
                testerGodMode.Value = false;
                testerSpeedBoost.Value = false;
                if (hasPreparedSnapshot && preparedAsReconnect)
                    ApplyPreparedSnapshotServer();
                else
                    ApplyDefaultSpawnStateServer();

                PlayerSpawnedServer?.Invoke(this);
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

            if (IsServer && preparedAsReconnect)
                BeginReconnectRestoreClientRpc(preparedSnapshot, campaignTransferSerial, CreateOwnerRpcParams());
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
            {
                NetworkGameManager.Instance?.CaptureDisconnectedPlayer(this);
                PlayerDespawnedServer?.Invoke(this);
            }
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

            CampaignMissionController.Instance?.RegisterTeamDowned(this);
            NetworkGameManager.Instance?.NotifyDirectorDown(this);

            NetworkGameManager.Instance?.Telemetry?.RecordDowned(
                StablePlayerId,
                NetworkManager != null && NetworkManager.IsListening ? NetworkManager.ServerTime.Tick : 0);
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

        public void TakeDamage(float damage) => ApplyDamage(damage, interruptTreatment: true);

        public void TakeDamage(DamageInfo damageInfo)
        {
            if (!PlayerDamageRules.AllowsAttributedDamage(in damageInfo)) return;
            ApplyDamage(damageInfo.amount, true, damageInfo.sourcePosition, damageInfo.hitZone, damageInfo.damageType, damageInfo.commonMelee);
        }

        // Sepsis drains health but must not make the five-second antidote impossible to finish.
        public void TakeInfectionDamage(float damage) =>
            ApplyDamage(damage, interruptTreatment: false, damageType: DamageType.Infection);

        private readonly BleedoutWindow commonBleedout = new();
        internal double LastDownedSwing = double.NegativeInfinity;
        private void ApplyDamage(float damage, bool interruptTreatment, Vector3? sourcePosition = null,
            HitboxZone zone = HitboxZone.Body, DamageType damageType = DamageType.Unspecified, bool commonMelee = false)
        {
            if (!IsServer || GameplayClock.IsPaused) return;
            if (TesterGodMode) return;
            if (networkIsDead.Value) return;
            var campaign = CampaignMissionController.Instance;
            if (campaign != null && (campaign.BlocksInput || CampaignNow < campaignProtectionUntil)) return;
            if (!float.IsFinite(damage) || damage <= 0) return;
            if (interruptTreatment) damageRevision.Value++;
            if (campaign != null && LifeState == PlayerLifeState.Downed)
            {
                float loss = damage * campaign.settings.bleedoutDamageSeconds;
                networkLifeStateDeadline.Value -= commonMelee ? commonBleedout.Consume(CampaignNow, loss) : loss;
                if (CampaignNow >= LifeStateDeadline) Die();
                return;
            }

            float previousHealth = networkHealth.Value;
            networkHealth.Value = Mathf.Max(0, previousHealth - damage);
            float actualDamage = previousHealth - networkHealth.Value;
            if (actualDamage <= 0f) return;

            DirectorTrace.Receiver?.Invoke($"damage,{NetworkManager?.ServerTime.Tick},{OwnerClientId},{actualDamage:F2},{networkHealth.Value:F2},{damageType},{commonMelee}");
            Vector3 source = sourcePosition ?? Vector3.zero;
            bool hasSource = sourcePosition.HasValue
                && float.IsFinite(source.x) && float.IsFinite(source.y) && float.IsFinite(source.z);
            bool depletedHealth = networkHealth.Value <= 0f;
            DamageFeedbackClientRpc(actualDamage, hasSource ? source : Vector3.zero, hasSource, damageType, depletedHealth);
            // Sepsis drain is not combat: counting it made an infected player look pressured, which lowered
            // difficulty and credited combat exposure with no enemy around. Health is still recorded.
            float combatDamage = damageType == DamageType.Infection ? 0f : actualDamage;
            if (combatDamage > 0f) NetworkGameManager.Instance?.NotifyDirectorDamage(this, combatDamage);

            NetworkGameManager.Instance?.Telemetry?.RecordHealth(
                StablePlayerId,
                NetworkManager != null && NetworkManager.IsListening ? NetworkManager.ServerTime.Tick : 0,
                networkHealth.Value,
                combatDamage);

            GameLog.Info(() => $"Player took {damage} damage. HP: {networkHealth.Value}/{maxHealth}");

            if (depletedHealth)
            {
                // Record the finishing hit before the state change so peers see both together.
                networkLifeHit.Value = PlayerLifeHit.From(transform.position, transform.forward, sourcePosition, zone,
                    damage, damageType, ++lifeHitSeed).Pack();
                if (campaign != null && campaign.ActivePlayerCount > 1)
                {
                    commonBleedout.Reset();
                    LastDownedSwing = double.NegativeInfinity;
                    networkLifeState.Value = PlayerLifeState.Downed;
                    networkLifeStateDeadline.Value = CampaignNow + campaign.settings.bleedoutSeconds;
                }
                else Die();
            }
        }

        [ClientRpc]
        private void DamageFeedbackClientRpc(float amount, Vector3 source, bool hasSource, DamageType damageType,
            bool depletedHealth)
        {
            // Teammates hear nonlethal hits in 3D, while the HUD feedback is owner-only.
            if (!depletedHealth) DamageAudioReceived?.Invoke(amount, damageType);
            if (!IsOwner) return;
            DamageFeedbackReceived?.Invoke(amount, source, hasSource, damageType);
        }

        private void Die()
        {
            if (networkIsDead.Value) return;

            networkIsDead.Value = true;
            networkLifeState.Value = PlayerLifeState.Dead;
            GameLog.Info(() => $"Player {OwnerClientId} died!");
            PlayerDiedServer?.Invoke(this, OwnerClientId);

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

        public void ResetHealth()
        {
            if (!IsServer) return;
            networkIsDead.Value = false;
            networkLifeState.Value = PlayerLifeState.Alive;
            networkLifeStateDeadline.Value = 0.0;
            networkHealth.Value = maxHealth;
        }

        public void Respawn(Vector3 position, Quaternion rotation)
        {
            if (!IsServer) return;

            GetComponent<SurvivalInventory>()?.CancelUseServer();
            GetComponent<SurvivalInventory>()?.CancelThrowServer();
            if (campaignTransferPending)
            {
                campaignTransferPending = false;
                networkInputReady.Value = true;
            }
            BeginTransfer();
            ApplyRespawnPose(position, rotation);
            networkIsDead.Value = false;
            networkLifeState.Value = PlayerLifeState.Alive;
            networkLifeStateDeadline.Value = 0.0;
            networkHealth.Value = maxHealth;
            RespawnClientRpc(position, rotation, campaignTransferSerial);
        }

        public void PrepareInitialSpawn(SessionPlayerId playerId)
        {
            preparedSnapshot = PlayerRuntimeSnapshot.CreateDefault(playerId, transform.position, transform.rotation);
            hasPreparedSnapshot = true;
            preparedAsReconnect = false;
        }

        public void PrepareReconnect(PlayerRuntimeSnapshot snapshot)
        {
            snapshot.ValidateSchema();
            preparedSnapshot = snapshot;
            hasPreparedSnapshot = true;
            preparedAsReconnect = true;
        }

        internal PlayerRuntimeSnapshot CreateDefaultCampaignSnapshot(Vector3 position, Quaternion rotation, CampaignChapter chapter)
        {
            var snapshot = PlayerRuntimeSnapshot.CreateDefault(StablePlayerId, position, rotation);
            snapshot.sceneName = new FixedString64Bytes(SceneManager.GetActiveScene().name);
            snapshot.health = maxHealth;
            snapshot.campaignChapter = (byte)((int)chapter + 1);
            if (TryGetComponent<WeaponManager>(out var manager))
            {
                snapshot.primaryWeaponId = manager.DefaultPrimaryWeaponId;
                if (!manager.TryGetPrimaryCandidate(snapshot.primaryWeaponId, out var primary))
                {
                    snapshot.primaryWeaponId = PrimaryWeaponId.Vandal;
                    manager.TryGetPrimaryCandidate(snapshot.primaryWeaponId, out primary);
                }

                snapshot.weaponSlot0 = CreateDefaultWeaponSnapshot(primary != null ? primary.GetComponent<Weapon>() : null, 0);
                snapshot.weaponSlot1 = CreateDefaultWeaponSnapshot(manager.GetWeapon(1), 1);
            }
            return snapshot;
        }

        private static WeaponRuntimeSnapshot CreateDefaultWeaponSnapshot(Weapon weapon, byte index)
        {
            if (weapon == null || weapon.Data == null)
                return default;
            var state = new WeaponServerState();
            state.EnsureInitialized(weapon.GetEntityId().GetHashCode(), weapon.Data);
            return state.Capture(index, weapon.Data);
        }

        public PlayerRuntimeSnapshot CaptureRuntimeSnapshot()
        {
            int serverTick = NetworkManager != null && NetworkManager.IsListening
                ? NetworkManager.ServerTime.Tick
                : 0;
            var snapshot = new PlayerRuntimeSnapshot
            {
                schemaVersion = NetworkProtocol.SnapshotSchemaVersion,
                sessionPlayerId = StablePlayerId,
                sceneName = new FixedString64Bytes(SceneManager.GetActiveScene().name),
                serverTick = serverTick,
                position = transform.position,
                rotation = transform.rotation,
                health = networkHealth.Value,
                infection = GetComponent<PlayerInfectionController>()?.CurrentInfection ?? 0f,
                lifeState = networkLifeState.Value,
                lifeStateDeadline = networkLifeStateDeadline.Value,
                inventorySchemaVersion = 6,
                medicineCount = GetComponent<SurvivalInventory>()?.MedkitCount.Value ?? 0,
                campaignChapter = CampaignMissionController.Instance != null ? (byte)((int)CampaignMissionController.Instance.SnapshotChapter + 1) : (byte)0
            };

            WeaponManager manager = GetComponent<WeaponManager>();
            snapshot.equippedWeaponSlot = (byte)Mathf.Clamp(manager != null ? manager.CurrentWeaponIndex : 0, 0, byte.MaxValue);
            snapshot.primaryWeaponId = manager != null ? manager.ActivePrimaryWeaponId : PrimaryWeaponId.Vandal;
            WeaponFireHandler fireHandler = GetComponent<WeaponFireHandler>();
            if (fireHandler != null)
            {
                snapshot.weaponSlot0 = fireHandler.CaptureWeaponSnapshot(0);
                snapshot.weaponSlot1 = fireHandler.CaptureWeaponSnapshot(1);
            }

            GetComponent<SurvivalInventory>()?.Capture(ref snapshot);
            return snapshot;
        }

        private void ApplyDefaultSpawnStateServer()
        {
            networkSessionPlayerId.Value = hasPreparedSnapshot
                ? preparedSnapshot.sessionPlayerId
                : default;
            networkHealth.Value = maxHealth;
            networkIsDead.Value = false;
            networkLifeState.Value = PlayerLifeState.Alive;
            networkLifeStateDeadline.Value = 0.0;
            networkInputReady.Value = true;
            GetComponent<PlayerInfectionController>()?.SetInfectionServer(0f);
        }

        private void ApplyPreparedSnapshotServer()
        {
            preparedSnapshot.ValidateSchema();
            GetComponent<SurvivalInventory>()?.RestoreServer(preparedSnapshot);
            networkSessionPlayerId.Value = preparedSnapshot.sessionPlayerId;
            networkHealth.Value = Mathf.Clamp(preparedSnapshot.health, 0f, maxHealth);
            networkLifeState.Value = ResolveExpiredLifeState(preparedSnapshot.lifeState, preparedSnapshot.lifeStateDeadline);
            networkIsDead.Value = networkLifeState.Value == PlayerLifeState.Dead
                || networkLifeState.Value == PlayerLifeState.Spectating;
            networkLifeStateDeadline.Value = networkLifeState.Value == PlayerLifeState.Downed
                ? preparedSnapshot.lifeStateDeadline
                : 0.0;
            networkInputReady.Value = !preparedAsReconnect;
            GetComponent<PlayerInfectionController>()?.SetInfectionServer(preparedSnapshot.infection);
            BeginTransfer();
            ApplyRespawnPose(preparedSnapshot.position, preparedSnapshot.rotation);

            WeaponManager manager = GetComponent<WeaponManager>();
            manager?.RestorePrimaryWeaponServer(preparedSnapshot.primaryWeaponId);

            WeaponFireHandler fireHandler = GetComponent<WeaponFireHandler>();
            if (fireHandler != null)
            {
                fireHandler.RestoreServerSnapshot(preparedSnapshot);
                preparedSnapshot.weaponSlot0 = fireHandler.CaptureWeaponSnapshot(0);
                preparedSnapshot.weaponSlot1 = fireHandler.CaptureWeaponSnapshot(1);
            }
            manager?.RestoreEquippedWeaponServer(preparedSnapshot.equippedWeaponSlot);
        }

        private PlayerLifeState ResolveExpiredLifeState(PlayerLifeState state, double deadline)
        {
            if (state != PlayerLifeState.Downed || deadline <= 0.0)
                return state;

            double now = GameplayClock.Now(NetworkManager);
            return now >= deadline ? PlayerLifeState.Dead : state;
        }

        [ClientRpc]
        private void BeginReconnectRestoreClientRpc(PlayerRuntimeSnapshot snapshot, uint serial, ClientRpcParams rpcParams = default)
        {
            if (!IsServer && !AcceptTransfer(serial)) return;
            snapshot.ValidateSchema();
            CombatFeedbackReset?.Invoke();
            ApplyRespawnPose(snapshot.position, snapshot.rotation);
            WeaponRuntimeSnapshot weaponSnapshot = snapshot.equippedWeaponSlot == 1
                ? snapshot.weaponSlot1
                : snapshot.weaponSlot0;
            double now = GameplayClock.Now(NetworkManager);
            GetComponent<WeaponManager>()?.ApplyAuthoritativeWeaponState(new WeaponOwnerState
            {
                slotIndex = snapshot.equippedWeaponSlot,
                magazineAmmo = weaponSnapshot.magazineAmmo,
                reserveAmmo = weaponSnapshot.reserveAmmo,
                isReloading = weaponSnapshot.reloadCompleteTime >= 0.0
                    && now < weaponSnapshot.reloadCompleteTime,
                equipCompleteTime = weaponSnapshot.equipCompleteTime,
                acknowledgedFireSequence = weaponSnapshot.lastAcceptedFireSequence,
                lastFireResult = FireRejectReason.None,
                authoritativeShotTick = snapshot.serverTick,
                stability = weaponSnapshot.stability,
                resolvedFireSequence = weaponSnapshot.resolvedFireSequence,
                hasResolvedFireSequence = weaponSnapshot.hasResolvedFireSequence
            });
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
            if (serial != campaignTransferSerial || !preparedAsReconnect || revision != preparedSnapshot.revision)
                return;

            networkInputReady.Value = true;
            preparedAsReconnect = false;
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

        [ClientRpc]
        private void RespawnClientRpc(Vector3 position, Quaternion rotation, uint serial)
        {
            if (!IsServer && !AcceptTransfer(serial)) return;
            CombatFeedbackReset?.Invoke();
            if (!IsServer) ApplyRespawnPose(position, rotation);
        }

        private void ApplyRespawnPose(Vector3 position, Quaternion rotation)
        {
            PlayerMovement movement = GetComponent<PlayerMovement>();
            if (movement != null)
            {
                movement.TeleportForRespawn(position, rotation);
                return;
            }

            transform.SetPositionAndRotation(position, rotation);
        }
    }
}
