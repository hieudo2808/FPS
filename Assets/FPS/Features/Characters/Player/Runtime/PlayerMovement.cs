using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    [DefaultExecutionOrder(-100)]
    public class PlayerMovement : NetworkBehaviour
    {
        private struct ServerAimSample
        {
            public bool valid;
            public int tick;
            public uint inputSequence;
            public Vector3 origin;
            public float yaw;
            public float pitch;
            public bool aim;
            public WeaponStabilityContext stabilityContext;
        }

        [Header("References")]
        [SerializeField] private CharacterController controller;
        [SerializeField] private Animator characterAnimation;
        [SerializeField] private MouseMovement mouseMovement;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform groundCheck;

        [Header("Movement")]
        [SerializeField] private float speed = 5f;
        [SerializeField] private float walkMultiplier = 2f;
        [SerializeField] private float jumpHeight = 0.5f;
        [SerializeField] private float gravityScale = 1f;

        [Header("Prediction / Reconciliation")]
        [SerializeField] private float reconciliationThreshold = 0.18f;
        // Thời gian smooth visual correction offset sau reconcile (giấu giật)
        [SerializeField] private float ownerCorrectionSmoothTime = 0.1f;
        // Cap tối đa của correction offset để tránh camera bay quá xa
        [SerializeField] private float maxVisualCorrectionOffset = 0.75f;

        [Header("Remote Interpolation")]
        // Số snapshot phải có trước khi bắt đầu interpolate remote player
        [SerializeField] private int remoteStartBufferSnapshots = 4;
        // Khoảng cách để teleport thay vì lerp (lag spike, respawn)
        [SerializeField] private float remoteTeleportDistance = 3f;

        [Header("Knockback")]
        [SerializeField] private float knockbackDecayRate = 8f;
        private Vector3 externalVelocity;

        public Vector3 ExternalVelocity => externalVelocity;

        // ==========================================
        // CONSTANTS
        private const float GRAVITY = -9.81f;
        // Animator damping never quite reaches zero. A denormalized residual
        // speed makes the Generic 1D additive locomotion blend tree select its
        // empty zero clip with an invalid effective length, which can prevent
        // the upper-body layers from evaluating.
        private const float AnimationStopSpeedThreshold = 0.01f;
        public const int SimulationHz = NetworkGameplayPolicy.SimulationHz;
        public const int SnapshotHz = NetworkGameplayPolicy.SnapshotHz;
        private const float TICK_DT = 1f / SimulationHz;
        private const int BUFFER_SIZE = 2048;
        private const int STATE_SEND_EVERY_N_TICKS = NetworkGameplayPolicy.StateSendEveryNTicks;
        private const int SERVER_INPUT_BUFFER_TICKS = 3;
        private NetworkTimer networkTimer;
        private Vector2 cachedMove;
        private bool jumpQueued;
        private bool sprintHeld;
        private bool serverSprinting;
        private bool aimHeld;
        private float cachedYaw;
        private float cachedPitch;
        private uint localCommandSequence;
        private PlayerInputPayload previousSentInput1;
        private PlayerInputPayload previousSentInput2;
        private byte sentInputHistoryCount;

        // ==========================================
        // CLIENT BUFFERS
        // ==========================================
        private PlayerInputPayload[] inputBuffer;
        private PlayerStatePayload[] stateBuffer;

        // ==========================================
        // SERVER STATE
        // ==========================================
        private Dictionary<int, PlayerInputPayload> pendingInputs;
        private readonly List<int> staleInputTicks = new();
        private int nextServerTick;
        private int lastSnapshotTick = -1;
        private uint transferSerial;
        private int lastServerSampleTick;
        private long tickOffset;
        private bool ownerClockInitialized;
        private PlayerInputPayload lastInput;
        private bool hasLastInput;
        private bool hasStartedServerTicking;
        private int repeatedInputTicks;
        private uint lastProcessedCommandSequence;
        private bool hasProcessedCommandSequence;
        private ServerAimSample[] serverAimHistory;
        private bool hasConfirmedFireReference;
        private uint confirmedFireInputSequence;
        private int confirmedFireTick;

        // ==========================================
        // REMOTE INTERPOLATION
        // ==========================================
        private readonly RemoteSnapshotBuffer remoteSnapshots = new();

        // ==========================================
        // GAMEPLAY STATE
        // ==========================================
        private float planarSpeed;
        private float verticalVelocity;
        private bool isGrounded;
        private LayerMask groundMask;

        // ==========================================
        // VISUAL INTERPOLATION (owner and host-side teammates)
        // ==========================================
        private Vector3 previousTickPosition;
        private Vector3 currentTickPosition;
        private Quaternion previousTickRotation;
        internal Vector3 PresentationPosition => IsServer && !IsOwner && hasTickedOnce
            ? Vector3.Lerp(previousTickPosition, currentTickPosition, networkTimer.Alpha) : transform.position;
        internal Quaternion PresentationRotation => IsServer && !IsOwner && hasTickedOnce
            ? Quaternion.Slerp(previousTickRotation, transform.rotation, networkTimer.Alpha) : transform.rotation;
        private Vector3 visualRootAuthoredLocalPosition;
        private Quaternion visualRootAuthoredLocalRotation = Quaternion.identity;
        private bool hasCachedVisualRootPose;
        // Offset để smooth visual sau reconcile thay vì snap cứng
        private Vector3 ownerVisualCorrectionOffset;
        private bool hasTickedOnce;
        private PlayerHealth playerHealth;
        private WeaponManager weaponManager;
        private PlayerInfectionController infectionController;
        private PlayerVisibilityController playerVisibility;
        private float ownerHardSnapDistance = NetworkGameplayPolicy.OwnerHardSnapDistance;
        private int maxRepeatedInputTicks = NetworkGameplayPolicy.MaxRepeatedInputTicks;
        private bool serverReplicationStopped;

        public int CurrentSimulationTick => networkTimer != null ? networkTimer.CurrentTick : 0;
        public Animator CharacterAnimation => characterAnimation;
        public float PlanarSpeed => planarSpeed;
        public float MaxMoveSpeed => speed;
        public bool IsGrounded => isGrounded;
        public Vector2 MoveInput => cachedMove;

        // ==========================================
        // INITIALIZATION
        // ==========================================

        private void Awake()
        {
            CacheVisualRootPose();
        }

        public override void OnNetworkSpawn()
        {
            CacheVisualRootPose();
            serverReplicationStopped = false;
            hasTickedOnce = false;
            networkTimer = new NetworkTimer(TICK_DT)
            {
                CurrentTick = NetworkManager != null && NetworkManager.IsListening
                    ? NetworkManager.ServerTime.Tick
                    : 0
            };
            lastServerSampleTick = networkTimer.CurrentTick;
            groundMask = LayerMask.GetMask("Ground");
            playerHealth = GetComponent<PlayerHealth>();
            weaponManager = GetComponent<WeaponManager>();
            infectionController = GetComponent<PlayerInfectionController>();
            playerVisibility = GetComponent<PlayerVisibilityController>();
            if (NetworkGameManager.Instance != null)
            {
                NetworkHardeningConfig settings = NetworkGameManager.Instance.Settings;
                ownerCorrectionSmoothTime = settings.OwnerCorrectionSmoothSeconds;
                ownerHardSnapDistance = settings.OwnerHardSnapDistance;
                maxRepeatedInputTicks = Mathf.Max(1,
                    Mathf.CeilToInt(settings.InputSilenceSeconds * SimulationHz));
            }

            if (IsOwner)
            {
                inputBuffer = new PlayerInputPayload[BUFFER_SIZE];
                stateBuffer = new PlayerStatePayload[BUFFER_SIZE];

                previousTickPosition = transform.position;
                currentTickPosition = transform.position;
            }

            if (IsServer)
                serverAimHistory = new ServerAimSample[BUFFER_SIZE];

            if (IsServer && !IsOwner)
            {
                pendingInputs = new Dictionary<int, PlayerInputPayload>();
            }

            if (!IsOwner && !IsServer)
            {
                remoteSnapshots.Reset();
                if (controller != null)
                    controller.enabled = false;
            }
        }

        // ==========================================
        // UPDATE
        // ==========================================

        private void Update()
        {
            if (networkTimer == null)
                return;

            // Downed players still look and aim their sidearm, so their input keeps flowing (movement zeroed below).
            bool downedAiming = playerHealth != null && playerHealth.IsDownedConscious;
            if (playerHealth != null && playerHealth.LifeState != PlayerLifeState.Alive && !downedAiming)
            {
                cachedMove = Vector2.zero;
                planarSpeed = 0f;
                sprintHeld = false;
                aimHeld = false;
                jumpQueued = false;
                UpdateAnimation();
                return;
            }

            if (playerHealth != null && !playerHealth.IsInputReady)
            {
                cachedMove = Vector2.zero;
                planarSpeed = 0f;
                sprintHeld = false;
                aimHeld = false;
                jumpQueued = false;
                UpdateAnimation();
                return;
            }

            if (IsOwner)
            {
                CaptureFrameInput();
                if (downedAiming)
                {
                    cachedMove = Vector2.zero;
                    sprintHeld = false;
                    jumpQueued = false;
                }
            }

            if (IsOwner && !IsServer && NetworkManager != null && NetworkManager.IsListening)
                AlignOwnerClock(NetworkManager.ServerTime.Tick);
            networkTimer.Accumulate(Time.deltaTime);

            while (networkTimer.CanTick())
            {
                networkTimer.ConsumeTick();

                if (IsOwner || IsServer)
                {
                    previousTickPosition = transform.position;
                    previousTickRotation = transform.rotation;
                    if (IsOwner) ClientOwnerTick();
                    else ServerTick();
                    currentTickPosition = transform.position;
                    hasTickedOnce = true;
                }

                networkTimer.CurrentTick++;
            }

            if (!IsOwner && !IsServer)
                InterpolateRemote();

            UpdateAnimation();
        }

        private void LateUpdate()
        {
            // Keep the authoritative controller and aim history at the simulation pose.
            if (IsServer && !IsOwner && hasTickedOnce)
                ApplyVisualPose(PresentationPosition, PresentationRotation, Vector3.zero);
            else
                SmoothOwnerVisual();
        }

        // ==========================================
        // FRAME INPUT
        // ==========================================

        private void CaptureFrameInput()
        {
            if (InputManager.GameplayInputBlocked)
            {
                cachedMove = Vector2.zero;
                sprintHeld = false;
                aimHeld = false;
                jumpQueued = false;
                cachedYaw = mouseMovement != null
                    ? mouseMovement.YRotation
                    : transform.eulerAngles.y;
                return;
            }

            InputManager inputManager = InputManager.Instance;
            cachedMove = inputManager != null ? inputManager.GetMove() : Vector2.zero;
            cachedMove = Vector2.ClampMagnitude(cachedMove, 1f);

            sprintHeld = inputManager != null
                && inputManager.GetSprintInput()
                && (infectionController == null || infectionController.CanSprint);
            Weapon activeWeapon = weaponManager != null
                ? weaponManager.CurrentWeapon?.GetComponent<Weapon>()
                : null;
            aimHeld = activeWeapon != null && activeWeapon.IsAimRequested;

            cachedYaw = mouseMovement != null
                ? mouseMovement.YRotation
                : transform.eulerAngles.y;
            cachedPitch = mouseMovement != null ? mouseMovement.XRotation : 0f;

            if (inputManager != null && inputManager.GetJumpInputDown())
            {
                jumpQueued = true;
            }
        }

        private PlayerInputPayload BuildInputForTick(int tick)
        {
            var input = new PlayerInputPayload
            {
                sequence = unchecked(++localCommandSequence),
                tick = tick,
                move = cachedMove,
                jumpPressed = jumpQueued,
                sprint = sprintHeld,
                aim = aimHeld,
                yaw = cachedYaw,
                pitch = cachedPitch
            };

            jumpQueued = false;
            return input;
        }

        // ==========================================
        // CLIENT OWNER TICK
        // ==========================================

        private void ClientOwnerTick()
        {
            int tick = networkTimer.CurrentTick;
            int index = tick % BUFFER_SIZE;

            var input = BuildInputForTick(tick);

            transform.rotation = Quaternion.Euler(0f, input.yaw, 0f);
            input = SimulateTick(input, TICK_DT);
            inputBuffer[index] = input;

            if (IsServer)
            {
                RecordServerAim(input, tick);
                confirmedFireInputSequence = input.sequence;
                confirmedFireTick = tick;
                hasConfirmedFireReference = true;
            }

            stateBuffer[index] = CaptureState(tick);

            if (IsServer)
            {
                // Host — đã simulate authoritative, gửi state luôn
                if (tick % STATE_SEND_EVERY_N_TICKS == 0)
                    SendStateClientRpc(CaptureState(tick));
            }
            else
            {
                input.tick = (int)(input.tick + tickOffset);
                var packet = new PlayerCommandPacket
                {
                    transferSerial = transferSerial,
                    commandCount = (byte)Mathf.Min(3, sentInputHistoryCount + 1),
                    latest = input,
                    previous1 = previousSentInput1,
                    previous2 = previousSentInput2
                };
                if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
                {
                    SendInputServerRpc(packet);
                }
                previousSentInput2 = previousSentInput1;
                previousSentInput1 = input;
                sentInputHistoryCount = (byte)Mathf.Min(2, sentInputHistoryCount + 1);
            }
        }

        // ==========================================
        // SERVER RPC — Nhận input từ client
        // ==========================================

        [ServerRpc(Delivery = RpcDelivery.Unreliable)]
        private void SendInputServerRpc(PlayerCommandPacket packet, ServerRpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId || packet.transferSerial != transferSerial
                || serverReplicationStopped || packet.commandCount == 0 || packet.commandCount > 3)
                return;

            if (pendingInputs == null)
                pendingInputs = new Dictionary<int, PlayerInputPayload>();

            int count = Mathf.Clamp(packet.commandCount, 0, 3);
            for (int i = count - 1; i >= 0; i--)
            {
                PlayerInputPayload input = packet.GetCommand(i);
                // Validate age against the network clock, not the cursor of a starving queue.
                if (!TrySanitizeInput(input, NetworkManager.ServerTime.Tick, out PlayerInputPayload sanitized)
                    || (hasProcessedCommandSequence && !NetworkSequence.IsNewer(input.sequence, lastProcessedCommandSequence)))
                    continue;

                if (pendingInputs.Count >= 256 && !pendingInputs.ContainsKey(sanitized.tick))
                {
                    continue;
                }

                if (pendingInputs.TryGetValue(sanitized.tick, out PlayerInputPayload queued)
                    && !NetworkSequence.IsNewer(sanitized.sequence, queued.sequence))
                {
                    continue;
                }

                pendingInputs[sanitized.tick] = sanitized;
            }

            CleanupOldInputs();
        }

        public static bool TrySanitizeInput(PlayerInputPayload input, int nextExpectedTick, out PlayerInputPayload sanitized)
        {
            sanitized = input;

            if (!IsFinite(input.move.x) || !IsFinite(input.move.y) || !IsFinite(input.yaw) || !IsFinite(input.pitch))
                return false;

            NetworkHardeningConfig settings = NetworkHardeningRuntime.Current;
            if (input.tick < nextExpectedTick - settings.MaxPastInputTicks)
                return false;

            if (input.tick > nextExpectedTick + settings.MaxFutureInputTicks)
                return false;

            sanitized.move = Vector2.ClampMagnitude(input.move, 1f);
            sanitized.yaw = Mathf.Repeat(input.yaw, 360f);
            sanitized.pitch = Mathf.Clamp(input.pitch, -90f, 90f);
            return true;
        }

        public bool TryBuildServerAim(
            int inputTick,
            uint inputSequence,
            out Vector3 origin,
            out Vector3 direction)
        {
            return TryBuildServerAim(inputTick, inputSequence, out origin, out direction, out _);
        }

        public bool TryBuildServerAim(
            int inputTick,
            uint inputSequence,
            out Vector3 origin,
            out Vector3 direction,
            out bool aim)
            => TryBuildServerAim(inputTick, inputSequence, out origin, out direction, out aim, out _);

        public bool TryBuildServerAim(int inputTick, uint inputSequence, out Vector3 origin,
            out Vector3 direction, out bool aim, out WeaponStabilityContext stabilityContext)
        {
            stabilityContext = StabilityContext;
            origin = default;
            direction = default;
            aim = false;
            if (!IsServer)
                return false;

            // 1. Try exact match in serverAimHistory
            if (serverAimHistory != null)
            {
                int index = PositiveModulo(inputTick, BUFFER_SIZE);
                ServerAimSample sample = serverAimHistory[index];
                if (sample.valid && sample.tick == inputTick && sample.inputSequence == inputSequence)
                {
                    origin = sample.origin;
                    direction = Quaternion.Euler(sample.pitch, sample.yaw, 0f) * Vector3.forward;
                    aim = sample.aim;
                    stabilityContext = sample.stabilityContext;
                    return direction.sqrMagnitude > 0.999f;
                }

                // 2. Fallback: Search for closest valid sample in history
                int newestTick = networkTimer != null ? networkTimer.CurrentTick : nextServerTick;
                int oldestTick = Mathf.Max(0, newestTick - BUFFER_SIZE + 1);
                for (int t = newestTick; t >= oldestTick; t--)
                {
                    ServerAimSample s = serverAimHistory[PositiveModulo(t, BUFFER_SIZE)];
                    if (s.valid && (s.inputSequence == inputSequence || Mathf.Abs(s.tick - inputTick) <= 10))
                    {
                        origin = s.origin;
                        direction = Quaternion.Euler(s.pitch, s.yaw, 0f) * Vector3.forward;
                        aim = s.aim;
                        stabilityContext = s.stabilityContext;
                        return direction.sqrMagnitude > 0.999f;
                    }
                }
            }

            // 3. Ultimate Fallback: Use current server transform position and eye height
            Camera bodyCamera = GetComponent<MouseMovement>()?.BodyCam;
            origin = bodyCamera != null
                ? bodyCamera.transform.position
                : transform.position + Vector3.up * 1.6f;
            if (hasLastInput)
            {
                direction = Quaternion.Euler(lastInput.pitch, lastInput.yaw, 0f) * Vector3.forward;
                aim = lastInput.aim;
                stabilityContext.aimed = aim;
            }
            else
            {
                direction = bodyCamera != null ? bodyCamera.transform.forward : transform.forward;
            }
            return direction.sqrMagnitude > 0.999f;
        }

        public bool TryGetLatestFireReference(out uint inputSequence, out int inputTick)
        {
            if (IsOwner && !IsServer)
            {
                // Use the sequence and network timestamp of the same emitted command.
                inputSequence = previousSentInput1.sequence;
                inputTick = previousSentInput1.tick;
                return sentInputHistoryCount != 0;
            }
            return TryGetConfirmedFireReference(out inputSequence, out inputTick);
        }

        // NGO buffers ServerTime behind the server and predicts LocalTime ahead.
        // Estimate the action time separately from the input history lookup key.
        public int EstimateActionTick(int sampleTick)
        {
            if (NetworkManager == null || !NetworkManager.IsListening) return sampleTick;
            // The host's capped movement clock can lag during insertion. Keep sampleTick
            // for the aim lookup only. Host actions happen on the server's current tick.
            if (IsServer) return NetworkManager.ServerTime.Tick;
            int behind = NetworkManager.ServerTime.Tick;
            var config = NetworkManager.NetworkConfig;
            ulong rtt = config.NetworkTransport?.GetCurrentRtt(Unity.Netcode.NetworkManager.ServerClientId) ?? 0;
            var clock = NetworkManager.NetworkTimeSystem;
            int rate = (int)config.TickRate;
            int confirmed = TryGetComponent(out WeaponFireHandler handler) ? handler.RecentServerTick(rate) : 0;
            return WeaponFireClock.EstimateRemoteTick(behind, NetworkManager.LocalTime.Tick, rtt, rate,
                clock.ServerBufferSec, clock.LocalBufferSec, confirmed);
        }

        public bool TryGetConfirmedFireReference(out uint inputSequence, out int inputTick)
        {
            inputSequence = confirmedFireInputSequence;
            inputTick = confirmedFireTick;
            return hasConfirmedFireReference;
        }

        // Keep prediction indexes monotonic. Only the timestamp on the wire follows NGO.
        private void AlignOwnerClock(int tick)
        {
            long error = tick - (networkTimer.CurrentTick + tickOffset);
            if (!ownerClockInitialized || error > 8 || error < -8)
            {
                tickOffset = (long)tick - networkTimer.CurrentTick;
                ownerClockInitialized = true;
            }
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        // ==========================================
        // SERVER TICK
        // ==========================================

        private void ServerTick()
        {
            if (serverReplicationStopped || pendingInputs == null)
                return;

            if (!hasStartedServerTicking && pendingInputs.Count > 0)
                CleanupOldInputs();
            if (hasStartedServerTicking && repeatedInputTicks > maxRepeatedInputTicks && pendingInputs.Count > 0)
            {
                // Consume at most one command per server step even after a long outage.
                CleanupOldInputs();
                if (pendingInputs.Count >= SERVER_INPUT_BUFFER_TICKS)
                    nextServerTick = GetMinPendingTick();
            }
            if (!hasStartedServerTicking)
            {
                // FIX 2: Chờ đủ buffer trước khi bắt đầu simulate
                // Tránh server chạy sớm quá, repeat lastInput liên tục khi input chưa kịp đến
                if (pendingInputs.Count < SERVER_INPUT_BUFFER_TICKS)
                    return;

                nextServerTick = GetMinPendingTick();
                hasStartedServerTicking = true;
            }

            PlayerInputPayload input;

            bool hasReceivedInput = pendingInputs.TryGetValue(nextServerTick, out var receivedInput);
            if (hasReceivedInput)
                pendingInputs.Remove(nextServerTick);

            bool sequenceAccepted = hasReceivedInput
                && (!hasProcessedCommandSequence
                    || NetworkSequence.IsNewer(receivedInput.sequence, lastProcessedCommandSequence));

            if (sequenceAccepted)
            {
                input = receivedInput;
                lastInput = input;
                hasLastInput = true;
                repeatedInputTicks = 0;
                lastProcessedCommandSequence = input.sequence;
                hasProcessedCommandSequence = true;
            }
            else
            {
                // Input trễ — repeat last (không jump)
                if (!hasLastInput)
                    return;

                input = lastInput;
                input.tick = nextServerTick;
                input.jumpPressed = false;
                repeatedInputTicks++;
                if (NetworkGameplayPolicy.ShouldNeutralizeInput(repeatedInputTicks, maxRepeatedInputTicks))
                {
                    input.move = Vector2.zero;
                    input.sprint = false;
                    input.aim = false;
                }
            }

            var health = GetComponent<PlayerHealth>();
            if ((health != null && !health.CanUseCombat) || CampaignMissionController.Instance?.BlocksInput == true)
            {
                input.move = Vector2.zero;
                input.sprint = false;
                input.jumpPressed = false;
                // A downed player cannot move but still turns to aim the sidearm.
                bool canLook = health != null && health.IsDownedConscious && CampaignMissionController.Instance?.BlocksInput != true;
                if (!canLook)
                {
                    input.yaw = transform.eulerAngles.y;
                    input.aim = false;
                }
            }
            transform.rotation = Quaternion.Euler(0f, input.yaw, 0f);
            SimulateTick(input, TICK_DT);
            RecordServerAim(input, nextServerTick);

            // Snapshot time cannot move backwards when the input cursor is re-anchored.
            if (++lastServerSampleTick % STATE_SEND_EVERY_N_TICKS == 0)
                SendStateClientRpc(CaptureState(lastServerSampleTick));

            nextServerTick++;
        }

        internal void StopServerReplicationForDisconnect()
        {
            serverReplicationStopped = true;
            pendingInputs?.Clear();
        }

        private int GetMinPendingTick()
        {
            int minTick = int.MaxValue;
            foreach (var key in pendingInputs.Keys)
                if (key < minTick) minTick = key;
            return minTick;
        }

        private void CleanupOldInputs()
        {
            staleInputTicks.Clear();
            int oldest = NetworkManager.ServerTime.Tick - NetworkHardeningRuntime.Current.MaxPastInputTicks;
            foreach (var pair in pendingInputs)
                if (pair.Key < oldest || (hasProcessedCommandSequence &&
                    !NetworkSequence.IsNewer(pair.Value.sequence, lastProcessedCommandSequence)))
                    staleInputTicks.Add(pair.Key);

            foreach (var key in staleInputTicks)
                pendingInputs.Remove(key);
        }

        // ==========================================
        // CLIENT RPC — Nhận state từ server
        // ==========================================

        [ClientRpc(Delivery = RpcDelivery.Unreliable)]
        private void SendStateClientRpc(PlayerStatePayload state)
        {
            if (state.transferSerial != transferSerial)
            {
                // Late observers did not receive earlier scene transfers.
                if (IsOwner || IsServer || !NetworkSequence.IsNewer(state.transferSerial, transferSerial)) return;
                transferSerial = state.transferSerial;
                remoteSnapshots.Reset();
            }
            if (IsOwner && !IsServer)
            {
                Reconcile(state);
                return;
            }

            if (!IsOwner && !IsServer)
            {
                remoteSnapshots.TryAdd(state);
            }
        }

        // ==========================================
        // RECONCILIATION
        // ==========================================

        private void Reconcile(PlayerStatePayload serverState)
        {
            if (serverState.tick <= lastSnapshotTick) return;
            lastSnapshotTick = serverState.tick;
            CaptureConfirmedFireReference(serverState.lastProcessedCommand);
            if (!hasConfirmedFireReference || confirmedFireInputSequence != serverState.lastProcessedCommand)
                return;
            int index = confirmedFireTick % BUFFER_SIZE;
            var predicted = stateBuffer[index];

            // Bỏ qua nếu tick không khớp (state cũ hơn buffer)
            if (predicted.tick != confirmedFireTick)
                return;

            float error = Vector3.Distance(predicted.position, serverState.position);

            if (error < reconciliationThreshold)
                return;

            // Lưu vị trí visual trước khi snap để tạo correction offset
            Vector3 visualBefore = visualRoot != null
                ? visualRoot.position
                : transform.position;

            ApplyAuthoritativeState(serverState);
            ReplayFrom(confirmedFireTick + 1);

            // Cập nhật tick positions sau replay
            previousTickPosition = transform.position;
            currentTickPosition = transform.position;

            // FIX 4: Thay vì snap visual cứng, tạo offset rồi smooth về 0
            // Người chơi thấy correction mượt thay vì giật mạnh
            if (visualRoot != null && error <= ownerHardSnapDistance)
            {
                ownerVisualCorrectionOffset += visualBefore - transform.position;

                // Cap offset để camera không bay quá xa
                if (ownerVisualCorrectionOffset.magnitude > maxVisualCorrectionOffset)
                    ownerVisualCorrectionOffset = ownerVisualCorrectionOffset.normalized * maxVisualCorrectionOffset;
            }
            else if (error > ownerHardSnapDistance)
            {
                ownerVisualCorrectionOffset = Vector3.zero;
            }
        }

        private void CaptureConfirmedFireReference(uint acknowledgedSequence)
        {
            if (inputBuffer == null || networkTimer == null)
                return;

            int newestTick = networkTimer.CurrentTick - 1;
            int oldestTick = Mathf.Max(0, newestTick - BUFFER_SIZE + 1);
            for (int tick = newestTick; tick >= oldestTick; tick--)
            {
                PlayerInputPayload input = inputBuffer[PositiveModulo(tick, BUFFER_SIZE)];
                if (input.tick != tick || input.sequence != acknowledgedSequence)
                    continue;

                confirmedFireInputSequence = acknowledgedSequence;
                confirmedFireTick = tick;
                hasConfirmedFireReference = true;
                return;
            }
        }

        private void RecordServerAim(PlayerInputPayload input, int tick)
        {
            if (serverAimHistory == null)
                return;

            Vector3 bodyOrigin = transform.position + Vector3.up * 0.5f;
            Camera bodyCamera = GetComponent<MouseMovement>()?.BodyCam;
            Vector3 desiredOrigin = bodyCamera != null
                ? bodyCamera.transform.position
                : transform.position + Vector3.up * 1.6f;
            Vector3 offset = desiredOrigin - bodyOrigin;
            if (Physics.Raycast(bodyOrigin, offset.normalized, out RaycastHit obstruction, offset.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && obstruction.collider.GetComponentInParent<NetworkObject>() != NetworkObject)
            {
                desiredOrigin = obstruction.point - offset.normalized * 0.02f;
            }

            serverAimHistory[PositiveModulo(tick, BUFFER_SIZE)] = new ServerAimSample
            {
                valid = true,
                tick = tick,
                inputSequence = input.sequence,
                origin = desiredOrigin,
                yaw = input.yaw,
                pitch = input.pitch,
                aim = input.aim,
                stabilityContext = new WeaponStabilityContext {
                    normalizedSpeed = Mathf.Clamp01(planarSpeed / Mathf.Max(0.001f, speed)),
                    grounded = isGrounded, sprinting = serverSprinting, aimed = input.aim }
            };
        }

        private static int PositiveModulo(int value, int divisor)
        {
            int remainder = value % divisor;
            return remainder < 0 ? remainder + divisor : remainder;
        }

        private void ApplyAuthoritativeState(PlayerStatePayload state)
        {
            if (controller != null)
                controller.enabled = false;

            transform.position = state.position;
            transform.rotation = Quaternion.Euler(0f, state.yaw, 0f);

            if (controller != null)
                controller.enabled = true;

            verticalVelocity = state.verticalVelocity;
            planarSpeed = state.planarSpeed;
            isGrounded = state.grounded;
            aimHeld = state.aiming;
        }

        internal void SetTransferSerial(uint serial) => transferSerial = serial;

        public void TeleportForRespawn(Vector3 position, Quaternion rotation)
        {
            pendingInputs?.Clear();
            hasStartedServerTicking = hasLastInput = hasProcessedCommandSequence = false;
            lastInput = previousSentInput1 = previousSentInput2 = default;
            sentInputHistoryCount = 0;
            repeatedInputTicks = nextServerTick = 0;
            lastProcessedCommandSequence = 0;
            lastSnapshotTick = -1;
            hasConfirmedFireReference = ownerClockInitialized = hasTickedOnce = false;
            jumpQueued = sprintHeld = aimHeld = serverSprinting = false;
            cachedMove = Vector2.zero;
            networkTimer?.Reset();
            if (inputBuffer != null) System.Array.Clear(inputBuffer, 0, inputBuffer.Length);
            if (stateBuffer != null) System.Array.Clear(stateBuffer, 0, stateBuffer.Length);
            if (serverAimHistory != null) System.Array.Clear(serverAimHistory, 0, serverAimHistory.Length);
            bool controllerWasEnabled = controller != null && controller.enabled;
            if (controller != null)
                controller.enabled = false;

            transform.SetPositionAndRotation(position, rotation);

            if (controller != null)
                controller.enabled = controllerWasEnabled;

            verticalVelocity = 0f;
            planarSpeed = 0f;
            isGrounded = false;
            previousTickPosition = position;
            currentTickPosition = position;
            ownerVisualCorrectionOffset = Vector3.zero;
            remoteSnapshots.Reset();

            ApplyVisualPose(position, rotation, Vector3.zero);
        }

        private void ReplayFrom(int startTick)
        {
            for (int tick = startTick; tick < networkTimer.CurrentTick; tick++)
            {
                int index = tick % BUFFER_SIZE;
                var input = inputBuffer[index];

                // Bỏ qua nếu buffer slot không đúng tick
                if (input.tick != tick)
                    continue;

                transform.rotation = Quaternion.Euler(0f, input.yaw, 0f);
                input = SimulateTick(input, TICK_DT);
                inputBuffer[index] = input;

                stateBuffer[index] = CaptureState(tick);
            }
        }

        // ==========================================
        // REMOTE INTERPOLATION
        // ==========================================

        private void InterpolateRemote()
        {
            if (!remoteSnapshots.TrySample(Time.deltaTime, remoteStartBufferSnapshots, remoteTeleportDistance,
                    out var a, out var b, out float t))
                return;

            transform.position = Vector3.Lerp(a.position, b.position, t);
            transform.rotation = Quaternion.Slerp(
                Quaternion.Euler(0f, a.yaw, 0f),
                Quaternion.Euler(0f, b.yaw, 0f),
                t
            );

            verticalVelocity = Mathf.Lerp(a.verticalVelocity, b.verticalVelocity, t);
            planarSpeed = Mathf.Lerp(a.planarSpeed, b.planarSpeed, t);
            isGrounded = b.grounded;
            aimHeld = b.aiming;
        }

        // ==========================================
        // VISUAL SMOOTH — Owner only, smooth VisualRoot
        // ==========================================

        private void SmoothOwnerVisual()
        {
            if (!IsOwner || visualRoot == null || !hasTickedOnce)
                return;

            float alpha = Mathf.Clamp01(networkTimer.Alpha);

            // Lerp VisualRoot giữa 2 tick positions — PlayerRoot không bị đụng tới
            Vector3 smoothPosition = Vector3.Lerp(
                previousTickPosition,
                currentTickPosition,
                alpha
            );

            // Smooth correction offset về 0 sau reconcile
            // Người chơi thấy correction mượt dần thay vì giật cứng
            if (ownerCorrectionSmoothTime > 0f)
            {
                float decay = 1f - Mathf.Exp(-Time.deltaTime / ownerCorrectionSmoothTime);
                ownerVisualCorrectionOffset = Vector3.Lerp(
                    ownerVisualCorrectionOffset,
                    Vector3.zero,
                    decay
                );
            }
            else
            {
                ownerVisualCorrectionOffset = Vector3.zero;
            }

            ApplyVisualPose(smoothPosition, transform.rotation, ownerVisualCorrectionOffset);
        }

        private void CacheVisualRootPose()
        {
            if (visualRoot == null || hasCachedVisualRootPose)
                return;

            visualRootAuthoredLocalPosition = visualRoot.localPosition;
            visualRootAuthoredLocalRotation = visualRoot.localRotation;
            hasCachedVisualRootPose = true;
        }

        private void ApplyVisualPose(
            Vector3 baseWorldPosition,
            Quaternion rootRotation,
            Vector3 correctionOffset)
        {
            if (visualRoot == null)
                return;

            CacheVisualRootPose();
            visualRoot.SetPositionAndRotation(
                baseWorldPosition
                    + correctionOffset
                    + rootRotation * visualRootAuthoredLocalPosition,
                rootRotation * visualRootAuthoredLocalRotation);
        }

        // ==========================================
        // SIMULATION — Client = Server, same dt
        // ==========================================

        private PlayerInputPayload SimulateTick(PlayerInputPayload input, float dt)
        {
            if (infectionController != null && !infectionController.CanSprint)
                input.sprint = false;

            if (IsServer) serverSprinting = input.sprint && input.move.sqrMagnitude > .01f;
            aimHeld = input.aim;
            if (controller == null)
                controller = GetComponent<CharacterController>();

            if (controller == null || !controller.enabled)
                return input;

            isGrounded = CheckGrounded();

            if (isGrounded && verticalVelocity < 0f)
                verticalVelocity = -2f;

            bool jumping = input.jumpPressed && isGrounded;
            if (jumping)
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * GRAVITY);

            verticalVelocity += GRAVITY * gravityScale * dt;

            Quaternion yawRot = Quaternion.Euler(0f, input.yaw, 0f);
            Vector3 move = yawRot * new Vector3(input.move.x, 0f, input.move.y);

            float currentSpeed = input.sprint
                ? speed
                : speed / walkMultiplier;
            if (playerHealth != null)
                currentSpeed *= playerHealth.TesterMoveSpeedMultiplier;
            if (infectionController != null)
                currentSpeed *= infectionController.MovementSpeedMultiplier;

            planarSpeed = input.move.magnitude * currentSpeed;

            Vector3 totalMove = move * currentSpeed;
            totalMove.y = verticalVelocity;
            totalMove += externalVelocity;

            CollisionFlags collisions = controller.Move(totalMove * dt);
            isGrounded = !jumping && (collisions & CollisionFlags.Below) != 0;

            if (externalVelocity.sqrMagnitude > 0.0001f)
            {
                externalVelocity = Vector3.Lerp(externalVelocity, Vector3.zero, knockbackDecayRate * dt);
                if (externalVelocity.sqrMagnitude < 0.0001f)
                    externalVelocity = Vector3.zero;
            }
            // Fire history must retain the command after simulation applies movement restrictions.
            return input;
        }

        public WeaponStabilityContext StabilityContext => new WeaponStabilityContext {
            normalizedSpeed = Mathf.Clamp01(planarSpeed / Mathf.Max(0.001f, speed)),
            grounded = isGrounded, sprinting = IsSprinting, aimed = aimHeld };

        public bool TryGetPredictedFireAim(uint sequence, out Vector3 direction,
            out bool aimed, out WeaponStabilityContext context)
        {
            direction = default;
            aimed = false;
            context = StabilityContext;
            if (!hasTickedOnce || inputBuffer == null || networkTimer == null) return false;
            int index = PositiveModulo(networkTimer.CurrentTick - 1, BUFFER_SIZE);
            var input = inputBuffer[index];
            if (input.sequence != sequence) return false;
            var state = stateBuffer[index];
            direction = Quaternion.Euler(input.pitch, input.yaw, 0f) * Vector3.forward;
            aimed = input.aim;
            context = new WeaponStabilityContext {
                normalizedSpeed = Mathf.Clamp01(state.planarSpeed / Mathf.Max(0.001f, speed)),
                grounded = state.grounded, sprinting = input.sprint && input.move.sqrMagnitude > 0.01f,
                aimed = aimed };
            return true;
        }

        public bool IsSprinting => (IsServer ? serverSprinting : sprintHeld && cachedMove.sqrMagnitude > 0.01f)
            && (infectionController == null || infectionController.CanSprint);

        private bool CheckGrounded()
        {
            if (controller != null && controller.isGrounded)
            {
                return true;
            }

            if (groundCheck == null)
            {
                return false;
            }

            int maskToUse = groundMask.value != 0 ? groundMask.value : LayerMask.GetMask("Ground");
            if (maskToUse == 0)
            {
                maskToUse = 1 << LayerMask.NameToLayer("Default");
            }

            return Physics.CheckSphere(groundCheck.position, 0.4f, maskToUse, QueryTriggerInteraction.Ignore);
        }

        // ==========================================
        // STATE CAPTURE
        // ==========================================

        private PlayerStatePayload CaptureState(int tick)
        {
            return new PlayerStatePayload
            {
                tick = tick,
                transferSerial = transferSerial,
                lastProcessedCommand = lastProcessedCommandSequence,
                position = transform.position,
                planarSpeed = planarSpeed,
                verticalVelocity = verticalVelocity,
                grounded = isGrounded,
                aiming = aimHeld,
                yaw = transform.eulerAngles.y
            };
        }

        // ==========================================
        // ANIMATION
        // ==========================================

        private void UpdateAnimation()
        {
            UpdateAnimation(Time.deltaTime);
        }

        // Keeping delta time explicit makes the animation handoff deterministic
        // in EditMode tests while preserving the normal runtime call above.
        private void UpdateAnimation(float deltaTime)
        {
            if (characterAnimation == null)
                return;

            characterAnimation.SetBool("Grounded", isGrounded);
            characterAnimation.SetBool("FreeFall", !isGrounded && verticalVelocity < -2f);
            float animationSpeed = planarSpeed <= AnimationStopSpeedThreshold
                ? 0f
                : planarSpeed;
            if (animationSpeed == 0f)
                characterAnimation.SetFloat("Speed", 0f);
            else
                characterAnimation.SetFloat(
                    "Speed",
                    animationSpeed,
                    0.1f,
                    Mathf.Max(0f, deltaTime));
            if (playerVisibility == null)
                playerVisibility = GetComponent<PlayerVisibilityController>();
            if (playerVisibility != null)
                playerVisibility.SetThirdPersonAiming(aimHeld);
            else
                SetAnimatorBoolIfPresent(characterAnimation, "Aiming", aimHeld);
        }

        private static void SetAnimatorBoolIfPresent(
            Animator animator,
            string parameterName,
            bool value)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
                return;

            int hash = Animator.StringToHash(parameterName);
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.nameHash == hash
                    && parameter.type == AnimatorControllerParameterType.Bool)
                {
                    animator.SetBool(hash, value);
                    return;
                }
            }
        }

        // ==========================================
        // KNOCKBACK API
        // ==========================================

        private const float MaxServerKnockbackMagnitude = 20f;

        public bool TryApplyServerKnockback(Vector3 force)
        {
            bool networked = NetworkManager != null && NetworkManager.IsListening;
            if (networked && !IsServer)
                return false;

            if (!IsFinite(force))
                return false;

            Vector3 clampedForce = Vector3.ClampMagnitude(force, MaxServerKnockbackMagnitude);
            externalVelocity += clampedForce;

            if (networked && OwnerClientId != NetworkManager.ServerClientId)
                ApplyKnockbackClientRpc(clampedForce, CreateOwnerClientRpcParams());

            return true;
        }

        // Compatibility for offline callers. Network clients cannot use this to request force.
        public void ApplyKnockback(Vector3 force)
        {
            TryApplyServerKnockback(force);
        }

        [ClientRpc]
        private void ApplyKnockbackClientRpc(Vector3 force, ClientRpcParams rpcParams = default)
        {
            if (!IsServer)
                externalVelocity += force;
        }

        private ClientRpcParams CreateOwnerClientRpcParams()
        {
            return new ClientRpcParams
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new[] { OwnerClientId }
                }
            };
        }

        private static bool IsFinite(Vector3 value)
        {
            return float.IsFinite(value.x)
                && float.IsFinite(value.y)
                && float.IsFinite(value.z);
        }
    }
}
