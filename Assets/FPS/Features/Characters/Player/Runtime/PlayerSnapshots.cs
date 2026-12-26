using Unity.Collections;
using UnityEngine.SceneManagement;
using UnityEngine;

namespace FPS
{
    /// <summary>Captures the player's runtime state and restores it at spawn, on reconnect, and when a campaign save loads.</summary>
    public sealed class PlayerSnapshots
    {
        internal bool hasPreparedSnapshot;
        internal bool preparedAsReconnect;
        internal PlayerRuntimeSnapshot preparedSnapshot;

        private readonly PlayerHealth player;

        public PlayerSnapshots(PlayerHealth player) => this.player = player;

        internal void PrepareInitialSpawn(SessionPlayerId playerId)
        {
            preparedSnapshot = PlayerRuntimeSnapshot.CreateDefault(playerId, player.transform.position, player.transform.rotation);
            hasPreparedSnapshot = true;
            preparedAsReconnect = false;
        }

        internal void PrepareReconnect(PlayerRuntimeSnapshot snapshot)
        {
            snapshot.ValidateSchema();
            preparedSnapshot = snapshot;
            hasPreparedSnapshot = true;
            preparedAsReconnect = true;
        }

        internal void RestoreCampaignSnapshot(PlayerRuntimeSnapshot snapshot)
        {
            snapshot.ValidateSchema();
            player.Relocation.campaignTransferPending = false;
            preparedSnapshot = snapshot;
            preparedAsReconnect = true;
            ApplyPreparedSnapshotServer();
        }

