using System.Collections.Generic;
using UnityEngine;
using Unity.Collections;
using UnityEngine.SceneManagement;

namespace FPS
{
    /// <summary>Runs the owner's commands at once, sends them to the server, and replays them when the server disagrees.</summary>
    public sealed class OwnerPrediction
    {
        internal PlayerInputPayload[] inputBuffer;
        internal PlayerStatePayload[] stateBuffer;
        private PlayerInputPayload previousSentInput1;
        private PlayerInputPayload previousSentInput2;
        private byte sentInputHistoryCount;
        private int lastSnapshotTick = -1;
        private long tickOffset;
        private bool ownerClockInitialized;
        private bool hasConfirmedFireReference;
        private uint confirmedFireInputSequence;
        private int confirmedFireTick;

        private readonly PlayerMovement player;

        public OwnerPrediction(PlayerMovement player) => this.player = player;

        internal void ClientOwnerTick()
        {
            int tick = player.networkTimer.CurrentTick;
            int index = tick % PlayerMovement.BUFFER_SIZE;

            var input = player.OwnerInput.BuildInputForTick(tick);

            player.transform.rotation = Quaternion.Euler(0f, input.yaw, 0f);
            input = player.Motor.SimulateTick(input, PlayerMovement.TICK_DT);
            inputBuffer[index] = input;

            if (player.IsServer)
            {
                player.AimHistory.RecordServerAim(input, tick);
                confirmedFireInputSequence = input.sequence;
                confirmedFireTick = tick;
                hasConfirmedFireReference = true;
            }

            stateBuffer[index] = player.Motor.CaptureState(tick);

            if (player.IsServer)
            {
                // Host — đã simulate authoritative, gửi state luôn
                if (tick % PlayerMovement.STATE_SEND_EVERY_N_TICKS == 0)
                    player.SendStateClientRpc(player.Motor.CaptureState(tick));
            }
            else
            {
                input.tick = (int)(input.tick + tickOffset);
                var packet = new PlayerCommandPacket
                {
                    transferSerial = player.transferSerial,
                    commandCount = (byte)Mathf.Min(3, sentInputHistoryCount + 1),
                    latest = input,
                    previous1 = previousSentInput1,
                    previous2 = previousSentInput2
                };
                if (player.IsSpawned && player.NetworkManager != null && player.NetworkManager.IsListening)
                {
                    player.SendInputServerRpc(packet);
                }
                previousSentInput2 = previousSentInput1;
                previousSentInput1 = input;
                sentInputHistoryCount = (byte)Mathf.Min(2, sentInputHistoryCount + 1);
            }
        }

        // Keep prediction indexes monotonic. Only the timestamp on the wire follows NGO.
        internal void AlignOwnerClock(int tick)
        {
            long error = tick - (player.networkTimer.CurrentTick + tickOffset);
            if (!ownerClockInitialized || error > 8 || error < -8)
            {
                tickOffset = (long)tick - player.networkTimer.CurrentTick;
                ownerClockInitialized = true;
            }
        }

        internal void Reconcile(PlayerStatePayload serverState)
        {
            if (serverState.tick <= lastSnapshotTick) return;
            lastSnapshotTick = serverState.tick;
            CaptureConfirmedFireReference(serverState.lastProcessedCommand);
            if (!hasConfirmedFireReference || confirmedFireInputSequence != serverState.lastProcessedCommand)
                return;
            int index = confirmedFireTick % PlayerMovement.BUFFER_SIZE;
            var predicted = stateBuffer[index];

            // Bỏ qua nếu tick không khớp (state cũ hơn buffer)
            if (predicted.tick != confirmedFireTick)
                return;

            float error = Vector3.Distance(predicted.position, serverState.position);

            if (error < player.reconciliationThreshold)
                return;

            // Lưu vị trí visual trước khi snap để tạo correction offset
            Vector3 visualBefore = player.visualRoot != null
                ? player.visualRoot.position
                : player.transform.position;

            player.Motor.ApplyAuthoritativeState(serverState);
            ReplayFrom(confirmedFireTick + 1);

            // Cập nhật tick positions sau replay
            player.Visual.previousTickPosition = player.transform.position;
            player.Visual.currentTickPosition = player.transform.position;

            player.Visual.AddCorrection(visualBefore, error);
        }

        private void ReplayFrom(int startTick)
        {
            for (int tick = startTick; tick < player.networkTimer.CurrentTick; tick++)
            {
                int index = tick % PlayerMovement.BUFFER_SIZE;
                var input = inputBuffer[index];

                // Bỏ qua nếu buffer slot không đúng tick
                if (input.tick != tick)
                    continue;

                player.transform.rotation = Quaternion.Euler(0f, input.yaw, 0f);
                input = player.Motor.SimulateTick(input, PlayerMovement.TICK_DT);
                inputBuffer[index] = input;

                stateBuffer[index] = player.Motor.CaptureState(tick);
            }
        }

        private void CaptureConfirmedFireReference(uint acknowledgedSequence)
        {
            if (inputBuffer == null || player.networkTimer == null)
                return;

            int newestTick = player.networkTimer.CurrentTick - 1;
            int oldestTick = Mathf.Max(0, newestTick - PlayerMovement.BUFFER_SIZE + 1);
            for (int tick = newestTick; tick >= oldestTick; tick--)
            {
                PlayerInputPayload input = inputBuffer[PlayerMovement.PositiveModulo(tick)];
                if (input.tick != tick || input.sequence != acknowledgedSequence)
                    continue;

                confirmedFireInputSequence = acknowledgedSequence;
                confirmedFireTick = tick;
                hasConfirmedFireReference = true;
                return;
            }
        }