        internal PlayerRuntimeSnapshot CreateDefaultCampaignSnapshot(Vector3 position, Quaternion rotation, CampaignChapter chapter)
        {
            var snapshot = PlayerRuntimeSnapshot.CreateDefault(player.StablePlayerId, position, rotation);
            snapshot.sceneName = new FixedString64Bytes(SceneManager.GetActiveScene().name);
            snapshot.health = player.MaxHealth;
            snapshot.campaignChapter = (byte)((int)chapter + 1);
            if (player.TryGetComponent<WeaponManager>(out var manager))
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

        internal PlayerRuntimeSnapshot CaptureRuntimeSnapshot()
        {
            int serverTick = player.NetworkManager != null && player.NetworkManager.IsListening
                ? player.NetworkManager.ServerTime.Tick
                : 0;
            var snapshot = new PlayerRuntimeSnapshot
            {
                schemaVersion = NetworkProtocol.SnapshotSchemaVersion,
                sessionPlayerId = player.StablePlayerId,
                sceneName = new FixedString64Bytes(SceneManager.GetActiveScene().name),
                serverTick = serverTick,
                position = player.transform.position,
                rotation = player.transform.rotation,
                health = player.networkHealth.Value,
                infection = player.GetComponent<PlayerInfectionController>()?.CurrentInfection ?? 0f,
                lifeState = player.networkLifeState.Value,
                lifeStateDeadline = player.networkLifeStateDeadline.Value,
                inventorySchemaVersion = 6,
                medicineCount = player.GetComponent<SurvivalInventory>()?.MedkitCount.Value ?? 0,
                campaignChapter = CampaignMissionController.Instance != null ? (byte)((int)CampaignMissionController.Instance.SnapshotChapter + 1) : (byte)0
            };

            WeaponManager manager = player.GetComponent<WeaponManager>();
            snapshot.equippedWeaponSlot = (byte)Mathf.Clamp(manager != null ? manager.CurrentWeaponIndex : 0, 0, byte.MaxValue);
            snapshot.primaryWeaponId = manager != null ? manager.ActivePrimaryWeaponId : PrimaryWeaponId.Vandal;
            WeaponFireHandler fireHandler = player.GetComponent<WeaponFireHandler>();
            if (fireHandler != null)
            {
                snapshot.weaponSlot0 = fireHandler.CaptureWeaponSnapshot(0);
                snapshot.weaponSlot1 = fireHandler.CaptureWeaponSnapshot(1);
            }

            player.GetComponent<SurvivalInventory>()?.Capture(ref snapshot);
            return snapshot;
        }

        internal void ApplyDefaultSpawnStateServer()
        {
            player.networkSessionPlayerId.Value = hasPreparedSnapshot
                ? preparedSnapshot.sessionPlayerId
                : default;
            player.networkHealth.Value = player.MaxHealth;
            player.networkIsDead.Value = false;
            player.networkLifeState.Value = PlayerLifeState.Alive;
            player.networkLifeStateDeadline.Value = 0.0;
            player.networkInputReady.Value = true;
            player.GetComponent<PlayerInfectionController>()?.SetInfectionServer(0f);
        }

        internal void ApplyPreparedSnapshotServer()
        {
            preparedSnapshot.ValidateSchema();
            player.GetComponent<SurvivalInventory>()?.RestoreServer(preparedSnapshot);
            player.networkSessionPlayerId.Value = preparedSnapshot.sessionPlayerId;
            player.networkHealth.Value = Mathf.Clamp(preparedSnapshot.health, 0f, player.MaxHealth);
            player.networkLifeState.Value = ResolveExpiredLifeState(preparedSnapshot.lifeState, preparedSnapshot.lifeStateDeadline);
            player.networkIsDead.Value = player.networkLifeState.Value == PlayerLifeState.Dead
                || player.networkLifeState.Value == PlayerLifeState.Spectating;
            player.networkLifeStateDeadline.Value = player.networkLifeState.Value switch
            {
                PlayerLifeState.Downed => preparedSnapshot.lifeStateDeadline,
                PlayerLifeState.Dead => player.Life.ReturnTime(),
                _ => 0.0
            };
            player.networkInputReady.Value = !preparedAsReconnect;
            player.GetComponent<PlayerInfectionController>()?.SetInfectionServer(preparedSnapshot.infection);
            player.Relocation.BeginTransfer();
            player.Relocation.ApplyRespawnPose(preparedSnapshot.position, preparedSnapshot.rotation);

            WeaponManager manager = player.GetComponent<WeaponManager>();
            manager?.RestorePrimaryWeaponServer(preparedSnapshot.primaryWeaponId);

            WeaponFireHandler fireHandler = player.GetComponent<WeaponFireHandler>();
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

            double now = GameplayClock.Now(player.NetworkManager);
            return now >= deadline ? PlayerLifeState.Dead : state;
        }

        internal void ApplyOwnerWeaponState(PlayerRuntimeSnapshot snapshot)
        {
            WeaponRuntimeSnapshot weaponSnapshot = snapshot.equippedWeaponSlot == 1
                ? snapshot.weaponSlot1
                : snapshot.weaponSlot0;
            double now = GameplayClock.Now(player.NetworkManager);
            player.GetComponent<WeaponManager>()?.ApplyAuthoritativeWeaponState(new WeaponOwnerState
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
        }
    }

    /// <summary>Changes the life state on the server: downed, dead, spectating, revived and respawned.</summary>
    public sealed class PlayerLife
    {
        private readonly PlayerHealth player;

        public PlayerLife(PlayerHealth player) => this.player = player;

        internal void EnterDowned(CampaignMissionController campaign)
        {
            player.networkLifeState.Value = PlayerLifeState.Downed;
            player.networkLifeStateDeadline.Value = player.CampaignNow + campaign.settings.bleedoutSeconds;
        }

        // A dead player's deadline is the earliest return to the squad.
        internal double ReturnTime() => player.CampaignNow + (CampaignMissionController.Instance?.settings?.returnSeconds ?? 0);

        internal void ReportDowned()
        {
            CampaignMissionController.Instance?.RegisterTeamDowned(player);
            NetworkGameManager.Instance?.NotifyDirectorDown(player);

            NetworkGameManager.Instance?.Telemetry?.RecordDowned(
                player.StablePlayerId,
                player.NetworkManager != null && player.NetworkManager.IsListening ? player.NetworkManager.ServerTime.Tick : 0);
        }

        internal void Die()
        {
            if (player.networkIsDead.Value) return;

            player.networkIsDead.Value = true;
            player.networkLifeState.Value = PlayerLifeState.Dead;
            player.networkLifeStateDeadline.Value = ReturnTime();
            GameLog.Info(() => $"Player {player.OwnerClientId} died!");
            player.AnnounceDeath();
        }

        internal void SetCampaignSpectating()
        {
            if (!player.IsServer) return;
            player.networkLifeState.Value = PlayerLifeState.Spectating;
            player.networkIsDead.Value = true;
            player.networkLifeStateDeadline.Value = 0;
        }

        internal void ReviveCampaign(float health)
        {
            if (!player.IsServer) return;
            player.networkIsDead.Value = false;
            player.networkLifeState.Value = PlayerLifeState.Alive;
            player.networkLifeStateDeadline.Value = 0;
            player.networkHealth.Value = Mathf.Clamp(health, 1, player.MaxHealth);
            player.campaignProtectionUntil = player.CampaignNow + (CampaignMissionController.Instance?.settings.reviveProtectionSeconds ?? 2);
        }

    }

    /// <summary>Moves the player to a new pose. Transfer serials keep late or repeated poses from being applied again.</summary>
    public sealed class PlayerRelocation
    {
        internal uint campaignTransferSerial;
        internal bool campaignTransferPending;
        private Vector3 campaignTransferPosition;
        private Quaternion campaignTransferRotation;
        private double nextCampaignTransferRetry;

        private readonly PlayerHealth player;

        public PlayerRelocation(PlayerHealth player) => this.player = player;

        private double TransferNow => player.NetworkManager != null && player.NetworkManager.IsListening
            ? player.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble;

        internal void BeginTransfer()
        {
            campaignTransferSerial++;
            player.GetComponent<PlayerMovement>()?.SetTransferSerial(campaignTransferSerial);
        }

        internal bool AcceptTransfer(uint serial)
        {
            if (player.IsServer || !NetworkSequence.IsNewer(serial, campaignTransferSerial)) return false;
            campaignTransferSerial = serial;
            player.GetComponent<PlayerMovement>()?.SetTransferSerial(serial);
            return true;
        }

        internal void RelocateCampaign(Vector3 position, Quaternion rotation)
        {
            if (!player.IsServer) return;
            BeginTransfer();
            campaignTransferPending = true;
            campaignTransferPosition = position;
            campaignTransferRotation = rotation;
            player.networkInputReady.Value = false;
            ApplyCampaignPose(position, rotation);
            SendCampaignTransfer();
        }

        internal void RetryCampaignTransfer()
        {
            if (campaignTransferPending && TransferNow >= nextCampaignTransferRetry)
                SendCampaignTransfer();
        }

        internal void ApplyCampaignPose(Vector3 position, Quaternion rotation)
        {
            if (player.IsOwner && player.TryGetComponent<MouseMovement>(out var look))
            {
                CampaignHUD.Instance?.CaptureCabin(look.BodyCam);
                look.SetCampaignYaw(rotation.eulerAngles.y);
            }
            ApplyRespawnPose(position, rotation);
        }

        private void SendCampaignTransfer()
        {
            nextCampaignTransferRetry = TransferNow + 1;
            player.CampaignTransferClientRpc(campaignTransferPosition, campaignTransferRotation, campaignTransferSerial);
        }

        internal void ApplyRespawnPose(Vector3 position, Quaternion rotation)
        {
            PlayerMovement movement = player.GetComponent<PlayerMovement>();
            if (movement != null)
            {
                movement.TeleportForRespawn(position, rotation);
                return;
            }

            player.transform.SetPositionAndRotation(position, rotation);
        }
    }
}