        public bool TryGetLatestFireReference(out uint inputSequence, out int inputTick)
        {
            if (player.IsOwner && !player.IsServer)
            {
                // Use the sequence and network timestamp of the same emitted command.
                inputSequence = previousSentInput1.sequence;
                inputTick = previousSentInput1.tick;
                return sentInputHistoryCount != 0;
            }
            return TryGetConfirmedFireReference(out inputSequence, out inputTick);
        }

        public bool TryGetConfirmedFireReference(out uint inputSequence, out int inputTick)
        {
            inputSequence = confirmedFireInputSequence;
            inputTick = confirmedFireTick;
            return hasConfirmedFireReference;
        }

        public bool TryGetPredictedFireAim(uint sequence, out Vector3 direction,
            out bool aimed, out WeaponStabilityContext context)
        {
            direction = default;
            aimed = false;
            context = player.Motor.StabilityContext;
            if (!player.Visual.hasTickedOnce || inputBuffer == null || player.networkTimer == null) return false;
            int index = PlayerMovement.PositiveModulo(player.networkTimer.CurrentTick - 1);
            var input = inputBuffer[index];
            if (input.sequence != sequence) return false;
            var state = stateBuffer[index];
            direction = Quaternion.Euler(input.pitch, input.yaw, 0f) * Vector3.forward;
            aimed = input.aim;
            context = new WeaponStabilityContext {
                normalizedSpeed = Mathf.Clamp01(state.PlanarSpeed / Mathf.Max(0.001f, player.speed)),
                grounded = state.grounded, sprinting = input.sprint && input.move.sqrMagnitude > 0.01f,
                aimed = aimed };
            return true;
        }

        internal void Reset()
        {
            previousSentInput1 = previousSentInput2 = default;
            sentInputHistoryCount = 0;
            lastSnapshotTick = -1;
            hasConfirmedFireReference = ownerClockInitialized = false;
            if (inputBuffer != null) System.Array.Clear(inputBuffer, 0, inputBuffer.Length);
            if (stateBuffer != null) System.Array.Clear(stateBuffer, 0, stateBuffer.Length);
        }
    }

    public sealed class RemoteSnapshotBuffer
    {
        private const int Capacity = 32;
        private const float TickDuration = 1f / NetworkGameplayPolicy.SimulationHz;

        private readonly List<PlayerStatePayload> snapshots = new(Capacity);
        private float elapsed;
        private bool started;

        public bool TryAdd(PlayerStatePayload snapshot)
        {
            if (snapshots.Count > 0 && snapshot.tick <= snapshots[snapshots.Count - 1].tick)
                return false;

            if (snapshots.Count == Capacity)
                snapshots.RemoveAt(0);

            snapshots.Add(snapshot);
            return true;
        }

        public void Reset()
        {
            snapshots.Clear();
            elapsed = 0f;
            started = false;
        }

        // A matching pair represents a single pose to apply.
        public bool TrySample(float deltaTime, int startBufferSnapshots, float teleportDistance,
            out PlayerStatePayload from, out PlayerStatePayload to, out float t)
        {
            from = to = default;
            t = 0f;

            if (!started)
            {
                if (snapshots.Count < 2 || snapshots.Count < startBufferSnapshots)
                    return false;

                started = true;
            }

            elapsed += deltaTime;
            while (snapshots.Count >= 2)
            {
                from = snapshots[0];
                to = snapshots[1];

                if (Vector3.Distance(from.position, to.position) > teleportDistance)
                {
                    // Start buffering from the destination, retaining newer snapshots.
                    snapshots.RemoveAt(0);
                    elapsed = 0f;
                    started = false;
                    from = to;
                    return true;
                }

                float duration = (to.tick - (long)from.tick) * TickDuration;
                if (elapsed <= duration)
                {
                    t = elapsed / duration;
                    return true;
                }

                elapsed -= duration;
                snapshots.RemoveAt(0);
            }

            // Hold the last pose without carrying stalled time into the next segment.
            elapsed = 0f;
            from = to = snapshots[0];
            return true;
        }
    }

    public class NetworkTimer
    {
        private readonly float tickDelta;
        private float accumulator;

        public int CurrentTick { get; set; }

        public float Alpha => Mathf.Clamp01(accumulator / tickDelta);

        public NetworkTimer(float tickDelta)
        {
            this.tickDelta = tickDelta;
        }

        private const int MAX_TICKS_PER_FRAME = 8;
        private int ticksThisFrame;

        public void Accumulate(float dt)
        {
            accumulator += dt;
            ticksThisFrame = 0;
            if (accumulator > tickDelta * MAX_TICKS_PER_FRAME)
            {
                accumulator = tickDelta * MAX_TICKS_PER_FRAME;
            }
        }

        public bool CanTick()
        {
            return accumulator >= tickDelta && ticksThisFrame < MAX_TICKS_PER_FRAME;
        }

        public void ConsumeTick()
        {
            accumulator -= tickDelta;
            ticksThisFrame++;
        }

        public void Reset()
        {
            accumulator = 0f;
        }
    }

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
